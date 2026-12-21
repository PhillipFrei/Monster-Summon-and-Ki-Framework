using System;
using System.Collections.Generic;
using System.Linq;

namespace MSKF
{
    // Bounded decision aid only. Native pathing decides how/if a cell is reached.
    public static class FlightCombatMath
    {
        public const int MinFlightDistance = 6;
        public const int MaxFlightDistance = 20;
        public const int MaxLandingChecks = 16;
        public const int RetryTicks = 180;
        public const int SelectedRetryTicks = 600;
        public const int TargetMoveLimit = 3;

        public static int Distance(int ax,int az,int bx,int bz) =>
            Math.Max(Math.Abs(ax-bx),Math.Abs(az-bz));

        public static bool WorthFlight(int distance) =>
            distance >= MinFlightDistance && distance <= MaxFlightDistance;

        // Land at actual perimeter contact, preferably on the near side.
        // Never aim inside the victim's footprint or exceed the order limit.
        public static IEnumerable<(int x,int z)> MeleeLandingCandidates(
            int ax,int az,int ar,int bx,int bz,int br)
        {
            if (ar < 0 || ar > 4 || br < 0 || br > 4) yield break;
            int ring = ar + br + 1;
            var cells = new List<(int x,int z)>();
            for(int z=bz-ring;z<=bz+ring;z++)
                for(int x=bx-ring;x<=bx+ring;x++)
                    if(Distance(x,z,bx,bz)==ring && WorthFlight(Distance(x,z,ax,az)))
                        cells.Add((x,z));
            // If already close to the target, never fly to its far side just to
            // meet the minimum flight distance.
            if (Distance(ax,az,bx,bz)-ring < MinFlightDistance) yield break;
            foreach(var cell in cells.OrderBy(c=>Distance(c.x,c.z,ax,az))
                .ThenBy(c=>Math.Abs(c.x-ax)+Math.Abs(c.z-az)).ThenBy(c=>c.z).ThenBy(c=>c.x)
                .Take(MaxLandingChecks))
                yield return cell;
        }
    }
}
