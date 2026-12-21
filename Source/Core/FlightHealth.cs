using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MSKF
{
    // Native part health; CanFlyNow is narrowed for explicitly configured profiles.
    // Read the native clock and phase only. Never extend flight time or set flight state.
    internal static class FlightHealth
    {
        internal const string AbilityId = "lowFlight";
        private static readonly Dictionary<ThingDef, CreatureProfileDef> profiles = new Dictionary<ThingDef, CreatureProfileDef>();
        private static FieldInfo ticksField, stateField;
        private static int landingState, groundedState;
        internal static bool IsReady { get; private set; }

        internal static bool Configured(CreatureProfileDef p) =>
            p?.partAbilityRules?.Any(r => r?.id == AbilityId) == true;

        internal static IEnumerable<string> ConfigErrors(CreatureProfileDef p)
        {
            if (Configured(p) && !LowFlightCollision.ValidProfile(p))
                yield return "lowFlight part ability requires a bound low-flight collision profile.";
            if (p.emergencyCrashDamage < 0 || !float.IsFinite(p.emergencyCrashDamage) || p.emergencyCrashDamage > 1000)
                yield return "emergencyCrashDamage must be finite and between 0 and 1000.";
            if (p.emergencyCrashDamage > 0 && !Configured(p))
                yield return "emergencyCrashDamage requires the lowFlight part ability rule.";
        }

        internal static void Install(IEnumerable<CreatureProfileDef> definitions)
        {
            if (IsReady) return;
            foreach (var group in definitions.Where(p => p.race != null).GroupBy(p => p.race))
            {
                if (group.Count() != 1) continue;
                var profile = group.Single();
                if (Configured(profile) && !profile.ConfigErrors().Any()) profiles[group.Key] = profile;
            }
            if (profiles.Count == 0) { IsReady = true; return; }
            var harmony = new Harmony(FrameworkMod.PackageId + ".flighthealth");
            MethodInfo target = null;
            try
            {
                var type = typeof(Pawn_FlightTracker);
                target = AccessTools.DeclaredMethod(type, "get_CanFlyNow", Type.EmptyTypes);
                var pawnField = AccessTools.Field(type, "pawn");
                ticksField = AccessTools.Field(type, "flyingTicks");
                stateField = AccessTools.Field(type, "flightState");
                if (target == null || target.IsStatic || target.ReturnType != typeof(bool) ||
                    pawnField?.FieldType != typeof(Pawn) || ticksField?.FieldType != typeof(int) ||
                    stateField == null || !stateField.FieldType.IsEnum)
                    throw new NotSupportedException("Unsupported native flight tracker API.");
                landingState = Convert.ToInt32(Enum.Parse(stateField.FieldType, "Landing"));
                groundedState = Convert.ToInt32(Enum.Parse(stateField.FieldType, "Grounded"));
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(FlightHealth).GetMethod(
                    nameof(AfterCanFlyNow), BindingFlags.Static | BindingFlags.NonPublic)));
                IsReady = true;
                Log.Message("[MSKF] Native flight anatomy gate ready: " + profiles.Count + " scoped races.");
            }
            catch (Exception ex)
            {
                if (target != null) harmony.Unpatch(target, HarmonyPatchType.All, harmony.Id);
                Log.Error("[MSKF] Flight anatomy gate unavailable; scoped flight orders disabled: " + ex);
            }
        }

        private static void AfterCanFlyNow(Pawn ___pawn, ref bool __result)
        {
            if (__result && ___pawn != null && profiles.ContainsKey(___pawn.def))
                __result = IsReady && Allows(___pawn, out _);
        }

        internal static bool Allows(Pawn pawn, out string reason)
        {
            reason = "";
            if (pawn == null) { reason = "missing pawn"; return false; }
            if (!profiles.TryGetValue(pawn.def, out var profile)) return true;
            if (!IsReady) { reason = "flight health hooks unavailable"; return false; }
            var status = PartAbilityRules.Evaluate(pawn, profile, AbilityId, out reason);
            return status == PartAbilityStatus.Available;
        }

        internal static bool CanSteer(Pawn pawn)
        {
            if (!IsReady || pawn?.flight?.Flying != true) return false;
            if (stateField == null) return true; // no anatomy-configured races
            int state = Convert.ToInt32(stateField.GetValue(pawn.flight));
            return state != landingState && state != groundedState;
        }

        internal static int RemainingTicks(Pawn pawn)
        {
            if (pawn?.flight == null || !CanSteer(pawn)) return 0;
            int elapsed = ticksField == null ? 0 : (int)ticksField.GetValue(pawn.flight);
            return Math.Max(0, pawn.flight.MaxFlightTicks - Math.Max(0, elapsed));
        }

        internal static float CrashDamage(Pawn pawn) =>
            pawn != null && profiles.TryGetValue(pawn.def, out var profile) ? profile.emergencyCrashDamage : 0f;
    }
}
