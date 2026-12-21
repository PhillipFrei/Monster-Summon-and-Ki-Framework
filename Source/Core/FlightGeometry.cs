using System;

namespace MSKF
{
    // Pure helpers: same centered footprint as the existing ground collision.
    public static class FlightGeometry
    {
        public static bool Fits(int width, int height, int x, int z, int radius)
            => radius >= 0 && radius <= 4 && x >= radius && z >= radius &&
                (long)x + radius < width && (long)z + radius < height;

        public static bool CanStep(int x, int z, int nx, int nz, Func<int,int,bool> clear)
        {
            if (Math.Abs((long)nx - x) > 1 || Math.Abs((long)nz - z) > 1 || clear == null) return false;
            return clear(nx, nz) && (nx == x || nz == z || (clear(nx,z) && clear(x,nz)));
        }
    }
}
