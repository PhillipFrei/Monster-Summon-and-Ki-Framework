using System;
using System.Collections.Generic;
using Verse;

namespace MSKF
{
    public sealed class DamageResistanceSpec
    {
        public DamageDef damageDef;
        public float multiplier=1f;
    }

    public sealed class PartProtectionSpec
    {
        public string bodyPart;
        public int bodyPartIndex;
        public DamageDef damageDef;
        public float resistanceOverride=-1f;
        public float extraArmor;
    }

    // Compiled once at explicit activation. Exact DamageDef and full BodyDef record
    // keys avoid accidental wildcard matches and duplicate application.
    internal sealed class CompiledProtection
    {
        private readonly Dictionary<DamageDef,float> global=new Dictionary<DamageDef,float>();
        private readonly Dictionary<(BodyPartRecord,DamageDef),PartProtectionSpec> local=
            new Dictionary<(BodyPartRecord,DamageDef),PartProtectionSpec>();

        internal CompiledProtection(CreatureProfileDef profile)
        {
            foreach(var r in profile.damageResistances)global.Add(r.damageDef,r.multiplier);
            if(profile.experimentalAnatomyEffects) foreach(var r in profile.partProtectionRules)
                local.Add((BodyPartMapping.Resolve(profile.race,r.bodyPart,r.bodyPartIndex),r.damageDef),r);
        }

        internal bool TryGet(DamageDef damage,BodyPartRecord part,out float factor,out float localFactor,out float armor)
        {
            factor=1;localFactor=-1;armor=0;
            if(damage==null)return false;
            bool matched=global.TryGetValue(damage,out float configured);
            if(matched)factor=configured;
            if(part!=null&&local.TryGetValue((part,damage),out var rule))
            {localFactor=rule.resistanceOverride;armor=rule.extraArmor;matched=true;}
            return matched;
        }
    }

    internal static class ProtectionRules
    {
        internal static IEnumerable<string> ConfigErrors(CreatureProfileDef profile)
        {
            if(profile.damageResistances==null||profile.partProtectionRules==null)
            {yield return "protection lists must not be null.";yield break;}
            if((profile.damageResistances.Count>0||profile.partProtectionRules.Count>0)&&profile.race==null)
                yield return "protection rules require a bound race.";
            var global=new HashSet<DamageDef>();
            foreach(var r in profile.damageResistances)
            {
                if(r==null||r.damageDef==null||!ProtectionMath.ValidMultiplier(r.multiplier))
                {yield return "invalid global resistance rule.";continue;}
                if(!global.Add(r.damageDef))yield return "duplicate resistance for "+r.damageDef.defName;
            }
            var local=new HashSet<(BodyPartRecord,DamageDef)>();
            foreach(var r in profile.partProtectionRules)
            {
                if(r==null||r.damageDef==null||!ProtectionMath.ValidOverride(r.resistanceOverride)||
                    !ProtectionMath.ValidArmor(r.extraArmor))
                {yield return "invalid body part protection rule.";continue;}
                var part=BodyPartMapping.Resolve(profile.race,r.bodyPart,r.bodyPartIndex);
                if(part==null||!local.Add((part,r.damageDef)))
                    yield return "unresolved or duplicate body part protection: "+r.bodyPart+"/"+r.damageDef.defName;
            }
        }
    }
}
