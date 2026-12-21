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

// Alpha.8: run together with all deferred geometry checks on explicit request.
checks = 0;
var directions = new (float x, float z)[] { (0, 1), (1, 0), (0, -1), (-1, 0) };
for (int r = 0; r < 4; r++)
{
    var front = directions[r];
    var rear = directions[(r + 2) % 4];
    var left = directions[(r + 3) % 4];
    var right = directions[(r + 1) % 4];
    Check(DirectionalCombatMath.FromSource(front.x, front.z, r) == AttackSector.Front, "front rotation " + r);
    Check(DirectionalCombatMath.FromSource(rear.x, rear.z, r) == AttackSector.Rear, "rear rotation " + r);
    Check(DirectionalCombatMath.FromSource(left.x, left.z, r) == AttackSector.Side, "left rotation " + r);
    Check(DirectionalCombatMath.FromSource(right.x, right.z, r) == AttackSector.Side, "right rotation " + r);
    Check(DirectionalCombatMath.FromSource(front.x + right.x, front.z + right.z, r) == AttackSector.Front, "front boundary " + r);
    Check(DirectionalCombatMath.FromSource(rear.x + left.x, rear.z + left.z, r) == AttackSector.Rear, "rear boundary " + r);
    Check(DirectionalCombatMath.FromSource(front.x + 2 * right.x, front.z + 2 * right.z, r) == AttackSector.Side, "near side " + r);
}
Check(DirectionalCombatMath.FromSource(0, 0, 0) == AttackSector.Unknown, "same cell");
Check(DirectionalCombatMath.FromSource(1, 1, 4) == AttackSector.Unknown, "invalid rotation");
Check(DirectionalCombatMath.FromSource(float.NaN, 1, 0) == AttackSector.Unknown, "NaN");
Check(DirectionalCombatMath.FromSource(float.PositiveInfinity, 1, 0) == AttackSector.Unknown, "infinite");
Check(DirectionalCombatMath.Factor(AttackSector.Front, 1.25f, 1.15f, .60f) == 1.25f, "front factor");
Check(DirectionalCombatMath.Factor(AttackSector.Side, 1.25f, 1.15f, .60f) == 1.15f, "side factor");
Check(DirectionalCombatMath.Factor(AttackSector.Rear, 1.25f, 1.15f, .60f) == .60f, "rear factor");
Check(DirectionalCombatMath.Factor(AttackSector.Unknown, 1.25f, 1.15f, .60f) == 1f, "unknown factor");
Check(!DirectionalCombatMath.ValidFactor(0f) && !DirectionalCombatMath.ValidFactor(float.NaN) &&
    !DirectionalCombatMath.ValidFactor(11f) && DirectionalCombatMath.ValidFactor(.05f) &&
    DirectionalCombatMath.ValidFactor(10f), "factor bounds");
Console.WriteLine($"Directional combat: {checks}/{checks} checks passed (pure geometry and multipliers).");

// Deferred Alpha.8.1 perimeter and route checks.
MeleeReachTests.Run();

// Deferred Alpha.9 projectile footprint and bearing policy checks.
ProjectileFootprintTests.Run();

// Deferred Alpha.10 whole-footprint blast and per-explosion dedup checks.
ExplosionFootprintTests.Run();

// Deferred Alpha.11 structural anatomy checks (not a RimWorld runtime test).
GolemAnatomyTests.Run(args.Length > 0 ? args[0] :
    System.IO.Path.Combine("Mods","MonsterSummonAndKiFrameworkTestCreatures","1.7","Defs"));

// Deferred Alpha.12 native part rule policy and profile checks.
PartAbilityTests.Run(args.Length > 0 ? args[0] :
    System.IO.Path.Combine("Mods","MonsterSummonAndKiFrameworkTestCreatures","1.7","Defs"));

// Deferred Alpha.13 native armor-input policy and profile checks.
ProtectionTests.Run(args.Length > 0 ? args[0] :
    System.IO.Path.Combine("Mods","MonsterSummonAndKiFrameworkTestCreatures","1.7","Defs"));

// Deferred integrated Alpha.14.7 aura policy and profile checks.
SuppressionTests.Run(args.Length > 0 ? args[0] :
    System.IO.Path.Combine("Mods","MonsterSummonAndKiFrameworkTestCreatures","1.7","Defs"));

// Deferred Alpha.15.1 flight configuration checks.
LowFlightTests.Run(args.Length > 0 ? args[0] :
    System.IO.Path.Combine("Mods","MonsterSummonAndKiFrameworkTestCreatures","1.7","Defs"));
