using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using MSKF;

internal static class ProtectionTests
{
    internal static void Run(string root)
    {
        int n = 0;
        void Check(bool v) { if (!v) throw new Exception("Protection check " + (n+1)); n++; }
        bool Calc(float a,float g,float? p,float expected) =>
            ProtectionMath.TryCalculate(a,g,p,out float result) && Math.Abs(result-expected)<1e-4;
        Check(Calc(100,1,null,100)); Check(Calc(100,.8f,null,80));
        Check(Calc(100,.8f,.65f,65)); // replacement, not stacking
        Check(Calc(100,1,.75f,75)); Check(Calc(100,1,1.2f,120));
        Check(Calc(100,1,4,400)); Check(Calc(100,.05f,null,5));
        Check(!ProtectionMath.TryCalculate(100,0,null,out _));
        Check(!ProtectionMath.TryCalculate(100,-1,null,out _));
        Check(!ProtectionMath.TryCalculate(100,4.1f,null,out _));
        Check(!ProtectionMath.TryCalculate(100,1,float.NaN,out _));
        Check(!ProtectionMath.TryCalculate(100,1,0,out _));
        Check(!ProtectionMath.TryCalculate(float.NaN,1,null,out _));
        Check(!ProtectionMath.TryCalculate(0,1,null,out _));
        Check(!ProtectionMath.TryCalculate(float.MaxValue,4,null,out _));
        var profiles = XDocument.Load(Path.Combine(root,"CreatureProfiles.xml")).Root.Elements("MSKF.CreatureProfileDef").ToArray();
        var golems = profiles.Where(p=>(string)p.Element("expectedBody")=="MSKF_GolemBody").ToArray();
        Check(golems.Length==4);
        Check(profiles.Except(golems).All(p=>p.Element("damageResistances")==null&&p.Element("partProtectionRules")==null));
        Check(profiles.All(p=>p.Element("hitZones")==null&&p.Element("requireDistinctBodyPartMappings")==null));
        var body = XDocument.Load(Path.Combine(root,"GolemBody.xml")).Root.Element("BodyDef").Element("corePart");
        var records = body.DescendantsAndSelf().Where(e=>e.Name=="corePart"||(e.Name=="li"&&e.Parent?.Name=="parts")).ToArray();
        string S(XElement e,string key)=>(string)e.Element(key);
        float N(XElement e,string key)=>float.Parse(S(e,key),CultureInfo.InvariantCulture);
        foreach (var golem in golems)
        {
            var global = golem.Element("damageResistances").Elements("li").ToDictionary(r=>S(r,"damageDef"),r=>N(r,"multiplier"));
            Check(global.Count==4&&global["Blunt"]==.8f&&global["Flame"]==.5f&&global["Burn"]==.5f&&global["Bomb"]==1.1f);
            var local = golem.Element("partProtectionRules").Elements("li").ToDictionary(r=>(S(r,"bodyPart"),(int?)r.Element("bodyPartIndex")??0,S(r,"damageDef")),r=>N(r,"multiplier"));
            Check(local.Count==4);
            Check(local[("MSKF_GolemTorso",0,"Bullet")]==.75f&&local[("MSKF_GolemHead",0,"Bullet")]==1.2f);
            Check(local[("MSKF_GolemLeftArm",0,"Blunt")]==.65f&&local[("MSKF_GolemRightArm",0,"Blunt")]==.65f);
            foreach(var kv in local)
                Check(kv.Key.Item2>=0&&records.Count(e=>S(e,"def")==kv.Key.Item1)>kv.Key.Item2&&ProtectionMath.ValidMultiplier(kv.Value));
        }
        var races = XDocument.Load(Path.Combine(root,"TestGolem.xml")).Root.Elements("ThingDef").Concat(
            XDocument.Load(Path.Combine(root,"TestGolemSizes.xml")).Root.Elements("ThingDef")).ToArray();
        Check(races.Length==4);
        foreach(var race in races)
        {
            var stats=race.Element("statBases");
            Check(N(stats,"ArmorRating_Sharp")==.9f&&N(stats,"ArmorRating_Blunt")==.6f&&N(stats,"ArmorRating_Heat")==.8f);
        }
        Console.WriteLine("Native part resistance policy and XML: "+n+"/"+n+" checks passed.");
    }
}
