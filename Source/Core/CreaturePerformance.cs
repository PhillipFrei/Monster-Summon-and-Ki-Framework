using System;
using System.Diagnostics;
using System.Linq;
using LudeonTK;
using Verse;

namespace MSKF
{
    // Dev-only explicit measurement window. Wall clock and Unity updates are
    // observed, not extrapolated from pure geometry benchmarks.
    public sealed class CreaturePerformance : MapComponent
    {
        internal readonly PathAdmission Admission=new PathAdmission();
        private Stopwatch clock;
        private int startTick,frames,creaturesStart;
        private long searches,deferred,found,noPath,budget,replans,blocks,registry;
        private double searchMs,peakMs;
        internal bool Measuring=>clock!=null;
        public CreaturePerformance(Map map):base(map){}
        internal bool Acquire(int tick)
        {
            bool ok=Admission.TryAcquire(tick);
            if(!ok&&Measuring)deferred++;
            return ok;
        }
        internal void Search(FootprintPathSearch.Status status,double ms)
        {
            if(!Measuring)return;
            searches++;searchMs+=ms;peakMs=Math.Max(peakMs,ms);
            if(status==FootprintPathSearch.Status.Found)found++;
            else if(status==FootprintPathSearch.Status.BudgetExceeded)budget++;
            else noPath++;
        }
        internal void Replan(){if(Measuring)replans++;}
        internal void Block(){if(Measuring)blocks++;}
        internal void Registry(){if(Measuring)registry++;}
        private int Count()=>map.mapPawns.AllPawnsSpawned.Count(p=>p is ActivePawn);
        [DebugAction("MSKF","Performance: start measurement",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void StartSelected()
        {
            if(!Prefs.DevMode||Find.CurrentMap==null)return;
            var state=Find.CurrentMap.GetComponent<CreaturePerformance>();
            if(state==null||state.Measuring)return;
            state.startTick=Find.TickManager.TicksGame;state.frames=0;state.creaturesStart=state.Count();
            state.searches=state.deferred=state.found=state.noPath=state.budget=state.replans=state.blocks=state.registry=0;
            state.searchMs=state.peakMs=0;state.clock=Stopwatch.StartNew();
            Log.Message("[MSKF] PERF start map="+Find.CurrentMap.uniqueID+" creatures="+state.creaturesStart+" speed="+Find.TickManager.CurTimeSpeed);
        }
        [DebugAction("MSKF","Performance: stop and log",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void StopSelected()
        {
            if(Prefs.DevMode)Find.CurrentMap?.GetComponent<CreaturePerformance>()?.Stop("user");
        }
        private void Stop(string reason)
        {
            if(!Measuring)return;
            double seconds=Math.Max(.001,clock.Elapsed.TotalSeconds);
            clock.Stop();clock=null;
            long ticks=(long)Find.TickManager.TicksGame-startTick;
            Log.Message(FormattableString.Invariant($"[MSKF] PERF {reason} map={map.uniqueID} creatures={creaturesStart}->{Count()} seconds={seconds:F2} ticks={ticks} observedTPS={ticks/seconds:F2} updateFPS={frames/seconds:F2} searches={searches} deferred={deferred} found={found} noPath={noPath} budget={budget} replans={replans} entryBlocks={blocks} registryRefresh={registry} searchMs={searchMs:F2} meanMs={searchMs/Math.Max(1,searches):F2} peakMs={peakMs:F2} speed={Find.TickManager.CurTimeSpeed}"));
        }
        public override void MapComponentUpdate()
        {
            if(!Measuring)return;
            if(!Prefs.DevMode||Find.CurrentMap!=map){Stop("measurement interrupted: map/dev mode changed");return;}
            frames++;
            if(clock.Elapsed.TotalSeconds>=120)Stop("120 second sample limit");
        }
        public override void MapComponentTick()
        {
            if(Measuring&&clock.Elapsed.TotalSeconds>=120)Stop("120 second sample limit");
        }
    }
}
