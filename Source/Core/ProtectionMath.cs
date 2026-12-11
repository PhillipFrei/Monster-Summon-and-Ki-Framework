using System;

namespace MSKF
{
    // Independent deterministic layer before native armor. Part-specific resistance
    // replaces the global factor; it does not multiply the same resistance twice.
    public static class ProtectionMath
    {
        public const double MaxMultiplier=4;
        public static bool ValidMultiplier(double value) =>
            double.IsFinite(value)&&value>=0&&value<=MaxMultiplier;
        public static bool ValidArmor(double value) =>
            double.IsFinite(value)&&value>=0&&value<=1;
        public static bool ValidOverride(double value) => value==-1||ValidMultiplier(value);

        public static bool TryCalculate(double amount,double globalMultiplier,double partOverride,
            double localArmor,double penetration,bool ignoreArmor,out double adjusted)
        {
            adjusted=amount;
            if(!double.IsFinite(amount)||amount<=0||!ValidMultiplier(globalMultiplier)||
                !ValidOverride(partOverride)||!ValidArmor(localArmor))return false;
            double multiplier=partOverride==-1?globalMultiplier:partOverride;
            // Do not guess an unresolved/default native penetration value.
            double reduction=ignoreArmor||!double.IsFinite(penetration)||penetration<0
                ?0:Math.Min(.95,Math.Max(0,localArmor-penetration));
            double result=amount*multiplier*(1-reduction);
            if(!double.IsFinite(result)||result>float.MaxValue)return false;
            // Only an explicit zero resistance multiplier represents immunity.
            if(multiplier!=0&&result<float.Epsilon)return false;
            adjusted=result;
            return true;
        }
    }
}
