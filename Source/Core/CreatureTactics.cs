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
                profile.activeSkills[0].icon,()=>p.autoSkills,p.ToggleAuto);
        }

        private static bool SafeLane(ActivePawn p,IntVec3 dest)
        {
            var diff=dest-p.Position;
            var last=p.Position;
            foreach(var step in ActiveMath.Line(diff.x,diff.z))
            {
                var cell=p.Position+new IntVec3(step.x,0,step.z);
                var sweep=ActiveJob.Sweep(p,last,cell).ToArray();
                if(ActiveJob.Contacts(p.Map,sweep,p).OfType<Pawn>().Any(other=>!other.HostileTo(p)))return false;
                foreach(var c in sweep)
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
                p.jobs.jobQueue.Count!=0||p.pather.Moving||
                p.stances.FullBodyBusy||!IndependentPlayerControl.CanIssueOrders(p)||!CreatureGizmos.TryProfile(p,out var profile))return;
            if(p.CurJob!=null&&p.CurJobDef!=JobDefOf.Wait_Combat&&p.CurJobDef!=JobDefOf.Wait&&!p.CurJobDef.isIdle)return;
            var enemies=p.Map.mapPawns.AllPawnsSpawned.Where(v=>v!=p&&!v.Dead&&!v.Downed&&
                v.HostileTo(p)&&(p.ward==null||v.Position.InHorDistOf(p.ward.Position,profile.guardRange))&&v.Position.InHorDistOf(p.Position,profile.scanRange)&&!v.Position.Fogged(p.Map))
                .OrderBy(v=>v.Position.DistanceToSquared(p.Position)).ThenBy(v=>v.thingIDNumber).Take(12).ToList();
            if(enemies.Count==0)return;
            int best=0;
            ActiveDef choice=null;
            var aim=IntVec3.Invalid;
            foreach(var d in profile.activeSkills)
            {
                if(d==null||d.effect==ActiveEffect.Hurl||d.effect==ActiveEffect.Repair||d.autoPriority<=0||d.friendlyFire||!CreatureAbilityApi.Query(p,d,AbilitySource.Autonomous).Available)continue;
                foreach(var target in enemies)
                {
                    var point=d.effect==ActiveEffect.Quake?p.Position:target.Position;
                    if(!CreatureAbilityApi.Query(p,d,AbilitySource.Autonomous,point).Available)continue;
                    bool roll=d.effect==ActiveEffect.Roll;
                    if(roll&&!SafeLane(p,point))continue;
                    if(d.effect==ActiveEffect.Quake&&ActiveJob.Contacts(p.Map,ActiveImpact.Circle(p.Map,point,d.radius),p)
                        .Any(t=>t is Building&&t.def.destroyable&&t.def.useHitPoints&&t.Faction!=null&&!t.HostileTo(p)))continue;
                    int count=roll?1:enemies.Count(v=>v.Position.InHorDistOf(point,d.radius));
                    int score=ActiveMath.Score(d.autoPriority,count,d.minTargets);
                    if(score>best){best=score;choice=d;aim=point;}
                    if(d.effect==ActiveEffect.Quake)break;
                }
            }
            if(choice==null)
            {
                // Use the ordinary footprint-aware melee job, not a second combat engine.
                // GuardDuty owns its own pursuit. An anchored creature cannot pursue.
                if(p.ward!=null||p.Anchored||!PlayerFootprintOrders.IsPlayerActor(p)||
                    Find.TickManager.TicksGame<p.autoRetryAt)return;
                var meleeStatus=PartAbilityRules.Evaluate(p,profile,"melee",out _);
                if(meleeStatus!=PartAbilityStatus.Available&&meleeStatus!=PartAbilityStatus.NotConfigured)return;
                var enemy=enemies[0];
                var melee=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("MSKF_FootprintMelee"),enemy);
                melee.playerForced=true; // existing player-job validation and repeated native attacks
                p.autoMeleeJob=melee.loadID;
                p.autoRetryAt=Find.TickManager.TicksGame+180;
                Log.Message($"[MSKF] auto melee #{p.thingIDNumber} -> {enemy.thingIDNumber}");
                p.jobs.StartJob(melee,JobCondition.InterruptForced);
                p.autoMeleeJob=p.CurJob==melee?melee.loadID:-1;
                return;
            }
            Log.Message($"[MSKF] auto #{p.thingIDNumber} {choice.defName} at {aim} score={best}");
            CreatureAbilityApi.TryStart(p,choice,aim,out _,AbilitySource.Autonomous);
        }
    }
}
