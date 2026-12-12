using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MSKF
{
    // Native player orders/drafting only, no replacement of AI, pathfinding or damage.
    // Mechanical prototype: Biotech's native colony mech classification is retained.
    // No synthetic overseer/control group and no change to global mech bandwidth stats.
    internal static class IndependentPlayerControl
    {
        private static readonly HashSet<ThingDef> races = new HashSet<ThingDef>();
        private static bool installed;

        internal static bool IsReady => installed;

        internal static void Install(IEnumerable<CreatureProfileDef> profiles)
        {
            if (installed) return;
            races.Clear();
            foreach (var group in profiles.Where(p => p.race != null).GroupBy(p => p.race))
            {
                if (group.Count() != 1) continue;
                var profile = group.Single();
                if (profile.independentPlayerControl && !profile.ConfigErrors().Any())
                    races.Add(profile.race);
            }
            if (races.Count == 0) return;
            var harmony = new Harmony(FrameworkMod.PackageId + ".independentcontrol");
            var patched = new List<MethodInfo>();
            try
            {
                // Method signatures checked against the uploaded 1.7.5028 rev893 assembly.
                var pawn = typeof(Pawn);
                var mech = typeof(MechanitorUtility);
                var draft = typeof(Pawn_DraftController);
                var field = AccessTools.Field(draft, "pawn");
                if (field == null || field.FieldType != pawn)
                    throw new NotSupportedException("Unsupported native draft controller.");
                Add(harmony, patched, pawn, "get_IsColonyMechPlayerControlled", Type.EmptyTypes, typeof(bool), false, nameof(AfterPlayerControlled));
                Add(harmony, patched, mech, "IsColonyMechRequiringMechanitor", new[] { pawn }, typeof(bool), true, nameof(AfterRequiresMechanitor));
                Add(harmony, patched, mech, "CanDraftMech", new[] { pawn }, typeof(AcceptanceReport), true, nameof(AfterCanDraft));
                Add(harmony, patched, mech, "InMechanitorCommandRange", new[] { pawn, typeof(LocalTargetInfo) }, typeof(bool), true, nameof(AfterCommandRange));
                Add(harmony, patched, draft, "get_ShowDraftGizmo", Type.EmptyTypes, typeof(bool), false, nameof(AfterShowDraft));
                Add(harmony, patched, mech, "CanControlMech", new[] { pawn, pawn }, typeof(AcceptanceReport), true, nameof(AfterCanLink));
                installed = true;
                Log.Message("[MSKF] Independent player control installed: " + patched.Count + " scoped native hooks; opted-in races=" + races.Count);
            }
            catch (Exception ex)
            {
                installed = false;
                races.Clear();
                foreach (var method in patched)
                    harmony.Unpatch(method, HarmonyPatchType.All, harmony.Id);
                Log.Error("[MSKF] Independent player control unavailable; native behaviour retained: " + ex);
            }
        }

        private static void Add(Harmony harmony, List<MethodInfo> patched, Type type,
            string name, Type[] args, Type returnType, bool isStatic, string callback)
        {
            var method = AccessTools.DeclaredMethod(type, name, args);
            var hook = typeof(IndependentPlayerControl).GetMethod(callback, BindingFlags.Static | BindingFlags.NonPublic);
            if (method == null || method.IsStatic != isStatic || method.ReturnType != returnType || hook == null)
                throw new NotSupportedException("Unsupported native control API " + type.FullName + "." + name);
            patched.Add(method);
            harmony.Patch(method, postfix: new HarmonyMethod(hook));
        }

        private static bool Eligible(Pawn pawn)
        {
            return installed && pawn != null && !pawn.Dead && races.Contains(pawn.def) &&
                pawn.Faction == Faction.OfPlayer && pawn.IsColonyMech;
        }

        private static bool Independent(Pawn pawn)
        {
            // Existing genuine overseer relations are not removed or impersonated.
            return Eligible(pawn) && MechanitorUtility.GetOverseer(pawn) == null;
        }

        internal static bool CanIssueOrders(Pawn pawn)
        {
            return Independent(pawn) && pawn.Spawned && !pawn.Downed &&
                pawn.needs?.energy?.IsLowEnergySelfShutdown != true;
        }

        private static void AfterPlayerControlled(Pawn __instance, ref bool __result)
        {
            if (Independent(__instance) && __instance.Spawned) __result = true;
        }

        private static void AfterRequiresMechanitor(Pawn __0, ref bool __result)
        {
            if (Independent(__0)) __result = false;
        }

        private static void AfterCanDraft(Pawn __0, ref AcceptanceReport __result)
        {
            if (CanIssueOrders(__0)) __result = true;
        }

        private static void AfterCommandRange(Pawn __0, LocalTargetInfo __1, ref bool __result)
        {
            if (CanIssueOrders(__0) && __1.IsValid && __1.Cell.InBounds(__0.Map) &&
                (!__1.HasThing || (__1.Thing.Spawned && __1.Thing.Map == __0.Map))) __result = true;
        }

        private static void AfterShowDraft(Pawn ___pawn, ref bool __result)
        {
            if (Independent(___pawn) && ___pawn.Spawned) __result = true;
        }

        private static void AfterCanLink(Pawn __1, ref AcceptanceReport __result)
        {
            if (Eligible(__1)) __result = (AcceptanceReport)"MSKF: independent creature; no mechanitor link required.";
        }
    }
}
