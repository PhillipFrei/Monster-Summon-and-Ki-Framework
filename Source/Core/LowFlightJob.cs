using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Alpha 15.1: only the 1x1 flight prototype. Native JobDriver_Goto, flight
    // tracker, path grid and save state; no custom path search or global patch.
    public sealed class LowFlightJob : JobDriver_Goto
    {
        private const string RaceName = "MSKF_TestLowFlight";
        private const string JobName = "MSKF_LowFlightGoto";
        private const int MaxOrderDistance = 20;

        private static bool Eligible(Pawn actor)
        {
            if (actor == null || !actor.Spawned || actor.Dead || actor.Downed ||
                actor.def.defName != RaceName || actor.flight == null || !actor.flight.CanEverFly)
                return false;
            var profiles = DefDatabase<CreatureProfileDef>.AllDefsListForReading
                .Where(p => p.race == actor.def).ToArray();
            if (profiles.Length != 1) return false;
            var p1 = profiles[0];
            return p1.allowGround && p1.allowLowFlight && !p1.allowHighFlight && !p1.allowJump &&
                p1.collisionWidth == 1 && p1.collisionLength == 1 && !p1.ConfigErrors().Any();
        }

        // Deliberately conservative landing cells for the first 1x1 trial.
        private static bool LandingCell(IntVec3 cell, Map map, Pawn actor)
        {
            return map != null && cell.InBounds(map) && cell.Standable(map) &&
                !cell.GetThingList(map).Any(t => (t is Pawn && t != actor) ||
                    t.def.category == ThingCategory.Building);
        }

        private static void Reject(string reason)
        {
            Messages.Message("MSKF low flight: " + reason, MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction("MSKF", "Spawn player low-flight test creature", actionType = DebugActionType.ToolMap,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Spawn()
        {
            if (!Prefs.DevMode) return;
            var map = Find.CurrentMap;
            var cell = UI.MouseCell();
            if (!ModsConfig.BiotechActive || !IndependentPlayerControl.IsReady)
            { Reject("Biotech and independent player control required for player spawn; use native debug spawn otherwise."); return; }
            if (!LandingCell(cell, map, null)) { Reject("Choose an empty standable cell."); return; }
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(RaceName);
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
            { Reject("Select a standing 1x1 low-flight test creature."); return; }
            if (actor.flight.Flying || !actor.flight.CanFlyNow)
            { Reject("Wait until the current flight and cooldown have finished."); return; }
            var destination = UI.MouseCell();
            if (destination == actor.Position || !LandingCell(destination, map, actor) ||
                Math.Abs(destination.x - actor.Position.x) > MaxOrderDistance ||
                Math.Abs(destination.z - actor.Position.z) > MaxOrderDistance)
            { Reject("Choose a different empty ground cell within 20 cells."); return; }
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
            if (!LandingCell(actor.Position, actor.Map, actor))
            { Reject("Current cell is not safe for landing; let the flight finish."); return; }
            actor.flight.ForceLand();
            actor.jobs.EndCurrentJob(JobCondition.InterruptForced);
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return Eligible(pawn) && LandingCell(job.targetA.Cell, pawn.Map, pawn) &&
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
            AddFinishAction(condition =>
            {
                if (condition != JobCondition.Succeeded || !Eligible(pawn)) return;
                if (LandingCell(pawn.Position, pawn.Map, pawn))
                {
                    pawn.flight.ForceLand();
                    Log.Message("[MSKF] Low-flight job arrived; native landing requested for " + pawn.ThingID);
                }
                else Log.Warning("[MSKF] Low-flight destination changed. Native interruption/landing rules apply.");
            });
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
        }
    }
}
