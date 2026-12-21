using System;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace MSKF
{
    // Dev-only spawn helpers; no alteration to normal PawnGenerator or faction relations.
    // Existing native debug spawn is left intact.
    public static class TestCreatureSpawn
    {
        [DebugAction("MSKF", "Spawn player test golem", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Player() => Spawn(0);

        [DebugAction("MSKF", "Spawn neutral test golem", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Neutral() => Spawn(1);

        [DebugAction("MSKF", "Spawn hostile test golem", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Hostile() => Spawn(2);

        private static void Spawn(int relation)
        {
            var map = Find.CurrentMap;
            if (!Prefs.DevMode || map == null) return;
            try
            {
                var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("MSKF_TestGolem");
                if (kind == null) { Log.Warning("[MSKF] Test golem definition missing."); return; }
                var profiles = DefDatabase<CreatureProfileDef>.AllDefsListForReading.Where(p => p.race == kind.race).ToArray();
                if (profiles.Length != 1 || profiles[0].ConfigErrors().Any())
                { Log.Warning("[MSKF] Test golem needs one valid profile."); return; }
                if (relation == 0 && (!ModsConfig.BiotechActive || !IndependentPlayerControl.IsReady))
                {
                    string reason = !ModsConfig.BiotechActive ? "Biotech inactive" : "independent-control hooks unavailable (see startup log)";
                    Log.Warning("[MSKF] Player test spawn refused: " + reason);
                    Messages.Message("MSKF: " + reason, MessageTypeDefOf.RejectInput, false);
                    return;
                }
                var player = Faction.OfPlayer;
                if (player == null) return;
                Faction faction = relation == 0 ? player :
                    Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f =>
                        f != player && !f.Hidden && !f.defeated &&
                        f.RelationKindWith(player) == (relation == 1 ? FactionRelationKind.Neutral : FactionRelationKind.Hostile));
                if (relation == 2 && Faction.OfMechanoids != null &&
                    Faction.OfMechanoids.RelationKindWith(player) == FactionRelationKind.Hostile)
                    faction = Faction.OfMechanoids;
                if (faction == null)
                { Log.Warning("[MSKF] No existing faction with the requested relation; no spawn."); return; }

                var cell = UI.MouseCell();
                int radius = FootprintCollision.RadiusFor(profiles[0]);
                for (int dx = -radius; dx <= radius; dx++)
                    for (int dz = -radius; dz <= radius; dz++)
                    {
                        var test = new IntVec3(cell.x + dx, 0, cell.z + dz);
                        if (!test.InBounds(map) || !test.Standable(map) || test.GetFirstPawn(map) != null ||
                            test.GetThingList(map).Any(t => t.def.category == ThingCategory.Building))
                        { Log.Warning("[MSKF] Test spawn refused: footprint not clear at " + test); return; }
                    }
                foreach (var other in map.mapPawns.AllPawnsSpawned)
                {
                    var otherProfile = DefDatabase<CreatureProfileDef>.AllDefsListForReading.FirstOrDefault(p => p.race == other.def);
                    int otherRadius = FootprintCollision.RadiusFor(otherProfile);
                    if (Math.Abs(other.Position.x-cell.x) <= radius+otherRadius &&
                        Math.Abs(other.Position.z-cell.z) <= radius+otherRadius)
                    { Log.Warning("[MSKF] Test spawn refused: overlapping pawn footprint."); return; }
                }
                var pawn = PawnGenerator.GeneratePawn(kind, faction);
                GenSpawn.Spawn(pawn, cell, map);
                Log.Message("[MSKF] Test golem spawned: " + pawn.ThingID + " faction=" + faction.Name +
                    " relation=" + relation + " at " + cell + " playerControlled=" + pawn.IsPlayerControlled +
                    " drafter=" + (pawn.drafter != null));
            }
            catch (Exception ex) { Log.Error("[MSKF] Test golem spawn failed: " + ex); }
        }
    }
}
