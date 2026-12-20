using System;

namespace MSKF
{
    // Pure grid math. The prototype supports centered odd squares only.
    public static class FootprintMath
    {
        public static bool ValidSize(int width, int length) =>
            width == length && width >= 3 && width <= 9 && width % 2 == 1;

        public static bool Contains(int cx, int cz, int x, int z, int radius) =>
            Math.Abs((long)x - cx) <= radius && Math.Abs((long)z - cz) <= radius;

        // A whole occupied outer grid cell; center is handled by the native engine.
        public static bool OuterCellInside(int x, int z, int cx, int cz, int radius) =>
            radius >= 1 && radius <= 4 && (x != cx || z != cz) && Contains(cx, cz, x, z, radius);

        public static int Overlap(int ax, int az, int ar, int bx, int bz, int br)
        {
            long x = Math.Max(0L, Math.Min((long)ax + ar, (long)bx + br) -
                Math.Max((long)ax - ar, (long)bx - br) + 1);
            long z = Math.Max(0L, Math.Min((long)az + ar, (long)bz + br) -
                Math.Max((long)az - ar, (long)bz - br) + 1);
            return (int)(x * z);
        }

        // Permit existing overlap to be reduced, but never enlarged.
        public static bool BlocksOverlap(int x0, int z0, int x1, int z1, int r,
            int bx, int bz, int br) =>
            Overlap(x1, z1, r, bx, bz, br) > Overlap(x0, z0, r, bx, bz, br);

        public static void SelfTest()
        {
            int count = 0;
            void Check(bool value) { if (!value) throw new InvalidOperationException("Footprint test " + (count + 1)); count++; }
            Check(ValidSize(3, 3));
            Check(ValidSize(9, 9));
            Check(!ValidSize(2, 2));
            Check(!ValidSize(3, 5));
            Check(!ValidSize(11, 11));
            Check(Contains(5, 5, 4, 4, 1));
            Check(!Contains(5, 5, 3, 5, 1));
            Check(Overlap(0, 0, 1, 0, 0, 1) == 9);
            Check(Overlap(0, 0, 1, 1, 0, 1) == 6);
            Check(Overlap(0, 0, 1, 1, 1, 1) == 4);
            Check(Overlap(0, 0, 1, 3, 0, 1) == 0);
            Check(BlocksOverlap(0, 0, 1, 0, 1, 3, 0, 1));
            Check(!BlocksOverlap(1, 0, 0, 0, 1, 3, 0, 1));
            Check(BlocksOverlap(3, 0, 1, 0, 0, 0, 0, 1));
            Check(!BlocksOverlap(1, 0, 2, 0, 0, 0, 0, 1));
            Check(BlocksOverlap(0, 0, 1, 1, 1, 2, 2, 0));
        }
    }
}
