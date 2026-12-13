using System;
using System.Collections.Generic;
using Verse;

namespace MSKF
{
    // Geometry is expressed in cells, relative to the creature's origin.
    public sealed class HitZoneSpec
    {
        public float sideShift;
        public string id;
        public float offsetX;
        public float offsetZ;
        public float radius = 0.5f;
        public string bodyPart;
        public int bodyPartIndex;
    }

    // AP29: Framework identity is separate from native RaceProperties.
    // These are declarative policies; non-native policies must not be used as
    // proof that native need/health/age behaviour has already been replaced.
    public enum CreatureNature { Biological, Magical, Mechanical, Undead }
    public enum CreatureNutrition { Native, None, Food }
    public enum CreatureEnergy { Native, None, Custom }
    public enum CreatureHealing { Native, None, Biological, Repair, Magical }
    public enum CreatureAging { Native, None, Biological }
    public enum CreatureBleeding { Native, None, Biological }

    public sealed class CreatureLifeProfile
    {
        public List<CreatureNature> natures = new List<CreatureNature>();
        public CreatureNutrition nutrition = CreatureNutrition.Native;
        public CreatureEnergy energy = CreatureEnergy.Native;
        public CreatureHealing healing = CreatureHealing.Native;
        public CreatureAging aging = CreatureAging.Native;
        public CreatureBleeding bleeding = CreatureBleeding.Native;

        public bool HasNature(CreatureNature nature) => natures != null && natures.Contains(nature);

        internal IEnumerable<string> ConfigErrors()
        {
            if (natures == null || natures.Count == 0)
                yield return "life profile requires at least one creature nature.";
            else
            {
                var seen = new HashSet<CreatureNature>();
                foreach (var nature in natures)
                    if (!Enum.IsDefined(typeof(CreatureNature), nature) || !seen.Add(nature))
                        yield return "invalid or duplicate creature nature: " + nature;
            }
            if (!Enum.IsDefined(typeof(CreatureNutrition), nutrition) ||
                !Enum.IsDefined(typeof(CreatureEnergy), energy) ||
                !Enum.IsDefined(typeof(CreatureHealing), healing) ||
                !Enum.IsDefined(typeof(CreatureAging), aging) ||
                !Enum.IsDefined(typeof(CreatureBleeding), bleeding))
                yield return "invalid life policy.";
        }
    }

    // Optional race binding; experimental features are explicit opt-ins.
    public sealed class CreatureProfileDef : Def
    {
        public ThingDef race;
        // Null preserves legacy/native semantics. Resistances remain independent in damageResistances.
        public CreatureLifeProfile life;
        public float drawWidth = 1f;
        public float drawHeight = 1f;
        public int collisionWidth = 1;
        public int collisionLength = 1;
        public bool independentPlayerControl;
        public bool experimentalGroundCollision;
        public bool experimentalMeleeHitZones;
        public bool experimentalProjectileHitZones;
        public bool experimentalExplosionHitZones;
        public bool requireDistinctBodyPartMappings;
        public bool allowGround = true;
        public bool allowLowFlight;
        public bool allowHighFlight;
        public bool allowJump;
        public bool partVisuals;
        public float fortressFactor=1;
        public int guardRange=10;
        public int scanRange=25;
        public List<ActiveDef> activeSkills = new List<ActiveDef>();
        public SuppressionAuraSpec suppressionAura;
        public List<string> suppressionImmuneCategories = new List<string>();
        public List<DamageResistanceSpec> damageResistances = new List<DamageResistanceSpec>();
        public List<PartProtectionSpec> partProtectionRules = new List<PartProtectionSpec>();
        public List<PartAbilityRule> partAbilityRules = new List<PartAbilityRule>();
        public List<HitZoneSpec> hitZones = new List<HitZoneSpec>();

        private static bool Positive(float value) =>
            float.IsFinite(value) && value > 0f;

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (var error in base.ConfigErrors()) yield return error;
            if (life != null)
                foreach (var error in life.ConfigErrors()) yield return error;
            if(!Positive(fortressFactor)||fortressFactor>1)yield return "Invalid fortress damage factor";
            if (!Positive(drawWidth) || !Positive(drawHeight))
                yield return "draw dimensions must be finite and positive.";
            if (collisionWidth < 1 || collisionLength < 1)
                yield return "collision dimensions must be positive.";
            if (experimentalGroundCollision && (race == null || !FootprintMath.ValidSize(collisionWidth, collisionLength) ||
                !allowGround || allowLowFlight || allowHighFlight || allowJump))
                yield return "experimental collision requires a bound ground-only profile and an odd square (3, 5, 7 or 9 cells wide).";
            if (experimentalMeleeHitZones && (race == null || hitZones == null || hitZones.Count == 0))
                yield return "experimental melee routing requires a race and mapped hit zones.";
            if (experimentalProjectileHitZones && (race == null || hitZones == null || hitZones.Count == 0))
                yield return "experimental projectile routing requires a race and mapped hit zones.";
            if (experimentalExplosionHitZones && (race == null || hitZones == null || hitZones.Count == 0))
                yield return "experimental explosion routing requires a race and mapped hit zones.";
            if (!allowGround && !allowLowFlight && !allowHighFlight)
                yield return "at least one movement mode must be enabled.";
            if (independentPlayerControl && (race == null || race.race == null || !race.race.IsMechanoid))
                yield return "independent player control requires a bound mechanical race in this prototype.";
            foreach (var error in PartAbilityRules.ConfigErrors(this)) yield return error;
            foreach (var error in ProtectionRules.ConfigErrors(this)) yield return error;
            foreach (var error in SuppressionConfig.Errors(this)) yield return error;
            if (hitZones == null)
            {
                yield return "hitZones must not be null.";
                yield break;
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var mappedParts = new HashSet<BodyPartRecord>();
            foreach (var zone in hitZones)
            {
                if (zone == null) { yield return "null hit zone."; continue; }
                if (string.IsNullOrWhiteSpace(zone.id) || !ids.Add(zone.id))
                    yield return "hit-zone IDs must be nonempty and unique.";
                if (!Positive(zone.radius) || !float.IsFinite(zone.offsetX) || !float.IsFinite(zone.offsetZ))
                    yield return "hit-zone geometry must be finite with a positive radius.";
                if (race != null && (string.IsNullOrWhiteSpace(zone.bodyPart) || zone.bodyPartIndex < 0))
                    yield return "bound hit zone requires a body part name and nonnegative index.";
                else if (race != null)
                {
                    var part = BodyPartMapping.Resolve(race, zone);
                    if (part == null)
                        yield return "unresolved native body part for zone " + zone.id + ": " + zone.bodyPart + "[" + zone.bodyPartIndex + "]";
                    else if (requireDistinctBodyPartMappings && !mappedParts.Add(part))
                        yield return "duplicate native body part for zone " + zone.id + " in distinct-mapping profile.";
                }
            }
        }
    }
}
