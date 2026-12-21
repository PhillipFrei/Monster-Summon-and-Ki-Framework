using System;
using System.Collections.Generic;
using System.Linq;

namespace MSKF
{
    public static class EmergencyLandingMath
    {
        public const int GlideRadius = 6;
        public const int GlideTicks = 180;
        public const int ReserveTicks = 180;
        public const int MaxAttempts = 6;
        public static bool Within(int x, int z, int ox, int oz) =>
            Math.Abs((long)x-ox) <= GlideRadius && Math.Abs((long)z-oz) <= GlideRadius;

        public static IEnumerable<(int x, int z)> Candidates(int x, int z, int ox, int oz)
        {
            var cells = new List<(int x,int z)>();
            for (int dz=-GlideRadius; dz<=GlideRadius; dz++)
                for (int dx=-GlideRadius; dx<=GlideRadius; dx++)
                {
                    if (dx==0 && dz==0 || !Within(x+dx,z+dz,ox,oz)) continue;
                    cells.Add((x+dx,z+dz));
                }
            return cells.OrderBy(c=>(c.x-x)*(c.x-x)+(c.z-z)*(c.z-z))
                .ThenBy(c=>c.z).ThenBy(c=>c.x);
        }
    }
}
