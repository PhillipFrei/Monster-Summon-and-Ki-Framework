using System;
using System.Linq;
using System.Collections.Generic;
using MSKF;

internal static class RumpfTests
{
    internal static void Run()
    {
        int count=0;
        void Check(bool v){if(!v)throw new Exception("AP32/33 rumpf check "+(count+1));count++;}
        foreach(var size in new[]{(1,1),(2,2),(3,3),(2,3),(3,4),(3,5),(5,5),(7,7),(9,9)})
        {
            var (w,l)=size;
            for(int f=0;f<4;f++)
            {
                var r=RumpfRect.At(10,10,w,l,f);
                Check(r.Area==w*l&&r.Cells().Distinct().Count()==w*l&&r.Contains(10,10));
                Check(r.Width==(f%2==0?w:l)&&r.Length==(f%2==0?l:w));
                Check(RumpfRect.AllFacings(10,10,w,l).Overlap(r)==r.Area);
            }
        }
        Check(!RumpfRect.ValidSize(0,3)&&!RumpfRect.ValidSize(3,10));
        var n=RumpfRect.At(0,0,2,3,0);
        var e=RumpfRect.At(0,0,2,3,1);
        Check(n.MinX==0&&n.MaxX==1&&n.MinZ==-1&&n.MaxZ==1);
        Check(e.MinX==-1&&e.MaxX==1&&e.MinZ==-1&&e.MaxZ==0);
        Check(n.Overlap(e)==4&&n.Union(e).Area==9);
        Check(!n.Fits(10,10)&&RumpfRect.At(1,1,2,3,0).Fits(10,10));
        Check(!RumpfRect.NeedsFacing(3,3)&&RumpfRect.NeedsFacing(2,2)&&RumpfRect.NeedsFacing(3,5));
        var a=RumpfRect.At(5,5,3,5,0);
        var b=RumpfRect.At(7,5,1,1,0);
        Check(a.TryContact(b,(x,z)=>true,out int sx,out int sz,out int tx,out int tz)&&sx==6&&tx==7);
        Check(!a.TryContact(b,(x,z)=>x!=7,out _,out _,out _,out _));
        Check(RumpfRect.At(5,6,3,5,0).Overlap(a)==12);
        Check(!RumpfRect.At(5,7,3,5,0).IncreasesOverlap(a,a));
        const int W=15,H=15;
        int C(int x,int z)=>z*W+x;
        int N(int x,int z,int f)=>OrientedFootprintSearch.Node(C(x,z),f);
        RumpfRect Rect(int node){int c=OrientedFootprintSearch.Cell(node);return RumpfRect.At(c%W,c/W,2,3,OrientedFootprintSearch.Facing(node));}
        var walls=new HashSet<(int x,int z)>();
        bool Clear(RumpfRect r)=>r.Fits(W,H)&&!r.Cells().Any(walls.Contains);
        bool Step(int from,int to)
        {
            var a1=Rect(from);var b1=Rect(to);
            int c=OrientedFootprintSearch.Cell(from),d=OrientedFootprintSearch.Cell(to);
            if(c==d)return Clear(a1.Union(b1));
            if(!Clear(b1))return false;
            int x=c%W,z=c/W,nx=d%W,nz=d/W,f=OrientedFootprintSearch.Facing(from);
            return x==nx||z==nz||Clear(RumpfRect.At(nx,z,2,3,f))&&Clear(RumpfRect.At(x,nz,2,3,f));
        }
        FootprintPathSearch.Status Find(int start,int goal,out List<int> p,int budget=4000)=>
            OrientedFootprintSearch.Find(W,H,start,x=>OrientedFootprintSearch.Cell(x)==goal,Step,budget,out p,goal);
        // Horizontal wall with a two-cell opening: long axis must point N/S.
        for(int x=0;x<W;x++)if(x!=7&&x!=8)walls.Add((x,7));
        Check(Find(N(7,3,1),C(7,11),out var route)==FootprintPathSearch.Status.Found);
        int prev=N(7,3,1);
        bool turned=false;
        foreach(int next in route){Check(Step(prev,next));turned|=OrientedFootprintSearch.Cell(prev)==OrientedFootprintSearch.Cell(next);prev=next;}
        Check(turned&&OrientedFootprintSearch.Cell(prev)==C(7,11));
        Check(Find(N(7,3,1),C(7,11),out var again)==FootprintPathSearch.Status.Found&&route.SequenceEqual(again));
        walls.Add((8,7));
        Check(Find(N(7,3,1),C(7,11),out _)==FootprintPathSearch.Status.NoPath);
        Check(Find(N(7,3,1),C(7,11),out _,0)==FootprintPathSearch.Status.BudgetExceeded);
        Check(Find(N(7,3,1),C(7,3),out var empty)==FootprintPathSearch.Status.Found&&empty.Count==0);
        Console.WriteLine("AP32/33 rectangle, anchor, contact, rotation and oriented path: "+count+"/"+count+" checks passed.");
    }
}
