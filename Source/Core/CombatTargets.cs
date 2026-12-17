using RimWorld;
using Verse;

namespace MSKF
{
    // Explicit player orders may target neutral or factionless pawns.
    // Autonomous orders retain their prior hostility / wild-roll policy.
    internal static class CombatTargets
    {
        private static bool ProtectedSide(Pawn source,Pawn target)
        {
            var faction=source.Faction;
            return faction!=null&&(target.Faction==faction||target.HostFaction==faction||
                target.Faction!=null&&target.Faction.RelationKindWith(faction)==FactionRelationKind.Ally);
        }

        internal static bool Damageable(Pawn source,Pawn target,bool manual,bool friendlyFire=false,bool wildRoll=false)
        {
            return source!=null&&target!=null&&source!=target&&!target.Dead&&
                ActiveMath.PawnDamage(target.HostileTo(source),wildRoll&&target.Faction==null&&target.RaceProps.Animal,
                    friendlyFire,manual,ProtectedSide(source,target));
        }

        internal static bool Attackable(Pawn source,Pawn target,bool manual)
        {
            return source!=null&&target!=null&&target.Spawned&&target.Map==source.Map&&!target.Downed&&
                Damageable(source,target,manual);
        }
    }
}
