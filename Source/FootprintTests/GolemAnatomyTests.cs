using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;

// Static package integrity, not the native RimWorld Def loader or capacity simulation.
internal static class GolemAnatomyTests
{
    internal static void Run(string root)
    {
        int n=0;
        void Check(bool v,string description)
        { if(!v)throw new Exception("Golem anatomy check: "+description); n++; }
        string Value(XElement e,string key)=>e?.Element(key)?.Value;
        double Number(XElement e,string key)=>double.Parse(Value(e,key),CultureInfo.InvariantCulture);
        XElement Load(string name)=>XDocument.Load(Path.Combine(root,name)).Root;
        var definitions=Load("GolemBodyParts.xml").Elements("BodyPartDef").ToArray();
        var parent=definitions.Single(x=>(string)x.Attribute("Name")=="MSKF_StonePartBase");
        Check((string)parent.Attribute("Abstract")=="True","abstract part base");
        Check(Value(parent,"bleedRate")=="0"&&Value(parent,"solid")=="true"&&Value(parent,"alive")=="false","stone physiology flags");
        var defs=definitions.Where(x=>x!=parent).ToDictionary(x=>Value(x,"defName"),StringComparer.Ordinal);
        Check(defs.Count==12,"12 custom part definitions");
        Check(defs.Values.All(x=>(string)x.Attribute("ParentName")=="MSKF_StonePartBase"&&
            Number(x,"hitPoints")>0&&double.IsFinite(Number(x,"hitPoints"))),"positive HP and stone inheritance");
        Check(defs.Keys.All(id=>id.StartsWith("MSKF_Golem",StringComparison.Ordinal)),"unique namespace");
        var body=Load("GolemBody.xml").Element("BodyDef");
        var core=body.Element("corePart");
        var records=core.DescendantsAndSelf().Where(e=>e.Name=="corePart"||
            (e.Name=="li"&&e.Parent?.Name=="parts")).ToArray();
        Check(Value(body,"defName")=="MSKF_GolemBody"&&Value(core,"def")=="MSKF_GolemTorso","custom body and torso root");
        Check(records.Length==17,"17 native body records");
        Check(records.All(r=>defs.ContainsKey(Value(r,"def"))),"all references resolve");
        Check(records.Select(r=>Value(r,"def")).Distinct().Count()==defs.Count,"every part def used");
        foreach(var r in records)
        {
            var children=r.Element("parts")?.Elements("li").ToArray()??Array.Empty<XElement>();
            Check(children.All(c=>double.IsFinite(Number(c,"coverage"))&&Number(c,"coverage")>0&&Number(c,"coverage")<=1)&&
                children.Sum(c=>Number(c,"coverage"))<=1.000001,"valid coverage under "+Value(r,"def"));
        }
        var primary=core.Element("parts").Elements("li").ToArray();
        Check(primary.Length==6,"five external children and one rune core");
        var rune=primary.Single(r=>Value(r,"def")=="MSKF_GolemRuneCore");
        Check(Value(rune,"depth")=="Inside","internal rune core");
        bool Tag(string part,string tag)=>defs["MSKF_Golem"+part].Element("tags")?.Elements("li").Any(t=>t.Value==tag)==true;
        Check(Tag("RuneCore","ConsciousnessSource"),"consciousness");
        Check(Tag("SightRune","SightSource")&&Tag("HearingRune","HearingSource"),"sensory tags");
        Check(Tag("LeftArm","ManipulationLimbCore")&&Tag("RightArm","ManipulationLimbCore")&&
            Tag("Fist","ManipulationLimbSegment")&&Tag("Grip","ManipulationLimbDigit"),"manipulation tags");
        Check(Tag("LeftLeg","MovingLimbCore")&&Tag("RightLeg","MovingLimbCore")&&Tag("Foot","MovingLimbSegment"),"movement tags");
        var head=primary.Single(r=>Value(r,"def")=="MSKF_GolemHead");
        Check(head.Element("groups").Elements("li").Any(e=>e.Value=="HeadAttackTool"),"existing native head weapon group");
        var race=Load("TestGolem.xml").Elements("ThingDef").Single();
        Check(Value(race.Element("race"),"body")=="MSKF_GolemBody","race binding");
        Check((string)race.Attribute("ParentName")=="BasePawn","no inherited mech components");
        Check(Value(race.Element("race"),"fleshType")=="MSKF_StoneConstruct"&&Value(race.Element("race"),"foodType")=="None"&&
            Value(race.Element("race"),"needsRest")=="false"&&Value(race.Element("race"),"bleedRateFactor")=="0","construct native life");
        var flesh=Load("TestGolem.xml").Elements("FleshTypeDef").Single();
        Check(Value(flesh,"defName")=="MSKF_StoneConstruct"&&Value(flesh,"isOrganic")=="false","nonorganic non-mech flesh");
        Check(Value(race.Element("race"),"thinkTreeMain")=="MSKF_ConstructMain"&&race.Element("comps")==null,"no mech AI or components");
        Check(race.Element("tools").Elements("li").Any(t=>Value(t,"linkedBodyPartsGroup")=="HeadAttackTool"),"native melee tool binding");
        var profiles=Load("CreatureProfiles.xml").Elements("MSKF.CreatureProfileDef").ToArray();
        var golem=profiles.Single(p=>Value(p,"defName")=="MSKF_TestGolemProfile");
        Check(Value(golem.Element("life"),"nutrition")=="None"&&Value(golem.Element("life"),"energy")=="None"&&
            Value(golem.Element("life"),"healing")=="Repair"&&Value(golem.Element("life"),"aging")=="None"&&
            Value(golem.Element("life"),"bleeding")=="None","golem life policy");
        var zones=golem.Element("hitZones").Elements("li").ToDictionary(z=>Value(z,"id"),StringComparer.Ordinal);
        Check(zones.Count==6,"six external zones");
        var expected=new Dictionary<string,string>{{"torso","Torso"},{"head","Head"},{"leftArm","LeftArm"},{"rightArm","RightArm"},{"leftLeg","LeftLeg"},{"rightLeg","RightLeg"}};
        foreach(var pair in expected)
        {
            var z=zones[pair.Key];
            var part="MSKF_Golem"+pair.Value;
            Check(Value(z,"bodyPart")==part&&records.Count(r=>Value(r,"def")==part)==1&&
                (Value(z,"bodyPartIndex")==null||Value(z,"bodyPartIndex")=="0"),"unique mapping "+pair.Key);
            Check(Number(z,"radius")>0,"positive zone radius "+pair.Key);
        }
        Check(Value(golem,"requireDistinctBodyPartMappings")=="true","strict runtime mapping");
        Check(Number(zones["leftLeg"],"offsetX")<0&&Number(zones["rightLeg"],"offsetX")>0&&
            Number(zones["leftLeg"],"offsetZ")<0&&Number(zones["rightLeg"],"offsetZ")<0,"leg zone sides");
        Check(Value(golem,"collisionWidth")=="3"&&Value(golem,"collisionLength")=="3"&&
            Value(golem,"drawWidth")=="3"&&Value(golem,"drawHeight")=="3","geometry baseline");
        Check(profiles.Length==3&&profiles.Where(p=>p!=golem).All(p=>p.Element("race")==null),"wolf/dragon unbound");
        Console.WriteLine("Golem anatomy XML: "+n+"/"+n+" checks passed.");
    }
}
