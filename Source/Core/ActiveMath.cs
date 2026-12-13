using System;
using System.Collections.Generic;

namespace MSKF
{
    public static class ActiveMath
    {
        public static int DamageStage(bool missing,float hp,float max)=>
            missing?3:max<=0||hp>=max?0:hp<=.25f*max?2:1;
        public static int Score(int priority,int targets,int minimum)=>
            priority>0&&targets>=Math.Max(1,minimum)?priority+Math.Min(12,targets)*10:0;
        public static bool Enough(int stack,int cost)=>cost>0&&stack>=cost;
        public static float Repair(float severity,float missing,float limit)=>
            float.IsFinite(severity)&&float.IsFinite(missing)&&float.IsFinite(limit)?
            Math.Max(0,Math.Min(limit,Math.Min(missing,severity))):0;
        public static bool Claim(ref bool spent)
        {
            if(spent)return false;
            spent=true;return true;
        }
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
