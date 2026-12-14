using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace MSKF
{
    public sealed class AbilityPartSpec
    {
        public string bodyPart;
        public int bodyPartIndex;
        public float minimumHealthFraction=.25f;
    }

    public sealed class AbilityPartGroup
    {
        public int minimumAvailable=1;
        public List<AbilityPartSpec> parts=new List<AbilityPartSpec>();
    }

    public sealed class PartAbilityRule
    {
        public string id;
        public List<AbilityPartGroup> groups=new List<AbilityPartGroup>();
    }

    public enum PartAbilityStatus { NotConfigured, Available, Blocked, Invalid }

    // Public, read-only evaluation API for future ability modules. Never modifies health.
    // Native part records are resolved against the complete BodyDef, not a filtered list.
    public static class PartAbilityRules
    {
        internal static IEnumerable<string> ConfigErrors(CreatureProfileDef profile)
        {
            var rules=profile.partAbilityRules;
            if(rules==null) { yield return "partAbilityRules must not be null."; yield break; }
            if(rules.Count==0)yield break;
            if(profile.race?.race?.body==null)yield return "part ability rules require a bound body.";
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var rule in rules)
            {
                if(rule==null){yield return "null part ability rule.";continue;}
                if(string.IsNullOrWhiteSpace(rule.id)||!ids.Add(rule.id))
                    yield return "part ability IDs must be nonempty and unique.";
                if(rule.groups==null||rule.groups.Count==0)
                {yield return "part ability "+rule.id+" requires a nonempty group list.";continue;}
                foreach(var group in rule.groups)
                {
                    if(group==null||group.parts==null||group.minimumAvailable<1||
                        group.minimumAvailable>group.parts.Count)
                    {yield return "invalid part group/minimum for "+rule.id;continue;}
                    var seen=new HashSet<BodyPartRecord>();
                    foreach(var spec in group.parts)
                    {
                        if(spec==null||!float.IsFinite(spec.minimumHealthFraction)||
                            spec.minimumHealthFraction<0||spec.minimumHealthFraction>1)
                        {yield return "invalid part/health threshold for "+rule.id;continue;}
                        var part=BodyPartMapping.Resolve(profile.race,spec.bodyPart,spec.bodyPartIndex);
                        if(part==null||!seen.Add(part))
                            yield return "missing or duplicate body part in group "+rule.id+": "+spec.bodyPart;
                    }
                }
            }
        }

        public static PartAbilityStatus Evaluate(Pawn pawn,CreatureProfileDef profile,string id,out string reason)
        {
            reason="";
            if(profile==null||profile.partAbilityRules==null||string.IsNullOrWhiteSpace(id))
            {reason="invalid profile/rule ID";return PartAbilityStatus.Invalid;}
            // Native consciousness, movement, tool availability and other gates remain.
            if(!profile.experimentalAnatomyEffects)
            {
                if(pawn==null||pawn.def!=profile.race||pawn.health?.hediffSet==null)
                {reason="invalid pawn binding";return PartAbilityStatus.Invalid;}
                if(pawn.Dead){reason="dead";return PartAbilityStatus.Blocked;}
                reason="custom anatomical effects deferred";
                return PartAbilityStatus.Available;
            }
            var matches=profile.partAbilityRules.Where(r=>r!=null&&r.id==id).ToArray();
            if(matches.Length==0)return PartAbilityStatus.NotConfigured;
            if(matches.Length!=1||pawn==null||pawn.def!=profile.race||pawn.health?.hediffSet==null)
            {reason="invalid rule/pawn binding";return PartAbilityStatus.Invalid;}
            if(pawn.Dead){reason="dead";return PartAbilityStatus.Blocked;}
            var rule=matches[0];
            if(rule.groups==null||rule.groups.Count==0)
            {reason="empty groups";return PartAbilityStatus.Invalid;}
            var surviving=new HashSet<BodyPartRecord>(pawn.health.hediffSet.GetNotMissingParts());
            for(int i=0;i<rule.groups.Count;i++)
            {
                var group=rule.groups[i];
                if(group==null||group.parts==null||group.minimumAvailable<1||
                    group.minimumAvailable>group.parts.Count)
                {reason="invalid group "+i;return PartAbilityStatus.Invalid;}
                var distinct=new HashSet<BodyPartRecord>();
                int available=0;
                foreach(var spec in group.parts)
                {
                    if(spec==null||!float.IsFinite(spec.minimumHealthFraction)||
                        spec.minimumHealthFraction<0||spec.minimumHealthFraction>1)
                    {reason="invalid part threshold";return PartAbilityStatus.Invalid;}
                    var part=BodyPartMapping.Resolve(profile.race,spec.bodyPart,spec.bodyPartIndex);
                    if(part==null||!distinct.Add(part))
                    {reason="unresolved or repeated part "+spec.bodyPart;return PartAbilityStatus.Invalid;}
                    if(surviving.Contains(part)&&PartAbilityMath.Usable(
                        pawn.health.hediffSet.GetPartHealth(part),part.def.GetMaxHealth(pawn),spec.minimumHealthFraction))
                        available++;
                }
                if(available<group.minimumAvailable)
                {reason="group "+(i+1)+": "+available+"/"+group.minimumAvailable+" usable";return PartAbilityStatus.Blocked;}
            }
            return PartAbilityStatus.Available;
        }
    }
}
