using System;
using System.Collections.Generic;
using LudeonTK;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Experimental explicit debug job, not a patch of native path requests.
    public sealed class FootprintPathJob : JobDriver
    {
        private List<int> route;
        private int index;
        private IntVec3 expected;
        private bool travelling;
        private int failures;
        private int retryAt;
        private int deadline, startedAt, totalFailures, expectedFacing;
        private bool started;
        private const int SearchBudget = 12000;
        private const int MaxFailures = 3;

        [DebugAction("MSKF", "Move via footprint-aware route", actionType = DebugActionType.ToolMap,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Order()
        {
            var pawn = Find.Selector.SingleSelectedThing as Pawn;
            var state = Find.CurrentMap?.GetComponent<FootprintCollision>();
            if (pawn == null || state == null || !state.DebugActive || pawn.Map != Find.CurrentMap ||
                state.RadiusFor(pawn) == 0 || pawn.jobs == null)
            {
                Log.Warning("[MSKF] Enable footprint collision and select an eligible standing creature.");
                return;
            }
            if (!PartAbilityGate.Allows(pawn,"groundMove")) return;
            var pnt = UI.MouseMapPosition();
            var target = new IntVec3(Mathf.FloorToInt(pnt.x), 0, Mathf.FloorToInt(pnt.z));
            if (!target.InBounds(pawn.Map)) return;
            var def = DefDatabase<JobDef>.GetNamed("MSKF_FootprintMove");
            pawn.jobs.StartJob(JobMaker.MakeJob(def, target), JobCondition.InterruptForced);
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
            var toil = ToilMaker.MakeToil("MSKF footprint travel");
            toil.defaultCompleteMode = ToilCompleteMode.Never;
            toil.tickIntervalAction = delta => Advance();
            AddFinishAction(condition=>
            {
                travelling=false;route=null;
                CreatureMotionApi.Finished(pawn,job,condition);
            });
            yield return toil;
        }

        // The existing cell-entry gate also calls this when a dynamic blocker appears.
        public override void Notify_PatherFailed()
        {
            Invalidate("native path failed or cell-entry blocked");
        }

        private void Invalidate(string reason)
        {
            if (route == null && !travelling && retryAt > Find.TickManager.TicksGame) return;
            route = null;
            travelling = false;
            failures++; totalFailures++;
            pawn.Map?.GetComponent<CreaturePerformance>()?.Replan();
            retryAt = Find.TickManager.TicksGame + 30;
            Log.Message("[MSKF] Footprint route replan " + failures + "/" + MaxFailures + ": " + reason);
        }

        // Cell-entry guard prevents a native detour from departing from a planned edge.
        internal bool HasPlannedFacing => route!=null;
        internal IEnumerable<IntVec3> PreviewRoute()
        {
            if(route==null||pawn.Map==null)yield break;
            bool oriented=pawn.Map.GetComponent<FootprintCollision>()?.NeedsFacing(pawn)==true;
            for(int i=index;i<route.Count;i++)
                yield return FootprintNavigation.Cell(route[i],pawn.Map.Size.x,oriented);
        }

        internal bool PermitsStep(IntVec3 next) => travelling && next == expected &&
            (pawn.Map?.GetComponent<FootprintCollision>()?.NeedsFacing(pawn)!=true||pawn.Rotation.AsInt==expectedFacing);

        private void Advance()
        {
            try
            {
                if(loaded)
                {
                    CreatureMotionApi.CancelLoaded(pawn,job,CreatureMotion.Move);
                    pawn.pather.StopDead();
                    EndJobWith(JobCondition.InterruptForced);
                    return;
                }
                var map = pawn.Map;
                var state = map?.GetComponent<FootprintCollision>();
                if (state == null || !state.Active || state.RadiusFor(pawn) == 0)
                { pawn.pather.StopDead(); EndJobWith(JobCondition.InterruptForced); return; }
                if (!PlayerFootprintOrders.AllowsJob(pawn, job, state) || !PlayerFootprintOrders.AllowsPart(pawn, job, "groundMove"))
                { pawn.pather.StopDead(); EndJobWith(JobCondition.Incompletable); return; }
                int now = Find.TickManager.TicksGame;
                if(!started){started=true;startedAt=now;CreatureMotionApi.Running(pawn,job,CreatureMotion.Move);}
                bool oriented=state.NeedsFacing(pawn);
                if (failures >= MaxFailures || totalFailures>=12 || now-startedAt>30000)
                { pawn.pather.StopDead(); Log.Message("[MSKF] Footprint route stopped: retry/time limit."); EndJobWith(JobCondition.Incompletable); return; }
                if (now < retryAt) return;
                var goal = job.targetA.Cell;
                if (!goal.InBounds(map))
                { EndJobWith(JobCondition.Incompletable); return; }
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
                        if(!pawn.pather.Moving||now>=deadline)
                        {
                            pawn.pather.StopDead();
                            Invalidate("route changed");
                        }
                        return;
                    }
                }
                if (!state.CanOccupyAny(pawn, goal))
                { Invalidate("destination blocked"); return; }
                if (pawn.Position == goal && state.CanOccupy(pawn,goal))
                { Log.Message("[MSKF] Footprint route arrived: " + goal); EndJobWith(JobCondition.Succeeded); return; }
                int width = map.Size.x;
                if (route == null)
                {
                    var status = FootprintNavigation.Find(pawn,state,(cell,goalFacing)=>cell==goal&&state.CanOccupy(pawn,cell,goalFacing),
                        SearchBudget,false,out route,goal);
                    if(status==FootprintPathSearch.Status.Deferred)
                    {
                        route=null;
                        retryAt=now+PathAdmission.Delay(pawn.thingIDNumber);
                        return;
                    }
                    if (status != FootprintPathSearch.Status.Found)
                    {
                        route = null;
                        if(status==FootprintPathSearch.Status.BudgetExceeded)
                        {Log.Message("[MSKF] Footprint route refused: " + status);EndJobWith(JobCondition.Incompletable);}
                        else Invalidate("no route");
                        return;
                    }
                    index = 0;
                    Log.Message("[MSKF] Footprint route planned: " + route.Count + " steps to " + goal);
                }
                if (index >= route.Count)
                { Invalidate("route exhausted"); return; }
                var next = FootprintNavigation.Cell(route[index],width,oriented);
                int face=FootprintNavigation.Facing(route[index],pawn,oriented);
                if(oriented&&next==pawn.Position)
                {
                    if(pawn.stances.FullBodyBusy)return;
                    pawn.pather.StopDead();
                    if(!state.TryTurn(pawn,face)){Invalidate("turn blocked");return;}
                    index++;return;
                }
                if (face!=pawn.Rotation.AsInt||Math.Abs(next.x - pawn.Position.x) > 1 || Math.Abs(next.z - pawn.Position.z) > 1 ||
                    !state.CanStep(pawn, pawn.Position, next))
                { Invalidate("next footprint changed"); return; }
                if (pawn.stances.FullBodyBusy) return;
                expected = next;
                expectedFacing=face;
                travelling = true;
                deadline = now + 600;
                if(!FootprintNavigation.Begin(pawn,route,index,width,oriented))
                {
                    pawn.pather.StopDead();
                    Invalidate("native path refused");
                }
            }
            catch (Exception ex)
            {
                pawn.pather.StopDead(); Log.Error("[MSKF] Footprint route aborted: " + ex);
                EndJobWith(JobCondition.Errored);
            }
        }

        private static IntVec3 Cell(int index, int width) => new IntVec3(index % width, 0, index / width);
    }
}
