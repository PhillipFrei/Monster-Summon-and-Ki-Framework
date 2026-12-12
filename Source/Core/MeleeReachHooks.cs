using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Only the explicit experimental melee job can extend native touch/shoot-line checks.
    // No target replacement, no direct damage, no blanket override of CanHitTargetFrom.
    internal static class MeleeReachHooks
    {
        private static bool installed;
        internal static void Ensure()
        {
            if (installed) return;
            var touch = Require(typeof(ReachabilityImmediate), "CanReachImmediate", typeof(bool), true,
                typeof(IntVec3), typeof(LocalTargetInfo), typeof(Map), typeof(PathEndMode), typeof(Pawn));
            var line = Require(typeof(Verb), "TryFindShootLineFromTo", typeof(bool), false,
                typeof(IntVec3), typeof(LocalTargetInfo), typeof(ShootLine).MakeByRefType(), typeof(bool));
            var cast = Require(typeof(Verb_MeleeAttack), "TryCastShot", typeof(bool), false);
            var harmony = new Harmony(FrameworkMod.PackageId + ".experimentalmeleereach");
            try
            {
                harmony.Patch(touch, postfix: Patch(nameof(AfterTouch)));
                harmony.Patch(line, postfix: Patch(nameof(AfterLine)));
                harmony.Patch(cast, prefix: Patch(nameof(BeforeCast)));
                installed = true;
            }
            catch
            {
                foreach (var method in new[] { touch, line, cast })
                    harmony.Unpatch(method, HarmonyPatchType.All, harmony.Id);
                throw;
            }
            Log.Message("[MSKF] Scoped melee reach hooks installed.");
        }

        private static MethodInfo Require(Type type, string name, Type result, bool isStatic, params Type[] args)
        {
            var method = AccessTools.DeclaredMethod(type, name, args);
            if (method == null || method.IsStatic != isStatic || method.IsAbstract || method.ReturnType != result)
                throw new NotSupportedException(type.FullName + "." + name + " signature not supported.");
            return method;
        }

        private static HarmonyMethod Patch(string name) =>
            new HarmonyMethod(typeof(MeleeReachHooks).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic));

        private static FootprintMeleeJob Scoped(Pawn actor, LocalTargetInfo target)
        {
            if (!installed || actor == null || !actor.Spawned || actor.Dead || actor.Downed ||
                !(actor.jobs?.curDriver is FootprintMeleeJob driver) || !driver.Matches(target.Thing as Pawn))
                return null;
            return driver;
        }

        private static void AfterTouch(IntVec3 __0, LocalTargetInfo __1, Map __2,
            PathEndMode __3, Pawn __4, ref bool __result)
        {
            if (__result || __3 != PathEndMode.Touch || __4 == null ||
                __4.Map != __2 || __0 != __4.Position) return;
            var driver = Scoped(__4, __1);
            if (driver != null && driver.Contact(__0, out _, out _)) __result = true;
        }

        private static void AfterLine(Verb __instance, IntVec3 __0, LocalTargetInfo __1,
            ref ShootLine __2, bool __3, ref bool __result)
        {
            if (__result || !(__instance is Verb_MeleeAttack)) return;
            var actor = __instance.CasterPawn;
            if (actor == null || __0 != actor.Position) return;
            var driver = Scoped(actor, __1);
            if (driver != null && driver.Contact(__0, out var from, out var to))
            {
                __2 = new ShootLine(from, to);
                __result = true;
            }
        }

        // Final validation: do not land a submitted extended strike after the target moves away.
        private static bool BeforeCast(Verb_MeleeAttack __instance, ref bool __result)
        {
            var actor = __instance.CasterPawn;
            if (!(actor?.jobs?.curDriver is FootprintMeleeJob driver)) return true;
            if (Scoped(actor, __instance.CurrentTarget) == driver &&
                driver.Contact(actor.Position, out _, out _) &&
                PlayerFootprintOrders.AllowsPart(actor, actor.CurJob, "melee")) return true;
            __result = false;
            return false;
        }
    }
}
