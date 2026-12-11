using System;
using System.Collections.Generic;
using MSKF;

internal static class AreaHitTests
{
    public static void Run()
    {
        int n=0;
        void Check(bool v){if(!v)throw new Exception("Area hit check "+(n+1));n++;}
        bool Hit(double x,double z,double cx,double cz,double r) =>
            AreaHitMath.IntersectsCell(x,z,cx,cz,r,out _);
        Check(Hit(0,0,0,0,.8));
        Check(Hit(1,0,.8,0,.4));
        Check(Hit(-1,0,-.8,0,.4));
        Check(Hit(0,1,0,.8,.35));
        Check(!Hit(0,-2,0,.8,.35));
        Check(!Hit(2,0,.8,0,.4));
        Check(!Hit(1,1,0,0,.5));
        Check(Hit(1,1,0,0,.8));
        Check(!Hit(1.5,0,0,0,1)); // exact tangent
        Check(Hit(1.499,0,0,0,1));
        Check(!Hit(double.NaN,0,0,0,1));
        Check(!Hit(0,0,0,0,0));
        Check(!Hit(0,0,0,0,double.PositiveInfinity));
        Check(AreaHitMath.Prefer(0,"arm",0,"torso"));
        Check(!AreaHitMath.Prefer(0,"torso",0,"arm"));
        Check(AreaHitMath.Prefer(.1,"z",.2,"a"));
        var damaged=new List<int>{10};
        var ignored=new List<int>{11};
        var first=new AreaHitClaims<int>();
        Check(!first.TryClaim(10,true,true,true,damaged,ignored));
        Check(!first.TryClaim(11,true,true,true,damaged,ignored));
        Check(!first.TryClaim(12,false,true,true,damaged,ignored));
        Check(!first.TryClaim(12,true,false,true,damaged,ignored));
        Check(!first.TryClaim(12,true,true,false,damaged,ignored));
        Check(!first.TryClaim(12,true,true,true,null,ignored));
        Check(first.TryClaim(12,true,true,true,damaged,ignored));
        Check(!first.TryClaim(12,true,true,true,damaged,ignored)); // no retry even absent native list entry
        Check(first.TryClaim(13,true,true,true,damaged,null)); // different creature, same blast
        damaged.Add(14);
        Check(!first.TryClaim(14,true,true,true,damaged,ignored));
        var second=new AreaHitClaims<int>();
        Check(second.TryClaim(12,true,true,true,new List<int>(),null)); // distinct explosion
        Check(!second.TryClaim(12,true,true,true,new List<int>(),null));
        Console.WriteLine("Area geometry and per-explosion dedup: "+n+"/"+n+" checks passed.");
    }
}
