using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Native movement/flight tracker plus a bounded emergency destination controller.
    // No alternative pathfinder or native flight-state mutation.
    public sealed class LowFlightJob : JobDriver_Goto
    {
        private const string RaceName = "MSKF_TestLowFlight";
        private const string JobName = "MSKF_LowFlightGoto";
        private const int MaxOrderDistance = 20;
        private bool started, emergency, pathSubmitted, pathFailed, finished;
        private int glideDeadline, attempts;
        private IntVec3 glideOrigin = IntVec3.Invalid;
        private List<IntVec3> tried = new List<IntVec3>();

        private static bool Eligible(Pawn actor)
        {
            return LowFlightCollision.IsReady && FlightHealth.IsReady && LowFlightCollision.Registered(actor) &&
                actor.Spawned && !actor.Dead && !actor.Downed &&
                actor.flight != null && actor.flight.CanEverFly;
        }

        private bool Autonomous => FlightCombatAI.IsFlightJob(job);

        private bool CombatTargetStillValid()
        {
            if (!Autonomous) return true;
            var enemy = job.targetB.Thing as Pawn;
            return FlightCombatAI.EligibleActor(pawn) && (!MonsterAIState.Owns(pawn)||pawn.Drafted) && FlightCombatAI.ValidEnemy(pawn,enemy) &&
                job.targetC.Cell.IsValid &&
                FlightCombatMath.Distance(enemy.Position.x,enemy.Position.z,
                    job.targetC.Cell.x,job.targetC.Cell.z) <= FlightCombatMath.TargetMoveLimit;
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
            if (!FlightHealth.Allows(actor, out string abilityReason))
            { Reject("Flight parts unavailable: " + abilityReason); return; }
            if (actor.flight.Flying || !actor.flight.CanFlyNow)
            { Reject("Wait until the current flight and cooldown have finished."); return; }
            if (!LowFlightCollision.TakeoffClear(map, actor.Position, Radius(actor), actor))
            { Reject("The takeoff footprint must be safe and the center standable."); return; }
            var destination = UI.MouseCell();
            if (destination == actor.Position || !LandingCell(destination, map, actor) ||
                Math.Abs(destination.x - actor.Position.x) > MaxOrderDistance ||
                Math.Abs(destination.z - actor.Position.z) > MaxOrderDistance ||
                !LowFlightCollision.HasAirRoute(actor,destination))
            { Reject("Choose a permitted landing footprint within 20 cells with a clear air route."); return; }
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
            if (!Eligible(actor) || !(actor.jobs?.curDriver is LowFlightJob driver) || !actor.flight.Flying)
            { Reject("Select the test creature during its flight job."); return; }
            if (!driver.TryTouchdown())
                Reject("Current footprint is not safe for landing; let the flight finish.");
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return Eligible(pawn) && FlightHealth.Allows(pawn, out _) &&
                !job.targetA.HasThing && LowFlightCollision.TakeoffClear(pawn.Map, pawn.Position, Radius(pawn), pawn) &&
                LandingCell(job.targetA.Cell, pawn.Map, pawn) && LowFlightCollision.HasAirRoute(pawn, job.targetA.Cell) &&
                (!Autonomous || CombatTargetStillValid() && !pawn.flight.Flying && pawn.flight.CanFlyNow && LowFlightCollision.NonCrushingLandingClear(
                    pawn.Map,job.targetA.Cell,Radius(pawn),pawn)) &&
                base.TryMakePreToilReservations(errorOnFailed);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref started, "mskfFlightStarted", false);
            Scribe_Values.Look(ref emergency, "mskfFlightEmergency", false);
            Scribe_Values.Look(ref pathSubmitted, "mskfFlightPathSubmitted", false);
            Scribe_Values.Look(ref pathFailed, "mskfFlightPathFailed", false);
            Scribe_Values.Look(ref finished, "mskfFlightFinished", false);
            Scribe_Values.Look(ref glideDeadline, "mskfGlideDeadline", 0);
            Scribe_Values.Look(ref attempts, "mskfGlideAttempts", 0);
            Scribe_Values.Look(ref glideOrigin, "mskfGlideOrigin", IntVec3.Invalid);
            Scribe_Collections.Look(ref tried, "mskfGlideTried", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && tried == null) tried = new List<IntVec3>();
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            AddFinishAction(condition =>
            {
                // A native forced interruption (e.g. downing, despawn or replaced job)
                // cannot safely start another job from Cleanup. Do not destroy terrain.
                // On an extant flight, request native landing without changing its state.
                if (finished || pawn == null || !pawn.Spawned || pawn.Dead || !LowFlightCollision.InFlight(pawn)) return;
                pawn.pather.StopDead();
                pawn.flight.ForceLand();
                Log.Warning("[MSKF] Low-flight job interrupted externally; native landing fallback.");
            });
            // StartJob enters the first toil BEFORE Notify_JobStarted. Waiting until
            // the first driver tick ensures all path requests use the native flying grid.
            var flight = ToilMaker.MakeToil("MSKF native flight and bounded emergency landing");
            flight.defaultCompleteMode = ToilCompleteMode.Never;
            flight.initAction = () => { if (!started) pawn.pather.StopDead(); };
            flight.tickIntervalAction = delta => Advance();
            yield return flight;
        }

        public override void Notify_PatherArrived()
        {
            // The controller checks the actual pawn cell on the following tick.
            pathSubmitted = false;
        }

        public override void Notify_PatherFailed()
        {
            pathFailed = true;
            pathSubmitted = false;
        }

        // Applied by the existing live entry gate, not a pathfinder replacement.
        internal bool PermitsFlightStep(IntVec3 next)
        {
            if (finished || !FlightHealth.CanSteer(pawn)) return false;
            if (!emergency) return FlightHealth.Allows(pawn, out _) && CombatTargetStillValid();
            return Find.TickManager.TicksGame < glideDeadline &&
                EmergencyLandingMath.Within(next.x, next.z, glideOrigin.x, glideOrigin.z);
        }

        private void BeginEmergency(string reason, int remaining)
        {
            if (emergency) return;
            emergency = true;
            glideOrigin = pawn.Position;
            int now = Find.TickManager.TicksGame;
            glideDeadline = now + Math.Max(0, Math.Min(EmergencyLandingMath.GlideTicks, remaining - 2));
            pawn.pather.StopDead();
            pathSubmitted = false;
            pathFailed = false;
            attempts = 0;
            tried.Clear();
            Log.Warning("[MSKF] Emergency low-flight landing: " + pawn.ThingID + " (" + reason + ")");
        }

        private void SubmitPath(IntVec3 target)
        {
            // Native destination reservation belongs to this job; replace only our
            // own claim. Existing area-reservation check observes the new targetA.
            var reservations = pawn.Map.pawnDestinationReservationManager;
            reservations.ReleaseClaimedBy(pawn, job);
            job.targetA = new LocalTargetInfo(target);
            reservations.Reserve(pawn, job, target);
            pathFailed = false;
            pathSubmitted = true;
            pawn.pather.StartPath(target, PathEndMode.OnCell);
        }

        private bool ChooseEmergencyTarget()
        {
            if (attempts >= EmergencyLandingMath.MaxAttempts) return false;
            var map = pawn.Map;
            foreach (var candidate in EmergencyLandingMath.Candidates(pawn.Position.x, pawn.Position.z,
                         glideOrigin.x, glideOrigin.z))
            {
                var cell = new IntVec3(candidate.x, 0, candidate.z);
                if (tried.Contains(cell) || !cell.InBounds(map) ||
                    !map.pawnDestinationReservationManager.CanReserve(cell, pawn, false) ||
                    !LandingCell(cell, map, pawn)) continue;
                tried.Add(cell);
                attempts++;
                SubmitPath(cell);
                Log.Message("[MSKF] Emergency native landing target: " + cell + " attempt " + attempts);
                return true;
            }
            return false;
        }

        private bool TryTouchdown()
        {
            if (finished || !Eligible(pawn) || !LowFlightCollision.InFlight(pawn) ||
                !FlightHealth.CanSteer(pawn) || !LandingCell(pawn.Position, pawn.Map, pawn)) return false;
            pawn.pather.StopDead();
            pathSubmitted = false;
            if (!LowFlightCollision.TryCommitLanding(pawn))
            { pathFailed = true; return false; }
            CompleteLanding(false);
            return true;
        }

        private void CompleteLanding(bool crash)
        {
            if (finished) return;
            finished = true; // one impact per controlled job, even if damage interrupts it
            var actor = pawn;
            actor.pather.StopDead();
            actor.flight?.ForceLand();
            float damage = crash ? FlightHealth.CrashDamage(actor) : 0f;
            Log.Message("[MSKF] " + (crash ? "Forced descent at current cell" :
                emergency ? "Emergency landing completed" : "Native landing requested") + ": " + actor.ThingID);
            // End the job before damage to avoid re-entrant job cleanup if it downs the pawn.
            if (actor.jobs?.curDriver == this)
                EndJobWith(crash ? JobCondition.Incompletable : JobCondition.Succeeded);
            if (damage > 0 && actor.Spawned && !actor.Dead)
                actor.TakeDamage(new DamageInfo(DamageDefOf.Crush, damage, 0f, -1f, null,
                    actor.RaceProps.body.corePart));
        }

        private void Advance()
        {
            if (finished) return;
            try
            {
                if (!Eligible(pawn) || !LowFlightCollision.InFlight(pawn))
                {
                    pawn.pather.StopDead();
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                if (!FlightHealth.CanSteer(pawn))
                {
                    // Native timer/forced descent already started; do not extend it.
                    CompleteLanding(!LowFlightCollision.TakeoffClear(pawn.Map, pawn.Position, Radius(pawn), pawn));
                    return;
                }
                int remaining = FlightHealth.RemainingTicks(pawn);
                if (!started)
                {
                    started = true;
                    if (!FlightHealth.Allows(pawn, out string firstReason))
                        BeginEmergency(firstReason, remaining);
                    else if (!CombatTargetStillValid())
                        BeginEmergency("native combat target invalid or moved", remaining);
                    else if (remaining <= EmergencyLandingMath.ReserveTicks)
                        BeginEmergency("flight time reserve", remaining);
                    else if (pawn.Position != job.targetA.Cell)
                        SubmitPath(job.targetA.Cell);
                }
                if (!emergency)
                {
                    if (!FlightHealth.Allows(pawn, out string reason))
                        BeginEmergency(reason, remaining);
                    else if (!CombatTargetStillValid())
                        BeginEmergency("native combat target invalid or moved", remaining);
                    else if (remaining <= EmergencyLandingMath.ReserveTicks)
                        BeginEmergency("flight time reserve", remaining);
                    else if (pathFailed || (!pathSubmitted && pawn.Position != job.targetA.Cell) ||
                        (pathSubmitted && !pawn.pather.Moving && pawn.Position != job.targetA.Cell))
                        BeginEmergency("native path denied or stopped", remaining);
                    else if (pawn.Position == job.targetA.Cell)
                    {
                        if ((!Autonomous || LowFlightCollision.NonCrushingLandingClear(pawn.Map,pawn.Position,Radius(pawn),pawn)) && TryTouchdown()) return;
                        BeginEmergency("destination obstructed", remaining);
                    }
                }
                if (!emergency) return;

                // Land at the first valid footprint; this includes the currently
                // occupied cell. Only actual touchdown may crush eligible obstacles.
                if (TryTouchdown()) return;
                int now = Find.TickManager.TicksGame;
                if (remaining <= 2 || now >= glideDeadline)
                { CompleteLanding(true); return; }
                if (pathFailed || !pathSubmitted || !pawn.pather.Moving ||
                    !LandingCell(job.targetA.Cell, pawn.Map, pawn))
                {
                    pawn.pather.StopDead();
                    pathSubmitted = false;
                    if (!ChooseEmergencyTarget()) CompleteLanding(true);
                }
            }
            catch (Exception ex)
            {
                Log.Error("[MSKF] Flight controller failed: " + ex);
                if (!finished && pawn.jobs?.curDriver == this) CompleteLanding(true);
            }
        }
    }
}
