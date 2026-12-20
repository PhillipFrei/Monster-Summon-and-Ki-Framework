using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;

// Deferred structural checks. This is not a native XML loader or capacity simulation.
internal static class GolemAnatomyTests
{
    internal static void Run(string root)
    {
        int n = 0;
        void Check(bool v, string description)
        { if (!v) throw new Exception("Golem anatomy check: " + description); n++; }
        string Value(XElement e, string key) => e?.Element(key)?.Value;
        double Number(XElement e, string key) => double.Parse(Value(e, key), CultureInfo.InvariantCulture);
        XElement Load(string name) => XDocument.Load(Path.Combine(root, name)).Root;
        var definitions = Load("GolemBodyParts.xml").Elements("BodyPartDef").ToArray();
        var parent = definitions.Single(x => (string)x.Attribute("Name") == "MSKF_StonePartBase");
        Check((string)parent.Attribute("Abstract") == "True", "abstract stone part base");
        Check(Value(parent,"bleedRate") == "0" && Value(parent,"solid") == "true" &&
            Value(parent,"alive") == "false" && Value(parent,"skinCovered") == "false" &&
            Value(parent,"permanentInjuryChanceFactor") == "0", "stone physiology flags");
        var defs = definitions.Where(x => x != parent).ToDictionary(x => Value(x,"defName"), StringComparer.Ordinal);
        Check(defs.Count == 14, "14 custom BodyPartDefs");
        Check(defs.Values.All(x => (string)x.Attribute("ParentName") == "MSKF_StonePartBase" &&
            Number(x,"hitPoints") > 0 && double.IsFinite(Number(x,"hitPoints")) &&
            Value(x,"defName").StartsWith("MSKF_Golem",StringComparison.Ordinal)), "unique namespace, positive HP, inheritance");
        var body = Load("GolemBody.xml").Element("BodyDef");
        var core = body.Element("corePart");
        var records = core.DescendantsAndSelf().Where(e => e.Name == "corePart" ||
            (e.Name == "li" && e.Parent?.Name == "parts")).ToArray();
        Check(Value(body,"defName") == "MSKF_GolemBody" && Value(core,"def") == "MSKF_GolemTorso", "custom root");
        Check(records.Length == 20, "20 native body records");
        Check(records.All(r => defs.ContainsKey(Value(r,"def"))), "all body parts resolve");
        Check(records.Select(r => Value(r,"def")).Distinct().Count() == defs.Count, "every part def used");
        foreach (var r in records)
        {
            var children = r.Element("parts")?.Elements("li").ToArray() ?? Array.Empty<XElement>();
            Check(children.All(c => double.IsFinite(Number(c,"coverage")) && Number(c,"coverage") > 0 &&
                Number(c,"coverage") <= 1) && children.Sum(c => Number(c,"coverage")) <= 1.000001,
                "valid coverage under " + Value(r,"def"));
        }
        var primary = core.Element("parts").Elements("li").ToArray();
        Check(primary.Length == 9, "five limb/head children and four internal rune records");
        foreach (var name in new[] {"RuneCore","PowerRune","FlowRune"})
            Check(primary.Where(r=>Value(r,"def")=="MSKF_Golem"+name).All(r=>Value(r,"depth")=="Inside"),
                name+" internal");
        Check(primary.Count(r=>Value(r,"def")=="MSKF_GolemFlowRune")==2,"pair of energy flow runes");
        bool Tag(string part,string tag) => defs["MSKF_Golem"+part].Element("tags")?.Elements("li").Any(t=>t.Value==tag)==true;
        Check(Tag("RuneCore","ConsciousnessSource"),"native lethal consciousness source");
        Check(Tag("PowerRune","BloodPumpingSource")&&Tag("FlowRune","BloodFiltrationSource"),
            "native mech power and filtration sources");
        Check(Tag("SightRune","SightSource")&&Tag("HearingRune","HearingSource"),"sensory tags");
        Check(Tag("LeftArm","ManipulationLimbCore")&&Tag("RightArm","ManipulationLimbCore")&&
            Tag("Fist","ManipulationLimbSegment")&&Tag("Grip","ManipulationLimbDigit"),"manipulation tags");
        Check(Tag("LeftLeg","MovingLimbCore")&&Tag("RightLeg","MovingLimbCore")&&Tag("Foot","MovingLimbSegment"),"movement tags");
        var head = primary.Single(r=>Value(r,"def")=="MSKF_GolemHead");
        Check(head.Element("groups").Elements("li").Any(e=>e.Value=="HeadAttackTool"),"native head tool group");
        foreach (var part in new[]{"Torso","Head","LeftArm","RightArm","LeftLeg","RightLeg","RuneCore","PowerRune"})
            Check(records.Count(r=>Value(r,"def")=="MSKF_Golem"+part)==1,"unique part "+part);
        var allRaces = Load("TestGolem.xml").Elements("ThingDef").Concat(
            Load("TestGolemSizes.xml").Elements("ThingDef")).ToArray();
        var profiles = Load("CreatureProfiles.xml").Elements("MSKF.CreatureProfileDef").ToArray();
        Check(allRaces.Length==4,"four size variants");
        Check(profiles.Length==6 && profiles.Count(p=>p.Element("race")==null)==2,"six profiles; wolf/dragon unbound");
        foreach (var size in new[]{3,5,7,9})
        {
            string id = "MSKF_TestGolem" + (size==3?"":size.ToString(CultureInfo.InvariantCulture));
            var race = allRaces.Single(x=>Value(x,"defName")==id);
            Check(Value(race.Element("race"),"body")=="MSKF_GolemBody","native body binding "+id);
            Check((string)race.Attribute("ParentName")=="BaseMechanoidWalker","mechanical race base "+id);
            Check(Value(race.Element("race"),"baseBodySize")=="2"&&Value(race.Element("race"),"baseHealthScale")=="2","unchanged scaling "+id);
            Check(race.Element("tools").Elements("li").Any(t=>Value(t,"linkedBodyPartsGroup")=="HeadAttackTool"),"native head tool "+id);
            var profile=profiles.Single(p=>Value(p,"race")==id);
            Check(Value(profile,"expectedBody")=="MSKF_GolemBody","profile body contract "+id);
            Check(Number(profile,"collisionWidth")==size&&Number(profile,"collisionLength")==size&&
                Number(profile,"drawWidth")==size&&Number(profile,"drawHeight")==size,"geometry unchanged "+id);
            Check(new[]{"experimentalGroundCollision","experimentalDirectionalCombat","experimentalProjectileFootprint","experimentalExplosionFootprint"}
                .All(k=>Value(profile,k)=="true"),"combat and footprint feature opt-ins "+id);
            Check(size==3 || profile.Element("hitZones")==null,"no new zone geometry on larger sizes "+id);
        }
        var golem=profiles.Single(p=>Value(p,"race")=="MSKF_TestGolem");
        var zones=golem.Element("hitZones").Elements("li").ToDictionary(z=>Value(z,"id"),StringComparer.Ordinal);
        Check(zones.Count==4,"only four pre-existing diagnostic zones retained");
        var expected=new Dictionary<string,string>{{"torso","Torso"},{"head","Head"},{"leftArm","LeftArm"},{"rightArm","RightArm"}};
        foreach(var pair in expected)
        {
            var zone=zones[pair.Key];
            var part="MSKF_Golem"+pair.Value;
            Check(Value(zone,"bodyPart")==part&&records.Count(r=>Value(r,"def")==part)==1&&
                (Value(zone,"bodyPartIndex")==null||Value(zone,"bodyPartIndex")=="0"),"unique diagnostic mapping "+pair.Key);
        }
        Check(Value(golem,"requireDistinctBodyPartMappings")=="true","strict diagnostic mapping contract");
        Console.WriteLine("Golem native anatomy XML: "+n+"/"+n+" checks passed (structural only).");
    }
}
