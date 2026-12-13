using System;
using System.Collections.Generic;
using HarmonyLib;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Native 1.7 consumes reversed nodes with Peek(1), starting on the current cell.
    // Keep the native tick, walking cost, door handling and entry notifications.
    internal static class PlannedWalk
    {
        private static readonly Action<Pawn_PathFollower> setup =
            (Action<Pawn_PathFollower>)Delegate.CreateDelegate(typeof(Action<Pawn_PathFollower>),
                AccessTools.DeclaredMethod(typeof(Pawn_PathFollower),"SetupMoveIntoNextCell",Type.EmptyTypes));

        internal static bool Begin(Pawn pawn,List<int> path,int width)
        {
            if(path==null||path.Count==0)return false;
            var follower=pawn.pather;
            var nodes=new PawnPath();
            for(int i=path.Count-1;i>=0;i--)
                nodes.AddNode(new IntVec3(path[i]%width,0,path[i]/width));
            nodes.AddNode(pawn.Position);
            while(nodes.BacktrackNode()){}
            if(nodes.NodesLeftCount!=path.Count+1||nodes.FirstNode!=pawn.Position)return false;
            follower.StopDead();
            follower.StartPath(nodes.LastNode,PathEndMode.OnCell);
            if(!follower.Moving)return false;
            follower.DisposeAndClearCurPathRequest();
            follower.DisposeAndClearCurPath();
            follower.curPath=nodes;
            follower.curPathJobIsStale=false;
            setup(follower);
            return follower.Moving;
        }
    }
}
