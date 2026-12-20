using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using Verse;

namespace MSKF
{
    // Experimental per-map, non-persistent opt-in. The native armor/health pipeline remains intact.
    public sealed class DirectionalCombat : MapComponent
    {
        private bool active;
        private static bool patchInstalled;
        private readonly Dictionary<ThingDef, CreatureProfileDef> profiles =
            new Dictionary<ThingDef, CreatureProfileDef>();

        public DirectionalCombat(Map map) : base(map) { }

        [DebugAction("MSKF", "Toggle experimental directional combat", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state = Find.CurrentMap?.GetComponent<DirectionalCombat>();
            if (state == null) return;
            if (state.active)
            {
                state.active = false;
                state.profiles.Clear();
                Log.Message("[MSKF] Directional combat OFF for this map.");
                return;
            }
            try
            {
                state.profiles.Clear();
                foreach (var profile in DefDatabase<CreatureProfileDef>.AllDefsListForReading)
                {
                    if (!profile.experimentalDirectionalCombat) continue;
                    if (!profile.ValidDirectionalCombat)
                        throw new InvalidOperationException("Invalid directional profile: " + profile.defName);
                    // A race may not have competing directional profiles.
                    state.profiles.Add(profile.race, profile);
                }
                if (state.profiles.Count == 0)
                {
                    Log.Warning("[MSKF] No eligible directional combat profiles.");
                    return;
                }
                EnsurePatch();
                state.active = true;
                Log.Message("[MSKF] Directional combat ON for this map; " + state.profiles.Count + " eligible races.");
            }
            catch (Exception ex)
            {
                state.active = false;
                state.profiles.Clear();
                Log.Error("[MSKF] Could not enable directional combat: " + ex);
            }
        }

        private static void EnsurePatch()
        {
            if (patchInstalled) return;
            var target = AccessTools.Method(typeof(Pawn), "PreApplyDamage", new[]
            {
                typeof(DamageInfo).MakeByRefType(), typeof(bool).MakeByRefType()
            });
            if (target == null || target.IsStatic || target.DeclaringType != typeof(Pawn) ||
                target.ReturnType != typeof(void))
                throw new NotSupportedException("Unsupported native damage signature; no directional patch installed.");

            var prefix = typeof(DirectionalCombat).GetMethod(nameof(BeforeDamage),
                BindingFlags.NonPublic | BindingFlags.Static);
            var harmony = new Harmony(FrameworkMod.PackageId + ".directionalcombat");
            harmony.Patch(target, prefix: new HarmonyMethod(prefix));
            patchInstalled = true;
            Log.Message("[MSKF] Directional damage hook installed.");
        }

        private static void BeforeDamage(Pawn __instance, ref DamageInfo dinfo)
        {
            if (!Prefs.DevMode || __instance == null || !__instance.Spawned || __instance.Dead || __instance.Downed) return;
            var state = __instance.Map?.GetComponent<DirectionalCombat>();
            if (state == null || !state.active || !state.profiles.TryGetValue(__instance.def, out var profile)) return;

            try
            {
                // Native area events are not directional attacks, even if they use Sharp/Blunt.
                if (ExplosionFootprint.IsAreaDamage(__instance, dinfo)) return;
                // Apply only to direct, armor-sensitive physical injury from a known map source.
                var damage = dinfo.Def;
                var source = dinfo.Instigator;
                bool flightBearing = ProjectileFootprint.TryConsumeDirection(__instance, dinfo, out var sector);
                if (damage == null || !damage.harmsHealth || !damage.ExternalViolenceFor(__instance) ||
                    damage.isExplosive || damage.execution || dinfo.IgnoreArmor ||
                    !(damage.Worker is DamageWorker_AddInjury) ||
                    (damage.armorCategory?.defName != "Sharp" && damage.armorCategory?.defName != "Blunt") ||
                    source == null || source == __instance) return;

                float original = dinfo.Amount;
                if (!float.IsFinite(original) || original <= 0f) return;
                if (!flightBearing)
                {
                    if (!source.Spawned || source.Map != __instance.Map) return;
                    var from = source.Position;
                    var to = __instance.Position;
                    sector = DirectionalCombatMath.FromSource(from.x - to.x, from.z - to.z, __instance.Rotation.AsInt);
                }
                if (sector == AttackSector.Unknown) return;
                float factor = DirectionalCombatMath.Factor(sector, profile.frontDamageMultiplier,
                    profile.sideDamageMultiplier, profile.rearDamageMultiplier);
                if (!DirectionalCombatMath.ValidFactor(factor)) return;
                float adjusted = original * factor;
                if (!float.IsFinite(adjusted)) return;

                // Only change the incoming amount. Native shields, health, armor rolls,
                // penetration, hit part and subsequent effects continue normally.
                dinfo.SetAmount(adjusted);
                Log.Message("[MSKF] Directional HIT: " + __instance.def.defName +
                    " sector=" + sector + " bearing=" + (flightBearing ? "projectile-flight" : "source-position") + " facing=" + __instance.Rotation.AsInt +
                    " damage=" + damage.defName + " raw=" + original.ToString("F2") +
                    " factor=" + factor.ToString("F2") + " adjusted=" + adjusted.ToString("F2"));
            }
            catch (Exception ex)
            {
                state.active = false;
                Log.Error("[MSKF] Directional combat disabled on this map: " + ex);
            }
        }
    }
}
