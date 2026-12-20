using System;
using System.Collections.Generic;
using MSKF;

FootprintMath.SelfTest();
Console.WriteLine("Footprint geometry: 16/16 checks passed.");

int checks = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new InvalidOperationException(description);
    checks++;
}
bool CanReach(ushort[] grid, int width, int height, int sx, int sz, int dx, int dz)
{
    var seen = new bool[grid.Length];
    var queue = new Queue<(int x, int z)>();
    queue.Enqueue((sx, sz));
    seen[sz * width + sx] = true;
    while (queue.Count != 0)
    {
        var (x, z) = queue.Dequeue();
        if (x == dx && z == dz) return true;
        for (int oz = -1; oz <= 1; oz++)
            for (int ox = -1; ox <= 1; ox++)
            {
                int xx = x + ox, zz = z + oz;
                if (!FootprintClearance.CanStep(grid, width, height, x, z, xx, zz)) continue;
                int index = zz * width + xx;
                if (seen[index]) continue;
                seen[index] = true;
                queue.Enqueue((xx, zz));
            }
    }
    return false;
}
bool Free(ushort[] grid, int w, int x, int z) => grid[z * w + x] == 0;
const int W = 31, H = 31;
for (int radius = 1; radius <= 4; radius++)
{
    int size = 2 * radius + 1;
    var obstacles = new bool[W * H];
    var grid = FootprintClearance.Build(obstacles, W, H, radius);
    Check(Free(grid, W, radius, radius), $"{size}: edge-valid center");
    Check(!Free(grid, W, radius - 1, radius), $"{size}: left map edge");
    Check(!Free(grid, W, W - radius, H - 1 - radius), $"{size}: right map edge");

    // Solid dividing wall with a too-narrow opening and a second wide detour.
    int wall = W / 2;
    for (int z = 0; z < H; z++) obstacles[z * W + wall] = true;
    int narrow = 6, wide = 21;
    for (int z = narrow - radius; z < narrow + radius; z++) obstacles[z * W + wall] = false;
    grid = FootprintClearance.Build(obstacles, W, H, radius);
    Check(!Free(grid, W, wall, narrow), $"{size}: {size - 1}-cell opening blocked");
    Check(!CanReach(grid, W, H, 5, narrow, 25, narrow), $"{size}: no route through narrow wall");
    for (int z = wide - radius; z <= wide + radius; z++) obstacles[z * W + wall] = false;
    grid = FootprintClearance.Build(obstacles, W, H, radius);
    Check(Free(grid, W, wall, wide), $"{size}: exact-width opening");
    Check(CanReach(grid, W, H, 5, narrow, 25, narrow), $"{size}: detour through wide opening");

    // A second creature occupying a larger square behaves as physical space, not just its center.
    Array.Clear(obstacles);
    FootprintClearance.MarkSquare(obstacles, W, H, 15, 15, 2);
    grid = FootprintClearance.Build(obstacles, W, H, radius);
    Check(!Free(grid, W, 15 + 2 + radius, 15), $"{size}: touching occupied cell is blocked");
    Check(Free(grid, W, 15 + 2 + radius + 1, 15), $"{size}: clear beside second creature");
}

// Diagonal movement needs both intermediate placements clear.
var corner = new ushort[9];
corner[1] = FootprintClearance.BlockedCost;
Check(!FootprintClearance.CanStep(corner, 3, 3, 0, 0, 1, 1), "diagonal corner blocked");
corner[1] = 0;
Check(FootprintClearance.CanStep(corner, 3, 3, 0, 0, 1, 1), "diagonal clear");

// Compare the linear-time algorithm against a direct oracle across rectangular grids.
var random = new Random(7107);
for (int trial = 0; trial < 40; trial++)
{
    int w = random.Next(3, 28), h = random.Next(3, 28), r = trial % 5;
    var obstacles = new bool[w * h];
    for (int i = 0; i < obstacles.Length; i++) obstacles[i] = random.Next(8) == 0;
    var grid = FootprintClearance.Build(obstacles, w, h, r);
    bool match = true;
    for (int z = 0; z < h; z++)
        for (int x = 0; x < w; x++)
        {
            bool expected = false;
            for (int zz = z - r; zz <= z + r; zz++)
                for (int xx = x - r; xx <= x + r; xx++)
                    if (xx < 0 || zz < 0 || xx >= w || zz >= h || obstacles[zz * w + xx])
                        expected = true;
            if ((grid[z * w + x] == FootprintClearance.BlockedCost) != expected) match = false;
        }
    Check(match, $"randomized clearance oracle {trial}");
}

Console.WriteLine($"Footprint clearance: {checks}/{checks} checks passed (geometry and route existence; no game runtime).");
