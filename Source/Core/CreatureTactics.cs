using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    internal static class CreatureTactics
    {
        internal static IEnumerable<Gizmo> Commands(Pawn pawn,CreatureProfileDef profile)
        {
            if(!(pawn is ActivePawn p)||Find.Selector.NumSelected!=1||profile.activeSkills.Count==0)yield break;
            if(profile.guardRange>0)foreach(var g in GuardDuty.Commands(p,profile.activeSkills[0].icon))yield return g;
            if(profile.fortressFactor<1)
                yield return CreatureGizmos.Toggle("MSKF_Fortress".Translate(),"MSKF_FortressDesc".Translate(),
                    profile.activeSkills[0].icon,()=>p.Anchored,p.ToggleFortress,
                    !p.anchored&&(!p.Drafted||p.jobs.curDriver is ActiveJob)?"MSKF_NoControl".Translate().ToString():null);
            yield return CreatureGizmos.Toggle("MSKF_Auto".Translate(),"MSKF_AutoDesc".Translate(),
                profile.activeSkills[0].icon,()=>p.autoSkills,()=>p.autoSkills=!p.autoSkills);
        }

        private static bool SafeLane(ActivePawn p,IntVec3 dest)
        {
            var diff=dest-p.Position;
            var last=p.Position;
            foreach(var step in ActiveMath.Line(diff.x,diff.z))
            {
                var cell=p.Position+new IntVec3(step.x,0,step.z);
                foreach(var c in ActiveJob.Sweep(last,cell))
                {
                    if(!c.InBounds(p.Map)||!c.Standable(p.Map)||c.GetEdifice(p.Map)!=null)return false;
                    foreach(var t in c.GetThingList(p.Map))
                        if(t is Pawn other&&other!=p&&!other.HostileTo(p))return false;
                }
                last=cell;
            }
            return true;
        }

        internal static void Think(ActivePawn p)
        {
            if(!p.autoSkills||!p.Spawned||!p.Drafted||p.Dead||p.Downed||p.InMentalState||
                p.jobs.jobQueue.Count!=0||p.CurJob?.playerForced==true||p.pather.Moving||
                p.stances.FullBodyBusy||!CreatureGizmos.TryProfile(p,out var profile))return;
            if(p.CurJob!=null&&p.CurJobDef!=JobDefOf.Wait_Combat&&p.CurJobDef!=JobDefOf.Wait&&!p.CurJobDef.isIdle)return;
            var enemies=p.Map.mapPawns.AllPawnsSpawned.Where(v=>v!=p&&!v.Dead&&!v.Downed&&
                v.HostileTo(p)&&(p.ward==null||v.Position.InHorDistOf(p.ward.Position,profile.guardRange))&&v.Position.InHorDistOf(p.Position,profile.scanRange)&&!v.Position.Fogged(p.Map))
                .OrderBy(v=>v.Position.DistanceToSquared(p.Position)).ThenBy(v=>v.thingIDNumber).Take(12).ToList();
            int best=0;
            ActiveDef choice=null;
            var aim=IntVec3.Invalid;
            foreach(var d in profile.activeSkills)
            {
                if(d==null||d.effect==ActiveEffect.Hurl||d.effect==ActiveEffect.Repair||d.autoPriority<=0||d.friendlyFire||ActiveOrders.Gate(p,d)!=null||d.ConfigErrors().Any())continue;
                foreach(var target in enemies)
                {
                    var point=d.effect==ActiveEffect.Quake?p.Position:target.Position;
                    if(!ActiveOrders.Valid(p,d,point))continue;
                    bool roll=d.effect==ActiveEffect.Roll;
                    if(roll&&!SafeLane(p,point))continue;
                    int count=roll?1:enemies.Count(v=>v.Position.InHorDistOf(point,d.radius));
                    int score=ActiveMath.Score(d.autoPriority,count,d.minTargets);
                    if(score>best){best=score;choice=d;aim=point;}
                    if(d.effect==ActiveEffect.Quake)break;
                }
            }
            if(choice==null)return;
            Log.Message($"[MSKF] auto #{p.thingIDNumber} {choice.defName} at {aim} score={best}");
            p.jobs.StartJob(JobMaker.MakeJob(choice.job,aim),JobCondition.InterruptForced);
        }
    }
}
