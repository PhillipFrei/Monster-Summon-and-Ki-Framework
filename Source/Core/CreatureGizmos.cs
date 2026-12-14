using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MSKF
{
    // One scoped native gizmo hook, extensible by feature providers. No pawn subclass
    // or replacement of vanilla gizmos. Providers are registered at startup.
    public static class CreatureGizmos
    {
        public delegate IEnumerable<Gizmo> Provider(Pawn pawn, CreatureProfileDef profile);
        private static readonly Dictionary<ThingDef, CreatureProfileDef> profiles = new Dictionary<ThingDef, CreatureProfileDef>();
        private static readonly List<Provider> providers = new List<Provider>();
        private static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        private static bool installed;

        public static void Register(Provider provider)
        {
            if (provider != null && !providers.Contains(provider)) providers.Add(provider);
        }

        internal static void Install(IEnumerable<CreatureProfileDef> definitions)
        {
            if (installed) return;
            foreach (var group in definitions.Where(p => p.race != null).GroupBy(p => p.race))
            {
                if (group.Count() != 1) continue;
                var profile = group.Single();
                if (!profile.ConfigErrors().Any())
                    profiles.Add(profile.race, profile);
            }
            if (profiles.Count == 0) return;
            var harmony = new Harmony(FrameworkMod.PackageId + ".creaturegizmos");
            MethodInfo target = null;
            try
            {
                target = AccessTools.DeclaredMethod(typeof(Pawn), "GetGizmos", Type.EmptyTypes);
                if (target == null || target.IsStatic || target.IsAbstract ||
                    target.ReturnType != typeof(IEnumerable<Gizmo>))
                    throw new NotSupportedException("Unsupported native Pawn.GetGizmos API.");
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(CreatureGizmos).GetMethod(
                    nameof(AfterGizmos), BindingFlags.Static | BindingFlags.NonPublic)));
                installed = true;
                Log.Message("[MSKF] Creature gizmo provider hook installed; opted-in races=" + profiles.Count);
            }
            catch (Exception ex)
            {
                profiles.Clear();
                if (target != null) harmony.Unpatch(target, HarmonyPatchType.All, harmony.Id);
                Log.Error("[MSKF] Creature gizmos unavailable: " + ex);
            }
        }

        internal static bool TryProfile(Pawn pawn, out CreatureProfileDef profile)
        {
            profile = null;
            return installed && pawn != null && !pawn.Dead && !pawn.Destroyed &&
                pawn.Faction == Faction.OfPlayer && profiles.TryGetValue(pawn.def, out profile) && profile.independentPlayerControl;
        }

        private static void AfterGizmos(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance == null || !__instance.Spawned || __instance.Dead || __instance.Destroyed ||
                !profiles.TryGetValue(__instance.def, out var profile)) return;
            __result = Append(__result, __instance, profile);
        }

        private static IEnumerable<Gizmo> Append(IEnumerable<Gizmo> original, Pawn pawn, CreatureProfileDef profile)
        {
            if (original != null) foreach (var gizmo in original) yield return gizmo;
            if (CreatureDevMenu.Eligible(pawn, profile))
                yield return CreatureDevMenu.Command(pawn, profile);
            if (!TryProfile(pawn, out _)) yield break;
            foreach (var provider in providers.ToArray())
            {
                Gizmo[] result;
                try { result = provider(pawn, profile)?.Where(g => g != null).ToArray() ?? Array.Empty<Gizmo>(); }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[MSKF] Creature gizmo provider failed: " + ex, provider.Method.GetHashCode());
                    continue;
                }
                foreach (var gizmo in result) yield return gizmo;
            }
        }

        private static Texture2D Icon(string path)
        {
            if (!icons.TryGetValue(path, out var icon))
            {
                icon = ContentFinder<Texture2D>.Get(path, false) ?? BaseContent.WhiteTex;
                icons[path] = icon;
            }
            return icon;
        }

        public static Command_Action Action(string label, string description, string iconPath, Action action,
            string disabledReason = null)
        {
            var command = new Command_Action { defaultLabel = label, defaultDesc = description, icon = Icon(iconPath), action = action };
            if (!string.IsNullOrEmpty(disabledReason)) command.Disable(disabledReason);
            return command;
        }

        public static Command_Toggle Toggle(string label, string description, string iconPath, Func<bool> active,
            Action toggle, string disabledReason = null)
        {
            var command = new Command_Toggle { defaultLabel = label, defaultDesc = description, icon = Icon(iconPath),
                isActive = active, toggleAction = toggle };
            if (!string.IsNullOrEmpty(disabledReason)) command.Disable(disabledReason);
            return command;
        }
    }
}
