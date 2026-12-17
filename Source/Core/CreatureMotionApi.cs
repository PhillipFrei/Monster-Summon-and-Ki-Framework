using System;
using System.Runtime.CompilerServices;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    public enum CreatureMotion { Move, Melee }
    public readonly struct MotionAvailability
    {
        public readonly AbilityBlock Block;
        public readonly string Reason;
        public readonly bool FootprintAware;
        // Availability means valid command/placement, not a path guarantee.
        public bool Available=>Block==AbilityBlock.None;
        internal MotionAvailability(AbilityBlock b,string r,bool footprint)
        {Block=b;Reason=r;FootprintAware=footprint;}
    }

    public static class CreatureMotionApi
    {
        private static readonly ConditionalWeakTable<Pawn,AbilityLifecycle> executions=
            new ConditionalWeakTable<Pawn,AbilityLifecycle>();
        private static AbilityLifecycle Ledger(Pawn p)=>p is ActivePawn a?a.motionLifecycle:
            executions.GetValue(p,_=>new AbilityLifecycle());
        private static bool TryLedger(Pawn p,out AbilityLifecycle ledger)
        {
            ledger=null;
            if(p==null)return false;
            if(p is ActivePawn a){ledger=a.motionLifecycle;return true;}
            return executions.TryGetValue(p,out ledger);
        }
        internal static void CancelLoaded(Pawn p,Job job,CreatureMotion kind)=>
            Ledger(p).CancelLoaded(job.loadID,kind.ToString());

        public static MotionAvailability Query(Pawn p,CreatureMotion kind,LocalTargetInfo? target=null)
            => QueryForSource(p,kind,target,AbilitySource.Manual);

        private static MotionAvailability QueryForSource(Pawn p,CreatureMotion kind,LocalTargetInfo? target,AbilitySource source)
        {
            bool footprint=false;
            MotionAvailability Result(AbilityBlock b,string reason)=>new MotionAvailability(b,reason,footprint);
            if(!Enum.IsDefined(typeof(CreatureMotion),kind))
                return Result(AbilityBlock.InvalidDefinition,"MSKF_NoControl".Translate());
            if(!IndependentPlayerControl.CanIssueOrders(p)||!p.Drafted||p.Map==null||
                !CreatureGizmos.TryProfile(p,out var profile)||p.stances.stunner.Stunned)
                return Result(AbilityBlock.Control,"MSKF_NoControl".Translate());
            if(p is ActivePawn a&&a.Anchored)return Result(AbilityBlock.Anchored,"MSKF_Anchored".Translate());
            footprint=profile.experimentalGroundCollision&&(profile.collisionWidth>1||profile.collisionLength>1);
            if(footprint&&(!PlayerFootprintOrders.IsReady||PlayerFootprintOrders.RadiusFor(p.def)==0))
                return Result(AbilityBlock.Control,"MSKF_NoControl".Translate());
            var part=PartAbilityRules.Evaluate(p,profile,kind==CreatureMotion.Move?"groundMove":"melee",out _);
            if(part!=PartAbilityStatus.Available&&part!=PartAbilityStatus.NotConfigured)
                return Result(AbilityBlock.Anatomy,"MSKF_Parts".Translate());
            if(target.HasValue)
            {
                var t=target.Value;
                if(!t.IsValid||!t.Cell.InBounds(p.Map)||t.Cell.Fogged(p.Map))
                    return Result(AbilityBlock.InvalidTarget,"MSKF_AbilityInvalidTarget".Translate());
                if(kind==CreatureMotion.Melee)
                {
                    var v=t.Pawn;
                    if(!CombatTargets.Attackable(p,v,source==AbilitySource.Manual))
                        return Result(AbilityBlock.InvalidTarget,"MSKF_AbilityInvalidTarget".Translate());
                }
                else if(t.HasThing||!t.Cell.Standable(p.Map)||footprint&&
                    p.Map.GetComponent<FootprintCollision>()?.CanOccupyAny(p,t.Cell)!=true)
                    return Result(AbilityBlock.InvalidDestination,"MSKF_AbilityInvalidTarget".Translate());
            }
            return Result(AbilityBlock.None,null);
        }

        public static bool TryStart(Pawn p,CreatureMotion kind,LocalTargetInfo target,out MotionAvailability result,
            AbilitySource source=AbilitySource.Manual)=>Start(p,kind,target,out result,source,false,out _);

        internal static bool TryDelegated(Pawn p,CreatureMotion kind,LocalTargetInfo target,bool guard,out Job job)=>
            Start(p,kind,target,out _,AbilitySource.Autonomous,guard,out job);

        private static bool Start(Pawn p,CreatureMotion kind,LocalTargetInfo target,out MotionAvailability result,
            AbilitySource source,bool guard,out Job job)
        {
            job=null;result=QueryForSource(p,kind,target,source);
            if(!result.Available)return false;
            if(!Enum.IsDefined(typeof(AbilitySource),source)){result=new MotionAvailability(AbilityBlock.InvalidDefinition,
                "MSKF_NoControl".Translate(),result.FootprintAware);return false;}
            if(source==AbilitySource.Autonomous)
            {
                if(!(p is ActivePawn active)||!active.AutomationReady||(!active.autoSkills&&!(guard&&active.ward!=null)))
                {result=new MotionAvailability(AbilityBlock.AutonomousDisabled,"MSKF_NoControl".Translate(),result.FootprintAware);return false;}
                if(p.jobs.jobQueue.Count!=0||p.pather.Moving||p.stances.FullBodyBusy||
                    p.CurJob!=null&&!p.CurJobDef.isIdle&&p.CurJobDef!=JobDefOf.Wait&&p.CurJobDef!=JobDefOf.Wait_Combat)
                {result=new MotionAvailability(AbilityBlock.Busy,"MSKF_Channel".Translate(),result.FootprintAware);return false;}
            }
            var def=kind==CreatureMotion.Move?JobDefOf.Goto:JobDefOf.AttackMelee;
            if(result.FootprintAware)
                def=DefDatabase<JobDef>.GetNamedSilentFail(kind==CreatureMotion.Move?"MSKF_FootprintMove":"MSKF_FootprintMelee");
            if(def==null)
            {result=new MotionAvailability(AbilityBlock.InvalidDefinition,"MSKF_NoControl".Translate(),result.FootprintAware);return false;}
            job=JobMaker.MakeJob(def,target);
            // Delegated player movement uses the same scoped repeated-melee job
            // validation as manual movement, not an unrestricted hostile AI path.
            job.playerForced=true;
            var ledger=Ledger(p);
            ledger.Accept(job.loadID,kind.ToString());
            bool ok=false;
            try
            {
                if(source==AbilitySource.Manual)ok=p.jobs.TryTakeOrderedJob(job,JobTag.Misc,false);
                else{p.jobs.StartJob(job,JobCondition.InterruptForced);ok=p.CurJob==job;}
            }
            catch(Exception ex){Log.Error("[MSKF] motion order rejected: "+ex);}
            if(ok)return true;
            ledger.Advance(job.loadID,AbilityStage.Failed,"native rejected");
            result=new MotionAvailability(AbilityBlock.NativeRejected,"MSKF_AbilityOrderFailed".Translate(),result.FootprintAware);
            return false;
        }

        public static AbilityExecution LastExecution(Pawn p)
        {
            if(p==null||!TryLedger(p,out var l))return new AbilityExecution(null);
            return new AbilityExecution(l);
        }
        // Native 1x1 job completion is not tracked by this adapter; only acceptance
        // is known. Footprint driver results are recorded exactly once.
        internal static void Running(Pawn p,Job job,CreatureMotion kind)
        {
            var l=Ledger(p);
            if(l.JobId!=job.loadID)l.Accept(job.loadID,kind.ToString());
            if(l.Stage==AbilityStage.Accepted)l.Advance(job.loadID,AbilityStage.WarmingUp);
            if(l.Stage==AbilityStage.WarmingUp)l.Advance(job.loadID,AbilityStage.Executing);
        }
        internal static void Finished(Pawn p,Job job,JobCondition condition)
        {
            if(TryLedger(p,out var l))
                l.Advance(job.loadID,condition==JobCondition.Succeeded?AbilityStage.Succeeded:
                    condition==JobCondition.Errored||condition==JobCondition.Incompletable?AbilityStage.Failed:AbilityStage.Cancelled,
                    condition.ToString());
        }
        public static bool TryCancel(Pawn p,int id)
        {
            if(!IndependentPlayerControl.CanIssueOrders(p)||!TryLedger(p,out var l)||
                l.JobId!=id||l.Terminal||p.CurJob?.loadID!=id)return false;
            p.pather.StopDead();p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            l.Advance(id,AbilityStage.Cancelled,"cancelled");
            return true;
        }
    }
}
