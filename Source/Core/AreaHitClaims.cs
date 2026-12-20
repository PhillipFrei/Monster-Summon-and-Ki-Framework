using System.Collections.Generic;

namespace MSKF
{
    // One claim per target per actual area event. The native damaged/ignored lists
    // take priority; a failed forwarded attempt is not retried.
    public sealed class AreaHitClaims<T>
    {
        private readonly HashSet<T> claimed = new HashSet<T>();

        public bool TryClaim(T target, bool enabled, bool clear, bool intersects,
            ICollection<T> damaged, ICollection<T> ignored)
        {
            if (!enabled || !clear || !intersects || damaged == null ||
                damaged.Contains(target) || (ignored != null && ignored.Contains(target))) return false;
            return claimed.Add(target);
        }
    }
}
