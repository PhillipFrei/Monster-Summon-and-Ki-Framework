using System;
using System.Collections.Generic;
using MSKF;

internal static class FootprintPathTests
{
    public static void Run()
    {
        const int W=15, H=15;
        int C(int x,int z)=>z*W+x;
        var walls=new HashSet<int>();
        bool Clear(int p)
        {
            int x=p%W,z=p/W;
            if(x<1||x>=W-1||z<1||z>=H-1)return false;
            for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)
                if(walls.Contains(C(x+i,z+j)))return false;
            return true;
        }
        bool Step(int a,int b)
        {
            if(!Clear(b))return false;
            int x=a%W,z=a/W,nx=b%W,nz=b/W;
            return x==nx||z==nz||(Clear(C(nx,z))&&Clear(C(x,nz)));
        }
        int count=0;
        void Check(bool ok){if(!ok)throw new Exception("Path check "+(count+1));count++;}
        FootprintPathSearch.Status Find(int a,int b,out List<int> p,int budget=1000)=>
            FootprintPathSearch.Find(W,H,a,b,Step,budget,out p);
        Check(Find(C(2,2),C(10,2),out var straight)==FootprintPathSearch.Status.Found && straight.Count==8);
        Check(Find(C(2,2),C(2,2),out var same)==FootprintPathSearch.Status.Found && same.Count==0);
        Check(Find(C(2,2),C(0,2),out _)==FootprintPathSearch.Status.NoPath);
        Check(Find(C(2,2),C(10,2),out _,0)==FootprintPathSearch.Status.BudgetExceeded);
        for(int z=0;z<H;z++)walls.Add(C(7,z));
        Check(Find(C(2,7),C(12,7),out _)==FootprintPathSearch.Status.NoPath);
        walls.Remove(C(7,7));
        Check(Find(C(2,7),C(12,7),out _)==FootprintPathSearch.Status.NoPath);
        walls.Remove(C(7,8));
        Check(Find(C(2,7),C(12,7),out _)==FootprintPathSearch.Status.NoPath);
        walls.Remove(C(7,6));
        Check(Find(C(2,7),C(12,7),out var wide)==FootprintPathSearch.Status.Found && wide.Contains(C(7,7)));
        walls.Add(C(7,7));
        Check(Find(C(2,7),C(12,7),out _)==FootprintPathSearch.Status.NoPath);
        walls.Clear();
        for(int z=2;z<=8;z++)walls.Add(C(7,z));
        Check(Find(C(2,5),C(12,5),out var detour)==FootprintPathSearch.Status.Found && detour.Count>10);
        int prev=C(2,5); foreach(int cell in detour){if(!Step(prev,cell))throw new Exception("Invalid detour");prev=cell;}
        Check(prev==C(12,5));
        Check(Find(C(2,5),C(12,5),out var repeat)==FootprintPathSearch.Status.Found && string.Join(",",detour)==string.Join(",",repeat));
        walls.Clear();walls.Add(C(5,2));
        Check(Clear(C(3,3)) && Clear(C(4,4)) && !Step(C(3,3),C(4,4)));
        Check(Find(C(3,3),C(4,4),out var corner)==FootprintPathSearch.Status.Found && corner.Count>1);
        Check(FootprintPathSearch.Find(W,H,-1,0,Step,100,out _)==FootprintPathSearch.Status.NoPath);
        Console.WriteLine("Footprint path search: "+count+"/"+count+" checks passed.");
    }
}
