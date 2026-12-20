using System;

namespace MSKF
{
    // Pure grid geometry shared by the native path customization and independent tests.
    // Row-major x + z * width. A cell is passable only if the entire centered footprint fits.
    public static class FootprintClearance
    {
        public const ushort BlockedCost = 10000;

        public static ushort[] Build(bool[] obstacles, int width, int height, int radius)
        {
            if (width <= 0 || height <= 0 || radius < 0 || radius > 4 ||
                obstacles == null || obstacles.Length != checked(width * height))
                throw new ArgumentException("Invalid footprint grid dimensions.");
            int stride = checked(width + 1);
            var sums = new int[checked(stride * (height + 1))];
            for (int z = 0; z < height; z++)
            {
                int row = 0;
                for (int x = 0; x < width; x++)
                {
                    if (obstacles[z * width + x]) row++;
                    sums[(z + 1) * stride + x + 1] = sums[z * stride + x + 1] + row;
                }
            }

            var result = new ushort[obstacles.Length];
            for (int z = 0; z < height; z++)
                for (int x = 0; x < width; x++)
                {
                    int minX = x - radius, maxX = x + radius;
                    int minZ = z - radius, maxZ = z + radius;
                    if (minX < 0 || minZ < 0 || maxX >= width || maxZ >= height ||
                        sums[(maxZ + 1) * stride + maxX + 1] - sums[minZ * stride + maxX + 1] -
                        sums[(maxZ + 1) * stride + minX] + sums[minZ * stride + minX] > 0)
                        result[z * width + x] = BlockedCost;
                }
            return result;
        }

        public static void MarkSquare(bool[] obstacles, int width, int height, int x, int z, int radius)
        {
            for (int zz = Math.Max(0, z - radius); zz <= Math.Min(height - 1, z + radius); zz++)
                for (int xx = Math.Max(0, x - radius); xx <= Math.Min(width - 1, x + radius); xx++)
                    obstacles[zz * width + xx] = true;
        }

        // Match the native diagonal corner test, used here to verify grid semantics offline.
        public static bool CanStep(ushort[] grid, int width, int height, int x0, int z0, int x1, int z1)
        {
            if (Math.Abs(x1 - x0) > 1 || Math.Abs(z1 - z0) > 1) return false;
            bool Free(int x, int z) => x >= 0 && z >= 0 && x < width && z < height &&
                grid[z * width + x] < BlockedCost;
            return Free(x1, z1) && (x0 == x1 || z0 == z1 ||
                (Free(x1, z0) && Free(x0, z1)));
        }
    }
}
