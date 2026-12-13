using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace MSKF
{
    // Native food/energy semantics are validated against the RaceDef, never
    // overridden for vanilla pawns. Other policy hooks are race-scoped.
    internal static class CreatureLifePolicy
    {
        private static readonly Dictionary<ThingDef, CreatureLifeProfile> profiles =
            new Dictionary<ThingDef, CreatureLifeProfile>();
        internal static bool IsReady { get; private set; }

        internal static void Install(IEnumerable<CreatureProfileDef> definitions)
        {
            if (IsReady) return;
            profiles.Clear();
            foreach (var group in definitions.Where(p => p.race != null).GroupBy(p => p.race))
            {
                if (group.Count() != 1) continue;
                var profile = group.Single();
                if (profile.life != null && !profile.life.UsesNativePolicies &&
                    profile.race.race != null && !profile.race.race.IsMechanoid &&
                    !profile.ConfigErrors().Any())
                    profiles.Add(profile.race, profile.life);
            }
            if (profiles.Count == 0) { IsReady = true; return; }
            var harmony = new Harmony(FrameworkMod.PackageId + ".life");
            var patched = new List<MethodInfo>();
            try
            {
                foreach (var type in new[] { typeof(Pawn_AgeTracker), typeof(Pawn_HealthTracker), typeof(HediffSet) })
                    if (AccessTools.Field(type, "pawn")?.FieldType != typeof(Pawn))
                        throw new NotSupportedException("Unsupported native life tracker: " + type.FullName);
                Add(harmony, patched, typeof(Pawn_AgeTracker), "get_BiologicalTicksPerTick", typeof(float), nameof(AfterAging));
                Add(harmony, patched, typeof(Pawn_HealthTracker), "get_CanBleed", typeof(bool), nameof(AfterBleeding));
                Add(harmony, patched, typeof(HediffSet), "HasNaturallyHealingInjury", typeof(bool), nameof(AfterPassiveHealing));
                Add(harmony, patched, typeof(HediffSet), "HasTendedAndHealingInjury", typeof(bool), nameof(AfterPassiveHealing));
                IsReady = true;
                Log.Message("[MSKF] Life policies installed: " + profiles.Count + " scoped races.");
            }
            catch (Exception ex)
            {
                profiles.Clear();
                foreach (var method in patched) harmony.Unpatch(method, HarmonyPatchType.All, harmony.Id);
                Log.Error("[MSKF] Life policies unavailable; native behaviour retained: " + ex);
            }
        }

        private static void Add(Harmony harmony, List<MethodInfo> patched, Type type,
            string name, Type result, string callback)
        {
            var method = AccessTools.DeclaredMethod(type, name, Type.EmptyTypes);
            var hook = typeof(CreatureLifePolicy).GetMethod(callback, BindingFlags.Static | BindingFlags.NonPublic);
            if (method == null || method.IsStatic || method.ReturnType != result || hook == null)
                throw new NotSupportedException("Unsupported native life API " + type.FullName + "." + name);
            patched.Add(method);
            harmony.Patch(method, postfix: new HarmonyMethod(hook));
        }

        private static CreatureLifeProfile For(Pawn pawn)
        {
            return IsReady && pawn != null && !pawn.RaceProps.IsMechanoid &&
                profiles.TryGetValue(pawn.def, out var profile) ? profile : null;
        }

        private static void AfterAging(Pawn ___pawn, ref float __result)
        {
            if (For(___pawn)?.aging == CreatureAging.None) __result = 0f;
        }

        private static void AfterBleeding(Pawn ___pawn, ref bool __result)
        {
            if (For(___pawn)?.bleeding == CreatureBleeding.None) __result = false;
        }

        private static void AfterPassiveHealing(Pawn ___pawn, ref bool __result)
        {
            var policy = For(___pawn)?.healing;
            // Do not block explicit repair, medicine effects, debug healing or other
            // direct Heal calls. Only the native passive injury selection is gated.
            if (policy == CreatureHealing.None || policy == CreatureHealing.Repair ||
                policy == CreatureHealing.Magical) __result = false;
        }
    }
}
