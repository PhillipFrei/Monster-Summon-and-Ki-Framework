using System;
using System.Collections.Generic;
using MSKF;

internal static class ExplosionFootprintTests
{
    public static void Run()
    {
        int count = 0;
        void Check(bool value) { if (!value) throw new Exception("Explosion footprint check " + (count + 1)); count++; }

        for (int r = 1; r <= 4; r++)
        {
            var damaged = new List<int>();
            var ignored = new List<int>();
            var ledger = new AreaHitClaims<int>();
            int geometricOuterCells = 0, forwarded = 0;
            for (int z = 10-r-1; z <= 10+r+1; z++)
                for (int x = 10-r-1; x <= 10+r+1; x++)
                {
                    bool outer = FootprintMath.OuterCellInside(x,z,10,10,r);
                    if (outer) geometricOuterCells++;
                    if (ledger.TryClaim(1,true,true,outer,damaged,ignored))
                    {
                        forwarded++;
                        // Mirror native ExplosionDamageThing adding its target before attempting injury.
                        damaged.Add(1);
                    }
                }
            Check(geometricOuterCells == (2*r+1)*(2*r+1)-1);
            Check(forwarded == 1);
            Check(damaged.Contains(1));
            Check(!FootprintMath.OuterCellInside(10,10,10,10,r));
            Check(FootprintMath.OuterCellInside(10+r,10-r,10,10,r));
            Check(!FootprintMath.OuterCellInside(10+r+1,10,10,10,r));
        }

        var prior = new List<int>{10};
        var ignoredTargets = new List<int>{11};
        var first = new AreaHitClaims<int>();
        Check(!first.TryClaim(10,true,true,true,prior,ignoredTargets)); // native center processed first
        Check(!first.TryClaim(11,true,true,true,prior,ignoredTargets)); // native ignored target
        Check(!first.TryClaim(12,false,true,true,prior,ignoredTargets));
        Check(!first.TryClaim(12,true,false,true,prior,ignoredTargets));
        Check(!first.TryClaim(12,true,true,false,prior,ignoredTargets));
        Check(!first.TryClaim(12,true,true,true,null,ignoredTargets));
        Check(first.TryClaim(12,true,true,true,prior,ignoredTargets));
        Check(!first.TryClaim(12,true,true,true,prior,ignoredTargets)); // failed attempt not retried
        Check(first.TryClaim(13,true,true,true,prior,null));          // another creature in same blast
        prior.Add(13);
        Check(!first.TryClaim(13,true,true,true,prior,null));
        var independentBlast = new AreaHitClaims<int>();
        Check(independentBlast.TryClaim(12,true,true,true,new List<int>(),null)); // distinct explosion
        Check(!independentBlast.TryClaim(12,true,true,true,new List<int>(),null));
        Check(!FootprintMath.OuterCellInside(1,0,0,0,0));
        Check(!FootprintMath.OuterCellInside(1,0,0,0,5));
        Check(!FootprintMath.OuterCellInside(int.MinValue,0,int.MaxValue,0,4));

        Console.WriteLine("Explosion whole-footprint and per-event dedup policy: " + count + "/" + count + " checks passed.");
    }
}
