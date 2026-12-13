using System;
using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Debug orders remain one-strike; drafted player orders repeat native attacks until the target is downed or the job ends.
    public sealed class FootprintMeleeJob : JobDriver
    {
        private List<int> route;
        private IntVec3 targetAt, expected;
        private int index, failures, retryAt, deadline, startedAt, nextAttackAt;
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
                gate == null || !gate.DebugActive)
            { Log.Warning("[MSKF] Enable footprint collision and select a standing attacker."); return; }
            if (!PartAbilityGate.Allows(actor,"melee")) return;
            var pnt = UI.MouseMapPosition();
            int x = Mathf.FloorToInt(pnt.x), z = Mathf.FloorToInt(pnt.z);
            Pawn victim = null;
            foreach (var other in map.mapPawns.AllPawnsSpawned)
            {
                if (other == actor || other.Dead || other.Downed ||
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

        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            var toil = ToilMaker.MakeToil("MSKF footprint melee");
            toil.defaultCompleteMode = ToilCompleteMode.Never;
            toil.tickIntervalAction = delta => Advance();
            yield return toil;
        }

        internal bool Matches(Pawn target)
        {
            var gate = Gate;
            return gate != null && gate.Active && PlayerFootprintOrders.AllowsJob(pawn, job, gate) && pawn.Spawned &&
                !pawn.Dead && !pawn.Downed && target != null && target == Victim &&
                target != pawn && target.Spawned && !target.Dead && !target.Downed &&
                target.Map == pawn.Map && (!job.playerForced || pawn.HostileTo(target)) &&
                (gate.RadiusFor(pawn) > 0 || gate.RadiusFor(target) > 0);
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

        internal bool PermitsStep(IntVec3 next) => travelling && next == expected;
        public override void Notify_PatherFailed() => Replan("native path failed or blocked");

        private void Replan(string reason)
        {
            if (route == null && !travelling && retryAt > Find.TickManager.TicksGame) return;
            route = null; travelling = false;
            failures++;
            retryAt = Find.TickManager.TicksGame + 30;
            Log.Message("[MSKF] Footprint melee replan " + failures + "/3: " + reason);
        }

        private void Advance()
        {
            try
            {
                var target = Victim;
                if (!Matches(target))
                {
                    pawn.pather.StopDead();
                    EndJobWith(target != null && (target.Dead || target.Downed) ? JobCondition.Succeeded : JobCondition.InterruptForced);
                    return;
                }
                if (!PlayerFootprintOrders.AllowsPart(pawn,job,"melee"))
                { pawn.pather.StopDead(); EndJobWith(JobCondition.Incompletable); return; }
                int now = Find.TickManager.TicksGame;
                if (!started) { started = true; startedAt = now; }
                if (failures >= 3 || now - startedAt > 7200)
                { Log.Message("[MSKF] Footprint melee stopped: retry/time limit."); EndJobWith(JobCondition.Incompletable); return; }
                // Respect the native stance and verb cooldown; repeat only explicit player attacks.
                if (submitted)
                {
                    if (pawn.stances.FullBodyBusy || now < nextAttackAt) return;
                    if (!job.playerForced) { EndJobWith(JobCondition.Succeeded); return; }
                    submitted = false;
                    route = null;
                }
                if (!PlayerFootprintOrders.AllowsPart(pawn,job,"groundMove") && (travelling || !Contact(pawn.Position,out _,out _)))
                { pawn.pather.StopDead(); EndJobWith(JobCondition.Incompletable); return; }
                if (now < retryAt) return;
                if (travelling)
                {
                    if (pawn.Position==expected)
                    {
                        failures=0;
                        index++;
                        deadline=now+600;
                        if(index==route.Count) travelling=false;
                        else expected=Cell(route[index],pawn.Map.Size.x);
                    }
                    if(travelling)
                    {
                        if(!pawn.pather.Moving||now>=deadline||target.Position!=targetAt)
                        {
                            pawn.pather.StopDead();
                            Replan("route changed");
                        }
                        return;
                    }
                }
                if (Contact(pawn.Position, out var from, out var to))
                {
                    if (pawn.stances.FullBodyBusy || now < nextAttackAt) return;
                    pawn.pather.StopDead();
                    if (pawn.meleeVerbs.TryMeleeAttack(target))
                    {
                        submitted = true;
                        nextAttackAt = now + 30;
                        failures = 0;
                        startedAt = now;
                        Log.Message("[MSKF] Native melee submitted at footprint contact " + from + " -> " + to);
                    }
                    else if (job.playerForced) nextAttackAt = now + 30;
                    else Replan("native melee refused");
                    return;
                }
                if (target.Position != targetAt) route = null;
                int width = pawn.Map.Size.x;
                if (route == null)
                {
                    targetAt = target.Position;
                    int start = pawn.Position.z * width + pawn.Position.x;
                    var status = FootprintPathSearch.FindAny(width, pawn.Map.Size.z, start,
                        c => Contact(Cell(c,width),out _,out _),
                        (a,b) => Gate.CanStepForMelee(pawn,Cell(a,width),Cell(b,width)), Budget, out route);
                    if (status != FootprintPathSearch.Status.Found)
                    { route=null; Log.Message("[MSKF] Footprint melee approach refused: " + status); EndJobWith(JobCondition.Incompletable); return; }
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
                if(!PlannedWalk.Begin(pawn,route,width))
                {
                    pawn.pather.StopDead();
                    Replan("native path refused");
                }
            }
            catch (Exception ex)
            {
                pawn.pather.StopDead(); Log.Error("[MSKF] Footprint melee aborted: " + ex);
                EndJobWith(JobCondition.Errored);
            }
        }

        private static IntVec3 Cell(int i,int w) => new IntVec3(i%w,0,i/w);
    }
}
