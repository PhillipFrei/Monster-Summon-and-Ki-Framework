using System;
using System.Linq;
using System.Collections.Generic;
using Verse;
using RimWorld;

namespace MSKF
{
    internal static class ActiveImpact
    {
        internal static List<IntVec3> Circle(Map map,IntVec3 center,int radius)=>
            CellRect.CenteredOn(center,radius).Cells.Where(c=>c.InBounds(map)&&
                ActiveMath.Within(c.x-center.x,c.z-center.z,radius)).ToList();

        internal static void Apply(Pawn source,ActiveDef d,Map map,IntVec3 center,Func<bool> valid)
        {
            var cells=Circle(map,center,d.radius);
            FleckMaker.Static(center,map,FleckDefOf.PsycastAreaEffect,d.radius*2);
            var targets=ActiveJob.Contacts(map,cells,source).OrderBy(t=>t.thingIDNumber).ToArray();
            foreach(var t in targets)
            {
                if(!valid())break;
                if(!t.Spawned||t.Map!=map||!ActiveJob.Allowed(source,t,d))continue;
                int damage=t is Pawn?d.damage:d.buildingDamage;
                if(damage<=0)continue;
                if(d.effect==ActiveEffect.Throw&&!GenSight.LineOfSight(center,t.Position,map,true))continue;
                var result=t.TakeDamage(new DamageInfo(DamageDefOf.Blunt,damage,d.penetration,-1,source));
                var victim=t as Pawn;
                if(d.stun>0&&result.totalDamageDealt>0&&victim!=null&&victim.Spawned&&!victim.Downed&&
                    !victim.Dead&&valid()&&ActiveJob.Allowed(source,victim,d))
                    victim.stances.stunner.Notify_DamageApplied(new DamageInfo(DamageDefOf.Stun,d.stun/30f,0,-1,source));
                Log.Message($"[MSKF] {d.defName} at {center} #{t.thingIDNumber} dealt={result.totalDamageDealt} stunned={victim?.stances?.stunner?.Stunned}");
            }
        }
    }

    public sealed class ActiveRock : Projectile
    {
        public override int UpdateRateTicks=>1;
        internal ActiveDef skill;
        private bool spent;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref skill,"mskfSkill");
            Scribe_Values.Look(ref spent,"mskfSpent");
        }
        protected override void Impact(Thing hitThing,bool blockedByShield=false)
        {
            if(!ActiveMath.Claim(ref spent))return;
            var map=Map;
            var caster=Launcher as Pawn;
            var center=Position;
            if(hitThing?.Spawned==true&&hitThing.Map==map)
                center=hitThing.OccupiedRect().Cells.OrderBy(c=>c.DistanceToSquared(Position)).First();
            base.Impact(hitThing,blockedByShield);
            if(blockedByShield||skill==null||caster==null||map==null||!center.InBounds(map))return;
            // Independent projectile after release. Cancel if its owner is no longer on this side.
            if(caster.Destroyed||caster.Faction!=Faction.OfPlayer)return;
            Log.Message($"[MSKF] impact #{thingIDNumber} at {center}");
            ActiveImpact.Apply(caster,skill,map,center,()=>!caster.Destroyed&&caster.Faction==Faction.OfPlayer);
        }
    }
}
