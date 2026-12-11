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
        Console.WriteLine("Melee reach and multi-goal approach: "+n+"/"+n+" checks passed.");
    }
}
