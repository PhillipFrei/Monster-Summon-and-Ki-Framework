using System;

namespace MSKF
{
    public enum SuppressionMode { Off, PsychicOnly, PsychicAndMagic, AllSupported }
    public enum SuppressionRelation { Self, Hostile, Allied, Neutral }

    public static class SuppressionMath
    {
        public const string Psychic="Psychic";
        public const string Magic="Magic";
        public const string NativeSpecial="NativeSpecial";
        public const string NormalWeapon="NormalWeapon";
        public const string NormalMovement="NormalMovement";

        public static bool ValidRadius(double r)=>double.IsFinite(r)&&r>0&&r<=250;

        // Native engine metadata, not substrings in ability names.
        public static string NativeCategory(bool nativePsycast,string explicitCategory,bool psychicEffect)
        {
            if(nativePsycast)return Psychic;
            if(!string.IsNullOrWhiteSpace(explicitCategory))return explicitCategory;
            return psychicEffect?Psychic:NativeSpecial;
        }

        // Only explicitly classified, supported abilities may be supplied by an adapter.
        public static bool Blocks(SuppressionMode mode,string category)
        {
            if(string.IsNullOrWhiteSpace(category)||category==NormalWeapon||category==NormalMovement)return false;
            switch(mode)
            {
                case SuppressionMode.PsychicOnly:return category==Psychic;
                case SuppressionMode.PsychicAndMagic:return category==Psychic||category==Magic;
                case SuppressionMode.AllSupported:return true;
                default:return false;
            }
        }

        public static bool InRange(int ax,int az,int bx,int bz,double radius)
        {
            if(!ValidRadius(radius))return false;
            double x=(double)ax-bx,z=(double)az-bz;
            return x*x+z*z<=radius*radius;
        }

        public static bool MatchesRelation(SuppressionRelation relation,bool self,bool hostile,bool allied,bool neutral)
        {
            switch(relation)
            {
                case SuppressionRelation.Self:return self;
                case SuppressionRelation.Hostile:return hostile;
                case SuppressionRelation.Allied:return allied;
                case SuppressionRelation.Neutral:return neutral;
                default:return false;
            }
        }

        public static long Expiry(long now,int duration)=>duration==0?long.MaxValue:now+duration;
        public static bool IsLive(long now,long expiry)=>now<expiry;
        internal static SuppressionMode ResetCooldownMode(SuppressionMode mode,long now,long expiry) =>
            IsActive(mode,now,expiry)?mode:SuppressionMode.Off;
        public static bool IsActive(SuppressionMode mode,long now,long expiry)=>
            mode>=SuppressionMode.PsychicOnly&&mode<=SuppressionMode.AllSupported&&IsLive(now,expiry);
    }
}
