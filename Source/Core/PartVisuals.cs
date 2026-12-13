using RimWorld;
using UnityEngine;
using Verse;

namespace MSKF
{
    // Screen-facing damage marks on top of intact original art. Independent from
    // combat geometry, with side-view offsets for the visible joints.
    internal sealed class PartVisuals
    {
        private readonly CreatureProfileDef profile;
        private readonly BodyPartRecord[] parts;
        private readonly int[] damage;
        private int refresh=-1;
        internal PartVisuals(ActivePawn pawn,CreatureProfileDef definition)
        {
            profile=definition;
            parts=new BodyPartRecord[profile.hitZones.Count];
            damage=new int[parts.Length];
            for(int i=0;i<parts.Length;i++)parts[i]=BodyPartMapping.Resolve(pawn.def,profile.hitZones[i]);
        }

        internal void Draw(ActivePawn pawn,Vector3 position)
        {
            if(pawn.Dead||pawn.Downed||!pawn.Spawned||pawn.Position.Fogged(pawn.Map)||pawn.IsPsychologicallyInvisible())return;
            int now=Find.TickManager.TicksGame;
            if(now>=refresh)
            {
                refresh=now+15;
                var set=pawn.health.hediffSet;
                for(int i=0;i<parts.Length;i++)
                {
                    var part=parts[i];
                    if(part==null)continue;
                    damage[i]=ActiveMath.DamageStage(set.PartIsMissing(part),set.GetPartHealth(part),part.def.GetMaxHealth(pawn));
                }
            }
            position.y=AltitudeLayer.MetaOverlays.AltitudeFor();
            for(int i=0;i<parts.Length;i++)
            {
                if(damage[i]==0)continue;
                var z=profile.hitZones[i];
                float x=z.offsetX;
                if(pawn.Rotation==Rot4.South)x=-x;
                if(pawn.Rotation.IsHorizontal)x=x*.40f+(pawn.Rotation==Rot4.East?1:-1)*z.sideShift;
                var center=position+new Vector3(x,0,z.offsetZ);
                var color=damage[i]==1?SimpleColor.Yellow:SimpleColor.Red;
                var a=new Vector3(.13f,0,.17f);
                var b=new Vector3(-.13f,0,.17f);
                if(damage[i]==3)
                {
                    GenDraw.DrawLineBetween(center-a,center+a,color,.085f);
                    GenDraw.DrawLineBetween(center-b,center+b,color,.085f);
                }
                else
                {
                    var tip=new Vector3(.07f,0,.01f);
                    GenDraw.DrawLineBetween(center+b,center+tip,color,.045f);
                    GenDraw.DrawLineBetween(center+tip,center-tip,color,.045f);
                    GenDraw.DrawLineBetween(center-tip,center-b,color,.045f);
                }
            }
        }
    }
}
