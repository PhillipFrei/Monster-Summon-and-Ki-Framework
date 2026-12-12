using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MSKF
{
    // A selected-source visualisation of the same policy used by native ability gates.
    // No target flags or modifications; only visible targets with known native abilities.
    public sealed class AuraFeedback : MapComponent
    {
        internal sealed class Snapshot
        {
            internal readonly List<Pawn> targets=new List<Pawn>();
            internal int abilities;
        }
        private Pawn cachedPawn;
        private IntVec3 cachedPosition;
        private SuppressionMode cachedMode;
        private int cachedFrame=-100;
        private Snapshot cached;
        public AuraFeedback(Map map):base(map) { }

        internal Snapshot For(Pawn source,CreatureProfileDef profile,SuppressionMode mode)
        {
            if(source==null||profile?.suppressionAura==null||source.Map!=map||
                mode==SuppressionMode.Off||!SuppressionAura.Usable(source,profile,map)||
                !SuppressionNativeHooks.IsReady)return null;
            int frame=Time.frameCount;
            if(cached!=null&&cachedPawn==source&&cachedPosition==source.Position&&cachedMode==mode&&
                frame>=cachedFrame&&frame-cachedFrame<15)return cached;
            var result=new Snapshot();
            try
            {
                foreach(var target in map.mapPawns.AllPawnsSpawned)
                {
                    if(target==null||target.Dead||!target.Spawned||target.abilities==null||target.Position.Fogged(map)||
                        !SuppressionMath.InRange(source.Position.x,source.Position.z,target.Position.x,target.Position.z,profile.suppressionAura.radius))
                        continue;
                    int count=0;
                    foreach(var ability in target.abilities.AllAbilitiesForReading)
                    {
                        string category=SuppressionNativeHooks.Category(ability);
                        if(category!=null&&SuppressionAura.Matches(source,profile,mode,target,category,ability.def))count++;
                    }
                    if(count>0){result.targets.Add(target);result.abilities+=count;}
                }
            }
            catch(Exception ex)
            {
                Log.ErrorOnce("[MSKF] Aura feedback unavailable: "+ex,1846419032);
                return null;
            }
            cachedPawn=source;cachedPosition=source.Position;cachedMode=mode;cachedFrame=frame;cached=result;
            return result;
        }

        public override void MapComponentUpdate()
        {
            base.MapComponentUpdate();
            if(Find.CurrentMap!=map)return;
            AuraFieldDrawing.Draw(map);
            var pawn=Find.Selector.SingleSelectedThing as Pawn;
            if(pawn==null||pawn.Map!=map||
                (!PlayerAuraState.IsFunctioning(pawn,out var profile,out var mode)&&
                 !SuppressionAura.TryDebugSource(pawn,out profile,out mode)))
            {cached=null;cachedPawn=null;return;}
            var color=mode==SuppressionMode.PsychicOnly?SimpleColor.Yellow:
                mode==SuppressionMode.PsychicAndMagic?SimpleColor.Green:SimpleColor.Red;
            // Position, not interpolated DrawPos: exactly matches the cell-distance query.
            var center=pawn.Position.ToVector3Shifted();
            center.y=AltitudeLayer.MetaOverlays.AltitudeFor();
            float radius=profile.suppressionAura.radius;
            const int segments=96;
            for(int i=0;i<segments;i++)
            {
                float a=i*Mathf.PI*2f/segments,b=(i+1)*Mathf.PI*2f/segments;
                GenDraw.DrawLineBetween(center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius,
                    center+new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*radius,color,.055f);
            }
            var snapshot=For(pawn,profile,mode);
            if(snapshot==null)return;
            foreach(var target in snapshot.targets)
            {
                if(target==null||!target.Spawned||target.Map!=map||target.Dead||target.Position.Fogged(map))continue;
                var pos=target.DrawPos;pos.y=center.y;
                float r=.36f;
                GenDraw.DrawLineBetween(pos+new Vector3(-r,0,-r),pos+new Vector3(r,0,r),color,.09f);
                GenDraw.DrawLineBetween(pos+new Vector3(-r,0,r),pos+new Vector3(r,0,-r),color,.09f);
            }
        }
    }
}
