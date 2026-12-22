using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // One centered footprint, two clearance policies. Use the existing native
    // Flying PathGrid and the shared footprint dilation, not a second pathfinder.
    internal static class LowFlightCollision
    {
        private static readonly Dictionary<ThingDef, int> flightRadii = new Dictionary<ThingDef, int>();
        private static readonly Dictionary<ThingDef, CreatureProfileDef> landingProfiles = new Dictionary<ThingDef, CreatureProfileDef>();
        private static readonly Dictionary<ThingDef, int> physicalRadii = new Dictionary<ThingDef, int>();
        internal static bool IsReady { get; private set; }

        internal static bool ValidProfile(CreatureProfileDef p) =>
            p != null && p.race != null && p.HasExpectedBody && p.experimentalLowFlightCollision &&
            p.allowGround && p.allowLowFlight && !p.allowHighFlight && !p.allowJump &&
            (p.collisionWidth == 1 && p.collisionLength == 1 ||
                FootprintMath.ValidSize(p.collisionWidth, p.collisionLength) && p.experimentalGroundCollision);

        internal static void Install(IEnumerable<CreatureProfileDef> definitions)
        {
            foreach (var group in definitions.Where(p => p.race != null).GroupBy(p => p.race))
            {
                if (group.Count() != 1) continue;
                var profile = group.Single();
                if (profile.ConfigErrors().Any()) continue;
                int ground = FootprintCollision.RadiusFor(profile);
                if (ground > 0) physicalRadii[group.Key] = ground;
                if (ValidProfile(profile))
                {
                    flightRadii[group.Key] = profile.collisionWidth / 2;
                    if (LandingObstacles.Configured(profile)) landingProfiles[group.Key] = profile;
                }
            }
            if (flightRadii.Count == 0) return;
            try
            {
                FootprintCollision.EnsurePatch();
                IsReady = FootprintPathing.EnsurePatch();
                Log.Message("[MSKF] Native low-flight clearance " + (IsReady ? "ready" : "unavailable") +
                    "; scoped races=" + flightRadii.Count);
            }
            catch (Exception ex) { Log.Error("[MSKF] Low-flight clearance unavailable: " + ex); }
        }

        internal static bool Registered(Pawn pawn) => pawn != null && flightRadii.ContainsKey(pawn.def);
        internal static int Radius(ThingDef race) =>
            race != null && flightRadii.TryGetValue(race, out int r) ? r : 0;
        internal static int PhysicalRadius(Pawn pawn) =>
            pawn != null && physicalRadii.TryGetValue(pawn.def, out int r) ? r : 0;
        // The native tracker includes takeoff/landing; job.flying also selects the native flight grid.
        internal static bool InFlight(Pawn pawn) => Registered(pawn) && pawn.flight?.Flying == true &&
            pawn.CurJob?.flying == true;
        internal static bool IsLarge(Pawn pawn) => Registered(pawn) && Radius(pawn.def) > 0;
        internal static bool IsFlightOrder(Pawn pawn) => InFlight(pawn) && pawn.jobs?.curDriver is LowFlightJob;

        private static bool ValidMapPawn(Pawn other, Pawn actor, Map map) =>
            other != actor && other.Spawned && !other.Dead && other.Map == map;

        // A pure whole-footprint plan. Spawning and unconfigured profiles keep the old
        // strict rule; takeoff and path previews never apply damage.
        internal static bool LandingClear(Map map, IntVec3 center, int radius, Pawn actor)
            => TryPlanLanding(map, center, radius, actor, true, out _);

        internal static bool NonCrushingLandingClear(Map map, IntVec3 center, int radius, Pawn actor)
            => TryPlanLanding(map, center, radius, actor, true, out var crush) && crush.Count == 0;

        internal static bool TakeoffClear(Map map, IntVec3 center, int radius, Pawn actor)
            => TryPlanLanding(map, center, radius, actor, false, out _);

        private static bool TryPlanLanding(Map map, IntVec3 center, int radius, Pawn actor,
            bool touchdown, out HashSet<Thing> crush)
        {
            crush = new HashSet<Thing>();
            if (map == null || !FlightGeometry.Fits(map.Size.x, map.Size.z, center.x, center.z, radius)) return false;
            CreatureProfileDef profile = null;
            if (actor != null) landingProfiles.TryGetValue(actor.def, out profile);

            for (int z = center.z - radius; z <= center.z + radius; z++)
                for (int x = center.x - radius; x <= center.x + radius; x++)
                {
                    var c = new IntVec3(x, 0, z);
                    if (profile == null)
                    {
                        if (!c.Standable(map) || c.GetTerrain(map)?.passability == Traversability.Impassable ||
                            c.GetThingList(map).Any(t => (t is Pawn && t != actor) || t.def.category == ThingCategory.Building))
                            return false;
                        continue;
                    }
                    // Deep water and every other non-standable terrain remain hard blockers.
                    // Native flight passability also blocks high/impassable obstacles.
                    if (c.GetTerrain(map)?.passability != Traversability.Standable || !AirCellClear(map, c, true))
                        return false;
                    bool atCenter = c == center;
                    bool clearsNonStandableCenter = false;
                    foreach (var thing in c.GetThingList(map))
                    {
                        if (thing == actor) continue;
                        if (thing is Pawn) return false;
                        var decision = LandingObstacles.Decide(thing, profile, atCenter, touchdown);
                        if (decision == LandingObstacleDecision.Block) return false;
                        if (decision == LandingObstacleDecision.Crush)
                        {
                            crush.Add(thing); // Multi-cell tables count exactly once.
                            if (atCenter && thing.def.passability != Traversability.Standable)
                                clearsNonStandableCenter = true;
                        }
                    }
                    // Outer cells may contain approved low things. The actual vanilla
                    // pawn cell must be standable after the planned removals.
                    if (atCenter && !c.Standable(map) && !clearsNonStandableCenter) return false;
                }
            foreach (var other in map.mapPawns.AllPawnsSpawned)
            {
                if (!ValidMapPawn(other, actor, map)) continue;
                int otherRadius = PhysicalRadius(other);
                if (FootprintMath.Overlap(center.x, center.z, radius, other.Position.x, other.Position.z, otherRadius) > 0)
                    return false;
                if (other.jobs?.curDriver is LowFlightJob && other.CurJob != null &&
                    !other.CurJob.targetA.HasThing && other.CurJob.targetA.Cell.InBounds(map))
                {
                    var reserved = other.CurJob.targetA.Cell;
                    if (FootprintMath.Overlap(center.x, center.z, radius, reserved.x, reserved.z, otherRadius) > 0)
                        return false;
                }
            }
            return true;
        }

        // Only a requested touchdown at the pawn's actual cell may commit the
        // plan. Each approved object follows its native kill path (trees leave
        // native stumps); no damage effect is applied on previews or transit.
        internal static bool TryCommitLanding(Pawn actor)
        {
            if (!InFlight(actor) || actor.Downed || actor.Dead || !actor.Spawned) return false;
            var map = actor.Map;
            var center = actor.Position;
            int radius = Radius(actor.def);
            // One bounded loop also handles the native stump spawned after a
            // center tree is broken. Debris/obstacles elsewhere are re-evaluated.
            const int MaxImpactObjects = 256;
            for (int i = 0; i <= MaxImpactObjects; i++)
            {
                if (!InFlight(actor) || actor.Downed || actor.Dead || actor.Map != map || actor.Position != center ||
                    !TryPlanLanding(map, center, radius, actor, true, out var crush)) return false;
                if (crush.Count == 0) return center.Standable(map);
                if (i == MaxImpactObjects || !landingProfiles.ContainsKey(actor.def)) return false;
                var thing = crush.OrderBy(t => t.thingIDNumber).First();
                if (thing.Destroyed || !thing.Spawned || thing.Map != map) return false;
                try
                {
                    var impact = new DamageInfo(DamageDefOf.Crush, thing.HitPoints + 1, 0f, -1f, actor);
                    thing.Kill(impact);
                    if (thing.Spawned && !thing.Destroyed) return false;
                    Log.Message("[MSKF] Landing crushed " + thing.def.defName + " for " + actor.ThingID);
                }
                catch (Exception ex)
                {
                    Log.Error("[MSKF] Native landing destruction failed: " + ex);
                    return false;
                }
            }
            return false;
        }

        // Native Flying grid describes what can be overflown, but doors require an explicit
        // closed-door check because native pathing can plan to open them.
        private static bool AirCellClear(Map map, IntVec3 c, bool live)
        {
            if (!c.InBounds(map)) return false;
            var grid = map.pathing.Flying.pathGrid;
            if (live ? grid.CalculatedCostAt(c, false, IntVec3.Invalid, null) >= FootprintClearance.BlockedCost :
                !grid.Walkable(c)) return false;
            foreach (var thing in c.GetThingList(map))
                if (thing is Building_Door door && !door.Open) return false;
            return true;
        }

        private static bool OtherFlyer(Pawn other, Pawn actor, Map map) =>
            ValidMapPawn(other, actor, map) && !other.Downed && other.flight?.Flying == true &&
            other.CurJob?.flying == true;

        internal static ushort[] Build(Map map, Pawn actor)
        {
            int width = map.Size.x, height = map.Size.z, radius = Radius(actor.def);
            if (map.cellIndices.NumGridCells != checked(width * height) ||
                map.cellIndices.CellToIndex(new IntVec3(width - 1, 0, height - 1)) != width * height - 1 ||
                (width > 1 && map.cellIndices.CellToIndex(new IntVec3(1, 0, 0)) != 1) ||
                (height > 1 && map.cellIndices.CellToIndex(new IntVec3(0, 0, 1)) != width))
                throw new NotSupportedException("Unexpected native flight grid layout.");
            var obstacles = new bool[checked(width * height)];
            for (int z = 0; z < height; z++)
                for (int x = 0; x < width; x++)
                    obstacles[z * width + x] = !AirCellClear(map, new IntVec3(x, 0, z), false);
            foreach (var other in map.mapPawns.AllPawnsSpawned)
                if (OtherFlyer(other, actor, map))
                    FootprintClearance.MarkSquare(obstacles, width, height, other.Position.x, other.Position.z,
                        Radius(other.def));
            return FootprintClearance.Build(obstacles, width, height, radius);
        }

        // Pure preflight route check on the same size-aware air grid used by
        // native requests. Native movement still owns travel and actual flight time.
        internal static bool HasAirRoute(Pawn actor,IntVec3 destination,ushort[] grid=null)
        {
            if (!IsReady || actor==null || !actor.Spawned || actor.Map==null ||
                !destination.InBounds(actor.Map) || !Registered(actor)) return false;
            var map=actor.Map;
            int w=map.Size.x,h=map.Size.z;
            grid=grid??Build(map,actor);
            if(grid.Length!=checked(w*h))return false;
            int start=actor.Position.z*w+actor.Position.x,goal=destination.z*w+destination.x;
            if(grid[goal]>=FootprintClearance.BlockedCost)return false;
            var result=FootprintPathSearch.Find(w,h,start,goal,
                (a,b)=>FootprintClearance.CanStep(grid,w,h,a%w,a/w,b%w,b/w),3000,out var path);
            return result==FootprintPathSearch.Status.Found && path.Count<=40;
        }

        private static bool AirPlacement(Map map, Pawn actor, IntVec3 center)
        {
            int r = Radius(actor.def);
            if (!FlightGeometry.Fits(map.Size.x, map.Size.z, center.x, center.z, r)) return false;
            for (int z = center.z - r; z <= center.z + r; z++)
                for (int x = center.x - r; x <= center.x + r; x++)
                    if (!AirCellClear(map, new IntVec3(x, 0, z), true)) return false;
            foreach (var other in map.mapPawns.AllPawnsSpawned)
                if (OtherFlyer(other, actor, map) &&
                    FootprintMath.Overlap(center.x, center.z, r, other.Position.x, other.Position.z, Radius(other.def)) > 0)
                    return false;
            return true;
        }

        internal static bool CanStep(Pawn actor, IntVec3 next)
        {
            var map = actor.Map;
            var from = actor.Position;
            if (!IsReady || map == null || !InFlight(actor)) return false;
            if (actor.jobs?.curDriver is LowFlightJob driver && !driver.PermitsFlightStep(next)) return false;
            if (next == from) return true;
            if (!FlightGeometry.CanStep(from.x, from.z, next.x, next.z,
                (x,z) => AirPlacement(map, actor, new IntVec3(x, 0, z)))) return false;
            // Last step requires full live landing clearance. Do not silently finish on a
            // now-occupied destination. A denied step is reported back to the emergency-aware flight driver.
            return !(actor.jobs?.curDriver is LowFlightJob) || next != actor.CurJob.targetA.Cell ||
                LandingClear(map, next, Radius(actor.def), actor);
        }
    }
}
