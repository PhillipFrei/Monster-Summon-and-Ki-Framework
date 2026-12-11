using System;

namespace MSKF
{
    // Ground footprint adjacency, not damage-zone geometry. Non-overlapping square grids.
    public static class MeleeReachMath
    {
        public static bool Touching(int ax, int az, int ar, int bx, int bz, int br)
        {
            if (ar < 0 || br < 0 || ar > 4 || br > 4) return false;
            long dx = Math.Abs((long)ax - bx), dz = Math.Abs((long)az - bz);
            long span = ar + br;
            return Math.Max(dx, dz) == span + 1;
        }

        // Test actual neighboring footprint cells, rejecting blocked endpoints and diagonal corners.
        // Prefer cardinal contact before diagonal, with deterministic coordinate ordering.
        public static bool TryContact(int ax, int az, int ar, int bx, int bz, int br,
            Func<int,int,bool> clear, out int sx, out int sz, out int tx, out int tz)
        {
            sx = sz = tx = tz = 0;
            if (clear == null || !Touching(ax, az, ar, bx, bz, br)) return false;
            for (int diagonal = 0; diagonal <= 1; diagonal++)
                for (int x = ax-ar; x <= ax+ar; x++)
                    for (int z = az-ar; z <= az+ar; z++)
                        for (int dx = -1; dx <= 1; dx++)
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                if (dx == 0 && dz == 0 || ((dx != 0 && dz != 0) ? 1 : 0) != diagonal)
                                    continue;
                                int nx = x + dx, nz = z + dz;
                                if (!FootprintMath.Contains(bx,bz,nx,nz,br) ||
                                    !clear(x,z) || !clear(nx,nz)) continue;
                                if (diagonal != 0 && (!clear(nx,z) || !clear(x,nz))) continue;
                                sx=x; sz=z; tx=nx; tz=nz; return true;
                            }
            return false;
        }
    }
}
