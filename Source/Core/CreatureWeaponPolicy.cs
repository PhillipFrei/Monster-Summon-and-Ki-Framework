using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace MSKF
{
    // Do not change ToolUser, native manipulation or weapon use for other races.
    internal static class CreatureWeaponPolicy
    {
        private static readonly HashSet<ThingDef> weaponless = new HashSet<ThingDef>();
        internal static bool IsReady { get; private set; }
        internal static void Install(IEnumerable<CreatureProfileDef> profiles)
        {
            if (IsReady) return;
            foreach (var group in profiles.Where(p => p.race != null).GroupBy(p => p.race))
                if (group.Count() == 1 && group.Single().preventWeaponGeneration && !group.Single().ConfigErrors().Any())
                    weaponless.Add(group.Key);
            if (weaponless.Count == 0) return;
            var harmony = new Harmony(FrameworkMod.PackageId + ".weaponpolicy");
            MethodInfo target = null;
            try
            {
                var type = AccessTools.TypeByName("RimWorld.PawnWeaponGenerator");
                if (type == null) throw new NotSupportedException("Missing native weapon generator.");
                target = AccessTools.DeclaredMethod(type, "TryGenerateWeaponFor", new[] { typeof(Pawn), typeof(PawnGenerationRequest) });
                if (target == null || !target.IsStatic || target.ReturnType != typeof(void))
                    throw new NotSupportedException("Unsupported native weapon generator API.");
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(CreatureWeaponPolicy).GetMethod(
                    nameof(BeforeGenerate), BindingFlags.Static | BindingFlags.NonPublic)));
                IsReady = true;
                Log.Message("[MSKF] Weapon generation disabled for " + weaponless.Count + " scoped races.");
            }
            catch (Exception ex)
            {
                if (target != null) harmony.Unpatch(target, HarmonyPatchType.All, harmony.Id);
                Log.Error("[MSKF] Weapon generation hook unavailable; weaponless XML remains: " + ex);
            }
        }

        private static bool BeforeGenerate(Pawn __0) => __0 == null || !weaponless.Contains(__0.def);

        // Only new MSKF dev/rune spawns, after generator hooks. Never strip
        // existing pawns on load or map transfer.
        internal static void EnsureNewSpawnUnarmed(Pawn pawn, CreatureProfileDef profile)
        {
            if (pawn == null || profile == null || !profile.preventWeaponGeneration || pawn.equipment?.Primary == null) return;
            Log.Message("[MSKF] Removing newly generated equipment from weaponless creature: " + pawn.ThingID);
            pawn.equipment.DestroyAllEquipment(DestroyMode.Vanish);
        }
    }
}
