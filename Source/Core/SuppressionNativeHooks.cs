using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MSKF
{
    // Local-target native Ability and Psycast only. Unknown custom overrides are not
    // presumed compatible. No sensitivity stat modification or weapon/verb-wide patch.
    internal static class SuppressionNativeHooks
    {
        private static bool installed;
        internal static bool IsReady => installed;
        internal static bool VerbGatesReady { get; private set; }
        private static Type psycastType;
        private static readonly Type[] castArgs={typeof(LocalTargetInfo),typeof(LocalTargetInfo)};
        private static readonly Type[] gizmoArgs={typeof(string).MakeByRefType()};

        internal static void Ensure()
        {
            if(installed)return;
            psycastType=typeof(Ability).Assembly.GetType("RimWorld.Psycast");
            if(psycastType==null||!typeof(Ability).IsAssignableFrom(psycastType))
                throw new NotSupportedException("Native Psycast type not found.");
            var methods=new List<(MethodInfo method,bool gizmo)>();
            Add(methods,typeof(Ability),"Activate",castArgs,false,true);
            Add(methods,psycastType,"Activate",castArgs,false,false);
            Add(methods,typeof(Ability),"GizmoDisabled",gizmoArgs,true,true);
            Add(methods,psycastType,"GizmoDisabled",gizmoArgs,true,false);
            var harmony=new Harmony(FrameworkMod.PackageId+".experimentalsuppression");
            try
            {
                foreach(var pair in methods)
                {
                    var hook=new HarmonyMethod(typeof(SuppressionNativeHooks).GetMethod(
                        pair.gizmo?nameof(AfterGizmo):nameof(BeforeActivate),BindingFlags.Static|BindingFlags.NonPublic));
                    if(pair.gizmo)harmony.Patch(pair.method,postfix:hook);
                    else harmony.Patch(pair.method,prefix:hook);
                }
                installed=true;
                Log.Message("[MSKF] Native local ability suppression and gizmo hooks installed: "+methods.Count);
                InstallVerbGates();
            }
            catch
            {
                foreach(var pair in methods)harmony.Unpatch(pair.method,HarmonyPatchType.All,harmony.Id);
                throw;
            }
        }

        // Separate optional installation: a failed early gate must not remove the
        // existing validated activation and gizmo hooks.
        private static void InstallVerbGates()
        {
            var harmony=new Harmony(FrameworkMod.PackageId+".suppressionverb");
            var patched=new List<MethodInfo>();
            try
            {
                var type=typeof(Verb_CastAbility);
                var start=AccessTools.DeclaredMethod(type,"TryStartCastOn",new[]{typeof(LocalTargetInfo),
                    typeof(LocalTargetInfo),typeof(bool),typeof(bool),typeof(bool),typeof(bool)});
                var shot=AccessTools.DeclaredMethod(type,"TryCastShot",Type.EmptyTypes);
                var getter=AccessTools.DeclaredMethod(type,"get_Ability",Type.EmptyTypes);
                if(start==null||shot==null||getter==null||start.IsStatic||shot.IsStatic||getter.IsStatic||
                    start.IsAbstract||shot.IsAbstract||start.ReturnType!=typeof(bool)||shot.ReturnType!=typeof(bool)||
                    getter.ReturnType!=typeof(Ability))
                    throw new NotSupportedException("Unsupported native Verb_CastAbility API.");
                patched.Add(start);
                harmony.Patch(start,prefix:new HarmonyMethod(typeof(SuppressionNativeHooks).GetMethod(
                    nameof(BeforeVerbStart),BindingFlags.Static|BindingFlags.NonPublic)));
                patched.Add(shot);
                harmony.Patch(shot,prefix:new HarmonyMethod(typeof(SuppressionNativeHooks).GetMethod(
                    nameof(BeforeVerbShot),BindingFlags.Static|BindingFlags.NonPublic)));
                VerbGatesReady=true;
                Log.Message("[MSKF] Native local ability start and shot suppression gates installed: 2.");
            }
            catch(Exception ex)
            {
                foreach(var method in patched)
                    try{harmony.Unpatch(method,HarmonyPatchType.All,harmony.Id);}catch(Exception rollback)
                    {Log.Error("[MSKF] Aura verb gate rollback failed: "+rollback);}
                VerbGatesReady=false;
                Log.Error("[MSKF] Additional aura verb gates unavailable; original activation hooks retained: "+ex);
            }
        }

        private static bool GateVerb(Verb_CastAbility verb,string stage,ref bool result)
        {
            // Only the same exact native ability types/categories already covered by
            // the activation gate. Never use a generic weapon or movement hook.
            if(!VerbGatesReady||verb==null||!Blocked(verb.Ability,out string reason))return true;
            result=false;
            var ability=verb.Ability;
            Log.Message("[MSKF] AURA CAST "+stage+" BLOCK: caster="+ability.pawn.ThingID+
                " ability="+ability.def.defName+" type="+ability.GetType().FullName+
                " category="+Category(ability)+" "+reason);
            return false;
        }
        private static bool BeforeVerbStart(Verb_CastAbility __instance,ref bool __result) =>
            GateVerb(__instance,"START",ref __result);
        private static bool BeforeVerbShot(Verb_CastAbility __instance,ref bool __result) =>
            GateVerb(__instance,"SHOT",ref __result);

        private static void Add(List<(MethodInfo method,bool gizmo)> methods,Type type,string name,
            Type[] args,bool gizmo,bool required)
        {
            var method=AccessTools.DeclaredMethod(type,name,args);
            if(method==null&&!required)return;
            if(method==null||method.IsStatic||method.IsAbstract||method.ReturnType!=typeof(bool))
                throw new NotSupportedException("Unsupported native ability API "+type.FullName+"."+name);
            methods.Add((method,gizmo));
        }

        internal static string Category(Ability ability) => Category(ability,out _);

        internal static string Category(Ability ability,out string rejection)
        {
            rejection=null;
            if(!installed){rejection="native hooks unavailable";return null;}
            if(ability==null||ability.def==null||ability.pawn==null){rejection="missing ability/def/caster";return null;}
            // Do not infer a third-party system from class/def names. A foreign subclass
            // may have separate execution, and must integrate an adapter explicitly.
            if(ability.GetType()!=typeof(Ability)&&ability.GetType()!=psycastType)
            {rejection="unsupported ability runtime type; explicit adapter required";return null;}
            var extension=ability.def.GetModExtension<SuppressionAbilityExtension>();
            if(extension?.immune==true){rejection="ability extension immune";return null;}
            // A native Psycast remains Psychic; explicit native Ability extensions
            // override the metadata fallback. The game itself marks psychic effects.
            bool psychicEffect=ability.def.comps!=null&&ability.def.comps
                .OfType<CompProperties_AbilityEffect>().Any(c=>c.psychic);
            return SuppressionMath.NativeCategory(ability.GetType()==psycastType,extension?.category??AbilityBindings.Lookup(ability.def.modContentPack?.PackageIdPlayerFacing,ability.def.defName),psychicEffect);
        }

        private static bool Blocked(Ability ability,out string reason)
        {
            reason="";
            string category=Category(ability);
            return category!=null&&SuppressionAura.IsSuppressed(ability.pawn,category,ability.def,out reason);
        }

        private static bool BeforeActivate(Ability __instance,ref bool __result)
        {
            if(!Blocked(__instance,out string reason))return true;
            __result=false;
            Log.Message("[MSKF] Native ability activation BLOCK: "+__instance.def.defName+" caster="+__instance.pawn.ThingID+
                " type="+__instance.GetType().FullName+" category="+Category(__instance)+" "+reason);
            return false;
        }

        private static void AfterGizmo(Ability __instance,ref string __0,ref bool __result)
        {
            // Preserve any native reason if the ability is already unavailable.
            if(__result||!Blocked(__instance,out string reason))return;
            __result=true;__0=reason;
            AuraDiagnostics.ReportGizmoBlock(__instance,reason);
        }
    }
}
