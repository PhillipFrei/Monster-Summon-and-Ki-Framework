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
    // Experimental movement gate, NOT a pathfinding/thing-grid replacement.
    // Opt-in per map, not serialized. No game patch until first explicit activation.
    public sealed class FootprintCollision : MapComponent
    {
        internal readonly Dictionary<Pawn,Grip> grips=new Dictionary<Pawn,Grip>();
        internal bool Held(Pawn p)
        {
            if(!grips.TryGetValue(p,out var grip))return false;
            if(grip.Attached)return true;
            grips.Remove(p);return false;
        }
        private bool active;
        private static bool patchInstalled;
        private readonly Dictionary<ThingDef, int> radii = new Dictionary<ThingDef, int>();
        private readonly List<Pawn> registered = new List<Pawn>();
        private int cachedTick = int.MinValue;
        private readonly Dictionary<Pawn, int> lastLog = new Dictionary<Pawn, int>();

        public FootprintCollision(Map map) : base(map) { }

        internal bool DebugActive => active && Prefs.DevMode;
        internal bool Active => DebugActive || PlayerFootprintOrders.IsReady;

        internal static int RadiusFor(CreatureProfileDef profile)
        {
            return profile != null && profile.experimentalGroundCollision && profile.race != null &&
                profile.allowGround && !profile.allowLowFlight && !profile.allowHighFlight && !profile.allowJump &&
                FootprintMath.ValidSize(profile.collisionWidth, profile.collisionLength)
                ? profile.collisionWidth / 2 : 0;
        }

        internal int RadiusFor(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || pawn.Map != map) return 0;
            if (DebugActive && radii.TryGetValue(pawn.def, out int r)) return r;
            return PlayerFootprintOrders.RadiusFor(pawn.def);
        }

        [DebugAction("MSKF", "Toggle experimental footprint collision", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state = Find.CurrentMap?.GetComponent<FootprintCollision>();
            if (state == null) return;
            if (state.active)
            {
                state.active = false;
                state.registered.Clear();
                state.lastLog.Clear();
                state.cachedTick = int.MinValue;
                Log.Message("[MSKF] Map-wide debug footprint collision OFF; automatic player orders unchanged.");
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
                state.active = true;
                Log.Message("[MSKF] Footprint collision ON for this map. Native paths unchanged; explicit footprint-route debug job available.");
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
            if (!PartAbilityGate.Allows(pawn,"groundMove")) return;
            var pnt = UI.MouseMapPosition();
            var cell = new IntVec3(Mathf.FloorToInt(pnt.x), 0, Mathf.FloorToInt(pnt.z));
            if (!cell.InBounds(pawn.Map)) return;
            try
            {
                var job = JobMaker.MakeJob(JobDefOf.Goto, cell);
                pawn.jobs.StartJob(job, JobCondition.InterruptForced);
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
            var state = ___pawn.Map?.GetComponent<FootprintCollision>();
            if (state == null || !state.Active || ___nextCell == ___pawn.Position) return true;
            if(state.Held(___pawn))return false;
            // Ordinary movers only interact with registered footprints. No ordinary
            // pawn-vs-pawn, building or terrain checks are replaced here.
            string reason;
            try
            {
                if(___pawn is ActivePawn anchored&&anchored.Anchored)reason="fortress";
                else if (___pawn.jobs?.curDriver is FootprintPathJob route && !route.PermitsStep(___nextCell))
                    reason = "native detour outside planned edge";
                else if (___pawn.jobs?.curDriver is FootprintMeleeJob melee && !melee.PermitsStep(___nextCell))
                    reason = "native detour outside melee approach edge";
                else if (!state.Blocked(___pawn, ___nextCell, out reason)) return true;
            }
            catch (Exception ex)
            {
                state.active = false;
                Log.Error("[MSKF] Footprint cell-entry check failed: " + ex);
                if(state.RadiusFor(___pawn)==0)return true;
                reason = "footprint check exception";
            }
            // Cancel this path instead of pretending the pawn entered the cell.
            __instance.StopDead();
            ___pawn.jobs?.curDriver?.Notify_PatherFailed();
            state.ReportBlocked(___pawn, ___nextCell, reason);
            return false;
        }

        internal List<Pawn> Registered()
        {
            RefreshRegistered();
            return registered;
        }

        internal void InvalidateRegistry()=>cachedTick=int.MinValue;

        internal bool SpaceFree(IntVec3 center,int radius)
        {
            RefreshRegistered();
            foreach(var other in registered)
            {
                int r=RadiusFor(other);
                if(r>0&&FootprintMath.Overlap(center.x,center.z,radius,other.Position.x,other.Position.z,r)>0)return false;
            }
            foreach(var cell in CellRect.CenteredOn(center,radius).Cells)
            {
                if(!cell.InBounds(map)||!cell.Standable(map))return false;
                foreach(var thing in cell.GetThingList(map))
                    if(thing is Pawn||thing is Building||thing is RimWorld.Blueprint||thing is RimWorld.Frame)return false;
            }
            return true;
        }

        private void RefreshRegistered()
        {
            int tick = Find.TickManager.TicksGame;
            if (tick == cachedTick) return;
            cachedTick = tick;
            registered.Clear();
            if(DebugActive)
            {
                foreach(var pawn in map.mapPawns.AllPawnsSpawned)
                    if(RadiusFor(pawn)>0)registered.Add(pawn);
            }
            else PlayerFootprintOrders.CollectLarge(map,registered);
            if (lastLog.Count > 256) lastLog.Clear();
        }

        private void ReportBlocked(Pawn pawn, IntVec3 cell, string reason)
        {
            int tick = Find.TickManager.TicksGame;
            if (lastLog.TryGetValue(pawn, out int last) && tick >= last && tick - last < 120) return;
            lastLog[pawn] = tick;
            Log.Message("[MSKF] Footprint BLOCK: " + pawn.def.defName + " -> " + cell + " (" + reason + ")");
        }

        private bool Blocked(Pawn pawn, IntVec3 next, out string reason)
        {
            reason = null;
            return BlockedFrom(pawn, pawn.Position, next, out reason);
        }

        internal bool CanStep(Pawn pawn, IntVec3 from, IntVec3 next) =>
            Active && RadiusFor(pawn) > 0 && !BlockedFrom(pawn, from, next, out _);

        internal bool ClearMeleeCell(IntVec3 cell, Pawn actor, Pawn victim)
        {
            if (!cell.InBounds(map)) return false;
            var terrain = cell.GetTerrain(map);
            if (terrain != null && terrain.passability == Traversability.Impassable) return false;
            foreach (var thing in cell.GetThingList(map))
            {
                if (thing == actor || thing == victim) continue;
                if (thing is Pawn other)
                { if (!other.Dead && !other.Downed) return false; }
                else if (thing is Building_Door door)
                { if (!door.Open) return false; }
                else if (thing.def.passability == Traversability.Impassable) return false;
            }
            return true;
        }

        internal bool CanStepForMelee(Pawn pawn, IntVec3 from, IntVec3 next)
        {
            if (!Active || BlockedFrom(pawn,from,next,out _) || !ClearMeleeCell(next,pawn,null)) return false;
            if (from.x != next.x && from.z != next.z)
            {
                var a = new IntVec3(next.x,0,from.z);
                var b = new IntVec3(from.x,0,next.z);
                if (!ClearMeleeCell(a,pawn,null) || !ClearMeleeCell(b,pawn,null) ||
                    BlockedFrom(pawn,from,a,out _) || BlockedFrom(pawn,from,b,out _)) return false;
            }
            return true;
        }

        internal bool CanOccupy(Pawn pawn, IntVec3 cell)
        {
            RefreshRegistered();
            int r = RadiusFor(pawn);
            return Active && r > 0 &&
                !BlockedAt(pawn, new IntVec3(-100, 0, -100), cell, r, out _);
        }

        private bool BlockedFrom(Pawn pawn, IntVec3 old, IntVec3 next, out string reason)
        {
            reason = null;
            RefreshRegistered();
            int r = RadiusFor(pawn);
            if (r == 0 && registered.Count == 0) return false;
            // Conservative diagonal sweep: both intermediate cardinal placements must fit.
            if (old.x != next.x && old.z != next.z)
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
                            if (!otherPawn.Dead && !otherPawn.Downed)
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
