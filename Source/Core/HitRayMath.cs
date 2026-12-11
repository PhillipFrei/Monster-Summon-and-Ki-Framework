using System;

namespace MSKF
{
    // Geometry only, independent of Unity, damage and the collision footprint.
    public static class HitRayMath
    {
        public static bool FirstContact(double sx, double sz, double ex, double ez,
            double cx, double cz, double radius, out double t)
        {
            t = double.PositiveInfinity;
            if (!double.IsFinite(sx) || !double.IsFinite(sz) ||
                !double.IsFinite(ex) || !double.IsFinite(ez) ||
                !double.IsFinite(cx) || !double.IsFinite(cz) ||
                !double.IsFinite(radius) || radius <= 0) return false;
            double x = sx - cx, z = sz - cz;
            double dx = ex - sx, dz = ez - sz;
            double c = x*x + z*z - radius*radius;
            if (c <= 0) { t = 0; return true; }
            double a = dx*dx + dz*dz;
            if (a == 0) return false;
            double b = x*dx + z*dz;
            double discriminant = b*b - a*c;
            if (discriminant < 0 || !double.IsFinite(discriminant)) return false;
            double hit = (-b - Math.Sqrt(discriminant)) / a;
            if (hit < 0 || hit > 1 || !double.IsFinite(hit)) return false;
            t = hit;
            return true;
        }

        public static bool Prefer(double candidate, string id, double best, string bestId)
        {
            return candidate < best || (candidate == best &&
                string.CompareOrdinal(id, bestId) < 0);
        }
    }
}
