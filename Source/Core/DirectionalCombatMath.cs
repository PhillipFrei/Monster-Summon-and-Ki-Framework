using System;

namespace MSKF
{
    public enum AttackSector { Unknown, Front, Side, Rear }

    // Positive Z is north, positive X east. A source vector points FROM defender TO attacker.
    public static class DirectionalCombatMath
    {
        public static AttackSector FromSource(float dx, float dz, int rotation)
        {
            if (!float.IsFinite(dx) || !float.IsFinite(dz) || (dx == 0f && dz == 0f))
                return AttackSector.Unknown;
            float forward, lateral;
            switch (rotation)
            {
                case 0: forward = dz; lateral = dx; break;
                case 1: forward = dx; lateral = -dz; break;
                case 2: forward = -dz; lateral = -dx; break;
                case 3: forward = -dx; lateral = dz; break;
                default: return AttackSector.Unknown;
            }
            // Front/rear each cover 90 degrees, including their 45-degree boundaries.
            if (Math.Abs(forward) >= Math.Abs(lateral))
                return forward > 0f ? AttackSector.Front : AttackSector.Rear;
            return AttackSector.Side;
        }

        public static float Factor(AttackSector sector, float front, float side, float rear)
        {
            switch (sector)
            {
                case AttackSector.Front: return front;
                case AttackSector.Side: return side;
                case AttackSector.Rear: return rear;
                default: return 1f;
            }
        }

        public static bool ValidFactor(float factor) =>
            float.IsFinite(factor) && factor >= 0.05f && factor <= 10f;
    }
}
