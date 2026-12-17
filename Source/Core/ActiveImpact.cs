using System;
using System.Linq;
using System.Collections.Generic;
using Verse;
using UnityEngine;
using RimWorld;

namespace MSKF
{
    internal static class ActiveImpact
    {
        internal static List<IntVec3> Circle(Map map,IntVec3 center,int radius)=>
            CellRect.CenteredOn(center,radius).Cells.Where(c=>c.InBounds(map)&&
                ActiveMath.Within(c.x-center.x,c.z-center.z,radius)).ToList();

        internal static void Apply(Pawn source,ActiveDef d,Map map,IntVec3 center,Func<bool> valid,
            bool manual=false,HashSet<int> hits=null)
        {
            var cells=Circle(map,center,d.radius);
            // Visual-only effects, independent from the damage transaction.
            // Use RimWorld's native dust and flying stone flecks, not a psychic ring.
            try { GroundEffects(d,map,center); }
            catch(Exception ex) { Log.Warning("[MSKF] impact visual unavailable: "+ex.Message); }
            var targets=ActiveJob.Contacts(map,cells,source).OrderBy(t=>t.thingIDNumber).ToArray();
            int attempted=0,damaged=0,filtered=0;
            foreach(var t in targets)
            {
                if(!valid())break;
                if(!t.Spawned||t.Map!=map)continue;
                bool structure=d.effect==ActiveEffect.Quake&&t is Building&&t.def.destroyable&&t.def.useHitPoints;
                if(!structure&&!ActiveJob.Allowed(source,t,d,manual)){filtered++;continue;}
                int damage=t is Pawn?d.damage:
                    t.def.building?.isNaturalRock==true&&d.rockDamage>0?d.rockDamage:d.buildingDamage;
                if(damage<=0)continue;
                if(d.effect==ActiveEffect.Throw)
                {
                    bool visible=t is Pawn body&&map.GetComponent<FootprintCollision>() is FootprintCollision collision?
                        collision.Cells(body).Any(c=>cells.Contains(c)&&GenSight.LineOfSight(center,c,map,true)):
                        GenSight.LineOfSight(center,t.Position,map,true);
                    if(!visible)continue;
                }
                if(hits!=null&&!hits.Add(t.thingIDNumber))continue;
                attempted++;
                var result=t.TakeDamage(new DamageInfo(DamageDefOf.Blunt,damage,d.penetration,-1,source));
                if(result.totalDamageDealt>0)damaged++;
                var victim=t as Pawn;
                if(d.stun>0&&result.totalDamageDealt>0&&victim!=null&&victim.Spawned&&!victim.Downed&&
                    !victim.Dead&&valid()&&ActiveJob.Allowed(source,victim,d,manual))
                    victim.stances.stunner.Notify_DamageApplied(new DamageInfo(DamageDefOf.Stun,d.stun/30f,0,-1,source));
                Log.Message($"[MSKF] {d.defName} at {center} #{t.thingIDNumber} dealt={result.totalDamageDealt} stunned={victim?.stances?.stunner?.Stunned}");
            }
            Log.Message($"[MSKF] {d.defName} impact summary manual={manual} contacts={targets.Length} filtered={filtered} attempted={attempted} damaged={damaged}");
        }

        private static void GroundEffects(ActiveDef d,Map map,IntVec3 center)
        {
            // Fixed angular spread; keep cosmetic random draws out of combat RNG.
            Rand.PushState();
            try
            {
                bool quake=d.effect==ActiveEffect.Quake;
                if(quake&&Find.CurrentMap==map)Find.CameraDriver.shaker.DoShake(0.8f,45);
                int count=quake?18:12;
                for(int i=0;i<count;i++)
                {
                    float angle=360f*i/count;
                    float distance=quake?d.radius*(i%3+1)/4f:0.35f;
                    var c=center+new IntVec3(Mathf.RoundToInt(Mathf.Sin(angle*Mathf.Deg2Rad)*distance),0,
                        Mathf.RoundToInt(Mathf.Cos(angle*Mathf.Deg2Rad)*distance));
                    if(!c.InBounds(map))continue;
                    FleckMaker.ThrowDustPuff(c,map,quake?1.1f:0.75f);
                    var fragment=FleckMaker.GetDataStatic(c.ToVector3Shifted(),map,FleckDefOf.Stone,
                        0.24f+(i%4)*0.07f);
                    fragment.velocityAngle=angle;
                    fragment.velocitySpeed=quake?1.1f+(i%3)*0.5f:3f+(i%4)*0.8f;
                    fragment.rotation=angle;
                    fragment.rotationRate=(i%2==0?1:-1)*120f;
                    fragment.airTimeLeft=0.35f+(i%3)*0.12f;
                    map.flecks.CreateFleck(fragment);
                }
            }
            finally { Rand.PopState(); }
        }
    }

    public sealed class ActiveRock : Projectile
    {
        public override int UpdateRateTicks=>1;
        internal ActiveDef skill;
        internal bool manual;
        private bool spent;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref skill,"mskfSkill");
            Scribe_Values.Look(ref spent,"mskfSpent");
            Scribe_Values.Look(ref manual,"mskfManual",false);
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
            ActiveImpact.Apply(caster,skill,map,center,()=>!caster.Destroyed&&caster.Faction==Faction.OfPlayer,manual);
        }
    }
}
