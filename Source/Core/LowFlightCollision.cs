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
                if (ValidProfile(profile)) flightRadii[group.Key] = profile.collisionWidth / 2;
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

        // Explicit landing (also used for takeoff and safe spawn): no buildings, water,
        // standing/downed pawns, overlapping large bodies or another flight's reserved destination.
        internal static bool LandingClear(Map map, IntVec3 center, int radius, Pawn actor)
        {
            if (map == null || !FlightGeometry.Fits(map.Size.x, map.Size.z, center.x, center.z, radius)) return false;
            for (int z = center.z - radius; z <= center.z + radius; z++)
                for (int x = center.x - radius; x <= center.x + radius; x++)
                {
                    var c = new IntVec3(x, 0, z);
                    if (!c.Standable(map) || c.GetTerrain(map)?.passability == Traversability.Impassable ||
                        c.GetThingList(map).Any(t => (t is Pawn && t != actor) || t.def.category == ThingCategory.Building))
                        return false;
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
            if (next == from) return true;
            if (!FlightGeometry.CanStep(from.x, from.z, next.x, next.z,
                (x,z) => AirPlacement(map, actor, new IntVec3(x, 0, z)))) return false;
            // Last step requires full live landing clearance. Do not silently finish on a
            // now-occupied destination. Native interruption/expiry is not emergency recovery.
            return !(actor.jobs?.curDriver is LowFlightJob) || next != actor.CurJob.targetA.Cell ||
                LandingClear(map, next, Radius(actor.def), actor);
        }
    }
}
