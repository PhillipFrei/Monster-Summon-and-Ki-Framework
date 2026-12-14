using System;
using System.Collections.Generic;

namespace MSKF
{
    // Node = cell * 4 + facing. Turn in place or translate without turning.
    // The caller validates swept cells; no mutation of native path grids.
    public static class OrientedFootprintSearch
    {
        public static int Node(int cell,int facing)=>cell*4+facing;
        public static int Cell(int node)=>node/4;
        public static int Facing(int node)=>node%4;
        private static readonly int[] Dx={0,1,0,-1,1,1,-1,-1};
        private static readonly int[] Dz={1,0,-1,0,1,-1,-1,1};
        public static FootprintPathSearch.Status Find(int width,int height,int start,
            Func<int,bool> goal,Func<int,int,bool> step,int budget,out List<int> path,int goalCell=-1)
        {
            path=new List<int>();
            if(width<=0||height<=0||(long)width*height>int.MaxValue/4||start<0||
                start>=(long)width*height*4||goal==null||step==null)
                return FootprintPathSearch.Status.NoPath;
            int Heuristic(int n)
            {
                if(goalCell<0)return 0;
                int a=Cell(n),x=Math.Abs(a%width-goalCell%width),z=Math.Abs(a/width-goalCell/width);
                return 10*Math.Max(x,z)+4*Math.Min(x,z);
            }
            var open=new PriorityQueue<(int node,long cost),(long score,long sequence)>();
            var costs=new Dictionary<int,long>{{start,0}};
            var parents=new Dictionary<int,int>();
            long sequence=0;
            open.Enqueue((start,0),(Heuristic(start),sequence++));
            int expanded=0;
            while(open.Count>0)
            {
                var current=open.Dequeue();
                if(costs[current.node]!=current.cost)continue;
                if(goal(current.node))
                {
                    for(int n=current.node;n!=start;n=parents[n])path.Add(n);
                    path.Reverse();return FootprintPathSearch.Status.Found;
                }
                if(expanded++>=budget)return FootprintPathSearch.Status.BudgetExceeded;
                int cell=Cell(current.node),face=Facing(current.node),x=cell%width,z=cell/width;
                void Offer(int next,int increment)
                {
                    long cost=current.cost+increment;
                    if(costs.TryGetValue(next,out long old)&&old<=cost||!step(current.node,next))return;
                    costs[next]=cost;parents[next]=current.node;
                    open.Enqueue((next,cost),(cost+Heuristic(next),sequence++));
                }
                Offer(Node(cell,(face+1)%4),8);
                Offer(Node(cell,(face+3)%4),8);
                for(int d=0;d<8;d++)
                {
                    int nx=x+Dx[d],nz=z+Dz[d];
                    if(nx>=0&&nx<width&&nz>=0&&nz<height)Offer(Node(nz*width+nx,face),d<4?10:14);
                }
            }
            return FootprintPathSearch.Status.NoPath;
        }
    }
}
