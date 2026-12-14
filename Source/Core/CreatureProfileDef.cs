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
        // Explicit opt-in; future weapon-using creatures keep native generation.
        public bool preventWeaponGeneration;
        public bool experimentalGroundCollision;
        // Ground body contact only; never selects an anatomical hit part.
        public bool rumpfCombatContact;
        public bool experimentalMeleeHitZones;
        public bool experimentalProjectileHitZones;
        public bool experimentalExplosionHitZones;
        public bool requireDistinctBodyPartMappings;
        public bool allowGround = true;
        public bool allowLowFlight;
        public bool allowHighFlight;
        public bool allowJump;
        // Deferred anatomical effects are opt-in, independent from the native BodyDef.
        public bool experimentalAnatomyEffects;
        public bool partVisuals;
        internal bool UsesGeometricHitZones => experimentalMeleeHitZones ||
            experimentalProjectileHitZones || experimentalExplosionHitZones;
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
            if (life != null && race?.race != null)
            {
                var props = race.race;
                // The native XML must agree with the declared food/energy policy.
                // Never reclassify another race or create unsupported resource trackers.
                if (life.nutrition == CreatureNutrition.None && props.EatsFood ||
                    life.nutrition == CreatureNutrition.Food && !props.EatsFood)
                    yield return "life nutrition disagrees with native race foodType.";
                if (props.IsMechanoid && !life.UsesNativePolicies)
                    yield return "native mechanoids may only declare native life policies.";
                if (life.energy == CreatureEnergy.Custom)
                    yield return "custom energy has no registered implementation in Alpha17.2.";
                if (life.healing == CreatureHealing.Biological && !props.IsFlesh)
                    yield return "biological healing requires an organic native flesh type.";
                if (life.bleeding == CreatureBleeding.Biological && (!props.IsFlesh || props.bleedRateFactor <= 0))
                    yield return "biological bleeding requires an organic race with positive bleed rate.";
            }
            if(!Positive(fortressFactor)||fortressFactor>1)yield return "Invalid fortress damage factor";
            if (!Positive(drawWidth) || !Positive(drawHeight))
                yield return "draw dimensions must be finite and positive.";
            if (collisionWidth < 1 || collisionLength < 1)
                yield return "collision dimensions must be positive.";
            if (experimentalGroundCollision && (race == null || !RumpfRect.ValidSize(collisionWidth, collisionLength) ||
                !allowGround || allowLowFlight || allowHighFlight || allowJump))
                yield return "ground collision requires a bound ground-only profile and dimensions from 1 to 9 cells.";
            if(rumpfCombatContact&&(!experimentalGroundCollision||UsesGeometricHitZones))
                yield return "rumpf combat contact requires ground collision and no geometric hit-zone routing.";
            if (experimentalMeleeHitZones && (race == null || hitZones == null || hitZones.Count == 0))
                yield return "experimental melee routing requires a race and mapped hit zones.";
            if (experimentalProjectileHitZones && (race == null || hitZones == null || hitZones.Count == 0))
                yield return "experimental projectile routing requires a race and mapped hit zones.";
            if (experimentalExplosionHitZones && (race == null || hitZones == null || hitZones.Count == 0))
                yield return "experimental explosion routing requires a race and mapped hit zones.";
            if (!allowGround && !allowLowFlight && !allowHighFlight)
                yield return "at least one movement mode must be enabled.";
            if (independentPlayerControl && (race == null || race.race == null || race.race.IsMechanoid || race.race.Humanlike))
                yield return "independent player control requires a bound non-humanlike, non-mechanoid race.";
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
