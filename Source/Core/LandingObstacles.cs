using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MSKF
{
    // Scoped to explicit large low-flight profiles. No shape change, automatic
    // ground destruction, radial damage, teleportation or new flight path search.
    internal static class LandingObstacles
    {
        internal static bool Configured(CreatureProfileDef profile) => profile != null &&
            (profile.landingCrushMaxHitPoints != 0 || profile.landingCrushTrees ||
             profile.landingCrushFences || profile.landingCrushLowBuildings ||
             (profile.landingLowBuildings != null && profile.landingLowBuildings.Count != 0));

        // Do not infer building height from graphics or hitpoints alone. Only explicit
        // small, non-roof-supporting, non-impassable, non-door definitions may be low.
        internal static bool SafeLowBuilding(ThingDef def) => def != null &&
            def.category == ThingCategory.Building && def.building != null && !def.holdsRoof &&
            def.passability != Traversability.Impassable &&
            def.size.x >= 1 && def.size.x <= 2 && def.size.z >= 1 && def.size.z <= 2 &&
            def.thingClass != null && !typeof(Building_Door).IsAssignableFrom(def.thingClass);

        internal static IEnumerable<string> ConfigErrors(CreatureProfileDef profile)
        {
            if (!Configured(profile)) yield break;
            if (!LowFlightCollision.ValidProfile(profile) || profile.collisionWidth <= 1)
                yield return "realistic landing obstacles require a registered large low-flight profile.";
            if (profile.landingCrushMaxHitPoints < 1 || profile.landingCrushMaxHitPoints > 10000)
                yield return "landingCrushMaxHitPoints must be 1..10000 for a configured landing policy.";
            if (profile.landingLowBuildings == null ||
                profile.landingLowBuildings.Any(def => !SafeLowBuilding(def)) ||
                profile.landingLowBuildings.Distinct().Count() != profile.landingLowBuildings.Count)
                yield return "landingLowBuildings must be unique explicit small, passable, non-roof-supporting non-door building defs.";
        }

        private static LandingObstacleKind Kind(Thing thing, CreatureProfileDef profile, bool center)
        {
            var def = thing.def;
            if (def.passability == Traversability.Impassable || def.holdsRoof || thing is Building_Door || thing is Blueprint || thing is Frame)
                return LandingObstacleKind.Forbidden;
            if (thing is Plant && def.plant?.IsTree == true)
                return def.plant.treeCategory == TreeCategory.Super
                    ? LandingObstacleKind.Forbidden : LandingObstacleKind.Tree;
            // Native tree death creates a pass-through-only stump. Keep it around
            // the creature, but remove a standard stump in the one native pawn cell.
            if (center && def.plant?.isStump == true &&
                (def.defName == "SmashedStump" || def.defName == "ChoppedStump"))
                return LandingObstacleKind.Tree;
            if (def.category == ThingCategory.Building)
            {
                if (!SafeLowBuilding(def)) return LandingObstacleKind.Forbidden;
                if (def.building.isFence && def.size.x == 1 && def.size.z == 1)
                    return LandingObstacleKind.Fence;
                return profile.landingLowBuildings.Contains(def)
                    ? LandingObstacleKind.LowBuilding : LandingObstacleKind.Forbidden;
            }
            return LandingObstacleKind.Ordinary;
        }

        internal static LandingObstacleDecision Decide(Thing thing, CreatureProfileDef profile,
            bool center, bool touchdown)
        {
            var def = thing.def;
            bool destructible = def.destroyable && def.useHitPoints && thing.Spawned && !thing.Destroyed;
            return LandingObstaclePolicy.Decide(Kind(thing, profile, center), center,
                def.passability == Traversability.Standable, def.passability != Traversability.Impassable,
                destructible, destructible ? thing.MaxHitPoints : 0, profile.landingCrushMaxHitPoints,
                profile.landingCrushTrees, profile.landingCrushFences, profile.landingCrushLowBuildings, touchdown);
        }
    }
}
