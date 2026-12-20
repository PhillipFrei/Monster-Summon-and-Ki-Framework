using System;
using MSKF;

internal static class ProjectileFootprintTests
{
    public static void Run()
    {
        int count = 0;
        void Check(bool value) { if (!value) throw new Exception("Projectile footprint check " + (count + 1)); count++; }
        for (int r = 1; r <= 4; r++)
        {
            Check(ProjectileFootprintMath.OuterCellInside(15+r, 15, 15, 15, r));
            Check(ProjectileFootprintMath.OuterCellInside(15-r, 15-r, 15, 15, r));
            Check(ProjectileFootprintMath.OuterCellInside(15, 15+r, 15, 15, r));
            Check(!ProjectileFootprintMath.OuterCellInside(15+r+1, 15, 15, 15, r));
            Check(!ProjectileFootprintMath.OuterCellInside(15, 15, 15, 15, r));
        }
        Check(!ProjectileFootprintMath.OuterCellInside(1,0,0,0,0));
        Check(!ProjectileFootprintMath.OuterCellInside(1,0,0,0,5));
        Check(ProjectileFootprintMath.AtTerminal(3,4,3,4,0));
        Check(!ProjectileFootprintMath.AtTerminal(3,4,3,4,1));
        Check(ProjectileFootprintMath.AtTerminal(3.005f,4,3,4,0));
        Check(!ProjectileFootprintMath.AtTerminal(3.02f,4,3,4,0));
        Check(!ProjectileFootprintMath.AtTerminal(float.NaN,4,3,4,0));
        Check(!ProjectileFootprintMath.AtTerminal(3,4,float.PositiveInfinity,4,0));
        Check(ProjectileFootprintMath.CanPromote(true,false,false,true,true,true,true,true));
        Check(!ProjectileFootprintMath.CanPromote(false,false,false,true,true,true,true,true));
        Check(!ProjectileFootprintMath.CanPromote(true,true,false,true,true,true,true,true));
        Check(!ProjectileFootprintMath.CanPromote(true,false,true,true,true,true,true,true));
        Check(!ProjectileFootprintMath.CanPromote(true,false,false,false,true,true,true,true));
        Check(!ProjectileFootprintMath.CanPromote(true,false,false,true,false,true,true,true));
        Check(!ProjectileFootprintMath.CanPromote(true,false,false,true,true,false,true,true));
        Check(!ProjectileFootprintMath.CanPromote(true,false,false,true,true,true,false,true));
        Check(!ProjectileFootprintMath.CanPromote(true,false,false,true,true,true,true,false));
        // A north-facing target sees a north-to-south projectile as frontal.
        var directions = new (float x,float z)[] { (0,1), (1,0), (0,-1), (-1,0) };
        for (int r=0; r<4; r++)
        {
            var front=directions[r];
            var back=directions[(r+2)%4];
            var side=directions[(r+1)%4];
            Check(ProjectileFootprintMath.FromFlight(front.x*10,front.z*10,0,0,r)==AttackSector.Front);
            Check(ProjectileFootprintMath.FromFlight(back.x*10,back.z*10,0,0,r)==AttackSector.Rear);
            Check(ProjectileFootprintMath.FromFlight(side.x*10,side.z*10,0,0,r)==AttackSector.Side);
        }
        Check(ProjectileFootprintMath.FromFlight(3,4,3,4,0)==AttackSector.Unknown);
        Check(ProjectileFootprintMath.FromFlight(float.NaN,4,3,4,0)==AttackSector.Unknown);
        Check(ProjectileFootprintMath.FromFlight(3,4,1,1,4)==AttackSector.Unknown);
        Console.WriteLine("Projectile footprint and flight bearing policy: "+count+"/"+count+" checks passed.");
    }
}
