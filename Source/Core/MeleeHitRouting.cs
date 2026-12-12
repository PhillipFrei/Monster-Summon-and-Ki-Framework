using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using Verse;

namespace MSKF
{
    // Only redirects native damage packets produced by the checked melee verb.
    // No extra TakeDamage calls; native hit chance, damage amount and armor remain native.
    public sealed class MeleeHitRouting : MapComponent
    {
        private bool active;
        private static bool patchInstalled;
        private readonly Dictionary<ThingDef, CreatureProfileDef> profiles =
            new Dictionary<ThingDef, CreatureProfileDef>();

        public MeleeHitRouting(Map map) : base(map) { }

        [DebugAction("MSKF", "Toggle experimental melee hit zones",
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state = Find.CurrentMap?.GetComponent<MeleeHitRouting>();
            if (state == null) return;
            if (state.active)
            {
                state.active = false;
                state.profiles.Clear();
                Log.Message("[MSKF] Melee hit zones OFF for this map.");
                return;
            }
            try
            {
                state.profiles.Clear();
                foreach (var profile in DefDatabase<CreatureProfileDef>.AllDefsListForReading)
                    if (profile.experimentalMeleeHitZones && profile.race != null &&
                        !profile.ConfigErrors().Any())
                        state.profiles.Add(profile.race, profile);
                if (state.profiles.Count == 0)
                { Log.Warning("[MSKF] No valid melee-enabled profiles."); return; }
                EnsurePatch();
                state.active = true;
                Log.Message("[MSKF] Melee hit zones ON for this map; native reach unchanged.");
            }
            catch (Exception ex)
            {
                state.active = false;
                state.profiles.Clear();
                Log.Error("[MSKF] Melee routing not enabled: " + ex);
            }
        }

        internal static void EnsurePatch()
        {
            if (patchInstalled) return;
            var target = AccessTools.DeclaredMethod(typeof(Verb_MeleeAttackDamage),
                "DamageInfosToApply", new[] { typeof(LocalTargetInfo) });
            if (target == null || target.IsStatic || target.IsAbstract ||
                target.ReturnType != typeof(IEnumerable<DamageInfo>))
                throw new NotSupportedException("Unsupported native melee damage signature.");
            var postfix = typeof(MeleeHitRouting).GetMethod(nameof(AfterDamageInfos),
                BindingFlags.NonPublic | BindingFlags.Static);
            var harmony = new Harmony(FrameworkMod.PackageId + ".experimentalmelee");
            harmony.Patch(target, postfix: new HarmonyMethod(postfix));
            patchInstalled = true;
            Log.Message("[MSKF] Native melee damage hook installed: " + target);
        }

        private static void AfterDamageInfos(Verb_MeleeAttackDamage __instance,
            LocalTargetInfo __0, ref IEnumerable<DamageInfo> __result)
        {
            if (__result == null) return;
            var victim = __0.Thing as Pawn;
            if (victim == null || !victim.Spawned || victim.Dead) return;
            var state = victim.Map?.GetComponent<MeleeHitRouting>();
            if (state == null) return;
            var actor = __instance.CasterPawn;
            CreatureProfileDef profile;
            bool explicitPlayer = actor != null && actor.jobs?.curDriver is FootprintMeleeJob driver &&
                PlayerFootprintOrders.IsPlayerActor(actor) && driver.Matches(victim);
            if (explicitPlayer && PlayerFootprintOrders.TryProfile(victim.def, out profile) && profile.experimentalMeleeHitZones) { }
            else if (!Prefs.DevMode || !state.active || !state.profiles.TryGetValue(victim.def, out profile)) return;
            try
            {
                var attacker = __instance.CasterPawn;
                if (attacker == null || !attacker.Spawned || attacker.Dead ||
                    attacker.Map != victim.Map || attacker == victim) return;
                int rotation = victim.Rotation.AsInt;
                if (rotation < 0 || rotation > 3) return;
                var origin = victim.DrawPos;
                var source = attacker.DrawPos;
                var local = HitZoneResolver.ToLocal(source.x - origin.x, source.z - origin.z, rotation);
                var zone = HitZoneResolver.ResolveApproach(profile, local.x, local.y, out double contact);
                if (zone == null)
                {
                    Log.Message("[MSKF] Melee zone MISS; native damage unchanged.");
                    return;
                }
                var part = BodyPartMapping.Resolve(victim.def, zone);
                string fallback = "";
                if (!Survives(victim, part))
                {
                    // Explicit torso fallback only, never silently change to another arm.
                    var torso = profile.hitZones.FirstOrDefault(z => z != null && z.id == "torso");
                    part = BodyPartMapping.Resolve(victim.def, torso);
                    if (!Survives(victim, part))
                    {
                        Log.Warning("[MSKF] Melee zone " + zone.id +
                            " missing; no surviving torso fallback. Native damage unchanged.");
                        return;
                    }
                    fallback = " fallback=torso";
                }
                string description = "zone=" + zone.id + " part=" + part.Label +
                    " facing=" + rotation + " contact=" + contact.ToString("F3") + fallback;
                __result = RoutePackets(__result, part, description);
            }
            catch (Exception ex)
            {
                state.active = false;
                Log.Error("[MSKF] Melee routing disabled after exception; native damage unchanged: " + ex);
            }
        }

        private static bool Survives(Pawn pawn, BodyPartRecord part) =>
            part != null && pawn.health.hediffSet.GetNotMissingParts().Contains(part);

        // Lazy, one-for-one wrapper; no materialization or duplicate enumeration.
        // Leave damage packets that already specify a body part entirely unchanged.
        private static IEnumerable<DamageInfo> RoutePackets(IEnumerable<DamageInfo> original,
            BodyPartRecord part, string description)
        {
            foreach (var packet in original)
            {
                var info = packet;
                if (info.HitPart == null)
                {
                    info.SetHitPart(part);
                    Log.Message("[MSKF] Melee native packet routed: " + description);
                }
                else Log.Message("[MSKF] Melee native explicit hit part preserved: " + info.HitPart.Label);
                yield return info;
            }
        }
    }
}
