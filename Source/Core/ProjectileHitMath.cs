namespace MSKF
{
    // Geometry policy: a native empty terminal impact can only be promoted at the actual
    // endpoint, never because its infinite ray passed through a zone earlier in flight.
    public static class ProjectileHitMath
    {
        public static bool EndpointInside(double x,double z,double cx,double cz,double r) =>
            HitRayMath.FirstContact(x,z,x,z,cx,cz,r,out _);

        public static bool CanPromote(bool enabled,bool shield,bool nativeHit,bool intendedEligible,
            bool atUsedDestination,bool clearCell,bool nativeCanHit,bool endpointInside) =>
            enabled && !shield && !nativeHit && intendedEligible && atUsedDestination &&
            clearCell && nativeCanHit && endpointInside;
    }
}
