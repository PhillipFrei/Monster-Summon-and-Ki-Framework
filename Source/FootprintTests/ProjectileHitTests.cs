using System;
using MSKF;
internal static class ProjectileHitTests
{
    public static void Run()
    {
        int n=0;
        void Check(bool v){if(!v)throw new Exception("Projectile check "+(n+1));n++;}
        Check(ProjectileHitMath.EndpointInside(0,.8,0,.8,.35));
        Check(ProjectileHitMath.EndpointInside(.8,0,.8,0,.4));
        Check(!ProjectileHitMath.EndpointInside(2,0,.8,0,.4));
        Check(!ProjectileHitMath.EndpointInside(double.NaN,0,0,0,1));
        Check(!ProjectileHitMath.EndpointInside(0,0,0,0,0));
        Check(ProjectileHitMath.EndpointInside(1,0,0,0,1));
        Check(HitRayMath.FirstContact(-3,0,-.7,0,-.8,0,.4,out double arm) && arm<1);
        Check(!HitRayMath.FirstContact(-3,0,-1.3,0,-.8,0,.4,out _));
        Check(HitRayMath.FirstContact(-3,0,3,0,0,0,.8,out _) &&
            !ProjectileHitMath.EndpointInside(3,0,0,0,.8));
        Check(ProjectileHitMath.CanPromote(true,false,false,true,true,true,true,true));
        Check(!ProjectileHitMath.CanPromote(false,false,false,true,true,true,true,true));
        Check(!ProjectileHitMath.CanPromote(true,true,false,true,true,true,true,true));
        Check(!ProjectileHitMath.CanPromote(true,false,true,true,true,true,true,true));
        Check(!ProjectileHitMath.CanPromote(true,false,false,false,true,true,true,true));
        Check(!ProjectileHitMath.CanPromote(true,false,false,true,false,true,true,true));
        Check(!ProjectileHitMath.CanPromote(true,false,false,true,true,false,true,true));
        Check(!ProjectileHitMath.CanPromote(true,false,false,true,true,true,false,true));
        Check(!ProjectileHitMath.CanPromote(true,false,false,true,true,true,true,false));
        Console.WriteLine("Projectile geometry and endpoint policy: "+n+"/"+n+" checks passed.");
    }
}
