using System;
using MSKF;

internal static class HitRayTests
{
    public static void Run()
    {
        int count = 0;
        void Check(bool success)
        {
            if (!success) throw new Exception("Hit ray check " + (count + 1));
            count++;
        }
        bool Hit(double sx,double sz,double ex,double ez,double cx,double cz,double r,out double t) =>
            HitRayMath.FirstContact(sx,sz,ex,ez,cx,cz,r,out t);

        Check(Hit(0,2,0,0,0,.8,.35,out double head) && Math.Abs(head-.425)<1e-8);
        Check(Hit(0,2,0,0,0,0,.8,out double torso) && head<torso);
        Check(Hit(-2,0,0,0,-.8,0,.4,out double left) && left<torso);
        Check(!Hit(-2,0,0,0,.8,0,.4,out _));
        Check(Hit(2,0,0,0,.8,0,.4,out double right) && Math.Abs(left-right)<1e-8);
        Check(!Hit(0,-2,0,0,0,.8,.35,out _));
        Check(Hit(0,-2,0,0,0,0,.8,out _));
        Check(!Hit(2,2,3,3,0,0,1,out _));
        Check(Hit(0,0,0,0,0,0,1,out double inside) && inside==0);
        Check(!Hit(2,0,2,0,0,0,1,out _));
        Check(Hit(-2,1,2,1,0,0,1,out double tangent) && tangent==.5);
        Check(!Hit(-2,1.01,2,1.01,0,0,1,out _));
        Check(Hit(-2,0,-1,0,0,0,1,out double end) && end==1);
        Check(!Hit(-2,0,-1.01,0,0,0,1,out _));
        Check(!Hit(-2,0,0,0,0,0,0,out _));
        Check(!Hit(double.NaN,0,0,0,0,0,1,out _));
        Check(!Hit(0,0,0,0,0,0,double.PositiveInfinity,out _));
        Check(HitRayMath.Prefer(.4,"z",.5,"a"));
        Check(HitRayMath.Prefer(.4,"a",.4,"z"));
        Check(!HitRayMath.Prefer(.4,"z",.4,"a"));
        Check(!HitRayMath.Prefer(.5,"a",.4,"z"));
        Console.WriteLine("Hit ray geometry: " + count + "/" + count + " checks passed.");
    }
}
