using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;

// Deferred structural checks only; native gameplay must be tested separately.
internal static class LowFlightTests
{
    internal static void Run(string root)
    {
        int count = 0;
        void Check(bool value, string name)
        { if (!value) throw new Exception("Low flight: " + name); count++; }
        string V(XElement element, string key) => (string)element?.Element(key);
        var profiles = XDocument.Load(Path.Combine(root, "CreatureProfiles.xml")).Root.Elements("MSKF.CreatureProfileDef").ToArray();
        var profile = profiles.Single(p => V(p,"race") == "MSKF_TestLowFlight");
        Check(profiles.Count(p => p.Element("race") != null && V(p,"allowLowFlight") == "true") == 1, "single bound flying profile");
        Check(V(profile,"collisionWidth") == "1" && V(profile,"collisionLength") == "1", "one cell");
        Check(V(profile,"allowGround") == "true" && V(profile,"allowLowFlight") == "true" &&
            V(profile,"allowHighFlight") == "false" && V(profile,"allowJump") == "false", "ground and low flight only");
        Check(profile.Elements().All(e => !e.Name.LocalName.StartsWith("experimental")), "no experimental footprint opt-in");
        var defs = XDocument.Load(Path.Combine(root,"TestLowFlight.xml")).Root;
        var race = defs.Element("ThingDef");
        var kind = defs.Element("PawnKindDef");
        Check(V(kind,"race") == V(race,"defName") && V(kind,"canMeleeAttack") == "false", "separate non-melee prototype");
        Check(V(race.Element("statBases"),"MaxFlightTime") == "30" && V(race.Element("statBases"),"FlightCooldown") == "3", "native flight limits");
        Check(V(race.Element("race"),"flightStartChanceOnJobStart") == "0", "no random job takeoff");
        var mods = Path.GetFullPath(Path.Combine(root,"..","..",".."));
        var job = XDocument.Load(Path.Combine(mods,"MonsterSummonAndKiFramework","1.7","Defs","LowFlightJobs.xml")).Root.Element("JobDef");
        Check(V(job,"driverClass") == "MSKF.LowFlightJob" && V(job,"tryStartFlying") == "true" &&
            V(job,"overrideFlyChance") == "1" && V(job,"ifFlyingKeepFlying") == "true", "native job flight flags");
        Console.WriteLine($"Low-flight XML: {count}/{count} checks passed (structural only).");
    }
}
