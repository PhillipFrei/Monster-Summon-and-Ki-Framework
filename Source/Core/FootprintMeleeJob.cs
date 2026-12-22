using System;
using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Explicit one-strike debug job. A bounded multi-goal search approaches a legal contact ring.
    public sealed class FootprintMeleeJob : JobDriver
    {
        private List<int> route;
        private IntVec3 targetAt, expected;
        private int index, failures, retryAt, deadline, startedAt, attackCount;
        private bool travelling, submitted, started;
        private const int Budget = 12000;
        private Pawn Victim => job.targetA.Thing as Pawn;
        private FootprintCollision Gate => pawn.Map?.GetComponent<FootprintCollision>();

        [DebugAction("MSKF", "Melee attack selected pawn at footprint", actionType = DebugActionType.ToolMap,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Order()
        {
            var actor = Find.Selector.SingleSelectedThing as Pawn;
            var map = Find.CurrentMap;
            var gate = map?.GetComponent<FootprintCollision>();
            if (actor == null || !actor.Spawned || actor.Map != map || actor.Dead || actor.Downed ||
                gate == null || !gate.Active)
            { Log.Warning("[MSKF] Enable footprint collision and select a standing attacker."); return; }
            if (actor.jobs == null || actor.meleeVerbs == null || !actor.kindDef.canMeleeAttack)
            { Log.Warning("[MSKF] Selected pawn cannot use native melee attacks."); return; }
            if (!PartAbilityGate.Allows(actor, "melee")) return;
            var pnt = UI.MouseMapPosition();
            int x = Mathf.FloorToInt(pnt.x), z = Mathf.FloorToInt(pnt.z);
            if (!new IntVec3(x, 0, z).InBounds(map)) return;
            Pawn victim = null;
            foreach (var other in map.mapPawns.AllPawnsSpawned)
            {
                if (other == actor || !other.Spawned || other.Map != map || other.Dead || other.Downed ||
                    (gate.RadiusFor(actor) == 0 && gate.RadiusFor(other) == 0)) continue;
                if (!FootprintMath.Contains(other.Position.x, other.Position.z, x, z, gate.RadiusFor(other))) continue;
                if (victim != null)
                { Log.Warning("[MSKF] Ambiguous footprint target; choose an unambiguous cell."); return; }
                victim = other;
            }
            if (victim == null)
            { Log.Warning("[MSKF] No eligible target; one participant must have an active footprint."); return; }
            try
            {
                MeleeReachHooks.Ensure();
                var def = DefDatabase<JobDef>.GetNamed("MSKF_FootprintMelee");
                pawnOrder(actor, victim, def);
            }
            catch (Exception ex) { Log.Error("[MSKF] Footprint melee order refused: " + ex); }
        }

        private static void pawnOrder(Pawn actor, Pawn victim, JobDef def)
        {
            actor.jobs.StartJob(JobMaker.MakeJob(def, victim), JobCondition.InterruptForced);
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            !UnifiedOrder || GroundMeleeCombat.Pair(pawn,Victim);
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref route,"mskfMeleeRoute",LookMode.Value);
            Scribe_Values.Look(ref targetAt,"mskfMeleeTargetAt",IntVec3.Invalid);
            Scribe_Values.Look(ref expected,"mskfMeleeExpected",IntVec3.Invalid);
            Scribe_Values.Look(ref index,"mskfMeleeIndex",0);
            Scribe_Values.Look(ref failures,"mskfMeleeFailures",0);
            Scribe_Values.Look(ref retryAt,"mskfMeleeRetryAt",0);
            Scribe_Values.Look(ref deadline,"mskfMeleeStepDeadline",0);
            Scribe_Values.Look(ref startedAt,"mskfMeleeStartedAt",0);
            Scribe_Values.Look(ref attackCount,"mskfMeleeAttackCount",0);
            Scribe_Values.Look(ref travelling,"mskfMeleeTravelling",false);
            Scribe_Values.Look(ref submitted,"mskfMeleeSubmitted",false);
            Scribe_Values.Look(ref started,"mskfMeleeStarted",false);
        }
        protected override IEnumerable<Toil> MakeNewToils()
        {
            AddFinishAction(condition =>
            {
                if (AIOrder && condition != JobCondition.Succeeded) MarkAIFailure();
                if (UnifiedOrder && !PlayerOrder && (condition==JobCondition.Incompletable||condition==JobCondition.Errored))
                    MarkAIFailure();
            });
            var toil = ToilMaker.MakeToil("MSKF footprint melee");
            toil.defaultCompleteMode = ToilCompleteMode.Never;
            toil.tickIntervalAction = delta => Advance();
            yield return toil;
        }

        private bool AIOrder => FlightCombatAI.IsMeleeJob(job);
        private bool UnifiedOrder => GroundMeleeCombat.IsCombatJob(job);
        private bool PlayerOrder => job?.playerForced == true;
        internal bool AllowsMelee() => UnifiedOrder ? GroundMeleeCombat.AllowsPart(pawn,"melee") : PlayerOrder ? PlayerFootprintOrders.AllowsPart(pawn,"melee") : AIOrder ? FlightCombatAI.AllowsGround(pawn,"melee") : PartAbilityGate.Allows(pawn,"melee");
        internal bool AllowsMovement() => UnifiedOrder ? GroundMeleeCombat.AllowsPart(pawn,"groundMove") : PlayerOrder ? PlayerFootprintOrders.AllowsPart(pawn,"groundMove") : AIOrder ? FlightCombatAI.AllowsGround(pawn,"groundMove") : PartAbilityGate.Allows(pawn,"groundMove");

        internal bool Matches(Pawn target)
        {
            var gate = Gate;
            return gate != null && (UnifiedOrder ? GroundMeleeCombat.Pair(pawn,target) : PlayerOrder ? PlayerFootprintOrders.IsPlayerActor(pawn) : AIOrder ? FlightCombatAI.EligibleActor(pawn) && LowFlightCollision.IsLarge(pawn) && pawn.flight?.Flying!=true && FlightCombatAI.ValidEnemy(pawn,target) && target.flight?.Flying!=true : gate.Active) && pawn.Spawned &&
                !pawn.Dead && !pawn.Downed && target != null && target == Victim &&
                target != pawn && target.Spawned && !target.Dead && !target.Downed &&
                target.Map == pawn.Map && (!PlayerOrder || pawn.HostileTo(target)) && (gate.RadiusFor(pawn) > 0 || gate.RadiusFor(target) > 0);
        }

        internal bool Contact(IntVec3 center, out IntVec3 from, out IntVec3 to)
        {
            from = to = IntVec3.Invalid;
            var target = Victim;
            if (!Matches(target)) return false;
            var b = target.Position;
            var gate = Gate;
            if (!MeleeReachMath.TryContact(center.x, center.z, gate.RadiusFor(pawn),
                b.x, b.z, gate.RadiusFor(target),
                (x,z) => gate.ClearMeleeCell(new IntVec3(x,0,z), pawn, target),
                out int sx, out int sz, out int tx, out int tz)) return false;
            from = new IntVec3(sx,0,sz); to = new IntVec3(tx,0,tz);
            return true;
        }

        internal bool PermitsStep(IntVec3 next) => travelling && next == expected &&
            (!UnifiedOrder || GroundMeleeCombat.Pair(pawn,Victim));
        public override void Notify_PatherFailed() => Replan("native path failed or blocked");

        private void Replan(string reason)
        {
            if (route == null && !travelling && retryAt > Find.TickManager.TicksGame) return;
            route = null; travelling = false;
            failures++;
            retryAt = Find.TickManager.TicksGame + 30;
            Log.Message("[MSKF] Footprint melee replan " + failures + "/3: " + reason);
        }

        private void MarkAIFailure()
        {
            if (AIOrder) FlightCombatAI.GroundFailed(pawn);
            if (UnifiedOrder && !PlayerOrder) GroundMeleeCombat.Failed(pawn,Victim);
        }

        private void Advance()
        {
            try
            {
                var target = Victim;
                if (!Matches(target))
                { pawn.pather.StopDead(); EndJobWith(JobCondition.InterruptForced); return; }
                int now = Find.TickManager.TicksGame;
                if (!started) { started = true; startedAt = now; }
                if (failures >= 3 || now - startedAt > 7200)
                { pawn.pather.StopDead(); Log.Message("[MSKF] Footprint melee stopped: retry/time limit."); MarkAIFailure(); EndJobWith(JobCondition.Incompletable); return; }
                // A successful submission is not proof of damage. Do not start a second attack.
                if (submitted)
                {
                    if (pawn.stances.FullBodyBusy) return;
                    if (!PlayerOrder || UnifiedOrder && job.maxNumMeleeAttacks>0 && attackCount>=job.maxNumMeleeAttacks)
                    { EndJobWith(JobCondition.Succeeded); return; }
                    // Continue only native repeated strikes from live legal contact.
                    submitted=false; travelling=false; route=null; failures=0; startedAt=now;
                }
                if (UnifiedOrder && !PlayerOrder && GroundMeleeCombat.WaitingToRetry(pawn,target)) return;
                if (!AllowsMelee() ||
                    (!Contact(pawn.Position, out _, out _) && !AllowsMovement()))
                { pawn.pather.StopDead(); EndJobWith(JobCondition.Incompletable); return; }
                if (now < retryAt) return;
                if (travelling)
                {
                    if (pawn.Position == expected) { travelling = false; index++; }
                    else
                    {
                        if (target.Position != targetAt || !pawn.pather.Moving || now >= deadline)
                        { pawn.pather.StopDead(); Replan("target moved or step stopped"); }
                        return;
                    }
                }
                if (Contact(pawn.Position, out var from, out var to))
                {
                    if (pawn.stances.FullBodyBusy) return;
                    pawn.pather.StopDead();
                    // In 1.7 TryMeleeAttack discards the TryStartCastOn return and can
                    // report success even when the verb refuses the cast. Use its native
                    // verb selector and the actual cast return instead.
                    var verb = UnifiedOrder ? GroundMeleeCombat.SelectVerb(pawn,target,job) :
                        pawn.kindDef.canMeleeAttack ? pawn.meleeVerbs?.TryGetMeleeVerb(target) : null;
                    if (verb is Verb_MeleeAttack && verb.IsStillUsableBy(pawn) &&
                        verb.TryStartCastOn(target, false, true, false, false))
                    {
                        submitted = true; attackCount++;
                        Log.Message("[MSKF] Native melee submitted at footprint contact " + from + " -> " + to);
                    }
                    else Replan("native melee refused");
                    return;
                }
                if (target.Position != targetAt) route = null;
                int width = pawn.Map.Size.x;
                if (route == null)
                {
                    targetAt = target.Position;
                    int start = pawn.Position.z * width + pawn.Position.x;
                    int height = pawn.Map.Size.z;
                    var grid = Gate.BuildMeleeClearance(pawn);
                    if (grid.Length != checked(width * height))
                    { EndJobWith(JobCondition.Incompletable); return; }
                    // Select a reachable perimeter cell using Alpha.7's clearance grid.
                    // Native movement executes the individual legal steps.
                    var status = FootprintPathSearch.FindContact(width, height, start, targetAt.x,targetAt.z,
                        Gate.RadiusFor(pawn)+Gate.RadiusFor(target)+1,
                        c => grid[c] < FootprintClearance.BlockedCost && Contact(Cell(c,width),out _,out _),
                        (a,b) => FootprintClearance.CanStep(grid,width,height,a%width,a/width,b%width,b/width),
                        Budget, out route);
                    if (status != FootprintPathSearch.Status.Found)
                    { route=null; Log.Message("[MSKF] Footprint melee approach refused: " + status); MarkAIFailure(); EndJobWith(JobCondition.Incompletable); return; }
                    index=0;
                    Log.Message("[MSKF] Footprint melee approach planned: " + route.Count + " steps.");
                }
                if (index >= route.Count) { Replan("contact changed"); return; }
                var next = Cell(route[index],width);
                if (Math.Abs(next.x-pawn.Position.x)>1 || Math.Abs(next.z-pawn.Position.z)>1 ||
                    !Gate.CanStepForMelee(pawn,pawn.Position,next))
                { Replan("next step blocked"); return; }
                if (pawn.stances.FullBodyBusy) return;
                expected=next; travelling=true; deadline=now+600;
                pawn.pather.StartPath(next,PathEndMode.OnCell);
            }
            catch (Exception ex)
            {
                Log.Error("[MSKF] Footprint melee aborted: " + ex);
                MarkAIFailure();
                EndJobWith(JobCondition.Errored);
            }
        }

        private static IntVec3 Cell(int i,int w) => new IntVec3(i%w,0,i/w);
    }
}
