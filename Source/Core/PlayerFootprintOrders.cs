using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Transform only native, explicit, drafted player orders for opted-in large creatures.
    // Preserve the original Job object, targets, order queue and vanilla UI validation.
    internal static class PlayerFootprintOrders
    {
        private static readonly Dictionary<ThingDef, CreatureProfileDef> profiles = new Dictionary<ThingDef, CreatureProfileDef>();
        internal static bool IsReady { get; private set; }

        internal static void Install(IEnumerable<CreatureProfileDef> definitions)
        {
            if (IsReady) return;
            foreach (var group in definitions.Where(p => p.race != null).GroupBy(p => p.race))
            {
                if (group.Count() != 1) continue;
                var profile = group.Single();
                if (FootprintCollision.RadiusFor(profile) > 0 && !profile.ConfigErrors().Any())
                    profiles.Add(profile.race, profile);
            }
            if (profiles.Count == 0) return;
            var harmony = new Harmony(FrameworkMod.PackageId + ".playerfootprintorders");
            MethodInfo target = null;
            try
            {
                var type = typeof(Pawn_JobTracker);
                var field = AccessTools.Field(type, "pawn");
                var candidates = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Where(m => m.Name == "TryTakeOrderedJob" && m.ReturnType == typeof(bool) &&
                        m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(Job)).ToArray();
                if (field?.FieldType != typeof(Pawn) || candidates.Length != 1)
                    throw new NotSupportedException("Unsupported native ordered job API.");
                target = candidates[0];
                FootprintCollision.EnsurePatch();
                if (DefDatabase<JobDef>.GetNamedSilentFail("MSKF_FootprintMove") == null)
                    throw new NotSupportedException("Missing footprint movement job.");
                if (DefDatabase<JobDef>.GetNamedSilentFail("MSKF_FootprintMelee") == null)
                    throw new NotSupportedException("Missing footprint melee job.");
                MeleeReachHooks.Ensure();
                if(profiles.Values.Any(p=>p.experimentalMeleeHitZones)) MeleeHitRouting.EnsurePatch();
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(PlayerFootprintOrders).GetMethod(nameof(BeforeOrder),
                    BindingFlags.Static | BindingFlags.NonPublic)));
                IsReady = true;
                Log.Message("[MSKF] Player footprint orders installed: " + target);
            }
            catch (Exception ex)
            {
                IsReady = false;
                profiles.Clear();
                if (target != null) harmony.Unpatch(target, HarmonyPatchType.All, harmony.Id);
                Log.Error("[MSKF] Player footprint orders unavailable; native orders retained: " + ex);
            }
        }

        internal static void CollectLarge(Map map,List<Pawn> result)
        {
            if(!IsReady)return;
            foreach(var def in profiles.Keys)
                foreach(var t in map.listerThings.ThingsOfDef(def))
                    if(t is Pawn pawn)result.Add(pawn);
        }

        internal static int RadiusFor(ThingDef race) =>
            IsReady && race != null && profiles.TryGetValue(race, out var profile) ? FootprintCollision.RadiusFor(profile) : 0;

        internal static bool TryProfile(ThingDef race, out CreatureProfileDef profile)
        {
            profile = null;
            return IsReady && race != null && profiles.TryGetValue(race, out profile);
        }

        internal static bool IsPlayerActor(Pawn pawn) =>
            IsReady && pawn != null && IndependentPlayerControl.CanIssueOrders(pawn) && pawn.Drafted && profiles.TryGetValue(pawn.def,out var profile) && profile.independentPlayerControl;

        internal static bool AllowsJob(Pawn pawn, Job job, FootprintCollision state) =>
            job != null && !(pawn is ActivePawn a&&a.Anchored) && (job.playerForced ? IsPlayerActor(pawn) : state != null && state.DebugActive);

        internal static bool AllowsPart(Pawn pawn, Job job, string id)
        {
            if (job == null || !job.playerForced) return PartAbilityGate.Allows(pawn, id);
            if (!IsPlayerActor(pawn) || !profiles.TryGetValue(pawn.def, out var profile)) return false;
            var status = PartAbilityRules.Evaluate(pawn, profile, id, out string reason);
            if (status == PartAbilityStatus.Available || status == PartAbilityStatus.NotConfigured) return true;
            Log.Message("[MSKF] Player footprint order blocked: " + id + " " + reason);
            return false;
        }

        private static bool BeforeOrder(Pawn ___pawn, Job __0,ref bool __result)
        {
            if (!IsPlayerActor(___pawn) || __0 == null) return true;
            string replacement;
            if (__0.def == JobDefOf.Goto && !__0.targetA.HasThing && __0.targetA.Cell.InBounds(___pawn.Map))
                replacement = "MSKF_FootprintMove";
            else if (__0.def == JobDefOf.AttackMelee && __0.targetA.Thing is Pawn victim &&
                victim != ___pawn && victim.Spawned && !victim.Dead && !victim.Downed &&
                victim.Map == ___pawn.Map && ___pawn.HostileTo(victim))
                replacement = "MSKF_FootprintMelee";
            else return true;
            var kind=replacement=="MSKF_FootprintMove"?CreatureMotion.Move:CreatureMotion.Melee;
            if(!CreatureMotionApi.Query(___pawn,kind,__0.targetA).Available)
            {__result=false;return false;}
            var def = DefDatabase<JobDef>.GetNamedSilentFail(replacement);
            if (def == null) {__result=false;return false;}
            __0.def = def;
            Log.Message("[MSKF] Player footprint order: " + ___pawn.ThingID + " " + replacement + " -> " + __0.targetA);
            return true;
        }
    }
}
