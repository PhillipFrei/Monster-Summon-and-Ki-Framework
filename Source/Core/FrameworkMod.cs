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
        public const string Version = "0.0.1-alpha.16.3";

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
                        if (profile.expectedBody != null)
                            Log.Message("[MSKF] Native anatomy " + profile.defName + " -> " +
                                profile.expectedBody.defName + " (" + profile.expectedBody.AllParts.Count() + " native records).");
                    }
                    else foreach (var error in errors)
                        Log.Error("[MSKF] Profile " + profile.defName + ": " + error);
                }
                Log.Message("[MSKF] Creature profiles: " + profiles.Count + " loaded, " + valid + " valid.");
                FootprintMath.SelfTest();
                Log.Message("[MSKF] Footprint geometry self-test PASS: 16 checks.");
                RunPatchProbe();
                if (ModsConfig.BiotechActive) IndependentPlayerControl.Install(profiles);
                PlayerFootprintOrders.Install(profiles);
                LowFlightCollision.Install(profiles);
                FlightHealth.Install(profiles);
                GroundMeleeCombat.Install(profiles);
                FlightCombatAI.Install(profiles);
                CombatReachability.Install();
                MonsterAI.Install(profiles);
                CreatureGizmos.Register(MonsterAIGizmos.Build);
                CreatureGizmos.Register(PlayerAuraGizmos.Build);
                CreatureGizmos.Register(FootprintOverlay.BuildGizmos);
                CreatureGizmos.Install(profiles);
                if (profiles.Any(p => p.suppressionAura != null && !p.ConfigErrors().Any()))
                {
                    try { SuppressionNativeHooks.Ensure(); }
                    catch (Exception ex) { Log.Error("[MSKF] Aura hooks unavailable: " + ex); }
                }
                Log.Message("[MSKF] Core ready: profile-scoped player orders and aura; other experimental combat opt-ins retained.");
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
