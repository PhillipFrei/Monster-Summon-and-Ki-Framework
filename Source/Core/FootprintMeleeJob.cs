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
        private int index, failures, retryAt, deadline, startedAt, nextAttackAt, totalFailures, expectedFacing, targetFacing;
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
                if (!gate.Shape(other).Contains(x,z)) continue;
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

        private bool loaded;
        public override void ExposeData()
        {
            base.ExposeData();
            if(Scribe.mode==LoadSaveMode.LoadingVars)loaded=true;
        }
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            var toil = ToilMaker.MakeToil("MSKF footprint melee");
            toil.defaultCompleteMode = ToilCompleteMode.Never;
            toil.tickIntervalAction = delta => Advance();
            AddFinishAction(condition=>
            {
                travelling=false;route=null;
                CreatureMotionApi.Finished(pawn,job,condition);
            });
            yield return toil;
        }

        // Delegated guard/auto jobs retain their hostile-only live gate.
        // Manual orders use the same faction policy at selection and contact.
        private bool ManualOrder => job.playerForced && !(pawn is ActivePawn a &&
            (a.autoMeleeJob==job.loadID||a.guardJob==job.loadID));

        internal bool Matches(Pawn target)
        {
            var gate = Gate;
            return gate != null && gate.Active && PlayerFootprintOrders.AllowsJob(pawn, job, gate) && pawn.Spawned &&
                !pawn.Dead && !pawn.Downed && target != null && target == Victim &&
                target != pawn && target.Spawned && !target.Dead && !target.Downed &&
                target.Map == pawn.Map && (!job.playerForced || CombatTargets.Attackable(pawn,target,ManualOrder)) &&
                (gate.RadiusFor(pawn) > 0 || gate.RadiusFor(target) > 0);
        }

        internal bool Contact(IntVec3 center, out IntVec3 from, out IntVec3 to)=>
            Contact(center,pawn.Rotation.AsInt,out from,out to);

        private bool Contact(IntVec3 center,int face,out IntVec3 from,out IntVec3 to)
        {
            from = to = IntVec3.Invalid;
            var target = Victim;
            if (!Matches(target)) return false;
            var gate = Gate;
            if (!gate.Shape(pawn,center,face).TryContact(gate.Shape(target),
                (x,z) => gate.ClearMeleeCell(new IntVec3(x,0,z), pawn, target),
                out int sx, out int sz, out int tx, out int tz)) return false;
            from = new IntVec3(sx,0,sz); to = new IntVec3(tx,0,tz);
            return true;
        }

        internal bool HasPlannedFacing => route!=null;
        internal IEnumerable<IntVec3> PreviewRoute()
        {
            if(route==null||pawn.Map==null)yield break;
            bool oriented=pawn.Map.GetComponent<FootprintCollision>()?.NeedsFacing(pawn)==true;
            for(int i=index;i<route.Count;i++)
                yield return FootprintNavigation.Cell(route[i],pawn.Map.Size.x,oriented);
        }

        internal bool PermitsStep(IntVec3 next) => travelling && next == expected &&
            (Gate?.NeedsFacing(pawn)!=true||pawn.Rotation.AsInt==expectedFacing);
        public override void Notify_PatherFailed() => Replan("native path failed or blocked");

        private void Replan(string reason)
        {
            if (route == null && !travelling && retryAt > Find.TickManager.TicksGame) return;
            route = null; travelling = false;
            failures++;totalFailures++;
            pawn.Map?.GetComponent<CreaturePerformance>()?.Replan();
            retryAt = Find.TickManager.TicksGame + 30;
            Log.Message("[MSKF] Footprint melee replan " + failures + "/3: " + reason);
        }

        private void Advance()
        {
            try
            {
                if(loaded)
                {
                    CreatureMotionApi.CancelLoaded(pawn,job,CreatureMotion.Melee);
                    pawn.pather.StopDead();
                    EndJobWith(JobCondition.InterruptForced);
                    return;
                }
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
                if(!started){started=true;startedAt=now;CreatureMotionApi.Running(pawn,job,CreatureMotion.Melee);}
                bool oriented=Gate.NeedsFacing(pawn);
                bool targetChanged=target.Position!=targetAt||Gate.NeedsFacing(target)&&target.Rotation.AsInt!=targetFacing;
                if (failures >= 3 || totalFailures>=12 || now - startedAt > 7200)
                { pawn.pather.StopDead(); Log.Message("[MSKF] Footprint melee stopped: retry/time limit."); EndJobWith(JobCondition.Incompletable); return; }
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
                        if(oriented){pawn.pather.StopDead();travelling=false;}
                        else if(index==route.Count) travelling=false;
                        else expected=FootprintNavigation.Cell(route[index],pawn.Map.Size.x,false);
                    }
                    if(travelling)
                    {
                        if(!pawn.pather.Moving||now>=deadline||targetChanged)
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
                    route=null;travelling=false;
                    if (pawn.meleeVerbs.TryMeleeAttack(target))
                    {
                        submitted = true;
                        nextAttackAt = now + 30;
                        failures = 0;totalFailures=0;
                        startedAt = now;
                        Log.Message("[MSKF] Native melee submitted at footprint contact " + from + " -> " + to);
                    }
                    else if (job.playerForced) nextAttackAt = now + 30;
                    else Replan("native melee refused");
                    return;
                }
                if (targetChanged) route = null;
                int width = pawn.Map.Size.x;
                if (route == null)
                {
                    targetAt = target.Position;
                    targetFacing=target.Rotation.AsInt;
                    var status = FootprintNavigation.Find(pawn,Gate,(cell,goalFacing)=>Contact(cell,goalFacing,out _,out _),
                        Budget,true,out route);
                    if(status==FootprintPathSearch.Status.Deferred)
                    {
                        route=null;
                        retryAt=now+PathAdmission.Delay(pawn.thingIDNumber);
                        return;
                    }
                    if (status != FootprintPathSearch.Status.Found)
                    {
                        route=null;
                        if(status==FootprintPathSearch.Status.BudgetExceeded)
                        {Log.Message("[MSKF] Footprint melee approach refused: " + status);EndJobWith(JobCondition.Incompletable);}
                        else Replan("no approach");
                        return;
                    }
                    index=0;
                    Log.Message("[MSKF] Footprint melee approach planned: " + route.Count + " steps.");
                }
                if (index >= route.Count) { Replan("contact changed"); return; }
                var next = FootprintNavigation.Cell(route[index],width,oriented);
                int face=FootprintNavigation.Facing(route[index],pawn,oriented);
                if(oriented&&next==pawn.Position)
                {
                    if(pawn.stances.FullBodyBusy)return;
                    pawn.pather.StopDead();
                    if(!Gate.TryTurn(pawn,face)){Replan("turn blocked");return;}
                    index++;return;
                }
                if (face!=pawn.Rotation.AsInt||Math.Abs(next.x-pawn.Position.x)>1 || Math.Abs(next.z-pawn.Position.z)>1 ||
                    !Gate.CanStepForMelee(pawn,pawn.Position,next))
                { Replan("next step blocked"); return; }
                if (pawn.stances.FullBodyBusy) return;
                expected=next;expectedFacing=face; travelling=true; deadline=now+600;
                if(!FootprintNavigation.Begin(pawn,route,index,width,oriented))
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
