using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

// Metadata only: do not execute or load reference game assemblies.
internal sealed class MeleeApiCheck : ISignatureTypeProvider<string, object>
{
    public static void CheckVef(string file)
    {
        using var stream=File.OpenRead(file);
        using var pe=new PEReader(stream);
        var md=pe.GetMetadataReader();
        var provider=new MeleeApiCheck();
        CheckField(md,provider,"Ability","pawn","Verse.Pawn");
        CheckField(md,provider,"Ability","def","VEF.Abilities.AbilityDef");
        foreach(string stage in new[]{"CreateCastJob","StartAbilityJob","Cast"})
        {
            CheckMethod(md,provider,"Ability",stage,false,"Void","RimWorld.Planet.GlobalTargetInfo[]");
            CheckMethod(md,provider,"Ability",stage,false,"Void","Verse.LocalTargetInfo");
        }
        Console.WriteLine("VEF 1.7 optional API PASS");
    }

    public static void Run(string file)
    {
        using var stream = File.OpenRead(file);
        using var pe = new PEReader(stream);
        var md = pe.GetMetadataReader();
        var provider = new MeleeApiCheck();
        var matches = md.TypeDefinitions.Select(md.GetTypeDefinition)
            .Where(t => md.GetString(t.Name) == "Verb_MeleeAttackDamage")
            .SelectMany(t => t.GetMethods().Select(md.GetMethodDefinition))
            .Where(m => md.GetString(m.Name) == "DamageInfosToApply" &&
                (m.Attributes & (MethodAttributes.Static | MethodAttributes.Abstract)) == 0)
            .Select(m => m.DecodeSignature(provider, null)).ToArray();
        var valid = matches.Count(s => s.ParameterTypes.Length == 1 &&
            s.ParameterTypes[0] == "Verse.LocalTargetInfo" &&
            s.ReturnType == "System.Collections.Generic.IEnumerable" +
                "\u00601<Verse.DamageInfo>");
        if (valid != 1) throw new Exception("Expected exactly one supported melee hook; found " +
            valid + ". Candidates: " + string.Join("; ", matches.Select(s =>
                s.ReturnType + "(" + string.Join(",",s.ParameterTypes) + ")")));
        var ordered = md.TypeDefinitions.Select(md.GetTypeDefinition)
            .Where(t => md.GetString(t.Name) == "Pawn_JobTracker" && md.GetString(t.Namespace) == "Verse.AI")
            .SelectMany(t => t.GetMethods().Select(md.GetMethodDefinition))
            .Where(m => md.GetString(m.Name) == "TryTakeOrderedJob" &&
                (m.Attributes & (MethodAttributes.Static | MethodAttributes.Abstract)) == 0)
            .Select(m => m.DecodeSignature(provider,null))
            .Count(s => s.ReturnType == "Boolean" && s.ParameterTypes.Length > 0 &&
                s.ParameterTypes[0] == "Verse.AI.Job");
        if (ordered != 1) throw new Exception("Unsupported native ordered job API: " + ordered);
        CheckField(md,provider,"Pawn_JobTracker","pawn","Verse.Pawn");
        CheckField(md,provider,"Job","playerForced","Boolean");
        CheckMethod(md,provider,"Hediff_Injury","Heal",false,"Void","Single");
        CheckMethod(md,provider,"Thing","SplitOff",false,"Verse.Thing","Int32");
        CheckMethod(md,provider,"ReservationManager","ReservedBy",false,"Boolean","Verse.LocalTargetInfo","Verse.Pawn","Verse.AI.Job");
        CheckMethod(md,provider,"Ability","Activate",false,"Boolean","RimWorld.Planet.GlobalTargetInfo");
        CheckMethod(md,provider,"Psycast","Activate",false,"Boolean","RimWorld.Planet.GlobalTargetInfo");
        CheckMethod(md,provider,"Projectile","Impact",false,"Void","Verse.Thing","Boolean");
        CheckMethod(md,provider,"StunHandler","Notify_DamageApplied",false,"Void","Verse.DamageInfo");
        CheckMethod(md,provider,"Pawn","Notify_Teleported",false,"Void","Boolean","Boolean");
        CheckMethod(md,provider,"Thing","set_Position",false,"Void","Verse.IntVec3");
        CheckMethod(md,provider,"Pawn","DynamicDrawPhaseAt",false,"Void","Verse.DrawPhase","UnityEngine.Vector3","Boolean");
        CheckMethod(md,provider,"Pawn_PathFollower","SetupMoveIntoNextCell",false,"Void");
        CheckMethod(md,provider,"PawnPath","BacktrackNode",false,"Boolean");
        CheckMethod(md,provider,"PawnPath","AddNode",false,"Void","Verse.IntVec3");
        CheckMethod(md,provider,"Pawn_PathFollower","TryEnterNextPathCell",false,"Void");
        CheckField(md,provider,"Pawn_PathFollower","pawn","Verse.Pawn");
        CheckField(md,provider,"Pawn_PathFollower","nextCell","Verse.IntVec3");
        Console.WriteLine("Player ordered job and footprint step API reference signatures PASS.");
        CheckMethod(md,provider,"ReachabilityImmediate","CanReachImmediate",true,
            "Boolean","Verse.IntVec3","Verse.LocalTargetInfo","Verse.Map","Verse.AI.PathEndMode","Verse.Pawn");
        CheckMethod(md,provider,"Verb","TryFindShootLineFromTo",false,
            "Boolean","Verse.IntVec3","Verse.LocalTargetInfo","Verse.ShootLine&","Boolean");
        CheckMethod(md,provider,"Verb_MeleeAttack","TryCastShot",false,"Boolean");
        CheckMethod(md,provider,"Bullet","Impact",false,"Void","Verse.Thing","Boolean");
        CheckMethod(md,provider,"Projectile","CanHit",false,"Boolean","Verse.Thing");
        CheckMethod(md,provider,"Thing","TakeDamage",false,"Verse.DamageWorker.DamageResult","Verse.DamageInfo");
        CheckField(md,provider,"Projectile","origin","UnityEngine.Vector3");
        CheckField(md,provider,"Projectile","launcher","Verse.Thing");
        CheckField(md,provider,"Projectile","intendedTarget","Verse.LocalTargetInfo");
        CheckField(md,provider,"Projectile","usedTarget","Verse.LocalTargetInfo");
        const string thingList="System.Collections.Generic.List\u00601<Verse.Thing>";
        CheckMethod(md,provider,"DamageWorker","ExplosionAffectCell",false,"Void",
            "Verse.Explosion","Verse.IntVec3",thingList,thingList,"Boolean");
        CheckMethod(md,provider,"DamageWorker","ExplosionDamageThing",false,"Void",
            "Verse.Explosion","Verse.Thing",thingList,thingList,"Verse.IntVec3");
        CheckMethod(md,provider,"DamageInfo","SetAmount",false,"Void","Single");
        CheckMethod(md,provider,"DamageInfo","get_Amount",false,"Single");
        CheckMethod(md,provider,"DamageInfo","get_ArmorPenetrationInt",false,"Single");
        CheckMethod(md,provider,"DamageInfo","get_IgnoreArmor",false,"Boolean");
        CheckMethod(md,provider,"Pawn","get_IsColonyMechPlayerControlled",false,"Boolean");
        CheckMethod(md,provider,"MechanitorUtility","IsColonyMechRequiringMechanitor",true,"Boolean","Verse.Pawn");
        CheckMethod(md,provider,"MechanitorUtility","CanDraftMech",true,"Verse.AcceptanceReport","Verse.Pawn");
        CheckMethod(md,provider,"MechanitorUtility","InMechanitorCommandRange",true,"Boolean","Verse.Pawn","Verse.LocalTargetInfo");
        CheckMethod(md,provider,"Pawn_DraftController","get_ShowDraftGizmo",false,"Boolean");
        CheckField(md,provider,"Pawn_DraftController","pawn","Verse.Pawn");
        CheckMethod(md,provider,"MechanitorUtility","CanControlMech",true,"Verse.AcceptanceReport","Verse.Pawn","Verse.Pawn");
        Console.WriteLine("Independent player control: all six native signatures and draft field PASS.");
        CheckMethod(md,provider,"Pawn","GetGizmos",false,"System.Collections.Generic.IEnumerable\u00601<Verse.Gizmo>");
        CheckMethod(md,provider,"Ability","Activate",false,"Boolean","Verse.LocalTargetInfo","Verse.LocalTargetInfo");
        CheckMethod(md,provider,"Ability","GizmoDisabled",false,"Boolean","String&");
        CheckMethod(md,provider,"Verb_CastAbility","get_Ability",false,"RimWorld.Ability");
        CheckMethod(md,provider,"Verb_CastAbility","TryStartCastOn",false,"Boolean",
            "Verse.LocalTargetInfo","Verse.LocalTargetInfo","Boolean","Boolean","Boolean","Boolean");
        CheckMethod(md,provider,"Verb_CastAbility","TryCastShot",false,"Boolean");
        CheckMethod(md,provider,"PawnUtility","GetPsylinkLevel",true,"Int32","Verse.Pawn");
        CheckMethod(md,provider,"PawnUtility","ChangePsylinkLevel",true,"Void","Verse.Pawn","Int32","Boolean");
        CheckMethod(md,provider,"Pawn_AbilityTracker","GainAbility",false,"Void","RimWorld.AbilityDef");
        CheckMethod(md,provider,"Pawn_AbilityTracker","GetAbility",false,"RimWorld.Ability","RimWorld.AbilityDef","Boolean");
        CheckMethod(md,provider,"Pawn_PsychicEntropyTracker","OffsetPsyfocusDirectly",false,"Void","Single");
        CheckMethod(md,provider,"Pawn_PsychicEntropyTracker","RemoveAllEntropy",false,"Void");
        Console.WriteLine("Local ability verb gates and Royalty test setup API signatures PASS.");
        if(!md.TypeDefinitions.Select(md.GetTypeDefinition).Any(t=>md.GetString(t.Name)=="Psycast"&&md.GetString(t.Namespace)=="RimWorld"))
            throw new Exception("Native Psycast type not found.");
        Console.WriteLine("Melee, projectile, explosion, protection and suppression API reference signatures PASS: " + Path.GetFileName(file));
    }
    private static void CheckField(MetadataReader md,MeleeApiCheck provider,string type,string name,string expected)
    {
        var fields=md.TypeDefinitions.Select(md.GetTypeDefinition)
            .Where(t=>md.GetString(t.Name)==type)
            .SelectMany(t=>t.GetFields().Select(md.GetFieldDefinition))
            .Where(f=>md.GetString(f.Name)==name && (f.Attributes & FieldAttributes.Static)==0)
            .Select(f=>f.DecodeSignature(provider,null)).ToArray();
        if(fields.Length!=1 || fields[0]!=expected)
            throw new Exception("Unsupported projectile field "+type+"."+name+": "+string.Join(",",fields));
    }
    private static void CheckMethod(MetadataReader md,MeleeApiCheck provider,string type,string name,
        bool isStatic,string result,params string[] parameters)
    {
        var signatures=md.TypeDefinitions.Select(md.GetTypeDefinition)
            .Where(t=>md.GetString(t.Name)==type)
            .SelectMany(t=>t.GetMethods().Select(md.GetMethodDefinition))
            .Where(m=>md.GetString(m.Name)==name &&
                ((m.Attributes & MethodAttributes.Static)!=0)==isStatic &&
                (m.Attributes & MethodAttributes.Abstract)==0)
            .Select(m=>m.DecodeSignature(provider,null)).ToArray();
        if(signatures.Count(s=>s.ReturnType==result && s.ParameterTypes.SequenceEqual(parameters))!=1)
            throw new Exception("Unsupported reach API "+type+"."+name+": "+
                string.Join("; ",signatures.Select(s=>s.ReturnType+"("+string.Join(",",s.ParameterTypes)+")")));
    }
    private static string Name(MetadataReader r, StringHandle ns, StringHandle name) =>
        (ns.IsNil || r.GetString(ns).Length == 0 ? "" : r.GetString(ns) + ".") + r.GetString(name);
    public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k)
    { var t=r.GetTypeDefinition(h); var parent=t.GetDeclaringType(); return parent.IsNil ? Name(r,t.Namespace,t.Name) : GetTypeFromDefinition(r,parent,k)+"."+r.GetString(t.Name); }
    public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k)
    { var t=r.GetTypeReference(h); return t.ResolutionScope.Kind==HandleKind.TypeReference ? GetTypeFromReference(r,(TypeReferenceHandle)t.ResolutionScope,k)+"."+r.GetString(t.Name) : Name(r,t.Namespace,t.Name); }
    public string GetTypeFromSpecification(MetadataReader r, object c, TypeSpecificationHandle h, byte k) =>
        r.GetTypeSpecification(h).DecodeSignature(this,c);
    public string GetGenericInstantiation(string type, ImmutableArray<string> args) =>
        type + "<" + string.Join(",",args) + ">";
    public string GetPrimitiveType(PrimitiveTypeCode t) => t.ToString();
    public string GetSZArrayType(string t) => t+"[]";
    public string GetArrayType(string t, ArrayShape s) => t+"["+new string(',',s.Rank-1)+"]";
    public string GetByReferenceType(string t) => t+"&";
    public string GetPointerType(string t) => t+"*";
    public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr";
    public string GetGenericMethodParameter(object c,int i) => "!!"+i;
    public string GetGenericTypeParameter(object c,int i) => "!"+i;
    public string GetModifiedType(string m,string t,bool required) => t;
    public string GetPinnedType(string t) => t;
}
