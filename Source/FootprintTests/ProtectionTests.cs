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
        int n=0;
        void Check(bool v){if(!v)throw new Exception("Protection check "+(n+1));n++;}
        bool Calc(double a,double g,double l,double armor,double ap,bool ignore,double expected)=>
            ProtectionMath.TryCalculate(a,g,l,armor,ap,ignore,out double result)&&Math.Abs(result-expected)<1e-5;
        Check(Calc(100,1,-1,0,0,false,100));
        Check(Calc(100,.8,-1,0,0,false,80));
        Check(Calc(100,.8,1.2,0,0,false,120)); // override, not .8*1.2
        Check(Calc(100,1,-1,.3,.1,false,80));
        Check(Calc(100,.8,-1,.3,.1,false,64)); // independent layers
        Check(Calc(100,1,-1,.3,.3,false,100));
        Check(Calc(100,1,-1,.3,.5,false,100));
        Check(Calc(100,1,-1,.3,-1,false,100));
        Check(Calc(100,1,-1,.3,double.NaN,false,100));
        Check(Calc(100,.8,-1,.3,.1,true,80));
        Check(Calc(100,0,-1,.3,.1,false,0));
        Check(Calc(100,.8,0,0,0,false,0));
        Check(Calc(100,0,1.2,0,0,false,120));
        Check(Calc(100,1,-1,1,0,false,5)); // local armor alone is not immunity
        Check(Calc(100,4,-1,0,0,false,400));
        Check(!ProtectionMath.TryCalculate(100,-.1,-1,0,0,false,out _));
        Check(!ProtectionMath.TryCalculate(100,4.1,-1,0,0,false,out _));
        Check(!ProtectionMath.TryCalculate(100,1,-2,0,0,false,out _));
        Check(!ProtectionMath.TryCalculate(100,1,-1,1.1,0,false,out _));
        Check(!ProtectionMath.TryCalculate(100,1,-1,double.NaN,0,false,out _));
        Check(!ProtectionMath.TryCalculate(double.NaN,1,-1,0,0,false,out _));
        Check(!ProtectionMath.TryCalculate(0,1,-1,0,0,false,out _));
        Check(!ProtectionMath.TryCalculate(-1,1,-1,0,0,false,out _));
        Check(!ProtectionMath.TryCalculate(float.MaxValue,4,-1,0,0,false,out _));
        var profiles=XDocument.Load(Path.Combine(root,"CreatureProfiles.xml")).Root.Elements("MSKF.CreatureProfileDef").ToArray();
        var golem=profiles.Single(p=>(string)p.Element("defName")=="MSKF_TestGolemProfile");
        var global=golem.Element("damageResistances").Elements("li").ToArray();
        var local=golem.Element("partProtectionRules").Elements("li").ToArray();
        double N(XElement e,string key,double fallback)=>e.Element(key)==null?fallback:
            double.Parse(e.Element(key).Value,CultureInfo.InvariantCulture);
        string S(XElement e,string key)=>(string)e.Element(key);
        Check(global.Length==5);
        Check(global.All(r=>!string.IsNullOrWhiteSpace(S(r,"damageDef"))&&
            ProtectionMath.ValidMultiplier(N(r,"multiplier",1))));
        Check(global.Select(r=>S(r,"damageDef")).Distinct().Count()==global.Length);
        Check(local.Length==4);
        var body=XDocument.Load(Path.Combine(root,"GolemBody.xml")).Root.Element("BodyDef").Element("corePart");
        var records=body.DescendantsAndSelf().Where(e=>e.Name=="corePart"||(e.Name=="li"&&e.Parent?.Name=="parts")).ToArray();
        var keys=new HashSet<(string,int,string)>();
        foreach(var r in local)
        {
            int index=(int?)r.Element("bodyPartIndex")??0;
            string part=S(r,"bodyPart"),damage=S(r,"damageDef");
            Check(!string.IsNullOrWhiteSpace(damage)&&index>=0&&records.Count(e=>S(e,"def")==part)>index&&
                keys.Add((part,index,damage))&&ProtectionMath.ValidOverride(N(r,"resistanceOverride",-1))&&
                ProtectionMath.ValidArmor(N(r,"extraArmor",0)));
        }
        Check(profiles.Where(p=>p!=golem).All(p=>p.Element("damageResistances")==null&&p.Element("partProtectionRules")==null));
        var race=XDocument.Load(Path.Combine(root,"TestGolem.xml")).Root.Element("ThingDef");
        var stats=race.Element("statBases");
        Check(N(stats,"ArmorRating_Sharp",0)==.9&&N(stats,"ArmorRating_Blunt",0)==.6&&N(stats,"ArmorRating_Heat",0)==.8);
        Console.WriteLine("Protection math and XML: "+n+"/"+n+" checks passed.");
    }
}
