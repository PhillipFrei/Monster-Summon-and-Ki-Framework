using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // A native AttackMelee job adapter, not an enemy selector. Only pairs with
    // an explicitly registered large grounded participant are affected.
    internal static class GroundMeleeCombat
    {
        private static readonly Dictionary<ThingDef,CreatureProfileDef> profiles =
            new Dictionary<ThingDef,CreatureProfileDef>();
        private sealed class Retry { internal int targetId; internal int until; }
        private static readonly ConditionalWeakTable<Pawn,Retry> retries = new ConditionalWeakTable<Pawn,Retry>();
        private static JobDef combatDef;
        private static FieldInfo cachedDriver;
        internal static bool IsReady { get; private set; }

        internal static IEnumerable<string> ConfigErrors(CreatureProfileDef p)
        {
            if(p.unifiedMeleeCombat && FootprintCollision.RadiusFor(p)==0)
                yield return "unifiedMeleeCombat requires an explicit bound large ground-capable footprint.";
        }

        internal static int Radius(ThingDef race) =>
            IsReady && race!=null && profiles.TryGetValue(race,out var p) ? FootprintCollision.RadiusFor(p) : 0;
        internal static bool IsCombatJob(Job job) => combatDef!=null && job?.def==combatDef;
        internal static bool IsCombatActor(Pawn pawn) => IsReady && pawn!=null &&
            IsCombatJob(pawn.CurJob) && pawn.jobs?.curDriver is FootprintMeleeJob;

        internal static void Install(IEnumerable<CreatureProfileDef> definitions)
        {
            if(IsReady)return;
            foreach(var group in definitions.Where(p=>p.race!=null).GroupBy(p=>p.race))
            {
                if(group.Count()!=1)continue;
                var profile=group.Single();
                if(profile.unifiedMeleeCombat && !profile.ConfigErrors().Any())profiles[group.Key]=profile;
            }
            if(profiles.Count==0)return;
            var harmony=new Harmony(FrameworkMod.PackageId+".groundmelee");
            MethodInfo start=null,fight=null,ordered=null;
            try
            {
                var tracker=typeof(Pawn_JobTracker);
                var starts=tracker.GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
                    .Where(m=>m.Name=="StartJob"&&m.ReturnType==typeof(void)&&m.GetParameters().Length>0&&
                        m.GetParameters()[0].ParameterType==typeof(Job)).ToArray();
                var orders=tracker.GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
                    .Where(m=>m.Name=="TryTakeOrderedJob"&&m.ReturnType==typeof(bool)&&m.GetParameters().Length>0&&
                        m.GetParameters()[0].ParameterType==typeof(Job)).ToArray();
                var pawnField=AccessTools.Field(tracker,"pawn");
                cachedDriver=AccessTools.Field(typeof(Job),"cachedDriver");
                fight=AccessTools.DeclaredMethod(typeof(JobGiver_AIFightEnemy),"TryGiveJob",new[]{typeof(Pawn)});
                combatDef=DefDatabase<JobDef>.GetNamedSilentFail("MSKF_CombatFootprintMelee");
                if(starts.Length!=1||orders.Length!=1||pawnField?.FieldType!=typeof(Pawn)||cachedDriver?.FieldType!=typeof(JobDriver)||
                    fight==null||fight.IsAbstract||fight.IsStatic||fight.ReturnType!=typeof(Job)||combatDef==null)
                    throw new NotSupportedException("Native combat job API does not match RimWorld 1.7.");
                start=starts[0]; ordered=orders[0];
                FootprintCollision.EnsurePatch();
                if(!FootprintPathing.EnsurePatch())throw new NotSupportedException("Native footprint pathing unavailable.");
                MeleeReachHooks.Ensure();
                harmony.Patch(start,prefix:Patch(nameof(BeforeStart)));
                var orderPrefix=Patch(nameof(BeforeStart));
                orderPrefix.after=new[]{FrameworkMod.PackageId+".playerfootprintorders"};
                harmony.Patch(ordered,prefix:orderPrefix);
                // Alpha 15.4 decides whether to fly first. Only remaining ground
                // attacks are adapted, including native job comparisons.
                var postfix=Patch(nameof(AfterFight));
                postfix.after=new[]{FrameworkMod.PackageId+".flightcombat"};
                harmony.Patch(fight,postfix:postfix);
                IsReady=true;
                Log.Message("[MSKF] Unified ground melee ready: "+profiles.Count+" configured large races.");
            }
            catch(Exception ex)
            {
                if(start!=null)harmony.Unpatch(start,HarmonyPatchType.All,harmony.Id);
                if(fight!=null)harmony.Unpatch(fight,HarmonyPatchType.All,harmony.Id);
                if(ordered!=null)harmony.Unpatch(ordered,HarmonyPatchType.All,harmony.Id);
                profiles.Clear();
                Log.Error("[MSKF] Unified melee unavailable; previous/native behaviour retained: "+ex);
            }
        }

        private static HarmonyMethod Patch(string name) =>
            new HarmonyMethod(typeof(GroundMeleeCombat).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic));

        // Hostile standing pawns only. Native social fights, attacks on structures,
        // predator hunt jobs and custom ability jobs retain their own execution.
        internal static bool Pair(Pawn actor,Pawn target)
        {
            if(!IsReady||actor==null||target==null||actor==target||
                (Radius(actor.def)==0&&Radius(target.def)==0))return false;
            return actor.Spawned&&!actor.Dead&&!actor.Downed&&actor.kindDef.canMeleeAttack&&
                target.Spawned&&!target.Dead&&!target.Downed&&actor.Map==target.Map&&actor.HostileTo(target)&&
                actor.flight?.Flying!=true&&target.flight?.Flying!=true&&
                !InvisibilityUtility.IsPsychologicallyInvisible(target);
        }

        internal static bool AllowsPart(Pawn pawn,string id)
        {
            if(pawn==null)return false;
            if(!profiles.TryGetValue(pawn.def,out var profile))return PartAbilityGate.Allows(pawn,id);
            var result=PartAbilityRules.Evaluate(pawn,profile,id,out _);
            return result==PartAbilityStatus.Available||result==PartAbilityStatus.NotConfigured;
        }

        internal static Verb_MeleeAttack SelectVerb(Pawn pawn,Pawn target,Job order)
        {
            // Preserve a specific native melee verb if the original job supplied one.
            // Special ability/strategy selection belongs to later packages.
            if(order?.verbToUse!=null)
                return order.verbToUse as Verb_MeleeAttack;
            return pawn.kindDef.canMeleeAttack?pawn.meleeVerbs?.TryGetMeleeVerb(target) as Verb_MeleeAttack:null;
        }

        internal static bool WaitingToRetry(Pawn pawn,Pawn target)
        {
            return pawn!=null&&target!=null&&retries.TryGetValue(pawn,out var retry)&&
                retry.targetId==target.thingIDNumber&&Find.TickManager.TicksGame<retry.until;
        }

        internal static void Failed(Pawn pawn,Pawn target)
        {
            if(pawn==null||target==null)return;
            var record=retries.GetValue(pawn,_=>new Retry());
            record.targetId=target.thingIDNumber;
            record.until=Find.TickManager.TicksGame+180;
        }

        private static void Adapt(Pawn actor,Job job)
        {
            if(job==null||job.def!=JobDefOf.AttackMelee||actor==null||actor.CurJob==job||
                (job.verbToUse!=null&&!(job.verbToUse is Verb_MeleeAttack))||
                !(job.targetA.Thing is Pawn target)||!Pair(actor,target))return;
            try
            {
                // In 1.7 Job.TryMakePreToilReservations can cache a driver before
                // StartJob. Clear only this proposed job's driver cache before
                // replacing its def, preserving the original native Job instance.
                cachedDriver.SetValue(job,null);
                job.def=combatDef;
                // Keep native target, playerForced, attack limit and expiry flags.
            }
            catch(Exception ex){Log.Error("[MSKF] Native melee adaptation refused: "+ex);}
        }

        private static void BeforeStart(Pawn ___pawn,Job __0)=>Adapt(___pawn,__0);
        private static void AfterFight(Pawn __0,ref Job __result)=>Adapt(__0,__result);
    }
}
