using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using Verse;

namespace MSKF
{
    // Native Thing.TakeDamage remains responsible for ordinary armor, injuries, and side effects.
    // The opt-in layer adjusts the input once; zero multiplier explicitly rejects that packet.
    public sealed class ProtectionGate : MapComponent
    {
        private bool active;
        private static bool installed;
        private readonly Dictionary<ThingDef,CompiledProtection> profiles=
            new Dictionary<ThingDef,CompiledProtection>();

        public ProtectionGate(Map map):base(map) { }

        [DebugAction("MSKF","Toggle experimental armor and resistances",
            allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state=Find.CurrentMap?.GetComponent<ProtectionGate>();
            if(state==null)return;
            state.profiles.Clear();
            if(state.active)
            {state.active=false;Log.Message("[MSKF] Extra armor and resistances OFF; native armor unchanged.");return;}
            try
            {
                foreach(var p in DefDatabase<CreatureProfileDef>.AllDefsListForReading)
                    if(p.race!=null&&p.damageResistances!=null&&p.partProtectionRules!=null&&
                        (p.damageResistances.Count>0||p.experimentalAnatomyEffects&&p.partProtectionRules.Count>0)&&!p.ConfigErrors().Any())
                        state.profiles.Add(p.race,new CompiledProtection(p));
                if(state.profiles.Count==0)
                {Log.Warning("[MSKF] No valid protection profiles.");return;}
                Ensure();
                state.active=true;
                Log.Message("[MSKF] Extra armor and resistances ON; native armor remains active.");
            }
            catch(Exception ex)
            {state.active=false;state.profiles.Clear();Log.Error("[MSKF] Protection activation refused: "+ex);}
        }

        private static void Ensure()
        {
            if(installed)return;
            var target=AccessTools.DeclaredMethod(typeof(Thing),"TakeDamage",new[]{typeof(DamageInfo)});
            if(target==null||target.IsStatic||target.IsAbstract||target.ReturnType!=typeof(DamageWorker.DamageResult))
                throw new NotSupportedException("Unsupported native damage API.");
            var setter=AccessTools.DeclaredMethod(typeof(DamageInfo),"SetAmount",new[]{typeof(float)});
            if(setter==null||setter.IsStatic||setter.ReturnType!=typeof(void))
                throw new NotSupportedException("Unsupported native damage amount setter.");
            var method=typeof(ProtectionGate).GetMethod(nameof(BeforeDamage),BindingFlags.Static|BindingFlags.NonPublic);
            var prefix=new HarmonyMethod(method)
            {
                priority=Priority.Low,
                after=new[]{FrameworkMod.PackageId+".experimentalprojectile"}
            };
            var harmony=new Harmony(FrameworkMod.PackageId+".experimentalprotection");
            try
            {
                harmony.Patch(target,prefix:prefix);
                installed=true;
            }
            catch
            {harmony.Unpatch(target,HarmonyPatchType.All,harmony.Id);throw;}
            Log.Message("[MSKF] Native damage protection prefix installed after MSKF projectile routing.");
        }

        private static bool BeforeDamage(Thing __instance,ref DamageInfo __0,
            ref DamageWorker.DamageResult __result)
        {
            if(!Prefs.DevMode||!(__instance is Pawn pawn)||!pawn.Spawned||pawn.Dead)return true;
            var state=pawn.Map?.GetComponent<ProtectionGate>();
            if(state==null||!state.active||!state.profiles.TryGetValue(pawn.def,out var protection))return true;
            try
            {
                // A local rule is applied only to an explicit surviving native HitPart.
                // Do not predict a random body part for native untargeted attacks.
                var part=__0.HitPart;
                if(part!=null&&!pawn.health.hediffSet.GetNotMissingParts().Contains(part))part=null;
                if(!protection.TryGet(__0.Def,part,out float factor,out float localFactor,out float armor))return true;
                var before=__0.Amount;
                if(!ProtectionMath.TryCalculate(before,factor,localFactor,armor,
                    __0.ArmorPenetrationInt,__0.IgnoreArmor,out double after)||after==before)return true;
                string detail=__0.Def.defName+" part="+(part?.Label??"native unspecified")+
                    " input="+before.ToString("F3")+" -> "+after.ToString("F3")+
                    " (before native armor)";
                if(after==0)
                {
                    var empty=new DamageWorker.DamageResult();
                    Log.Message("[MSKF] Protection immunity: "+detail);
                    __result=empty;
                    return false;
                }
                var adjusted=__0;
                adjusted.SetAmount((float)after);
                Log.Message("[MSKF] Protection adjusted: "+detail);
                __0=adjusted;
            }
            catch(Exception ex)
            {
                // Preserve original packet on calculation/validation exception.
                state.active=false;
                Log.Error("[MSKF] Protection disabled after exception; original damage unchanged: "+ex);
            }
            return true;
        }
    }
}
