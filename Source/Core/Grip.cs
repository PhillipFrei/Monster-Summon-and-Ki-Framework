using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MSKF
{
    internal sealed class Grip
    {
        private readonly Pawn actor,victim;
        private readonly BodyPartRecord arm;
        private readonly float health;
        private readonly IntVec3 origin;
        private readonly Map map;
        private readonly ActiveDef skill;
        private readonly ActiveJob owner;
        private readonly bool manual;
        private readonly int deadline;

        internal static bool Eligible(Pawn p,ActiveDef d,Pawn v,bool manual=true)
        {
            if(!CombatTargets.Attackable(p,v,manual)||v.InBed()||
                v.BodySize>d.maxSize||v.BodySize>=p.BodySize||v.ParentHolder is Pawn)return false;
            var state=p.Map.GetComponent<FootprintCollision>();
            return state.RadiusFor(v)==0&&state.Shape(p).Expand(1).Contains(v.Position.x,v.Position.z)
                &&GenSight.LineOfSight(p.Position,v.Position,p.Map,true);
        }

        internal static bool Lane(Pawn p,ActiveDef d,Pawn v,IntVec3 dest,bool manual=true)
        {
            if(!Eligible(p,d,v,manual)||!dest.IsValid||!dest.InBounds(p.Map))return false;
            var diff=dest-v.Position;
            if(diff==IntVec3.Zero||!ActiveMath.Within(diff.x,diff.z,d.range))return false;
            var state=p.Map.GetComponent<FootprintCollision>();
            var prev=v.Position;
            foreach(var step in ActiveMath.Line(diff.x,diff.z))
            {
                var cell=v.Position+new IntVec3(step.x,0,step.z);
                foreach(var s in ActiveMath.Sweep(prev.x,prev.z,cell.x-prev.x,cell.z-prev.z,0))
                {
                    var c=new IntVec3(s.x,0,s.z);
                    if(c!=prev&&!state.SpaceFree(c,0))return false;
                }
                prev=cell;
            }
            return true;
        }

        internal static void Target(Pawn p,ActiveDef d)
        {
            Find.Targeter.BeginTargeting(new TargetingParameters{canTargetPawns=true,canTargetBuildings=false},a=>{
                var v=a.Pawn;
                Find.Targeter.BeginTargeting(new TargetingParameters{canTargetLocations=true,canTargetPawns=false,canTargetBuildings=false},
                    b=>{
                        if(p.Map==Find.CurrentMap)
                            CreatureAbilityApi.TryStart(p,d,a,out _,AbilitySource.Manual,b);
                    },b=>{
                        if(!v.Spawned||v.Map!=Find.CurrentMap||!b.IsValid)return;
                        GenDraw.DrawRadiusRing(v.Position,d.range);
                        if(b.Cell.InBounds(v.Map))GenDraw.DrawFieldEdges(new List<IntVec3>{b.Cell},Lane(p,d,v,b.Cell)?Color.green:Color.red);
                    },b=>p.Map==Find.CurrentMap&&CreatureAbilityApi.Query(p,d,AbilitySource.Manual,a,b).Available,p);
            },null,a=>p.Map==Find.CurrentMap&&CreatureAbilityApi.Query(p,d,AbilitySource.Manual,a).Available,p);
        }

        private Grip(ActiveJob job,Pawn p,ActiveDef d,Pawn v,BodyPartRecord part,bool manual)
        {
            owner=job;actor=p;skill=d;victim=v;origin=v.Position;map=p.Map;this.manual=manual;
            arm=part;health=part==null?0:p.health.hediffSet.GetPartHealth(part);
            deadline=Find.TickManager.TicksGame+d.warmup+60;
        }

        internal static Grip Begin(ActiveJob job,Pawn p,ActiveDef d,Job order)
        {
            var v=order.targetA.Pawn;
            if(!Lane(p,d,v,order.targetB.Cell,order.playerForced))return null;
            var state=p.Map.GetComponent<FootprintCollision>();
            if(state.Held(v))return null;
            if(!CreatureGizmos.TryProfile(p,out var profile))return null;
            BodyPartRecord part=null;
            if(profile.experimentalAnatomyEffects)
            {
                part=new[]{d.gripPart,d.secondGripPart}.Where(x=>x!=null)
                    .Select(x=>BodyPartMapping.Resolve(p.def,x,0)).FirstOrDefault(x=>x!=null&&
                        !p.health.hediffSet.PartIsMissing(x)&&PartAbilityMath.Usable(p.health.hediffSet.GetPartHealth(x),x.def.GetMaxHealth(p),.25f));
                if(part==null)return null;
            }
            var grip=new Grip(job,p,d,v,part,order.playerForced);
            state.grips[v]=grip;
            return grip;
        }

        internal bool Attached=>actor.Spawned&&actor.Map==map&&actor.jobs.curDriver==owner&&
            Find.TickManager.TicksGame<=deadline&&!actor.Dead&&!actor.Downed&&actor.Drafted&&
            CombatTargets.Attackable(actor,victim,manual)&&victim.Map==map&&victim.Position==origin&&
            (arm==null||actor.health.hediffSet.GetPartHealth(arm)>=health&&!actor.health.hediffSet.PartIsMissing(arm));
        internal void Release()
        {
            var grips=map.GetComponent<FootprintCollision>().grips;
            if(grips.TryGetValue(victim,out var current)&&current==this)grips.Remove(victim);
        }
        internal bool Throw(IntVec3 dest)
        {
            if(!Attached||!Lane(actor,skill,victim,dest,manual))return false;
            Release();
            float resistance=Mathf.Clamp01(victim.GetStatValue(StatDefOf.MeleeDodgeChance)+skill.sizeResistance*victim.BodySize/actor.BodySize);
            if(Rand.Chance(resistance)){Log.Message("[MSKF] grip resisted");return false;}
            victim.pather.StopDead();
            victim.Position=dest;
            victim.Notify_Teleported();
            if(victim.Spawned&&victim.Position==dest&&victim.Map==map&&CombatTargets.Damageable(actor,victim,manual))
            {
                var hit=victim.TakeDamage(new DamageInfo(DamageDefOf.Blunt,skill.damage,skill.penetration,-1,actor));
                Log.Message($"[MSKF] throw #{victim.thingIDNumber} at {dest} dealt={hit.totalDamageDealt}");
            }
            return true;
        }
    }
}
