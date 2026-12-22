using System;
using System.Collections.Generic;

namespace MSKF
{
    // Bounded, deterministic, scoped A*. The caller supplies the swept footprint rule.
    // No persistent map cache, no mutation of native path grids.
    public static class FootprintPathSearch
    {
        public enum Status { Found, NoPath, BudgetExceeded }
        private static readonly int[] Dx = { 0, 1, 0, -1, 1, 1, -1, -1 };
        private static readonly int[] Dz = { 1, 0, -1, 0, 1, -1, -1, 1 };
        public static Status Find(int width, int height, int start, int goal,
            Func<int, int, bool> canStep, int budget, out List<int> path)
        {
            if (width <= 0 || height <= 0 || width > int.MaxValue / height ||
                goal < 0 || goal >= width * height)
            { path = new List<int>(); return Status.NoPath; }
            return Search(width,height,start,c=>c==goal,c=>Heuristic(c,goal,width),canStep,budget,out path);
        }

        // Multi-goal Dijkstra uses the same bounded queue and deterministic ordering.
        public static Status FindAny(int width,int height,int start,Func<int,bool> isGoal,
            Func<int,int,bool> canStep,int budget,out List<int> path) =>
            Search(width,height,start,isGoal,c=>0L,canStep,budget,out path);

        // Admissible lower bound to the entire square contact ring.
        public static Status FindContact(int width,int height,int start,int targetX,int targetZ,int ring,
            Func<int,bool> isGoal,Func<int,int,bool> canStep,int budget,out List<int> path) =>
            Search(width,height,start,isGoal,c=>10L*Math.Max(0L,
                Math.Max(Math.Abs((long)c%width-targetX),Math.Abs((long)c/width-targetZ))-ring),
                canStep,budget,out path);

        private static Status Search(int width,int height,int start,Func<int,bool> isGoal,
            Func<int,long> heuristic,Func<int,int,bool> canStep,int budget,out List<int> path)
        {
            path = new List<int>();
            if (width <= 0 || height <= 0 || width > int.MaxValue / height ||
                start < 0 || start >= width * height || isGoal == null || canStep == null)
                return Status.NoPath;
            if (isGoal(start)) return Status.Found;
            var open = new PriorityQueue<(int cell, int cost), (long score, long sequence)>();
            var costs = new Dictionary<int, int>();
            var parent = new Dictionary<int, int>();
            long sequence = 0;
            costs[start] = 0;
            open.Enqueue((start, 0), (heuristic(start), sequence++));
            int expanded = 0;
            while (open.Count != 0)
            {
                var node = open.Dequeue();
                int current = node.cell;
                if (costs[current] != node.cost) continue;
                if (isGoal(current))
                {
                    for (int c = current; c != start; c = parent[c]) path.Add(c);
                    path.Reverse();
                    return Status.Found;
                }
                if (expanded++ >= budget) return Status.BudgetExceeded;
                int x = current % width, z = current / width;
                for (int d = 0; d < 8; d++)
                {
                    int nx = x + Dx[d], nz = z + Dz[d];
                    if (nx < 0 || nz < 0 || nx >= width || nz >= height) continue;
                    int next = nz * width + nx;
                    int cost = node.cost + (d < 4 ? 10 : 14);
                    if (costs.TryGetValue(next, out int previous) && previous <= cost) continue;
                    if (!canStep(current, next)) continue;
                    costs[next] = cost;
                    parent[next] = current;
                    open.Enqueue((next, cost), (cost + heuristic(next), sequence++));
                }
            }
            return Status.NoPath;
        }

        private static long Heuristic(int a, int b, int width)
        {
            long x = Math.Abs(a % width - b % width);
            long z = Math.Abs(a / width - b / width);
            return 10 * Math.Max(x, z) + 4 * Math.Min(x, z);
        }
    }
}
