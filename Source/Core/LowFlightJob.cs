using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Native JobDriver_Goto and flight tracker; explicit registered flight profiles.
    // Alpha 15.2 adds request-local footprint clearance and live placement checks.
    public sealed class LowFlightJob : JobDriver_Goto
    {
        private const string RaceName = "MSKF_TestLowFlight";
        private const string JobName = "MSKF_LowFlightGoto";
        private const int MaxOrderDistance = 20;

        private static bool Eligible(Pawn actor)
        {
            return LowFlightCollision.IsReady && LowFlightCollision.Registered(actor) &&
                actor.Spawned && !actor.Dead && !actor.Downed &&
                actor.flight != null && actor.flight.CanEverFly;
        }

        private static int Radius(Pawn actor) => LowFlightCollision.Radius(actor.def);

        private static bool LandingCell(IntVec3 cell, Map map, Pawn actor)
            => LowFlightCollision.LandingClear(map, cell, Radius(actor), actor);

        private static void Reject(string reason)
        {
            Messages.Message("MSKF low flight: " + reason, MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction("MSKF", "Spawn player low-flight test creature", actionType = DebugActionType.ToolMap,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnOne() => Spawn(1);

        [DebugAction("MSKF", "Spawn player low-flight test creature 3x3", actionType = DebugActionType.ToolMap,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnThree() => Spawn(3);

        [DebugAction("MSKF", "Spawn player low-flight test creature 5x5", actionType = DebugActionType.ToolMap,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnFive() => Spawn(5);

        [DebugAction("MSKF", "Spawn player low-flight test creature 7x7", actionType = DebugActionType.ToolMap,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnSeven() => Spawn(7);

        [DebugAction("MSKF", "Spawn player low-flight test creature 9x9", actionType = DebugActionType.ToolMap,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnNine() => Spawn(9);

        private static void Spawn(int size)
        {
            if (!Prefs.DevMode) return;
            var map = Find.CurrentMap;
            var cell = UI.MouseCell();
            if (!ModsConfig.BiotechActive || !IndependentPlayerControl.IsReady)
            { Reject("Biotech and independent player control required for player spawn; use native debug spawn otherwise."); return; }
            if (!LowFlightCollision.IsReady) { Reject("Native footprint hooks are unavailable."); return; }
            if (!LowFlightCollision.LandingClear(map, cell, size / 2, null))
            { Reject("Choose a completely empty standable footprint."); return; }
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(RaceName + (size == 1 ? "" : size.ToString()));
            if (kind == null) { Reject("Test creature definition missing."); return; }
            try
            {
                var actor = PawnGenerator.GeneratePawn(kind, Faction.OfPlayer);
                GenSpawn.Spawn(actor, cell, map);
                Log.Message("[MSKF] Low-flight test creature spawned: " + actor.ThingID);
            }
            catch (Exception ex) { Log.Error("[MSKF] Low-flight spawn failed: " + ex); }
        }

        [DebugAction("MSKF", "Fly selected test creature here", actionType = DebugActionType.ToolMap,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Fly()
        {
            if (!Prefs.DevMode) return;
            var actor = Find.Selector.SingleSelectedThing as Pawn;
            var map = Find.CurrentMap;
            if (!Eligible(actor) || actor.Map != map)
            { Reject("Select a standing registered low-flight test creature."); return; }
            if (actor.flight.Flying || !actor.flight.CanFlyNow)
            { Reject("Wait until the current flight and cooldown have finished."); return; }
            if (!LowFlightCollision.TakeoffClear(map, actor.Position, Radius(actor), actor))
            { Reject("The takeoff footprint must be safe and the center standable."); return; }
            var destination = UI.MouseCell();
            if (destination == actor.Position || !LandingCell(destination, map, actor) ||
                Math.Abs(destination.x - actor.Position.x) > MaxOrderDistance ||
                Math.Abs(destination.z - actor.Position.z) > MaxOrderDistance)
            { Reject("Choose a permitted landing footprint within 20 cells."); return; }
            var def = DefDatabase<JobDef>.GetNamedSilentFail(JobName);
            if (def == null) { Reject("Flight job definition missing."); return; }
            try
            {
                var order = JobMaker.MakeJob(def, destination);
                order.playerForced = true;
                // Notify_JobStarted uses JobDef.tryStartFlying and marks Job.flying.
                // Do not write the flag or the flight tracker's internal state ourselves.
                actor.jobs.StartJob(order, JobCondition.InterruptForced);
            }
            catch (Exception ex) { Log.Error("[MSKF] Low-flight order failed: " + ex); }
        }

        [DebugAction("MSKF", "Land selected test creature", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Land()
        {
            if (!Prefs.DevMode) return;
            var actor = Find.Selector.SingleSelectedThing as Pawn;
            if (!Eligible(actor) || actor.CurJob?.def.defName != JobName || !actor.flight.Flying)
            { Reject("Select the test creature during its flight job."); return; }
            if (!LowFlightCollision.TryCommitLanding(actor))
            { Reject("Current footprint is not safe for landing; let the flight finish."); return; }
            actor.flight.ForceLand();
            actor.jobs.EndCurrentJob(JobCondition.InterruptForced);
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return Eligible(pawn) && !job.targetA.HasThing && LowFlightCollision.TakeoffClear(pawn.Map, pawn.Position, Radius(pawn), pawn) &&
                LandingCell(job.targetA.Cell, pawn.Map, pawn) &&
                base.TryMakePreToilReservations(errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            // In 1.7 StartJob enters the first toil BEFORE Notify_JobStarted.
            // Delay the native Goto by one driver tick so it starts on the flight grid,
            // not the ground grid. Native takeoff failure must not become a ground move.
            AddEndCondition(() => CurToilIndex <= 0 ||
                (Eligible(pawn) && job.flying && pawn.flight.Flying)
                ? JobCondition.Ongoing : JobCondition.Incompletable);
            var awaitNativeFlight = ToilMaker.MakeToil("MSKF await native flight notification");
            awaitNativeFlight.defaultCompleteMode = ToilCompleteMode.Never;
            awaitNativeFlight.initAction = () => pawn.pather.StopDead();
            awaitNativeFlight.tickIntervalAction = delta =>
            {
                if (!Eligible(pawn) || !job.flying || !pawn.flight.Flying)
                { EndJobWith(JobCondition.Incompletable); return; }
                ReadyForNextToil();
            };
            yield return awaitNativeFlight;
            foreach (var toil in base.MakeNewToils()) yield return toil;
            // Commit while this flight job is still current, not in native cleanup.
            var touchdown = ToilMaker.MakeToil("MSKF checked native touchdown");
            touchdown.defaultCompleteMode = ToilCompleteMode.Instant;
            touchdown.initAction = () =>
            {
                if (pawn.Position != job.targetA.Cell || !LowFlightCollision.TryCommitLanding(pawn))
                {
                    Log.Warning("[MSKF] Low-flight touchdown rejected. Native interruption/landing rules apply; emergency recovery is not implemented.");
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                pawn.flight.ForceLand();
                Log.Message("[MSKF] Low-flight job arrived; native landing requested for " + pawn.ThingID);
            };
            yield return touchdown;
        }
    }
}
