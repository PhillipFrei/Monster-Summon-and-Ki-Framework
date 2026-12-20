using System;

namespace MSKF
{
    // Pure policy for the whole square footprint. No anatomical or sub-hitbox geometry.
    public static class ProjectileFootprintMath
    {
        public static bool OuterCellInside(int x, int z, int cx, int cz, int radius) =>
            radius >= 1 && radius <= 4 && (x != cx || z != cz) &&
            FootprintMath.Contains(cx, cz, x, z, radius);

        public static bool AtTerminal(float x, float z, float destinationX, float destinationZ, int ticksToImpact)
        {
            return ticksToImpact <= 0 && float.IsFinite(x) && float.IsFinite(z) &&
                float.IsFinite(destinationX) && float.IsFinite(destinationZ) &&
                Math.Abs(x - destinationX) <= 0.01f && Math.Abs(z - destinationZ) <= 0.01f;
        }

        // All of these conditions must hold before native Bullet.Impact may be given
        // the intended pawn instead of null. Native interception is never replaced.
        public static bool CanPromote(bool enabled, bool shield, bool nativeHit, bool intendedEligible,
            bool atCellDestination, bool clearCell, bool nativeCanHit, bool outerCell) =>
            enabled && !shield && !nativeHit && intendedEligible && atCellDestination &&
            clearCell && nativeCanHit && outerCell;

        // Native ExactRotation is destination minus origin; the sector expects the
        // reverse direction (from the defender towards the launch side).
        public static AttackSector FromFlight(float originX, float originZ,
            float destinationX, float destinationZ, int rotation) =>
            DirectionalCombatMath.FromSource(originX - destinationX, originZ - destinationZ, rotation);
    }
}
