using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Experimental movement gate plus request-local native pathfinding clearance.
    // Opt-in per map, not serialized. No game patch until first explicit activation.
    public sealed class FootprintCollision : MapComponent
    {
        private bool active;
        private bool pathingActive;
        private bool playerPathingFaulted;
        private readonly Dictionary<Pawn, int> lastPathLog = new Dictionary<Pawn, int>();
        private static bool patchInstalled;
        private readonly Dictionary<ThingDef, int> radii = new Dictionary<ThingDef, int>();
        private readonly List<Pawn> registered = new List<Pawn>();
        private int cachedTick = int.MinValue;
        private int smallGridTick = int.MinValue;
        private ushort[] smallGrid = Array.Empty<ushort>();
        private int previewTick = int.MinValue, previewsThisTick;
        private readonly Dictionary<Pawn, int> lastLog = new Dictionary<Pawn, int>();

        public FootprintCollision(Map map) : base(map) { }

        internal bool Active => active && Prefs.DevMode;
        internal bool PathingActive => Active && pathingActive;
        internal bool ActiveFor(Pawn pawn) => Active || LowFlightCollision.IsLarge(pawn) ||
            GroundMeleeCombat.Radius(pawn?.def)>0 || GroundMeleeCombat.IsCombatActor(pawn) ||
            (PlayerFootprintOrders.IsPlayerJob(pawn) && PlayerFootprintOrders.IsPlayerActor(pawn));
        internal bool PathingActiveFor(Pawn pawn) => PathingActive ||
            (!playerPathingFaulted && FootprintPathing.IsReady && (LowFlightCollision.IsLarge(pawn)||GroundMeleeCombat.Radius(pawn?.def)>0)) ||
            (!playerPathingFaulted && FootprintPathing.IsReady && PlayerFootprintOrders.IsPlayerJob(pawn) &&
            PlayerFootprintOrders.IsPlayerActor(pawn));

        internal static int RadiusFor(CreatureProfileDef profile)
        {
            return profile != null && profile.experimentalGroundCollision && profile.race != null && profile.HasExpectedBody &&
                profile.allowGround && (!profile.allowLowFlight || LowFlightCollision.ValidProfile(profile)) && !profile.allowHighFlight && !profile.allowJump &&
                FootprintMath.ValidSize(profile.collisionWidth, profile.collisionLength)
                ? profile.collisionWidth / 2 : 0;
        }

        internal int RadiusFor(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || pawn.Map != map || LowFlightCollision.InFlight(pawn)) return 0;
            if (LowFlightCollision.IsLarge(pawn)) return LowFlightCollision.Radius(pawn.def);
            int combat = GroundMeleeCombat.Radius(pawn.def);
            if(combat>0) return combat;
            return (Active && radii.TryGetValue(pawn.def, out int r)) ? r : PlayerFootprintOrders.RadiusFor(pawn.def);
        }

        [DebugAction("MSKF", "Toggle experimental footprint collision", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state = Find.CurrentMap?.GetComponent<FootprintCollision>();
            if (state == null) return;
            if (state.active)
            {
                state.active = false;
                state.pathingActive = false;
                state.registered.Clear();
                state.lastPathLog.Clear();
                state.lastLog.Clear();
                Log.Message("[MSKF] Footprint collision OFF for this map.");
                return;
            }
            try
            {
                state.radii.Clear();
                foreach (var profile in DefDatabase<CreatureProfileDef>.AllDefsListForReading)
                {
                    int r = RadiusFor(profile);
                    if (r > 0) state.radii.Add(profile.race, r);
                }
                if (state.radii.Count == 0) { Log.Warning("[MSKF] No eligible collision profiles."); return; }
                EnsurePatch();
                state.cachedTick = int.MinValue;
                state.pathingActive = FootprintPathing.EnsurePatch();
                state.active = true;
                Log.Message("[MSKF] Footprint collision ON for this map; native clearance pathing " +
                    (state.pathingActive ? "ON." : "UNAVAILABLE (cell-entry gate only)."));
            }
            catch (Exception ex)
            {
                state.active = false;
                Log.Error("[MSKF] Could not enable footprint collision: " + ex);
            }
        }

        [DebugAction("MSKF", "Move selected test creature here", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void MoveSelected()
        {
            var pawn = Find.Selector.SingleSelectedThing as Pawn;
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Downed || pawn.Map != Find.CurrentMap ||
                pawn.jobs == null || !DefDatabase<CreatureProfileDef>.AllDefsListForReading.Any(p => p.race == pawn.def))
            {
                Log.Warning("[MSKF] Select a living, standing registered creature first.");
                return;
            }
            var pnt = UI.MouseMapPosition();
            var cell = new IntVec3(Mathf.FloorToInt(pnt.x), 0, Mathf.FloorToInt(pnt.z));
            if (!cell.InBounds(pawn.Map)) return;
            try
            {
                if (!PartAbilityGate.Allows(pawn, "groundMove")) return;
                var job = JobMaker.MakeJob(JobDefOf.Goto, cell);
                pawn.jobs.StartJob(job, JobCondition.InterruptForced);
                PartAbilityGate.TrackMove(pawn, job);
                Log.Message("[MSKF] Test move requested: " + cell);
            }
            catch (Exception ex) { Log.Error("[MSKF] Test move failed: " + ex); }
        }

        internal static void EnsurePatch()
        {
            if (patchInstalled) return;
            var type = typeof(Pawn_PathFollower);
            var method = AccessTools.Method(type, "TryEnterNextPathCell", Type.EmptyTypes);
            var pawnField = AccessTools.Field(type, "pawn");
            var nextField = AccessTools.Field(type, "nextCell");
            if (method == null || method.IsStatic || method.ReturnType != typeof(void) ||
                pawnField?.FieldType != typeof(Pawn) || nextField?.FieldType != typeof(IntVec3))
                throw new NotSupportedException("Unsupported path follower signature; no patch installed.");
            var prefix = typeof(FootprintCollision).GetMethod(nameof(BeforeEnter),
                BindingFlags.Static | BindingFlags.NonPublic);
            var harmony = new Harmony(FrameworkMod.PackageId + ".experimentalcollision");
            harmony.Patch(method, prefix: new HarmonyMethod(prefix));
            patchInstalled = true;
            Log.Message("[MSKF] Footprint movement hook installed.");
        }

        private static bool BeforeEnter(Pawn_PathFollower __instance, Pawn ___pawn, IntVec3 ___nextCell)
        {
            if (___pawn == null || !___pawn.Spawned || ___pawn.Dead || ___pawn.Downed) return true;
            // A controlled flight job may not silently turn into ground walking
            // if the native tracker has already finished landing.
            if (___pawn.jobs?.curDriver is LowFlightJob stoppedFlight && !LowFlightCollision.InFlight(___pawn))
            {
                __instance.StopDead();
                stoppedFlight.Notify_PatherFailed();
                return false;
            }
            // Only explicitly registered flight-capable pawns use this policy.
            if (LowFlightCollision.InFlight(___pawn))
            {
                try { if (LowFlightCollision.CanStep(___pawn, ___nextCell)) return true; }
                catch (Exception ex) { Log.Error("[MSKF] Flight clearance failed: " + ex); }
                __instance.StopDead();
                ___pawn.jobs?.curDriver?.Notify_PatherFailed();
                Log.Warning("[MSKF] Low-flight step blocked: " + ___nextCell);
                return false;
            }
            var meleeJob = ___pawn.jobs?.curDriver as FootprintMeleeJob;
            bool playerJob = PlayerFootprintOrders.IsPlayerJob(___pawn);
            if (playerJob && (!PlayerFootprintOrders.IsPlayerActor(___pawn) ||
                !PlayerFootprintOrders.AllowsPart(___pawn,"groundMove")))
            {
                __instance.StopDead();
                ___pawn.jobs?.curDriver?.Notify_PatherFailed();
                return false;
            }
            // Stop only framework-issued movement if native part health has changed.
            if (___nextCell != ___pawn.Position &&
                (meleeJob != null || PartAbilityGate.IsTrackedMove(___pawn)) &&
                !PartAbilityGate.Allows(___pawn, "groundMove"))
            {
                __instance.StopDead();
                ___pawn.jobs?.curDriver?.Notify_PatherFailed();
                return false;
            }
            var state = ___pawn.Map?.GetComponent<FootprintCollision>();
            if (state == null || !state.ActiveFor(___pawn))
            {
                if (meleeJob == null)
                {
                    // Ordinary walkers must not enter a registered grounded monster footprint.
                    if (state == null || !state.BlockedByActiveMonster(___pawn, ___nextCell)) return true;
                    __instance.StopDead();
                    ___pawn.jobs?.curDriver?.Notify_PatherFailed();
                    return false;
                }
                __instance.StopDead();
                meleeJob.Notify_PatherFailed();
                return false;
            }
            if (___nextCell == ___pawn.Position) return true;
            string reason;
            try
            {
                if (meleeJob != null)
                {
                    if (!meleeJob.AllowsMovement()) reason = "melee movement part unavailable";
                    else if (!meleeJob.PermitsStep(___nextCell)) reason = "native detour outside melee approach edge";
                    else if (!state.CanStepForMelee(___pawn, ___pawn.Position, ___nextCell))
                        reason = "melee approach edge no longer clear";
                    else return true;
                }
                else if (!state.Blocked(___pawn, ___nextCell, out reason)) return true;
            }
            catch (Exception ex)
            {
                state.active = false;
                Log.Error("[MSKF] Footprint collision disabled after exception: " + ex);
                if (meleeJob == null && !playerJob) return true;
                reason = "scoped collision check failed";
            }
            // Cancel this path rather than enter an obstacle that changed after the snapshot.
            __instance.StopDead();
            ___pawn.jobs?.curDriver?.Notify_PatherFailed();
            state.ReportBlocked(___pawn, ___nextCell, reason);
            return false;
        }

        internal void DisablePathing(Exception ex)
        {
            pathingActive = false; playerPathingFaulted = true;
            Log.Error("[MSKF] Native footprint pathing disabled on this map: " + ex);
        }

        internal ushort[] BuildPathClearance(Pawn pawn)
        {
            if (!PathingActiveFor(pawn) || pawn.Map != map || RadiusFor(pawn) == 0)
                return Array.Empty<ushort>();
            int radius = RadiusFor(pawn);
            int width = map.Size.x, height = map.Size.z;
            // The native CellIndices ordering must match our independent row-major geometry.
            if (map.cellIndices.NumGridCells != checked(width * height) ||
                map.cellIndices.CellToIndex(new IntVec3(width - 1, 0, height - 1)) != width * height - 1 ||
                (width > 1 && map.cellIndices.CellToIndex(new IntVec3(1, 0, 0)) != 1) ||
                (height > 1 && map.cellIndices.CellToIndex(new IntVec3(0, 0, 1)) != width))
                throw new NotSupportedException("Unexpected native cell index layout.");

            var clearance = BuildClearanceSnapshot(pawn, radius);
            // Do not exempt a blocked origin: it might be revisited or requested as a destination.
            // Native search initializes at its start; the movement gate still checks each entry.
            int tick = Find.TickManager.TicksGame;
            if (lastPathLog.Count > 256) lastPathLog.Clear();
            if (!lastPathLog.TryGetValue(pawn, out var previous) || tick < previous || tick - previous >= 120)
            {
                lastPathLog[pawn] = tick;
                Log.Message("[MSKF] Native footprint route grid " + pawn.def.defName +
                    ": " + (radius * 2 + 1) + "x" + (radius * 2 + 1) + " clearance.");
            }
            return clearance;
        }

        // Reuse Alpha.7's snapshot for perimeter goal selection, including radius-zero
        // ordinary attackers; the native path request itself remains separate.
        internal ushort[] BuildMeleeClearance(Pawn pawn, bool preview = false)
        {
            if (pawn == null || (!preview && !ActiveFor(pawn)) || !pawn.Spawned || pawn.Dead || pawn.Downed || pawn.Map != map)
                return Array.Empty<ushort>();
            return BuildClearanceSnapshot(pawn, RadiusFor(pawn));
        }

        // A radius-zero normal walker keeps native door, terrain, danger and
        // pawn costs. Only the occupied cells of grounded large profiles are added.
        internal bool NeedsSmallPathClearance(Pawn pawn)
        {
            if (pawn == null || playerPathingFaulted || !FootprintPathing.IsReady ||
                pawn.Map != map || RadiusFor(pawn) != 0 ||
                pawn.flight?.Flying == true && pawn.CurJob?.flying == true) return false;
            RefreshRegistered();
            bool any=false;
            foreach (var other in registered)
            {
                if(other==pawn||(!LowFlightCollision.IsLarge(other)&&GroundMeleeCombat.Radius(other.def)==0))continue;
                int r=RadiusFor(other);
                if(r==0)continue;
                // Do not trap a pawn already overlapped by a spawned/landed
                // creature. Its live gate still forbids increasing overlap.
                if(FootprintMath.Contains(other.Position.x,other.Position.z,pawn.Position.x,pawn.Position.z,r))return false;
                any=true;
            }
            return any;
        }

        internal ushort[] BuildSmallPathClearance(Pawn pawn)
        {
            if (!NeedsSmallPathClearance(pawn)) return Array.Empty<ushort>();
            int tick=Find.TickManager.TicksGame;
            if (smallGridTick == tick) return smallGrid;
            int width=map.Size.x,height=map.Size.z;
            if(map.cellIndices.NumGridCells!=checked(width*height) ||
                map.cellIndices.CellToIndex(new IntVec3(width-1,0,height-1))!=width*height-1 ||
                (width>1 && map.cellIndices.CellToIndex(new IntVec3(1,0,0))!=1) ||
                (height>1 && map.cellIndices.CellToIndex(new IntVec3(0,0,1))!=width))
                throw new NotSupportedException("Unexpected small-pawn grid layout.");
            var grid=new ushort[width*height];
            foreach(var other in registered)
            {
                if(!LowFlightCollision.IsLarge(other)&&GroundMeleeCombat.Radius(other.def)==0)continue;
                int r=RadiusFor(other);
                if(r==0)continue;
                var c=other.Position;
                for(int z=Math.Max(0,c.z-r);z<=Math.Min(height-1,c.z+r);z++)
                    for(int x=Math.Max(0,c.x-r);x<=Math.Min(width-1,c.x+r);x++)
                        grid[z*width+x]=FootprintClearance.BlockedCost;
            }
            smallGrid=grid;smallGridTick=tick;
            return grid;
        }

        // Hard per-map cap for speculative combat target checks; actual jobs are not capped here.
        internal bool SpendCombatPreview()
        {
            int tick=Find.TickManager.TicksGame/30;
            if(tick!=previewTick){previewTick=tick;previewsThisTick=0;}
            if(previewsThisTick>=6)return false;
            previewsThisTick++;return true;
        }

        private ushort[] BuildClearanceSnapshot(Pawn pawn, int radius)
        {
            int width = map.Size.x, height = map.Size.z;
            var obstacles = new bool[checked(width * height)];
            for (int z = 0; z < height; z++)
                for (int x = 0; x < width; x++)
                {
                    var cell = new IntVec3(x, 0, z);
                    var terrain = cell.GetTerrain(map);
                    if (terrain != null && terrain.passability == Traversability.Impassable)
                    {
                        obstacles[z * width + x] = true;
                        continue;
                    }
                    foreach (var thing in cell.GetThingList(map))
                    {
                        if (thing is Pawn) continue;
                        if (thing is Building_Door door ? !door.Open : thing.def.passability == Traversability.Impassable)
                        {
                            obstacles[z * width + x] = true;
                            break;
                        }
                    }
                }
            foreach (var other in map.mapPawns.AllPawnsSpawned)
            {
                if (other == pawn || other.Dead || other.Downed || !other.Spawned || other.Map != map || LowFlightCollision.InFlight(other)) continue;
                FootprintClearance.MarkSquare(obstacles, width, height, other.Position.x, other.Position.z, RadiusFor(other));
            }

            return FootprintClearance.Build(obstacles, width, height, radius);
        }

        internal bool ClearMeleeCell(IntVec3 cell, Pawn actor, Pawn victim)
        {
            if (!cell.InBounds(map)) return false;
            var terrain = cell.GetTerrain(map);
            if (terrain != null && terrain.passability == Traversability.Impassable) return false;
            foreach (var thing in cell.GetThingList(map))
            {
                if (thing == actor || thing == victim) continue;
                if (thing is Pawn other)
                { if (!other.Dead && !other.Downed && !LowFlightCollision.InFlight(other)) return false; }
                else if (thing is Building_Door door)
                { if (!door.Open) return false; }
                else if (thing.def.passability == Traversability.Impassable) return false;
            }

            // Other monsters occupy their whole footprint, not just their vanilla cell.
            RefreshRegistered();
            foreach (var other in registered)
            {
                if (other == actor || other == victim) continue;
                int r = RadiusFor(other);
                if (r > 0 && FootprintMath.Contains(other.Position.x, other.Position.z, cell.x, cell.z, r))
                    return false;
            }
            return true;
        }

        private bool ClearMeleePlacement(Pawn pawn, IntVec3 center, int radius)
        {
            for (int x = center.x - radius; x <= center.x + radius; x++)
                for (int z = center.z - radius; z <= center.z + radius; z++)
                    if (!ClearMeleeCell(new IntVec3(x, 0, z), pawn, null)) return false;
            return true;
        }

        // Strict live check on the next placement and both diagonal intermediate
        // placements, including ordinary attackers and all other standing pawns.
        internal bool CanStepForMelee(Pawn pawn, IntVec3 from, IntVec3 next)
        {
            if (pawn == null || !ActiveFor(pawn) || !pawn.Spawned || pawn.Map != map || pawn.Dead || pawn.Downed ||
                Math.Abs(next.x - from.x) > 1 || Math.Abs(next.z - from.z) > 1 || next == from)
                return false;
            int radius = RadiusFor(pawn);
            if (!ClearMeleePlacement(pawn, next, radius)) return false;
            return next.x == from.x || next.z == from.z ||
                (ClearMeleePlacement(pawn, new IntVec3(next.x, 0, from.z), radius) &&
                 ClearMeleePlacement(pawn, new IntVec3(from.x, 0, next.z), radius));
        }

        private void RefreshRegistered()
        {
            int tick = Find.TickManager.TicksGame;
            if (tick == cachedTick) return;
            cachedTick = tick;
            registered.Clear();
            foreach (var pawn in map.mapPawns.AllPawnsSpawned)
                if (RadiusFor(pawn) > 0) registered.Add(pawn);
            if (lastLog.Count > 256) lastLog.Clear();
        }

        private void ReportBlocked(Pawn pawn, IntVec3 cell, string reason)
        {
            int tick = Find.TickManager.TicksGame;
            if (lastLog.TryGetValue(pawn, out int last) && tick >= last && tick - last < 120) return;
            lastLog[pawn] = tick;
            Log.Message("[MSKF] Footprint BLOCK: " + pawn.def.defName + " -> " + cell + " (" + reason + ")");
        }

        private bool BlockedByActiveMonster(Pawn pawn, IntVec3 next)
        {
            if (next == pawn.Position || pawn.flight?.Flying == true && pawn.CurJob?.flying == true) return false;
            RefreshRegistered();
            foreach (var other in registered)
            {
                if (other == pawn || (!LowFlightCollision.IsLarge(other) && GroundMeleeCombat.Radius(other.def)==0) || LowFlightCollision.InFlight(other)) continue;
                int radius = RadiusFor(other);
                if (radius > 0 && FootprintMath.BlocksOverlap(pawn.Position.x, pawn.Position.z,
                    next.x, next.z, 0, other.Position.x, other.Position.z, radius)) return true;
            }
            return false;
        }

        private bool Blocked(Pawn pawn, IntVec3 next, out string reason)
        {
            reason = null;
            RefreshRegistered();
            int r = RadiusFor(pawn);
            if (r == 0 && registered.Count == 0) return false;
            var old = pawn.Position;
            // Conservative diagonal sweep: both intermediate cardinal placements must fit.
            if (r > 0 && old.x != next.x && old.z != next.z)
            {
                if (BlockedAt(pawn, old, new IntVec3(next.x, old.y, old.z), r, out reason) ||
                    BlockedAt(pawn, old, new IntVec3(old.x, old.y, next.z), r, out reason)) return true;
            }
            return BlockedAt(pawn, old, next, r, out reason);
        }

        private bool BlockedAt(Pawn pawn, IntVec3 old, IntVec3 next, int r, out string reason)
        {
            reason = null;
            // Only collisions involving an opted-in creature are handled.
            foreach (var other in registered)
            {
                if (other == pawn) continue;
                int or = RadiusFor(other);
                if (or == 0) continue;
                var b = other.Position;
                if (FootprintMath.BlocksOverlap(old.x, old.z, next.x, next.z, r, b.x, b.z, or))
                { reason = "creature footprint"; return true; }
            }
            if (r == 0) return false;
            for (int x = next.x - r; x <= next.x + r; x++)
                for (int z = next.z - r; z <= next.z + r; z++)
                {
                    // Ignore cells already covered, to allow escape from pre-existing overlap.
                    if (FootprintMath.Contains(old.x, old.z, x, z, r)) continue;
                    var cell = new IntVec3(x, next.y, z);
                    if (!cell.InBounds(map)) { reason = "map edge"; return true; }
                    var terrain = cell.GetTerrain(map);
                    if (terrain != null && terrain.passability == Traversability.Impassable)
                    { reason = "impassable terrain"; return true; }
                    foreach (var thing in cell.GetThingList(map))
                    {
                        if (thing == pawn) continue;
                        if (thing is Pawn otherPawn)
                        {
                            if (!otherPawn.Dead && !otherPawn.Downed && !LowFlightCollision.InFlight(otherPawn))
                            { reason = "standing pawn"; return true; }
                        }
                        else if (thing is Building_Door door)
                        {
                            if (!door.Open) { reason = "closed door"; return true; }
                        }
                        else if (thing.def.passability == Traversability.Impassable)
                        { reason = "impassable thing"; return true; }
                    }
                }
            return false;
        }
    }
}
