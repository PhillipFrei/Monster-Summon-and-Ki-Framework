using System;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    public readonly struct AbilityAvailability
    {
        public readonly AbilityBlock Block;
        public readonly string Reason;
        public readonly long CooldownTicks;
        public readonly int Range, Cost, WarmupTicks, Damage, Radius;
        public readonly ActiveEffect? Effect;
        public readonly string Category, Description, RequiredRule, AlternativeRule;
        public readonly ThingDef Material;
        public readonly Thing SuggestedMaterial;
        public bool Available=>Block==AbilityBlock.None;
        internal AbilityAvailability(ActiveDef d,AbilityBlock block,string reason,long cooldown,Thing stock)
        {
            Block=block;Reason=reason;CooldownTicks=cooldown;Range=d?.range??0;Cost=d?.cost??0;
            WarmupTicks=d?.warmup??0;Material=d?.material;SuggestedMaterial=stock;
            Damage=d?.damage??0;Radius=d?.radius??0;Effect=d?.effect;Category=d?.category;
            RequiredRule=d?.rule;AlternativeRule=d?.alternateRule;
            Description=d==null?null:(d.defName+"Desc").Translate(d.range,d.damage,d.cooldown,d.buildingDamage,d.radius,d.stun,d.cost,d.heal).ToString();
        }
    }

    public readonly struct AbilityExecution
    {
        public readonly int JobId;
        public readonly AbilityStage Stage;
        public readonly string Ability,Reason;
        internal AbilityExecution(AbilityLifecycle l)
        {JobId=l?.JobId??-1;Stage=l?.Stage??AbilityStage.None;Ability=l?.Ability;Reason=l?.Reason;}
    }

    // Shared by gizmos and the existing delegated player AI. No selector, job creation,
    // reservation, RNG, spending or cooldown mutation during Query. Current adapter is
    // limited to owned, drafted ActivePawn profiles; hostile AI is not enabled here.
    public static class CreatureAbilityApi
    {
        public static AbilityAvailability Query(Pawn pawn,ActiveDef ability,AbilitySource source=AbilitySource.Manual,
            LocalTargetInfo? target=null,LocalTargetInfo? destination=null)
        {
            long remaining=0;
            if(pawn is ActivePawn a&&ability!=null&&a.until.TryGetValue(ability.defName,out long end))
                remaining=ActiveMath.Remaining(end,ActiveOrders.Now);
            AbilityAvailability Result(AbilityBlock b,string reason,Thing stock=null)=>
                new AbilityAvailability(ability,b,reason,remaining,stock);
            if(ability==null||ability.ConfigErrors().Any()||!Enum.IsDefined(typeof(AbilitySource),source))
                return Result(AbilityBlock.InvalidDefinition,"MSKF_NoControl".Translate());
            var block=ActiveOrders.CheckGate(pawn,ability,out string reasonText);
            if(block!=AbilityBlock.None)return Result(block,reasonText);
            if(source==AbilitySource.Autonomous)
            {
                if(!(pawn is ActivePawn auto)||!auto.autoSkills||!auto.AutomationReady)
                    return Result(AbilityBlock.AutonomousDisabled,"MSKF_NoControl".Translate());
                if(pawn.jobs.jobQueue.Count!=0||pawn.pather.Moving||
                    (pawn.CurJob!=null&&!pawn.CurJobDef.isIdle&&pawn.CurJobDef!=JobDefOf.Wait&&pawn.CurJobDef!=JobDefOf.Wait_Combat))
                    return Result(AbilityBlock.Busy,"MSKF_Channel".Translate());
            }
            Thing material=null;
            if(ability.effect==ActiveEffect.Repair)
            {
                material=target.HasValue?target.Value.Thing:ActiveRepair.FindMaterial(pawn,ability);
                if(!ActiveRepair.Valid(pawn,material,ability))
                    return Result(AbilityBlock.NoMaterial,"MSKF_NoRepairMaterial".Translate(ability.cost,ability.range));
            }
            if(target.HasValue&&(!ActiveOrders.Valid(pawn,ability,target.Value,source==AbilitySource.Manual)||ability.effect==ActiveEffect.Hurl&&
                pawn.Map.GetComponent<FootprintCollision>().IsHeld(target.Value.Pawn)))
                return Result(AbilityBlock.InvalidTarget,"MSKF_AbilityInvalidTarget".Translate(),material);
            if(destination.HasValue&&(ability.effect!=ActiveEffect.Hurl||!target.HasValue||
                destination.Value.HasThing||!Grip.Lane(pawn,ability,target.Value.Pawn,destination.Value.Cell,source==AbilitySource.Manual)))
                return Result(AbilityBlock.InvalidDestination,"MSKF_AbilityInvalidTarget".Translate(),material);
            return Result(AbilityBlock.None,null,material);
        }

        public static bool TryStart(Pawn pawn,ActiveDef ability,LocalTargetInfo target,
            out AbilityAvailability result,AbilitySource source=AbilitySource.Manual,LocalTargetInfo? destination=null)
        {
            result=Query(pawn,ability,source,target,destination);
            if(!result.Available)return false;
            if(ability.effect==ActiveEffect.Hurl&&!destination.HasValue)
            {
                result=new AbilityAvailability(ability,AbilityBlock.InvalidDestination,"MSKF_AbilityInvalidTarget".Translate(),result.CooldownTicks,null);
                return false;
            }
            var job=destination.HasValue?JobMaker.MakeJob(ability.job,target,destination.Value):JobMaker.MakeJob(ability.job,target);
            var active=(ActivePawn)pawn;
            job.playerForced=source==AbilitySource.Manual;
            bool accepted=false;
            active.abilityLifecycle.Accept(job.loadID,ability.defName);
            try
            {
                if(source==AbilitySource.Manual)accepted=pawn.jobs.TryTakeOrderedJob(job,JobTag.Misc,false);
                else
                {
                    pawn.jobs.StartJob(job,JobCondition.InterruptForced);
                    accepted=pawn.CurJob==job;
                }
            }
            catch(Exception ex){Log.Error("[MSKF] Ability start rejected: "+ex);}
            if(accepted)return true;
            active.abilityLifecycle.Advance(job.loadID,AbilityStage.Failed,"native rejected");
            result=new AbilityAvailability(ability,AbilityBlock.NativeRejected,"MSKF_AbilityOrderFailed".Translate(),result.CooldownTicks,result.SuggestedMaterial);
            return false;
        }

        public static AbilityExecution LastExecution(Pawn pawn)=>new AbilityExecution((pawn as ActivePawn)?.abilityLifecycle);

        // Cancel only the currently running exact ability job, never another
        // pawn's job, queued work, cooldowns or already released projectiles.
        public static bool TryCancel(Pawn pawn,int jobId)
        {
            if(!(pawn is ActivePawn)||!IndependentPlayerControl.CanIssueOrders(pawn)||
                !(pawn.jobs.curDriver is ActiveJob)||pawn.CurJob?.loadID!=jobId)return false;
            pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
            return true;
        }
    }
}
