using System;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace MSKF
{
    // Deliberately opt-in dev tools; no projectile or global damage interception.
    public static class HitZoneDebugActions
    {
        [DebugAction("MSKF", "Legacy: Probe geometric hit zone", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Probe() { Test(false); }

        [DebugAction("MSKF", "Legacy: Damage geometric hit zone (5 blunt)", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Damage() { Test(true); }

        private static void Test(bool damage)
        {
            if (Find.CurrentMap == null) return;
            var point = UI.MouseMapPosition();
            Pawn victim = null;
            HitZoneSpec best = null;
            float bestScore = float.PositiveInfinity;
            var profiles = DefDatabase<CreatureProfileDef>.AllDefsListForReading;
            foreach (var pawn in Find.CurrentMap.mapPawns.AllPawnsSpawned)
            {
                if (pawn.Dead) continue;
                var profile = profiles.FirstOrDefault(p => p.race == pawn.def);
                if (profile == null || !profile.UsesGeometricHitZones) continue;
                if (pawn.Rotation.AsInt > 3) continue;
                var pos = pawn.DrawPos;
                var local = HitZoneResolver.ToLocal(point.x - pos.x, point.z - pos.z, pawn.Rotation.AsInt);
                var zone = HitZoneResolver.Resolve(profile, local.x, local.y, out float score);
                if (zone != null && score < bestScore)
                {
                    victim = pawn; best = zone; bestScore = score;
                }
            }
            if (victim == null)
            {
                Log.Message("[MSKF] Hit probe MISS; requires an opted-in geometric profile. For native anatomy select the creature and use the MSKF Dev menu.");
                return;
            }
            // Index is taken from the full stable body definition, never from surviving parts.
            var part = BodyPartMapping.Resolve(victim.def, best);
            if (part == null || !victim.health.hediffSet.GetNotMissingParts().Contains(part))
            {
                Log.Warning("[MSKF] Hit probe zone " + best.id + ": no surviving mapped body part. No damage.");
                return;
            }
            Log.Message("[MSKF] Hit probe HIT: " + victim.def.defName + " zone=" + best.id + " part=" + part.Label + " facing=" + victim.Rotation.AsInt + " score=" + bestScore.ToString("F3"));
            if (!damage) return;
            var info = new DamageInfo(DamageDefOf.Blunt, 5f, 10f);
            info.SetHitPart(part);
            var result = victim.TakeDamage(info);
            Log.Message("[MSKF] Native damage result: " + result.totalDamageDealt + " damage dealt.");
            Log.Message("[MSKF] Native damage submitted to " + part.Label + "; inspect Health tab for actual injury.");
        }
    }
}
