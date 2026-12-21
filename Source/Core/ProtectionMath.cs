using System;

namespace MSKF
{
    // One resistance multiplier. Native armor and penetration remain entirely native.
    public static class ProtectionMath
    {
        public static bool ValidMultiplier(double value) =>
            double.IsFinite(value) && value >= 0.05 && value <= 4;

        public static bool TryCalculate(float amount, float global, float? part, out float adjusted)
        {
            adjusted = amount;
            if (!float.IsFinite(amount) || amount <= 0 ||
                !ValidMultiplier(global) || (part.HasValue && !ValidMultiplier(part.Value))) return false;
            double result = (double)amount * (part ?? global);
            if (!double.IsFinite(result) || result > float.MaxValue || result < float.Epsilon) return false;
            adjusted = (float)result;
            return true;
        }
    }
}
