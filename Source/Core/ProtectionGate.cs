using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using Verse;

namespace MSKF
{
    // Native AddInjury first resolves the actual body part, then invokes the native
    // armor utility. Adjust only its amount argument, not the part, damage type,
    // armor rating, penetration, result, or injury mechanics.
    public sealed class ProtectionGate : MapComponent
    {
        private bool active;
        private static bool installed;
        private readonly Dictionary<ThingDef,CompiledProtection> profiles =
            new Dictionary<ThingDef,CompiledProtection>();

        public ProtectionGate(Map map) : base(map) { }

        [DebugAction("MSKF","Toggle experimental armor and resistances",
            allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state = Find.CurrentMap?.GetComponent<ProtectionGate>();
            if(state == null) return;
            state.profiles.Clear();
            if(state.active)
            { state.active = false; Log.Message("[MSKF] Resistances OFF; native armor unchanged."); return; }
            try
            {
                foreach(var group in DefDatabase<CreatureProfileDef>.AllDefsListForReading
                    .Where(p => p.race != null).GroupBy(p => p.race))
                {
                    if(group.Count() != 1) continue;
                    var p = group.Single();
                    if(p.damageResistances != null && p.partProtectionRules != null &&
                        (p.damageResistances.Count > 0 || p.partProtectionRules.Count > 0) && !p.ConfigErrors().Any())
                        state.profiles.Add(p.race,new CompiledProtection(p));
                }
                if(state.profiles.Count == 0)
                { Log.Warning("[MSKF] No valid protection profiles."); return; }
                Ensure();
                state.active = true;
                Log.Message("[MSKF] Native-part damage multipliers ON; native armor remains active.");
            }
            catch(Exception ex)
            { state.active = false; state.profiles.Clear(); Log.Error("[MSKF] Protection activation refused: " + ex); }
        }

        private static void Ensure()
        {
            if(installed) return;
            var target = AccessTools.DeclaredMethod(typeof(ArmorUtility),"GetPostArmorDamage",new[]{
                typeof(Pawn),typeof(float),typeof(float),typeof(BodyPartRecord),
                typeof(DamageDef).MakeByRefType(),typeof(bool).MakeByRefType(),typeof(bool).MakeByRefType()});
            if(target == null || !target.IsStatic || target.IsAbstract || target.ReturnType != typeof(float))
                throw new NotSupportedException("Unsupported native armor API.");
            var method = typeof(ProtectionGate).GetMethod(nameof(BeforeArmor),BindingFlags.Static|BindingFlags.NonPublic);
            var harmony = new Harmony(FrameworkMod.PackageId + ".experimentalprotection");
            try
            {
                harmony.Patch(target,prefix:new HarmonyMethod(method));
                installed = true;
            }
            catch
            { harmony.Unpatch(target,HarmonyPatchType.All,harmony.Id); throw; }
            Log.Message("[MSKF] Native armor amount hook installed.");
        }

        private static void BeforeArmor(Pawn __0, ref float __1, BodyPartRecord __3, ref DamageDef __4)
        {
            if(!Prefs.DevMode || __0 == null || !__0.Spawned || __0.Dead || __3 == null || __4 == null) return;
            var state = __0.Map?.GetComponent<ProtectionGate>();
            if(state == null || !state.active || !state.profiles.TryGetValue(__0.def,out var protection)) return;
            try
            {
                // Both random and explicit native part selection reach this call.
                // A part-specific factor replaces the global one for this armor evaluation.
                if(!protection.TryGet(__4,__3,out float factor,out float? partFactor)) return;
                if(!ProtectionMath.TryCalculate(__1,factor,partFactor,out float result) || result == __1) return;
                Log.Message("[MSKF] Resistance: " + __0.def.defName + " " + __4.defName + " part=" +
                    __3.Label + " factor=" + (partFactor ?? factor).ToString("F2") +
                    " amount=" + __1.ToString("F2") + " -> " + result.ToString("F2") + " before native armor.");
                __1 = result;
            }
            catch(Exception ex)
            {
                state.active = false;
                Log.Error("[MSKF] Protection disabled after exception; original amount unchanged: " + ex);
            }
        }
    }
}
