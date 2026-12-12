using System;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace MSKF
{
    // Explicit DevMode helper for a disposable save. Does not grant powers to
    // normal pawns automatically or bypass the actual native cast pipeline.
    internal static class AuraTestPreparation
    {
        [DebugAction("MSKF","Aura: Prepare selected colonist for psycast test",
            allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Prepare()
        {
            if(!Prefs.DevMode)return;
            var pawn=Find.Selector.SingleSelectedThing as Pawn;
            if(!ModsConfig.RoyaltyActive||pawn==null||!pawn.Spawned||pawn.Dead||
                pawn.Downed||pawn.Faction!=Faction.OfPlayer||!pawn.RaceProps.Humanlike||pawn.abilities==null)
            {Refuse("Select a living standing player colonist with Royalty active.");return;}
            try
            {
                var psycastType=typeof(Ability).Assembly.GetType("RimWorld.Psycast");
                // Look up actual loaded definitions, refuse modified/foreign classes
                // instead of silently substituting an unknown cast implementation.
                var def=new[]{"Stun","Burden"}.Select(DefDatabase<AbilityDef>.GetNamedSilentFail)
                    .FirstOrDefault(d=>d!=null&&psycastType!=null&&d.abilityClass==psycastType&&d.level==1);
                if(def==null)
                {Refuse("Native level-one Stun/Burden not found. Use an existing native Royalty psycaster.");return;}
                int before=PawnUtility.GetPsylinkLevel(pawn);
                if(before<1)PawnUtility.ChangePsylinkLevel(pawn,1-before,false);
                if(PawnUtility.GetPsylinkLevel(pawn)<1||pawn.psychicEntropy==null)
                {Refuse("Native psylink or psychic tracker unavailable after setup.");return;}
                if(pawn.abilities.GetAbility(def,false)==null)pawn.abilities.GainAbility(def);
                var ability=pawn.abilities.GetAbility(def,false);
                if(ability==null||ability.GetType()!=psycastType)
                {Refuse("The granted ability is not an exact native Psycast.");return;}
                pawn.psychicEntropy.OffsetPsyfocusDirectly(1f);
                pawn.psychicEntropy.RemoveAllEntropy();
                bool disabled=ability.GizmoDisabled(out string reason);
                Log.Message("[MSKF] AURA TEST READY: pawn="+pawn.ThingID+" ability="+def.defName+
                    " type="+ability.GetType().FullName+" psylink="+PawnUtility.GetPsylinkLevel(pawn)+
                    " gizmoDisabled="+disabled+" reason="+reason+" (test pawn modified; no cast performed)");
                Messages.Message("MSKF: "+def.label+" test prepared. Check ability outside aura first.",MessageTypeDefOf.NeutralEvent,false);
                AuraDiagnostics.ReportTarget(pawn);
            }
            catch(Exception ex){Log.Error("[MSKF] AURA TEST preparation failed: "+ex);}
        }
        private static void Refuse(string reason)
        {
            Log.Warning("[MSKF] AURA TEST refused: "+reason);
            Messages.Message("MSKF: "+reason,MessageTypeDefOf.RejectInput,false);
        }

        [DebugAction("MSKF","Aura: Check selected pawn native gizmos",
            allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void CheckGizmos()
        {
            if(!Prefs.DevMode)return;
            var pawn=Find.Selector.SingleSelectedThing as Pawn;
            if(pawn==null||!pawn.Spawned||pawn.abilities==null){Refuse("Select a spawned pawn with native abilities.");return;}
            try
            {
                AuraDiagnostics.ReportTarget(pawn);
                foreach(var ability in pawn.abilities.AllAbilitiesForReading.Take(64))
                {
                    if(ability==null||SuppressionNativeHooks.Category(ability)==null)continue;
                    bool disabled=ability.GizmoDisabled(out string reason);
                    Log.Message("[MSKF] AURA TEST GIZMO: pawn="+pawn.ThingID+" ability="+ability.def.defName+
                        " disabled="+disabled+" reason="+reason+" (actual native GizmoDisabled query; no cast)");
                }
            }
            catch(Exception ex){Log.Error("[MSKF] AURA TEST gizmo query failed: "+ex);}
        }
    }
}
