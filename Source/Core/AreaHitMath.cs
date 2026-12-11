using System;
using System.Collections.Generic;

namespace MSKF
{
    // All lengths are map cells. A cardinally rotated unit cell remains a unit square.
    // Positive-area overlap only: exact tangency is not treated as an additional blast hit.
    public static class AreaHitMath
    {
        public static bool IntersectsCell(double cellX,double cellZ,double zoneX,double zoneZ,double radius,
            out double score)
        {
            score=double.PositiveInfinity;
            if(!double.IsFinite(cellX)||!double.IsFinite(cellZ)||
                !double.IsFinite(zoneX)||!double.IsFinite(zoneZ)||
                !double.IsFinite(radius)||radius<=0)return false;
            double dx=Math.Max(0,Math.Abs(cellX-zoneX)-.5);
            double dz=Math.Max(0,Math.Abs(cellZ-zoneZ)-.5);
            double q=(dx/radius)*(dx/radius)+(dz/radius)*(dz/radius);
            if(!double.IsFinite(q)||q>=1)return false;
            score=q;
            return true;
        }

        public static bool Prefer(double score,string id,double best,string bestId) =>
            score<best || (score==best && string.CompareOrdinal(id,bestId)<0);
    }

    // One claim per target per actual area event. The native lists take priority.
    // A failed native attempt is not retried: it may have partially applied damage.
    public sealed class AreaHitClaims<T>
    {
        private readonly HashSet<T> claimed=new HashSet<T>();
        public bool TryClaim(T target,bool enabled,bool clear,bool intersects,
            ICollection<T> damaged,ICollection<T> ignored)
        {
            if(!enabled || !clear || !intersects || damaged==null ||
                damaged.Contains(target) || (ignored!=null && ignored.Contains(target)))return false;
            return claimed.Add(target);
        }
    }
}
