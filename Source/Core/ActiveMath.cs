using System;
using System.Collections.Generic;

namespace MSKF
{
    public static class ActiveMath
    {
        public static long Remaining(long until,long now)=>Math.Max(0,until-now);
        public static bool Within(int x,int z,int range)=>x*x+z*z<=range*range;
        public static bool First(HashSet<int> hits,int id)=>hits.Add(id);
        public static IEnumerable<(int x,int z)> Line(int x,int z)
        {
            int steps=Math.Max(Math.Abs(x),Math.Abs(z));
            for(int i=1;i<=steps;i++)
                yield return ((int)Math.Round((double)x*i/steps),(int)Math.Round((double)z*i/steps));
        }
        public static IEnumerable<(int x,int z)> Sweep(int x,int z,int dx,int dz,int r)
        {
            for(int a=x+Math.Min(0,dx)-r;a<=x+Math.Max(0,dx)+r;a++)
            for(int b=z+Math.Min(0,dz)-r;b<=z+Math.Max(0,dz)+r;b++)
                yield return (a,b);
        }
    }
}
