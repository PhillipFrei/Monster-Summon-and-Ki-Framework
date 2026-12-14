using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Verse;

namespace MSKF
{
    public sealed class FrameworkMod : Mod
    {
        public const string PackageId = "phillipfrei.mskf.core";
        public const string Version = "0.0.1-alpha.17.6";

        public FrameworkMod(ModContentPack content) : base(content)
        {
            Log.Message("[MSKF] Core " + Version + " initialized; Harmony assembly " + typeof(Harmony).Assembly.GetName().Version + ".");
            LongEventHandler.ExecuteWhenFinished(ReportReady);
        }

        private static void ReportReady()
        {
            try
            {
                var profiles = DefDatabase<CreatureProfileDef>.AllDefsListForReading;
                var valid = 0;
                foreach (var profile in profiles)
                {
                    var errors = profile.ConfigErrors().ToArray();
                    if (errors.Length == 0)
                    {
                        valid++;
                        if (profile.race != null)
                            foreach (var zone in profile.hitZones)
                                Log.Message("[MSKF] Body mapping " + profile.defName + "/" + zone.id + " -> " + BodyPartMapping.Resolve(profile.race, zone).Label + " [" + zone.bodyPart + ":" + zone.bodyPartIndex + "]");
                    }
                    else foreach (var error in errors)
                        Log.Error("[MSKF] Profile " + profile.defName + ": " + error);
                }
                Log.Message("[MSKF] Creature profiles: " + profiles.Count + " loaded, " + valid + " valid.");
                HitZoneResolver.SelfTest();
                FootprintMath.SelfTest();
                Log.Message("[MSKF] Footprint geometry self-test PASS: 16 legacy checks; Alpha17.6: scoped map clicks, weapon-generation policy, explicit ability diagnostics and overrun balance.");
                RunPatchProbe();
                CreatureLifePolicy.Install(profiles);
                IndependentPlayerControl.Install(profiles);
                CreatureWeaponPolicy.Install(profiles);
                PlayerFootprintOrders.Install(profiles);
                IndependentPlayerControl.InstallMouseOrders();
                RumpfCombatContact.Install(profiles);
                CreatureGizmos.Install(profiles);
                CreatureGizmos.Register(IndependentPlayerControl.Commands);
                CreatureGizmos.Register(ActiveOrders.Commands);
                CreatureGizmos.Register(CreatureTactics.Commands);
                CreatureGizmos.Register(PlayerAuraGizmos.Build);
                if(profiles.Any(p=>p.independentPlayerControl&&(p.suppressionAura!=null||p.activeSkills.Count>0)&&!p.ConfigErrors().Any()))
                {
                    try { SuppressionNativeHooks.Ensure(); AbilityAdapters.Ensure(); }
                    catch(Exception ex) { Log.Error("[MSKF] Aura hooks unavailable: "+ex); }
                }
                Log.Message("[MSKF] Core startup callback reached. Player footprint orders use profile opt-in; player aura gizmos are available on opted-in creatures; other experimental combat remains opt-in.");
            }
            catch (Exception ex)
            {
                Log.Error("[MSKF] Core diagnostic failed: " + ex);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int ProbeTarget() { return 41; }

        private static void ProbePostfix(ref int __result) { __result += 1; }

        private static void RunPatchProbe()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var target = typeof(FrameworkMod).GetMethod(nameof(ProbeTarget), flags);
            var postfix = typeof(FrameworkMod).GetMethod(nameof(ProbePostfix), flags);
            var harmony = new Harmony(PackageId + ".selftest");
            if (ProbeTarget() != 41) throw new InvalidOperationException("Unexpected unpatched probe result.");
            harmony.Patch(target, postfix: new HarmonyMethod(postfix));
            if (ProbeTarget() != 42) throw new InvalidOperationException("Harmony postfix did not change the probe result.");
            Log.Message("[MSKF] Harmony self-test PASS (41 -> 42); only private probe method patched.");
        }
    }
}
