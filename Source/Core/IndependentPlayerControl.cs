using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Native orders and draft controller without impersonating a colonist or mech.
    internal static class IndependentPlayerControl
    {
        private static readonly Dictionary<ThingDef, CreatureProfileDef> races = new Dictionary<ThingDef, CreatureProfileDef>();
        internal static bool IsReady { get; private set; }

        internal static void Install(IEnumerable<CreatureProfileDef> profiles)
        {
            if (IsReady) return;
            races.Clear();
            foreach (var group in profiles.Where(p => p.race != null).GroupBy(p => p.race))
            {
                if (group.Count() != 1) continue;
                var profile = group.Single();
                if (profile.independentPlayerControl && !profile.ConfigErrors().Any() &&
                    (profile.life == null || profile.life.UsesNativePolicies || CreatureLifePolicy.IsReady))
                    races.Add(profile.race, profile);
            }
            if (races.Count == 0) return;
            var harmony = new Harmony(FrameworkMod.PackageId + ".independentcontrol");
            var patched = new List<MethodInfo>();
            try
            {
                Patch(harmony, patched, typeof(Pawn), "get_IsPlayerControlled", Type.EmptyTypes,
                    typeof(bool), false, null, nameof(AfterPlayerControlled));
                Patch(harmony, patched, typeof(PawnComponentsUtility), "AddAndRemoveDynamicComponents",
                    new[] { typeof(Pawn), typeof(bool) }, typeof(void), true, nameof(BeforeDynamic), nameof(AfterDynamic));
                IsReady = true;
                Log.Message("[MSKF] Independent non-mech player control installed: " + races.Count + " scoped races.");
            }
            catch (Exception ex)
            {
                IsReady = false;
                races.Clear();
                foreach (var method in patched) harmony.Unpatch(method, HarmonyPatchType.All, harmony.Id);
                Log.Error("[MSKF] Independent control unavailable; native behaviour retained: " + ex);
            }
        }

        internal static bool MouseReady { get; private set; }
        // Separate hook: failure must not disable draft and movement gizmos.
        internal static void InstallMouseOrders()
        {
            if (!IsReady || MouseReady) return;
            var harmony = new Harmony(FrameworkMod.PackageId + ".mouseorders");
            var method = AccessTools.DeclaredMethod(typeof(Selector), "HandleMapClicks", Type.EmptyTypes);
            try
            {
                if (method == null || method.IsStatic || method.ReturnType != typeof(void))
                    throw new NotSupportedException("Unsupported native Selector.HandleMapClicks.");
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(IndependentPlayerControl).GetMethod(
                    nameof(BeforeMapClicks), BindingFlags.Static | BindingFlags.NonPublic)));
                MouseReady = true;
                Log.Message("[MSKF] Scoped single-creature right-click orders installed.");
            }
            catch (Exception ex)
            {
                if (method != null) harmony.Unpatch(method, HarmonyPatchType.All, harmony.Id);
                Log.Error("[MSKF] Mouse orders unavailable; movement gizmos retained: " + ex);
            }
        }

        // Native selector filters map clicks. Leave other pawns, targeting, multi-selection
        // and shift orders native. No fake colonist or mech identity.
        private static bool BeforeMapClicks(Selector __instance)
        {
            var e = Event.current;
            if (e == null || e.type != EventType.MouseDown || e.button != 1 || e.shift ||
                Find.Targeter.IsTargeting || __instance.NumSelected != 1 ||
                !(__instance.SingleSelectedThing is Pawn pawn) ||
                !Ready(pawn, Find.CurrentMap, true)) return true;
            var map = pawn.Map;
            var cell = UI.MouseCell();
            if (!cell.InBounds(map) || cell.Fogged(map)) return true;
            var victim = cell.GetThingList(map).OfType<Pawn>()
                .FirstOrDefault(v => v != pawn && v.Spawned && !v.Dead && !v.Downed && pawn.HostileTo(v));
            if (victim == null)
            {
                var state = map.GetComponent<FootprintCollision>();
                var large = new List<Pawn>();
                PlayerFootprintOrders.CollectLarge(map, large);
                var targets = large.Where(v => v != pawn && v.Spawned && !v.Dead && !v.Downed &&
                    pawn.HostileTo(v) && state != null && state.Shape(v).Contains(cell.x, cell.z)).Take(2).ToArray();
                if (targets.Length == 1) victim = targets[0];
            }
            if (victim == null && (cell.GetThingList(map).OfType<Pawn>().Any(v => v != pawn) || !cell.Standable(map)))
                return true;
            var kind = victim == null ? CreatureMotion.Move : CreatureMotion.Melee;
            LocalTargetInfo target = victim == null ? new LocalTargetInfo(cell) : new LocalTargetInfo(victim);
            var result = CreatureMotionApi.Query(pawn, kind, target);
            if (!result.Available)
                Messages.Message(result.Reason, MessageTypeDefOf.RejectInput, false);
            else if (!CreatureMotionApi.TryStart(pawn, kind, target, out result))
                Messages.Message(result.Reason ?? "MSKF_IndependentOrderFailed".Translate().ToString(), MessageTypeDefOf.RejectInput, false);
            else
                Log.Message("[MSKF] Mouse order " + pawn.ThingID + " " + kind + " -> " + target);
            e.Use();
            return false;
        }

        private static void Patch(Harmony harmony, List<MethodInfo> patched, Type type,
            string name, Type[] args, Type returnType, bool isStatic, string prefix, string postfix)
        {
            var method = AccessTools.DeclaredMethod(type, name, args);
            if (method == null || method.IsStatic != isStatic || method.ReturnType != returnType)
                throw new NotSupportedException("Unsupported native control API " + type.FullName + "." + name);
            HarmonyMethod Hook(string callback) => callback == null ? null :
                new HarmonyMethod(typeof(IndependentPlayerControl).GetMethod(callback, BindingFlags.Static | BindingFlags.NonPublic));
            patched.Add(method);
            harmony.Patch(method, prefix: Hook(prefix), postfix: Hook(postfix));
        }

        private static bool Own(Pawn pawn) =>
            IsReady && pawn != null && !pawn.Dead && !pawn.Destroyed && pawn.RaceProps != null &&
            !pawn.RaceProps.IsMechanoid && !pawn.RaceProps.Humanlike && races.ContainsKey(pawn.def) &&
            Faction.OfPlayer != null && pawn.Faction == Faction.OfPlayer && pawn.HostFaction == null;

        internal static bool CanIssueOrders(Pawn pawn) =>
            Own(pawn) && pawn.Spawned && !pawn.Downed && !pawn.InMentalState && pawn.drafter != null;

        // Native code clears the drafter on component recalculation. Preserve a loaded tracker.
        private static void BeforeDynamic(Pawn __0, out Pawn_DraftController __state)
        { __state = Own(__0) ? __0.drafter : null; }
        private static void AfterDynamic(Pawn __0, Pawn_DraftController __state)
        {
            if (Own(__0) && __0.Spawned)
                __0.drafter = __state ?? __0.drafter ?? new Pawn_DraftController(__0);
        }
        private static void AfterPlayerControlled(Pawn __instance, ref bool __result)
        { if (CanIssueOrders(__instance)) __result = true; }

        private static bool Ready(Pawn pawn, Map map, bool requireDraft) =>
            CanIssueOrders(pawn) && pawn.Map == map && map == Find.CurrentMap && (!requireDraft || pawn.Drafted);
        private static bool LargeReady(Pawn pawn, CreatureProfileDef profile) =>
            !profile.experimentalGroundCollision || profile.collisionWidth==1&&profile.collisionLength==1 || PlayerFootprintOrders.IsReady && PlayerFootprintOrders.RadiusFor(pawn.def) > 0;
        private static bool Allowed(Pawn pawn, CreatureProfileDef profile, string id)
        {
            var result = PartAbilityRules.Evaluate(pawn, profile, id, out _);
            return result == PartAbilityStatus.Available || result == PartAbilityStatus.NotConfigured;
        }

        internal static IEnumerable<Gizmo> Commands(Pawn pawn, CreatureProfileDef profile)
        {
            if (!Own(pawn)) yield break;
            var map = pawn.Map;
            yield return CreatureGizmos.Toggle("MSKF_IndependentDraft".Translate(),
                "MSKF_IndependentDraftDesc".Translate(), "UI/Commands/Draft",
                () => pawn.Drafted, () =>
                {
                    if (Ready(pawn, map, false)) pawn.drafter.Drafted = !pawn.Drafted;
                }, Ready(pawn, map, false) ? null : "MSKF_NoControl".Translate().ToString());
            if (!pawn.Drafted || Find.Selector.NumSelected != 1) yield break;
            var last=CreatureMotionApi.LastExecution(pawn);
            if(last.JobId>=0&&pawn.CurJob?.loadID==last.JobId)
                yield return CreatureGizmos.Action("MSKF_MotionCancel".Translate(),"MSKF_MotionCancelDesc".Translate(),
                    "UI/Commands/ForbidOff",()=>CreatureMotionApi.TryCancel(pawn,last.JobId));
            var move=CreatureMotionApi.Query(pawn,CreatureMotion.Move);
            var melee=CreatureMotionApi.Query(pawn,CreatureMotion.Melee);
            yield return CreatureGizmos.Action("MSKF_IndependentMove".Translate(),
                "MSKF_IndependentMoveDesc".Translate(), "UI/Commands/ForbidOff",
                () => Target(pawn, profile, map, false),
                move.Reason);
            yield return CreatureGizmos.Action("MSKF_IndependentAttack".Translate(),
                "MSKF_IndependentAttackDesc".Translate(), "UI/Commands/Attack",
                () => Target(pawn, profile, map, true),
                melee.Reason);
        }

        private static void Target(Pawn pawn, CreatureProfileDef profile, Map map, bool attack)
        {
            var kind=attack?CreatureMotion.Melee:CreatureMotion.Move;
            bool Valid(LocalTargetInfo target)=>pawn.Map==map&&map==Find.CurrentMap&&CreatureMotionApi.Query(pawn,kind,target).Available;
            if (!Ready(pawn, map, true)) return;
            Find.Targeter.BeginTargeting(new TargetingParameters
            {
                canTargetLocations = !attack, canTargetPawns = attack, canTargetBuildings = false,
                canTargetItems = false, mapObjectTargetsMustBeAutoAttackable = false
            }, target =>
            {
                if (!Valid(target)) return;
                if (!CreatureMotionApi.TryStart(pawn,kind,target,out _))
                    Messages.Message("MSKF_IndependentOrderFailed".Translate(), MessageTypeDefOf.RejectInput, false);
            }, null, Valid, pawn);
        }
    }
}
