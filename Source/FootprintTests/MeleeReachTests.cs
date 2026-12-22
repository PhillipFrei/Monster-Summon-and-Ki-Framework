using System;
using System.Collections.Generic;
using MSKF;

internal static class MeleeReachTests
{
    public static void Run()
    {
        int n=0;
        void Check(bool v){if(!v)throw new Exception("Melee reach check "+(n+1));n++;}
        Check(MeleeReachMath.Touching(0,0,0,2,0,1));
        Check(MeleeReachMath.Touching(0,0,1,2,0,0));
        Check(MeleeReachMath.Touching(0,0,1,3,0,1));
        Check(MeleeReachMath.Touching(0,0,1,3,3,1));
        Check(!MeleeReachMath.Touching(0,0,1,2,0,1));
        Check(!MeleeReachMath.Touching(0,0,0,3,0,1));
        Check(!MeleeReachMath.Touching(0,0,0,1,0,5));
        Check(MeleeReachMath.Touching(0,0,0,1,1,0));
        var blocked=new HashSet<(int,int)>();
        bool Clear(int x,int z)=>!blocked.Contains((x,z));
        bool Contact(int ax,int az,int ar,int bx,int bz,int br)=>
            MeleeReachMath.TryContact(ax,az,ar,bx,bz,br,Clear,out _,out _,out _,out _);
        Check(MeleeReachMath.TryContact(0,0,0,2,0,1,Clear,out var x,out var z,out var tx,out var tz)&&x==0&&z==0&&tx==1&&tz==0);
        blocked.Add((1,0)); Check(Contact(0,0,0,2,0,1)==false);
        blocked.Clear(); Check(Contact(0,0,0,2,2,1));
        blocked.Add((1,0)); Check(!Contact(0,0,0,2,2,1));
        blocked.Clear(); blocked.Add((0,1)); Check(!Contact(0,0,0,2,2,1));
        blocked.Clear(); Check(Contact(0,0,1,3,0,1));
        blocked.Add((1,-1)); blocked.Add((1,0)); blocked.Add((1,1)); Check(!Contact(0,0,1,3,0,1));
        blocked.Clear(); Check(!Contact(0,0,1,2,0,1));
        const int W=15,H=15;
        int C(int a,int b)=>b*W+a;
        bool Step(int a,int b)=> b!=C(7,7)&&b!=C(6,7);
        bool Goal(int c)=>MeleeReachMath.Touching(c%W,c/W,0,7,7,1);
        Check(FootprintPathSearch.FindAny(W,H,C(2,7),Goal,Step,1000,out var path)==FootprintPathSearch.Status.Found && Goal(path[^1]));
        Check(FootprintPathSearch.FindAny(W,H,C(5,7),Goal,Step,1000,out var already)==FootprintPathSearch.Status.Found && already.Count==0);
        Check(FootprintPathSearch.FindAny(W,H,C(2,7),Goal,Step,0,out _)==FootprintPathSearch.Status.BudgetExceeded);
        Check(FootprintPathSearch.FindAny(W,H,C(2,7),_=>false,Step,1000,out _)==FootprintPathSearch.Status.NoPath);
        Check(FootprintPathSearch.FindAny(W,H,-1,Goal,Step,1000,out _)==FootprintPathSearch.Status.NoPath);
        // Each supported footprint size, ordinary/monster reciprocal contact and
        // a real clearance-based route around a blocked section of the contact ring.
        for(int r=1;r<=4;r++)
        {
            Check(MeleeReachMath.Touching(0,0,0,r+1,0,r));
            Check(MeleeReachMath.Touching(0,0,r,r+1,0,0));
            Check(MeleeReachMath.Touching(0,0,r,2*r+1,0,r));
            Check(!MeleeReachMath.Touching(0,0,r,2*r,0,r));
            Check(Contact(0,0,0,0,r+1,r));
            Check(Contact(0,0,r,0,-r-1,0));
            const int w=31,h=31;
            var obstacles=new bool[w*h];
            FootprintClearance.MarkSquare(obstacles,w,h,15,15,r);
            // Block the center of the west approach; an alternate ring cell must be used.
            obstacles[15*w+15-r-1]=true;
            var grid=FootprintClearance.Build(obstacles,w,h,0);
            bool GoalAt(int c)=>grid[c]<FootprintClearance.BlockedCost &&
                MeleeReachMath.Touching(c%w,c/w,0,15,15,r);
            bool StepAt(int a,int b)=>FootprintClearance.CanStep(grid,w,h,a%w,a/w,b%w,b/w);
            Check(FootprintPathSearch.FindAny(w,h,15*w+2,GoalAt,StepAt,2000,out var found)
                ==FootprintPathSearch.Status.Found && found.Count>0 && GoalAt(found[^1]) &&
                !found.Contains(15*w+15-r-1));
        }
        // Reciprocal contact between every supported size pair. No synthetic center overlap.
        for(int ar=0;ar<=4;ar++)
            for(int br=0;br<=4;br++)
            {
                int d=ar+br+1;
                Check(Contact(0,0,ar,d,0,br)&&Contact(d,0,br,0,0,ar));
                Check(!Contact(0,0,ar,d-1,0,br)&&!Contact(0,0,ar,d+1,0,br));
                Check(Contact(0,0,ar,d,d,br)&&Contact(d,d,br,0,0,ar));
            }
        Console.WriteLine("Melee reach and multi-goal approach: "+n+"/"+n+" checks passed.");
    }
}
