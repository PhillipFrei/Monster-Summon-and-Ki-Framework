using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MSKF
{
    internal static class AbilityAdapters
    {
        private static FieldInfo caster,definition;
        private static readonly string[] stages={"CreateCastJob","StartAbilityJob","Cast"};
        private static readonly BindingFlags Declared=BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly;
        private static void Install(string suffix,List<MethodInfo> methods,string callback)
        {
            var harmony=new Harmony(FrameworkMod.PackageId+"."+suffix);
            try
            {
                var prefix=new HarmonyMethod(AccessTools.DeclaredMethod(typeof(AbilityAdapters),callback));
                foreach(var method in methods)harmony.Patch(method,prefix:prefix);
                Log.Message($"[MSKF] {suffix} execution gates installed={methods.Count}");
            }
            catch
            {
                foreach(var method in methods)harmony.Unpatch(method,HarmonyPatchType.All,harmony.Id);
                throw;
            }
        }

        internal static void Ensure()
        {
            if(!SuppressionNativeHooks.IsReady)return;
            try
            {
                var global=new List<MethodInfo>();
                foreach(var type in new[]{typeof(Ability),typeof(Psycast)})
                {
                    var m=type.GetMethod("Activate",Declared,null,new[]{typeof(GlobalTargetInfo)},null);
                    if(m==null||m.ReturnType!=typeof(bool))throw new NotSupportedException(type.FullName);
                    global.Add(m);
                }
                Install("globalAbility",global,nameof(BeforeGlobal));
            }
            catch(Exception e){Log.Warning("[MSKF] global target adapter unavailable: "+e.Message);}
            if(!ModsConfig.IsActive("oskarpotocki.vanillafactionsexpanded.core"))return;
            try
            {
                var assembly=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="VEF");
                var type=assembly.GetType("VEF.Abilities.Ability",true);
                caster=type.GetField("pawn",Declared);
                definition=type.GetField("def",Declared);
                if(caster?.FieldType!=typeof(Pawn)||definition?.FieldType.FullName!="VEF.Abilities.AbilityDef"||
                    !typeof(Def).IsAssignableFrom(definition.FieldType))throw new NotSupportedException("VEF binding");
                var methods=new List<MethodInfo>();
                foreach(var t in assembly.GetTypes().Where(x=>type.IsAssignableFrom(x)&&!x.ContainsGenericParameters))
                foreach(string stage in stages)
                foreach(var arg in new[]{typeof(GlobalTargetInfo[]),typeof(LocalTargetInfo)})
                {
                    var m=t.GetMethod(stage,Declared,null,new[]{arg},null);
                    if(m!=null&&!m.IsAbstract&&m.ReturnType==typeof(void))methods.Add(m);
                }
                if(stages.Any(s=>!methods.Any(m=>m.DeclaringType==type&&m.Name==s&&
                    m.GetParameters()[0].ParameterType==typeof(GlobalTargetInfo[]))))
                    throw new NotSupportedException("VEF cast signatures");
                Install("vefAbility",methods,nameof(BeforeVef));
            }
            catch(Exception e){Log.Warning("[MSKF] VEF adapter unavailable: "+e.Message);}
        }

        private static bool BeforeGlobal(Ability __instance,ref bool __result)
        {
            var category=SuppressionNativeHooks.Category(__instance);
            if(category==null||!SuppressionAura.IsSuppressed(__instance.pawn,category,__instance.def,out _))return true;
            __result=false;
            Log.Message("[MSKF] GLOBAL BLOCK "+__instance.def.defName);
            return false;
        }
        private static bool BeforeVef(object __instance,MethodBase __originalMethod)
        {
            var p=caster.GetValue(__instance) as Pawn;
            var def=definition.GetValue(__instance) as Def;
            if(p==null||def==null||!p.Spawned)return true;
            var spec=def.GetModExtension<SuppressionAbilityExtension>();
            if(spec?.immune==true)return true;
            var category=spec?.category??SuppressionMath.NativeSpecial;
            if(!SuppressionAura.IsSuppressed(p,category,out _))return true;
            Log.Message($"[MSKF] VEF BLOCK {__originalMethod.Name} {def.defName} #{p.thingIDNumber} {category}");
            return false;
        }
    }
}
