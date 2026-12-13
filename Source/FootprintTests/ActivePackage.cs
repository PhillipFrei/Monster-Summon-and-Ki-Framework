using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;

internal static class ActivePackage
{
    internal static void Check(string root)
    {
        XElement Read(string path)=>XDocument.Load(path).Root;
        var defs=Read(Path.Combine(root,"Active.xml"));
        var skills=defs.Elements("MSKF.ActiveDef").ToDictionary(e=>(string)e.Element("defName"));
        var jobs=defs.Elements("JobDef").ToDictionary(e=>(string)e.Element("defName"));
        var profiles=Read(Path.Combine(root,"CreatureProfiles.xml")).Elements().ToArray();
        var profile=profiles.Single(p=>p.Element("activeSkills")!=null);
        var rules=profile.Element("partAbilityRules").Elements().Select(r=>(string)r.Element("id")).ToHashSet();
        if((string)profile.Element("race")!="MSKF_TestGolem"||skills.Count!=5||
           !profile.Element("activeSkills").Elements().Select(x=>x.Value).SequenceEqual(skills.Keys)||
           (string)Read(Path.Combine(root,"TestGolem.xml")).Element("ThingDef").Element("thingClass")!="MSKF.ActivePawn")
           throw new Exception("Invalid active profile or opt-in");
        var mods=Path.GetFullPath(Path.Combine(root,"../../.."));
        var langs=new List<HashSet<string>>();
        foreach(var lang in new[]{"German","English"})
        {
            var keys=Read(Path.Combine(mods,"MonsterSummonAndKiFramework","1.7","Languages",lang,"Keyed","MSKF_Gizmos.xml"))
                .Elements().Where(e=>!string.IsNullOrWhiteSpace(e.Value)).ToDictionary(e=>e.Name.LocalName);
            langs.Add(keys.Keys.ToHashSet());
        }
        if(!langs[0].SetEquals(langs[1]))throw new Exception("Language drift");
        foreach(var pair in skills)
        {
            var d=pair.Value;
            string Field(string key)=>(string)d.Element(key);
            if((string)jobs[Field("job")].Element("driverClass")!="MSKF.ActiveJob"||
               !rules.Contains(Field("rule"))||(Field("alternateRule")!=null&&!rules.Contains(Field("alternateRule")))||
               !langs[0].Contains(pair.Key)||!langs[0].Contains(pair.Key+"Desc")||
               (int)d.Element("cooldown")<=0||Field("friendlyFire")=="true"||
               (Field("icon")!="Things/Mote/Stone"&&!File.Exists(Path.Combine(root,"../Textures",Field("icon")+".png"))))
                throw new Exception("Invalid ability "+pair.Key);
        }
        if((string)skills["MSKF_Repair"].Element("material")!="BlocksGranite"||
           (string)defs.Element("ThingDef").Element("thingClass")!="MSKF.ActiveRock"||
           (string)defs.Element("ThingDef").Element("defName")!=(string)skills["MSKF_Throw"].Element("projectile"))
            throw new Exception("Invalid resource or projectile");
        Console.WriteLine("Active bindings, opt-in, language parity and icons PASS");
    }
}
