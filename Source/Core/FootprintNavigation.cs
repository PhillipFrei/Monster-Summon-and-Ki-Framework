using System;
using System.Collections.Generic;
using System.Diagnostics;
using Verse;

namespace MSKF
{
    // Odd squares keep the native multi-cell path handoff. Asymmetric bodies use
    // orientation-state nodes and submit one checked native walking edge at a time.
    internal static class FootprintNavigation
    {
        internal static IntVec3 Cell(int node,int width,bool oriented)
        {
            int c=oriented?OrientedFootprintSearch.Cell(node):node;
            return new IntVec3(c%width,0,c/width);
        }
        internal static int Facing(int node,Pawn p,bool oriented)=>
            oriented?OrientedFootprintSearch.Facing(node):p.Rotation.AsInt;
        internal static FootprintPathSearch.Status Find(Pawn p,FootprintCollision state,
            Func<IntVec3,int,bool> goal,int budget,bool melee,out List<int> route,IntVec3? exact=null)
        {
            var perf=p.Map.GetComponent<CreaturePerformance>();
            if(perf!=null&&!perf.Acquire(Verse.Find.TickManager.TicksGame))
            {route=null;return FootprintPathSearch.Status.Deferred;}
            long startTime=perf?.Measuring==true?Stopwatch.GetTimestamp():0;
            var status=FindCore(p,state,goal,budget,melee,out route,exact);
            if(startTime!=0)perf.Search(status,(Stopwatch.GetTimestamp()-startTime)*1000.0/Stopwatch.Frequency);
            return status;
        }

        private static FootprintPathSearch.Status FindCore(Pawn p,FootprintCollision state,
            Func<IntVec3,int,bool> goal,int budget,bool melee,out List<int> route,IntVec3? exact)
        {
            int w=p.Map.Size.x,h=p.Map.Size.z;
            int start=p.Position.z*w+p.Position.x;
            bool oriented=state.NeedsFacing(p);
            bool Step(IntVec3 a,IntVec3 b,int face)=>melee?state.CanStepForMelee(p,a,b,face):state.CanStep(p,a,b,face);
            if(!oriented)
            {
                if(exact.HasValue)
                    return FootprintPathSearch.Find(w,h,start,exact.Value.z*w+exact.Value.x,
                        (a,b)=>Step(Cell(a,w,false),Cell(b,w,false),p.Rotation.AsInt),budget,out route);
                return FootprintPathSearch.FindAny(w,h,start,c=>goal(Cell(c,w,false),p.Rotation.AsInt),
                    (a,b)=>Step(Cell(a,w,false),Cell(b,w,false),p.Rotation.AsInt),budget,out route);
            }
            int facing=p.Rotation.AsInt;
            if(facing<0||facing>3){route=new List<int>();return FootprintPathSearch.Status.NoPath;}
            return OrientedFootprintSearch.Find(w,h,OrientedFootprintSearch.Node(start,facing),
                node=>goal(Cell(node,w,true),OrientedFootprintSearch.Facing(node)),
                (a,b)=>
                {
                    var from=Cell(a,w,true);var to=Cell(b,w,true);
                    int oldFace=OrientedFootprintSearch.Facing(a),newFace=OrientedFootprintSearch.Facing(b);
                    return from==to?state.CanTurn(p,from,oldFace,newFace):
                        oldFace==newFace&&Step(from,to,oldFace);
                },budget,out route,exact.HasValue?exact.Value.z*w+exact.Value.x:-1);
        }

        internal static bool Begin(Pawn p,List<int> route,int index,int width,bool oriented)
        {
            if(oriented)
                return PlannedWalk.Begin(p,new List<int>{OrientedFootprintSearch.Cell(route[index])},width);
            // On a restart the route's consumed prefix must not be reinserted.
            return PlannedWalk.Begin(p,index==0?route:route.GetRange(index,route.Count-index),width);
        }
    }
}
