using System;
using System.Collections.Generic;
using Verse;

namespace MSKF
{
    // Geometry is expressed in cells, relative to the creature's origin.
    public sealed class HitZoneSpec
    {
        public string id;
        public float offsetX;
        public float offsetZ;
        public float radius = 0.5f;
        public string bodyPart;
        public int bodyPartIndex;
    }

    // Optional race binding; opt-in experimental ground pathfinding and directional damage.
    public sealed class CreatureProfileDef : Def
    {
        public ThingDef race;
        // Optional body contract for creature mods; no hard-coded golem dependency.
        public BodyDef expectedBody;
        public bool requireDistinctBodyPartMappings;
        public float drawWidth = 1f;
        public float drawHeight = 1f;
        public int collisionWidth = 1;
        public int collisionLength = 1;
        public bool experimentalGroundCollision;
        public bool experimentalDirectionalCombat;
        public bool experimentalProjectileFootprint;
        public bool experimentalExplosionFootprint;
        public float frontDamageMultiplier = 1.25f;
        public float sideDamageMultiplier = 1.15f;
        public float rearDamageMultiplier = 0.60f;

        internal bool HasExpectedBody => expectedBody == null || race?.race?.body == expectedBody;

        internal bool ValidDirectionalCombat => race != null && HasExpectedBody &&
            DirectionalCombatMath.ValidFactor(frontDamageMultiplier) &&
            DirectionalCombatMath.ValidFactor(sideDamageMultiplier) &&
            DirectionalCombatMath.ValidFactor(rearDamageMultiplier);
        public bool allowGround = true;
        public bool allowLowFlight;
        public bool allowHighFlight;
        public bool allowJump;
        public List<PartAbilityRule> partAbilityRules = new List<PartAbilityRule>();
        public List<HitZoneSpec> hitZones = new List<HitZoneSpec>();

        private static bool Positive(float value) =>
            float.IsFinite(value) && value > 0f;

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (var error in base.ConfigErrors()) yield return error;
            if (!HasExpectedBody)
                yield return "bound race does not use expectedBody " + expectedBody.defName + ".";
            if (!Positive(drawWidth) || !Positive(drawHeight))
                yield return "draw dimensions must be finite and positive.";
            if (collisionWidth < 1 || collisionLength < 1)
                yield return "collision dimensions must be positive.";
            if (experimentalGroundCollision && (race == null || !FootprintMath.ValidSize(collisionWidth, collisionLength) ||
                !allowGround || allowLowFlight || allowHighFlight || allowJump))
                yield return "experimental collision requires a bound ground-only profile and an odd square (3, 5, 7 or 9 cells wide).";
            if (experimentalProjectileFootprint && FootprintCollision.RadiusFor(this) == 0)
                yield return "experimental projectile footprint requires an active-capable, bound ground-only square footprint.";
            if (experimentalExplosionFootprint && FootprintCollision.RadiusFor(this) == 0)
                yield return "experimental explosion footprint requires an active-capable, bound ground-only square footprint.";
            if (experimentalDirectionalCombat && !ValidDirectionalCombat)
                yield return "experimental directional combat requires a bound race and finite damage multipliers from 0.05 to 10.";
            if (!allowGround && !allowLowFlight && !allowHighFlight)
                yield return "at least one movement mode must be enabled.";
            foreach (var error in PartAbilityRules.ConfigErrors(this)) yield return error;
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
                        yield return "duplicate native body part for diagnostic zone " + zone.id + ".";
                }
            }
        }
    }
}
