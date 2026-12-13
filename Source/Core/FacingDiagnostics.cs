using System;
using System.Linq;
using LudeonTK;
using UnityEngine;
using Verse;

namespace MSKF
{
    // Read-only, manually armed trace. Compare DrawPos displacement to Rot4;
    // not a renderer override, not a claim about actual sprite orientation.
    public sealed class FacingDiagnostics : MapComponent
    {
        private Pawn tracked;
        private Vector3 previous;
        private int lastDirection=-1,lastRotation=-1,samples;
        public FacingDiagnostics(Map map):base(map) { }

        [DebugAction("MSKF","Trace selected creature facing",
            allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            if(!Prefs.DevMode)return;
            var state=Find.CurrentMap?.GetComponent<FacingDiagnostics>();
            if(state==null)return;
            if(state.tracked!=null){state.Stop("manual");return;}
            var pawn=Find.Selector.SingleSelectedThing as Pawn;
            if(pawn==null||!pawn.Spawned||pawn.Dead||
                !DefDatabase<CreatureProfileDef>.AllDefsListForReading.Any(p=>p.race==pawn.def))
            {Log.Warning("[MSKF] FACING TRACE: select one registered creature.");return;}
            state.tracked=pawn;state.previous=pawn.DrawPos;state.samples=0;
            state.lastDirection=-1;state.lastRotation=-1;
            Log.Message("[MSKF] FACING TRACE ON: "+pawn.ThingID+" cell="+pawn.Position+
                " rot="+pawn.Rotation.AsInt+" (0=N,1=E,2=S,3=W)");
        }
        private void Stop(string reason)
        {
            Log.Message("[MSKF] FACING TRACE OFF: "+reason+" samples="+samples);
            tracked=null;
        }
        public override void MapComponentUpdate()
        {
            base.MapComponentUpdate();
            if(tracked==null)return;
            try
            {
                if(!Prefs.DevMode||Find.CurrentMap!=map||tracked.Dead||!tracked.Spawned||
                    tracked.Map!=map||Find.Selector.SingleSelectedThing!=tracked)
                {Stop("selection/map/devmode changed");return;}
                var position=tracked.DrawPos;
                var delta=position-previous;
                // Accumulate small per-frame displacements rather than drop slow steps.
                if(delta.x*delta.x+delta.z*delta.z<.0004f)return;
                previous=position;
                if(Mathf.Abs(Mathf.Abs(delta.x)-Mathf.Abs(delta.z))<.005f)return;
                int direction=Mathf.Abs(delta.x)>Mathf.Abs(delta.z)?(delta.x>0?1:3):(delta.z>0?0:2);
                int rotation=tracked.Rotation.AsInt;
                if(direction==lastDirection&&rotation==lastRotation)return;
                lastDirection=direction;lastRotation=rotation;samples++;
                var graphic=tracked.ageTracker.CurKindLifeStage.bodyGraphicData?.Graphic;
                Log.Message("[MSKF] FACING MATERIAL: west="+graphic?.MatWest?.mainTexture?.name+
                    " east="+graphic?.MatEast?.mainTexture?.name+" westFallback="+graphic?.WestFlipped);
                Log.Message("[MSKF] FACING TRACE: "+tracked.ThingID+" cell="+tracked.Position+
                    " motion="+direction+" rot="+rotation+" match="+(direction==rotation)+
                    " job="+(tracked.CurJob?.def?.defName??"none")+" (DrawPos vs Rot4; inspect sprite separately)");
                if(samples>=48)Stop("sample cap");
            }
            catch(Exception ex){Log.Warning("[MSKF] FACING TRACE failed: "+ex);Stop("exception");}
        }
    }
}
