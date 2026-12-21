using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using MSKF;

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
        var flyers = profiles.Where(p => p.Element("race") != null && V(p,"allowLowFlight") == "true").ToArray();
        Check(flyers.Length == 5, "five bound flying profiles");
        var defs = XDocument.Load(Path.Combine(root,"TestLowFlight.xml")).Root;
        foreach (int size in new[]{1,3,5,7,9})
        {
            string id = "MSKF_TestLowFlight" + (size == 1 ? "" : size.ToString());
            var profile = flyers.Single(p => V(p,"race") == id);
            Check(V(profile,"collisionWidth") == size.ToString() && V(profile,"collisionLength") == size.ToString(), "square " + id);
            Check(V(profile,"allowGround") == "true" && V(profile,"allowLowFlight") == "true" &&
                V(profile,"allowHighFlight") == "false" && V(profile,"allowJump") == "false", "ground and low flight only " + id);
            Check(V(profile,"experimentalLowFlightCollision") == "true" &&
                (V(profile,"experimentalGroundCollision") == "true") == (size > 1), "explicit scoped clearance " + id);
            Check(profile.Element("experimentalProjectileFootprint") == null && profile.Element("experimentalExplosionFootprint") == null &&
                profile.Element("suppressionAura") == null, "no combat or aura opt-in " + id);
            var race = defs.Elements("ThingDef").Single(e => V(e,"defName") == id);
            var kind = defs.Elements("PawnKindDef").Single(e => V(e,"defName") == id);
            Check(V(kind,"race") == V(race,"defName") && V(kind,"canMeleeAttack") == "false", "separate non-melee prototype " + id);
            Check(V(race.Element("statBases"),"MaxFlightTime") == "30" && V(race.Element("statBases"),"FlightCooldown") == "3", "native flight limits " + id);
            Check(V(race.Element("race"),"flightStartChanceOnJobStart") == "0", "no random job takeoff " + id);
            int r = size / 2;
            Check(FlightGeometry.Fits(20,20,r,r,r) && !FlightGeometry.Fits(20,20,20-r,r,r), "map edges " + id);
            var obstacles = new bool[20*20];
            obstacles[10*20+10] = true;
            var grid = FootprintClearance.Build(obstacles,20,20,r);
            Check(grid[10*20+10+r] == FootprintClearance.BlockedCost &&
                grid[10*20+10+r+1] == 0, "flight obstacle dilation " + id);
            Check(FootprintMath.Overlap(10,10,r,10+2*r,10,r)>0 &&
                FootprintMath.Overlap(10,10,r,10+2*r+1,10,r)==0, "same-altitude and landing overlap " + id);
        }
        Check(FlightGeometry.CanStep(5,5,6,6,(x,z) => true), "diagonal clear");
        Check(!FlightGeometry.CanStep(5,5,6,6,(x,z) => x!=6 || z!=5), "diagonal intermediate blocked");
        Check(!FlightGeometry.CanStep(5,5,7,5,(x,z) => true), "non-neighbor denied");
        var mods = Path.GetFullPath(Path.Combine(root,"..","..",".."));
        var job = XDocument.Load(Path.Combine(mods,"MonsterSummonAndKiFramework","1.7","Defs","LowFlightJobs.xml")).Root.Element("JobDef");
        Check(V(job,"driverClass") == "MSKF.LowFlightJob" && V(job,"tryStartFlying") == "true" &&
            V(job,"overrideFlyChance") == "1" && V(job,"ifFlyingKeepFlying") == "true", "native job flight flags");
        Console.WriteLine($"Low-flight XML: {count}/{count} checks passed (structural only).");
    }
}
