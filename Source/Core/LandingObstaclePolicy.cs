namespace MSKF
{
    // Pure decision policy. Native ThingDefs supply the classification; the flight
    // job commits approved destruction only after a complete touchdown inspection.
    public enum LandingObstacleKind { Ordinary, Tree, Fence, LowBuilding, Forbidden }
    public enum LandingObstacleDecision { Preserve, Crush, Block }

    public static class LandingObstaclePolicy
    {
        public static LandingObstacleDecision Decide(LandingObstacleKind kind, bool center,
            bool standable, bool passable, bool destructible, int maxHitPoints, int crushLimit,
            bool crushTrees, bool crushFences, bool crushLowBuildings, bool touchdown)
        {
            if (!passable || kind == LandingObstacleKind.Forbidden) return LandingObstacleDecision.Block;
            if (kind == LandingObstacleKind.Ordinary)
                return !center || standable ? LandingObstacleDecision.Preserve : LandingObstacleDecision.Block;
            if (kind == LandingObstacleKind.LowBuilding && (!center || standable))
                return LandingObstacleDecision.Preserve;

            // Takeoff never demolishes anything. The center must already be standable.
            if (!touchdown)
                return (!center || standable) ? LandingObstacleDecision.Preserve : LandingObstacleDecision.Block;

            bool permitted = kind == LandingObstacleKind.Tree ? crushTrees :
                kind == LandingObstacleKind.Fence ? crushFences :
                kind == LandingObstacleKind.LowBuilding && crushLowBuildings;
            return permitted && destructible && maxHitPoints > 0 && maxHitPoints <= crushLimit
                ? LandingObstacleDecision.Crush : LandingObstacleDecision.Block;
        }
    }
}
