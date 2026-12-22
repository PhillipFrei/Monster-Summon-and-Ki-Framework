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
        var body = XDocument.Load(Path.Combine(root,"FlyerBody.xml")).Root.Element("BodyDef");
        var wings = XDocument.Load(Path.Combine(root,"FlyerBodyParts.xml")).Root.Elements("BodyPartDef").ToArray();
        Check(V(body,"defName")=="MSKF_FlyerBody" && wings.Length==2,"separate native wing body");
        var torsoParts = body.Element("corePart").Element("parts").Elements("li").ToArray();
        Check(torsoParts.Sum(p => (double)p.Element("coverage")) <= 1.0,
            "native torso coverage including wings");
        Check(wings.Select(p => V(p,"defName")).OrderBy(n=>n).SequenceEqual(
            new[]{"MSKF_FlyerLeftWing","MSKF_FlyerRightWing"}) &&
            wings.All(p => V(p,"hitPoints")=="30" && torsoParts.Count(t=>V(t,"def")==V(p,"defName"))==1),
            "two distinct native wings");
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
            Check(V(kind,"race") == V(race,"defName") && V(kind,"canMeleeAttack") == "true", "native melee prototype " + id);
            Check(V(race.Element("statBases"),"MaxFlightTime") == "30" && V(race.Element("statBases"),"FlightCooldown") == "3", "native flight limits " + id);
            Check(V(race.Element("race"),"flightStartChanceOnJobStart") == "0", "no random job takeoff " + id);
            Check(V(profile,"autonomousLowFlightCombat")=="true" &&
                V(race.Element("tools").Element("li"),"linkedBodyPartsGroup")=="HeadAttackTool" &&
                V(race.Element("tools").Element("li"),"power")=="5","scoped flight AI and native head tool " + id);
            Check(V(profile,"expectedBody")=="MSKF_FlyerBody" && V(race.Element("race"),"body")=="MSKF_FlyerBody",
                "wing body contract " + id);
            var rule=profile.Element("partAbilityRules").Elements("li").Single();
            Check(V(rule,"id")=="lowFlight","flight ability contract " + id);
            var groups=rule.Element("groups").Elements("li").ToArray();
            Check(groups.Length==2 && V(groups[0],"minimumAvailable")=="2" &&
                groups[0].Element("parts").Elements("li").Select(e=>V(e,"bodyPart")).OrderBy(n=>n)
                    .SequenceEqual(new[]{"MSKF_FlyerLeftWing","MSKF_FlyerRightWing"}) &&
                V(groups[1],"minimumAvailable")=="1" &&
                V(groups[1].Element("parts").Element("li"),"bodyPart")=="MSKF_GolemRuneCore" &&
                groups.SelectMany(g=>g.Element("parts").Elements("li")).All(e=>V(e,"minimumHealthFraction")=="0.25"),
                "both wings and core at 25 percent " + id);
            Check((int)profile.Element("emergencyCrashDamage") == (size==1?8:6+size*2), "provisional crash damage " + id);

            if (size == 1) Check(profile.Element("landingCrushMaxHitPoints") == null &&
                profile.Element("landingLowBuildings") == null, "small flyer unchanged");
            else
            {
                int limit = size == 3 ? 200 : size == 5 ? 300 : size == 7 ? 450 : 600;
                Check(V(profile,"landingCrushMaxHitPoints") == limit.ToString() &&
                    V(profile,"landingCrushTrees") == "true" && V(profile,"landingCrushFences") == "true" &&
                    V(profile,"landingCrushLowBuildings") == "true", "explicit landing capacity " + id);
                var low = profile.Element("landingLowBuildings").Elements("li").Select(e => e.Value).ToArray();
                var expected = size == 3 ? new[]{"Stool","DiningChair","EndTable","Table1x2c"} :
                    new[]{"Stool","DiningChair","EndTable","Table1x2c","Table2x2c"};
                Check(low.SequenceEqual(expected), "explicit low furniture only " + id);
            }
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
        Check(profiles.Except(flyers).All(p => p.Element("landingCrushMaxHitPoints") == null &&
            p.Element("landingLowBuildings") == null), "no ground golem or unbound profile changes");
        LandingObstacleDecision D(LandingObstacleKind kind, bool center = true, bool standable = false,
            bool passable = true, bool destructible = true, int hp = 200, int limit = 200,
            bool trees = true, bool fences = true, bool furniture = true, bool touchdown = true)
            => LandingObstaclePolicy.Decide(kind,center,standable,passable,destructible,hp,limit,
                trees,fences,furniture,touchdown);
        Check(D(LandingObstacleKind.Tree)==LandingObstacleDecision.Crush,"tree within capacity");
        Check(D(LandingObstacleKind.Tree,limit:199)==LandingObstacleDecision.Block,"tree beyond capacity");
        Check(D(LandingObstacleKind.Tree,trees:false)==LandingObstacleDecision.Block,"tree crushing opt-in");
        Check(D(LandingObstacleKind.Fence)==LandingObstacleDecision.Crush,"fence in capacity");
        Check(D(LandingObstacleKind.Fence,fences:false)==LandingObstacleDecision.Block,"fence crushing opt-in");
        Check(D(LandingObstacleKind.LowBuilding,center:false)==LandingObstacleDecision.Preserve,"furniture under body retained");
        Check(D(LandingObstacleKind.LowBuilding,standable:true)==LandingObstacleDecision.Preserve,"standable center furniture retained");
        Check(D(LandingObstacleKind.LowBuilding)==LandingObstacleDecision.Crush,"non-standable center furniture removed");
        Check(D(LandingObstacleKind.LowBuilding,furniture:false)==LandingObstacleDecision.Block,"center crush disabled");
        Check(D(LandingObstacleKind.Forbidden,limit:10000)==LandingObstacleDecision.Block,"hard obstacle never crushable");
        Check(D(LandingObstacleKind.Tree,passable:false)==LandingObstacleDecision.Block,"native impassable obstacle");
        Check(D(LandingObstacleKind.Tree,destructible:false)==LandingObstacleDecision.Block,"indestructible obstacle");
        Check(D(LandingObstacleKind.Tree,touchdown:false)==LandingObstacleDecision.Block,"center takeoff not crushed");
        Check(D(LandingObstacleKind.Tree,center:false,touchdown:false)==LandingObstacleDecision.Preserve,"outer takeoff not crushed");
        Check(D(LandingObstacleKind.Ordinary,standable:true)==LandingObstacleDecision.Preserve,"ordinary plant retained");
        Check(EmergencyLandingMath.GlideTicks==180 && EmergencyLandingMath.MaxAttempts==6,"bounded glide");
        var candidates=EmergencyLandingMath.Candidates(10,10,10,10).ToArray();
        Check(candidates.Length==168 && candidates.Distinct().Count()==168 &&
            candidates.All(c=>EmergencyLandingMath.Within(c.x,c.z,10,10)),"bounded unique destinations");
        Check(candidates[0]==(10,9) && candidates.Take(4).All(c=>
            Math.Abs(c.x-10)+Math.Abs(c.z-10)==1),"nearest deterministic candidates first");
        Check(EmergencyLandingMath.Candidates(16,16,10,10).All(c=>c.x<=16&&c.z<=16),"no expansion beyond original glide envelope");
        Check(PartAbilityMath.Usable(7.5,30,.25) && !PartAbilityMath.Usable(7.49,30,.25),"wing loss threshold");
        var mods = Path.GetFullPath(Path.Combine(root,"..","..",".."));
        var job = XDocument.Load(Path.Combine(mods,"MonsterSummonAndKiFramework","1.7","Defs","LowFlightJobs.xml")).Root.Element("JobDef");
        Check(V(job,"driverClass") == "MSKF.LowFlightJob" && V(job,"tryStartFlying") == "true" &&
            V(job,"overrideFlyChance") == "1" && V(job,"ifFlyingKeepFlying") == "true", "native job flight flags");
        var aiJobs=XDocument.Load(Path.Combine(mods,"MonsterSummonAndKiFramework","1.7","Defs","FlightAIJobs.xml")).Root.Elements("JobDef").ToArray();
        Check(aiJobs.Length==2 && aiJobs.Any(j=>V(j,"defName")=="MSKF_AutonomousLowFlight" &&
            V(j,"driverClass")=="MSKF.LowFlightJob"&&V(j,"tryStartFlying")=="true"&&V(j,"overrideFlyChance")=="1") &&
            aiJobs.Any(j=>V(j,"defName")=="MSKF_FlightAIMelee"&&V(j,"driverClass")=="MSKF.FootprintMeleeJob"),
            "reuse existing native flight and ground melee drivers");
        Check(profiles.Count(p=>V(p,"autonomousLowFlightCombat")=="true")==5,"AI scoped to five flyers");
        Check(profiles.Count(p=>V(p,"unifiedMeleeCombat")=="true")==8 &&
            profiles.Where(p=>V(p,"unifiedMeleeCombat")=="true").All(p=>V(p,"experimentalGroundCollision")=="true"),
            "unified ground melee scoped to eight large profiles");
        var combat=XDocument.Load(Path.Combine(mods,"MonsterSummonAndKiFramework","1.7","Defs","CombatMeleeJobs.xml")).Root.Element("JobDef");
        Check(V(combat,"defName")=="MSKF_CombatFootprintMelee" && V(combat,"driverClass")=="MSKF.FootprintMeleeJob" &&
            V(combat,"tryStartFlying")=="false","ground adapter reuses perimeter driver");
        Check(!FlightCombatMath.WorthFlight(5)&&FlightCombatMath.WorthFlight(6)&&FlightCombatMath.WorthFlight(20)&&
            !FlightCombatMath.WorthFlight(21),"flight bounds inclusive");
        Check(!FlightCombatMath.MeleeLandingCandidates(0,0,4,10,0,0).Any(),"near target remains on ground");
        var aiCells=FlightCombatMath.MeleeLandingCandidates(0,0,4,15,0,0).ToArray();
        Check(aiCells.Length>0&&aiCells.Length<=16&&aiCells.Distinct().Count()==aiCells.Length&&
            aiCells.All(c=>MeleeReachMath.Touching(c.x,c.z,4,15,0,0)&&
                FlightCombatMath.WorthFlight(FlightCombatMath.Distance(c.x,c.z,0,0))),"bounded real contact ring");
        Check(aiCells[0]==(10,0),"near side preferred");
        Console.WriteLine($"Low-flight XML: {count}/{count} checks passed (structural only).");
    }
}
