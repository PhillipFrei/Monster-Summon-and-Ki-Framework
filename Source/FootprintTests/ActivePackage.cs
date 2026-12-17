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
        var roll=skills["MSKF_Roll"];
        if((int)roll.Element("damage")!=100||(int)roll.Element("buildingDamage")!=200)
            throw new Exception("Alpha17.6 Overrun balance drift");
        var kinds=new[]{"TestGolem.xml","RumpfTestCreatures.xml"}
            .SelectMany(file=>Read(Path.Combine(root,file)).Elements("PawnKindDef")).ToArray();
        if(kinds.Length!=9||kinds.Any(k=>(string)k.Element("weaponMoney")!="0~0"||
            k.Element("weaponTags")==null||k.Element("weaponTags").HasElements))
            throw new Exception("Weaponless test kind configuration drift");
        if(!(bool)profile.Element("preventWeaponGeneration")||
           Read(Path.Combine(root,"RumpfTestCreatures.xml")).Elements("MSKF.CreatureProfileDef")
               .Any(p=>(bool?)p.Element("preventWeaponGeneration")!=true))
            throw new Exception("Weaponless test profile opt-in drift");
        foreach(var key in new[]{"MSKF_NativeDowned","MSKF_NativeMental","MSKF_NativeStunned","MSKF_ActiveJobBusy","MSKF_NativeStanceBusy","MSKF_DevDamage","MSKF_DevDestroy","MSKF_DevDamageConfirm"})
            if(!langs[0].Contains(key))throw new Exception("Missing control diagnosis "+key);
        var quake=skills["MSKF_Quake"];
        if((int)quake.Element("damage")!=15||(int)quake.Element("buildingDamage")!=75||
            (int)quake.Element("rockDamage")!=100)
            throw new Exception("Quake damage distribution drift");
        var recipe=Read(Path.Combine(root,"Creation.xml")).Element("ThingDef").Element("modExtensions").Element("li");
        if((string)recipe.Element("kind")!="MSKF_TestGolem"||(int)recipe.Element("delay")<=0||
            !MSKF.ActiveMath.Enough(30,(int)recipe.Element("cost"))||MSKF.ActiveMath.Enough(29,(int)recipe.Element("cost")))
            throw new Exception("Invalid creation recipe");
        if((float)profile.Element("fortressFactor")!=.7f||(int)profile.Element("guardRange")!=10||
            (bool)profile.Element("partVisuals")||(bool)profile.Element("experimentalAnatomyEffects")||skills.Values.Count(x=>x.Element("autoPriority")!=null)!=3)
            throw new Exception("Profile integration drift");
        var probes=new[]{"AuraProbes.xml","AdapterProbes.xml"}.SelectMany(file=>Read(Path.Combine(root,file)).Elements("AbilityDef")).ToArray();
        if(probes.Length!=5||probes.Any(x=>(string)x.Element("comps").Element("li").Attribute("Class")!="MSKF.AuraProbeProperties")||
            probes.Select(x=>x.Descendants("category").Single().Value).Distinct().Count()!=5)
            throw new Exception("Invalid effect probes");
        Console.WriteLine("Active bindings, opt-in, language parity and icons PASS");
    }
}
