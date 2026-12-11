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
        CheckMethod(md,provider,"ReachabilityImmediate","CanReachImmediate",true,
            "Boolean","Verse.IntVec3","Verse.LocalTargetInfo","Verse.Map","Verse.AI.PathEndMode","Verse.Pawn");
        CheckMethod(md,provider,"Verb","TryFindShootLineFromTo",false,
            "Boolean","Verse.IntVec3","Verse.LocalTargetInfo","Verse.ShootLine&","Boolean");
        CheckMethod(md,provider,"Verb_MeleeAttack","TryCastShot",false,"Boolean");
        Console.WriteLine("Melee API reference signatures PASS: " + Path.GetFileName(file));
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
    { var t=r.GetTypeDefinition(h); return Name(r,t.Namespace,t.Name); }
    public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k)
    { var t=r.GetTypeReference(h); return Name(r,t.Namespace,t.Name); }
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
