using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MSKF
{
    public sealed class SuppressionAuraSpec
    {
        public float radius=30f;
        public bool affectHostile=true;
        public bool affectAllied;
        public bool affectNeutral;
        public bool affectSelf;
        public int durationTicks;
        public int cooldownTicks;
        public string requiredPartAbility;
        public List<string> excludedCategories=new List<string>();
        public List<AbilityDef> excludedAbilities=new List<AbilityDef>();
    }

    // Explicit classification for abilities using the native Ability cast path.
    // Other frameworks need their own adapter which calls SuppressionAura.IsSuppressed.
    public sealed class SuppressionAbilityExtension : DefModExtension
    {
        public string category;
        public bool immune;
    }

    internal static class SuppressionConfig
    {
        internal static IEnumerable<string> Errors(CreatureProfileDef profile)
        {
            if(profile.suppressionImmuneCategories==null)
                yield return "suppression immune categories must not be null.";
            else if(profile.suppressionImmuneCategories.Any(string.IsNullOrWhiteSpace)||
                profile.suppressionImmuneCategories.Distinct(StringComparer.Ordinal).Count()!=profile.suppressionImmuneCategories.Count)
                yield return "invalid or duplicate suppression immune category.";
            var aura=profile.suppressionAura;
            if(aura==null)yield break;
            if(profile.race==null||!SuppressionMath.ValidRadius(aura.radius)||aura.durationTicks<0||aura.cooldownTicks<0)
                yield return "suppression aura requires a bound race, radius (0,250] and nonnegative timings.";
            if(!string.IsNullOrEmpty(aura.requiredPartAbility)&&
                (profile.partAbilityRules==null||profile.partAbilityRules.Count(r=>r!=null&&r.id==aura.requiredPartAbility)!=1))
                yield return "suppression aura required part ability is missing or ambiguous.";
            if(aura.excludedCategories==null||aura.excludedCategories.Any(string.IsNullOrWhiteSpace)||
                aura.excludedCategories.Distinct(StringComparer.Ordinal).Count()!=aura.excludedCategories.Count)
                yield return "invalid suppression excluded categories.";
            if(aura.excludedAbilities==null||aura.excludedAbilities.Any(a=>a==null)||
                aura.excludedAbilities.Distinct().Count()!=aura.excludedAbilities.Count)
                yield return "invalid suppression excluded ability defs.";
        }
    }
}
