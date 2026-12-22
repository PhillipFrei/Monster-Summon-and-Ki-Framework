using System;
using System.Collections.Generic;
using Verse;

namespace MSKF
{
    // Optional race binding; opt-in experimental ground pathfinding and directional damage.
    public sealed class CreatureProfileDef : Def
    {
        public ThingDef race;
        // Optional body contract for creature mods; no hard-coded golem dependency.
        public BodyDef expectedBody;
        public float drawWidth = 1f;
        public float drawHeight = 1f;
        public int collisionWidth = 1;
        public int collisionLength = 1;
        public bool independentPlayerControl;
        public bool experimentalGroundCollision;
        public bool unifiedMeleeCombat;
        public bool experimentalLowFlightCollision;
        public bool autonomousLowFlightCombat;
        // An empty list keeps legacy/native AI. NPC default is profile-specific,
        // player tactical autonomy is initially off.
        public List<MonsterAIMode> aiModes = new List<MonsterAIMode>();
        public MonsterAIMode defaultAIMode = MonsterAIMode.GroundCombat;
        // Opt-in capacity for large landings, independent of the provisional pawn stats.
        public int landingCrushMaxHitPoints;
        public float emergencyCrashDamage;
        public bool landingCrushTrees;
        public bool landingCrushFences;
        public bool landingCrushLowBuildings;
        public List<ThingDef> landingLowBuildings = new List<ThingDef>();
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
        public SuppressionAuraSpec suppressionAura;
        public List<string> suppressionImmuneCategories = new List<string>();
        public List<PartAbilityRule> partAbilityRules = new List<PartAbilityRule>();
        public List<DamageResistanceSpec> damageResistances = new List<DamageResistanceSpec>();
        public List<PartProtectionSpec> partProtectionRules = new List<PartProtectionSpec>();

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
                !allowGround || (allowLowFlight && !LowFlightCollision.ValidProfile(this)) || allowHighFlight || allowJump))
                yield return "experimental ground collision requires a bound odd square (3, 5, 7 or 9), ground movement and no other movement mode except explicitly enabled low flight.";
            if (experimentalLowFlightCollision && !LowFlightCollision.ValidProfile(this))
                yield return "low-flight collision requires a bound 1x1 or odd 3–9 square ground/low-flight profile, with ground collision for large sizes.";
            if (experimentalProjectileFootprint && (allowLowFlight || FootprintCollision.RadiusFor(this) == 0))
                yield return "experimental projectile footprint requires an active-capable, bound ground-only square footprint.";
            if (experimentalExplosionFootprint && (allowLowFlight || FootprintCollision.RadiusFor(this) == 0))
                yield return "experimental explosion footprint requires an active-capable, bound ground-only square footprint.";
            if (experimentalDirectionalCombat && !ValidDirectionalCombat)
                yield return "experimental directional combat requires a bound race and finite damage multipliers from 0.05 to 10.";
            if (!allowGround && !allowLowFlight && !allowHighFlight)
                yield return "at least one movement mode must be enabled.";
            if (independentPlayerControl && (race == null || race.race == null || !race.race.IsMechanoid))
                yield return "independent player control requires a bound mechanical race.";
            foreach (var error in LandingObstacles.ConfigErrors(this)) yield return error;
            foreach (var error in FlightHealth.ConfigErrors(this)) yield return error;
            foreach (var error in FlightCombatAI.ConfigErrors(this)) yield return error;
            foreach (var error in GroundMeleeCombat.ConfigErrors(this)) yield return error;
            foreach (var error in MonsterAI.ConfigErrors(this)) yield return error;
            foreach (var error in SuppressionConfig.Errors(this)) yield return error;
            foreach (var error in PartAbilityRules.ConfigErrors(this)) yield return error;
            foreach (var error in ProtectionRules.ConfigErrors(this)) yield return error;
        }
    }
}
