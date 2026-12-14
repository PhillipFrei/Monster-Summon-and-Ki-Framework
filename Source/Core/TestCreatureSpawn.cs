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

        [DebugAction("MSKF","Spawn player rumpf test 1x1",actionType=DebugActionType.ToolMap,allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Rumpf1x1()=>Spawn(0,"MSKF_RumpfTest1x1");

        [DebugAction("MSKF","Spawn player rumpf test 2x2",actionType=DebugActionType.ToolMap,allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Rumpf2x2()=>Spawn(0,"MSKF_RumpfTest2x2");

        [DebugAction("MSKF","Spawn player rumpf test 2x3",actionType=DebugActionType.ToolMap,allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Rumpf2x3()=>Spawn(0,"MSKF_RumpfTest2x3");

        [DebugAction("MSKF","Spawn player rumpf test 3x4",actionType=DebugActionType.ToolMap,allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Rumpf3x4()=>Spawn(0,"MSKF_RumpfTest3x4");

        [DebugAction("MSKF","Spawn player rumpf test 3x5",actionType=DebugActionType.ToolMap,allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Rumpf3x5()=>Spawn(0,"MSKF_RumpfTest3x5");

        [DebugAction("MSKF","Spawn player rumpf test 5x5",actionType=DebugActionType.ToolMap,allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Rumpf5x5()=>Spawn(0,"MSKF_RumpfTest5x5");

        [DebugAction("MSKF","Spawn player rumpf test 7x7",actionType=DebugActionType.ToolMap,allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Rumpf7x7()=>Spawn(0,"MSKF_RumpfTest7x7");

        [DebugAction("MSKF","Spawn player rumpf test 9x9",actionType=DebugActionType.ToolMap,allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Rumpf9x9()=>Spawn(0,"MSKF_RumpfTest9x9");

        private static void Spawn(int relation,string kindName="MSKF_TestGolem")
        {
            var map = Find.CurrentMap;
            if (!Prefs.DevMode || map == null) return;
            try
            {
                var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(kindName);
                if (kind == null) { Log.Warning("[MSKF] Test golem definition missing."); return; }
                var profiles = DefDatabase<CreatureProfileDef>.AllDefsListForReading.Where(p => p.race == kind.race).ToArray();
                if (profiles.Length != 1 || profiles[0].ConfigErrors().Any())
                { Log.Warning("[MSKF] Test golem needs one valid profile."); return; }
                if (relation == 0 && !IndependentPlayerControl.IsReady)
                {
                    string reason = "independent-control hooks unavailable (see startup log)";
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
                if (faction == null)
                { Log.Warning("[MSKF] No existing faction with the requested relation; no spawn."); return; }

                var cell = UI.MouseCell();
                var state=map.GetComponent<FootprintCollision>();
                var profile=profiles[0];
                if(state==null||!state.Active&&FootprintCollision.RadiusFor(profile)>0)
                {Log.Warning("[MSKF] Test spawn refused: collision hooks unavailable.");return;}
                var envelope=FootprintCollision.SpawnEnvelope(profile,cell);
                if(!state.SpaceFree(envelope))
                {Log.Warning("[MSKF] Test spawn refused: rotation envelope not clear.");return;}
                var pawn=PawnGenerator.GeneratePawn(kind,faction);
                if(!state.SpaceFree(envelope))
                {pawn.Destroy(DestroyMode.Vanish);return;}
                GenSpawn.Spawn(pawn,cell,map);
                if(pawn.Position!=cell||FootprintCollision.RadiusFor(profile)>0&&!state.CanOccupy(pawn,cell))
                {
                    pawn.Destroy(DestroyMode.Vanish);
                    Log.Warning("[MSKF] Test spawn cancelled: native placement changed or footprint occupied.");
                    return;
                }
                Log.Message("[MSKF] Test golem spawned: " + pawn.ThingID + " faction=" + faction.Name +
                    " relation=" + relation + " at " + cell + " playerControlled=" + pawn.IsPlayerControlled +
                    " drafter=" + (pawn.drafter != null));
            }
            catch (Exception ex) { Log.Error("[MSKF] Test golem spawn failed: " + ex); }
        }
    }
}
