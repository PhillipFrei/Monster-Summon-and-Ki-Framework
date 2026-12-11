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
            path = new List<int>();
            if (width <= 0 || height <= 0 || width > int.MaxValue / height ||
                start < 0 || goal < 0 || start >= width * height || goal >= width * height)
                return Status.NoPath;
            if (start == goal) return Status.Found;
            var open = new PriorityQueue<(int cell, int cost), (long score, long sequence)>();
            var costs = new Dictionary<int, int>();
            var parent = new Dictionary<int, int>();
            long sequence = 0;
            costs[start] = 0;
            open.Enqueue((start, 0), (Heuristic(start, goal, width), sequence++));
            int expanded = 0;
            while (open.Count != 0)
            {
                var node = open.Dequeue();
                int current = node.cell;
                if (costs[current] != node.cost) continue;
                if (current == goal)
                {
                    for (int c = goal; c != start; c = parent[c]) path.Add(c);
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
                    open.Enqueue((next, cost), (cost + Heuristic(next, goal, width), sequence++));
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
