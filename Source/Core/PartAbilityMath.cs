using System;
using System.Collections.Generic;

namespace MSKF
{
    // All groups must pass; each group needs a configurable number of distinct usable parts.
    // Unknown, missing, nonfinite or zero-health parts never count as available.
    public static class PartAbilityMath
    {
        public static bool Usable(double health,double maximum,double minimumFraction)
        {
            return double.IsFinite(health) && double.IsFinite(maximum) &&
                double.IsFinite(minimumFraction) && health>0 && maximum>0 &&
                minimumFraction>=0 && minimumFraction<=1 && health/maximum>=minimumFraction;
        }

        public static bool Satisfies<T>(IEnumerable<T> parts,int minimum,Func<T,bool> usable)
        {
            if(parts==null || usable==null || minimum<1)return false;
            var distinct=new HashSet<T>();
            int count=0;
            foreach(var part in parts)
            {
                if(part==null || !distinct.Add(part))continue;
                if(usable(part))count++;
            }
            return count>=minimum;
        }

        public static bool AllGroups(IEnumerable<bool> groups)
        {
            if(groups==null)return false;
            bool any=false;
            foreach(bool pass in groups)
            {
                any=true;
                if(!pass)return false;
            }
            return any;
        }
    }
}
