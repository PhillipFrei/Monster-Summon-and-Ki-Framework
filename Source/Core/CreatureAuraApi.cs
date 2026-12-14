using System;
using Verse;

namespace MSKF
{
    public readonly struct AuraAvailability
    {
        public readonly SuppressionMode Current,Requested;
        public readonly string Reason;
        public readonly float Radius;
        public readonly long CooldownTicks;
        public readonly bool Functioning;
        public bool Available=>Reason==null;
        internal AuraAvailability(SuppressionMode current,SuppressionMode requested,string reason,float radius,long cooldown,bool functioning)
        {Current=current;Requested=requested;Reason=reason;Radius=radius;CooldownTicks=cooldown;Functioning=functioning;}
    }

    // Aura keeps its own persistent mode/expiry semantics. Turning it off remains
    // possible while suspended; reselecting a live mode never refreshes its expiry.
    public static class CreatureAuraApi
    {
        public static AuraAvailability Query(Pawn pawn,SuppressionMode requested)
        {
            if(!PlayerAuraState.CanRequest(pawn)||!Enum.IsDefined(typeof(SuppressionMode),requested)||
                !CreatureGizmos.TryProfile(pawn,out var profile))
                return new AuraAvailability(SuppressionMode.Off,requested,"MSKF_AuraUnavailable".Translate(),0,0,false);
            var current=PlayerAuraState.ModeFor(pawn);
            return new AuraAvailability(current,requested,requested==SuppressionMode.Off?null:PlayerAuraState.Unavailable(pawn),
                profile.suppressionAura.radius,PlayerAuraState.DebugCooldown(pawn),PlayerAuraState.IsFunctioning(pawn,out _,out _));
        }
        public static bool TrySetMode(Pawn pawn,SuppressionMode requested)
        {
            if(!Query(pawn,requested).Available)return false;
            PlayerAuraState.Request(pawn,requested);
            return PlayerAuraState.ModeFor(pawn)==requested;
        }
    }
}
