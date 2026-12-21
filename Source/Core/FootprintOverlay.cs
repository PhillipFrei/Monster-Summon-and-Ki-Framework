using System;
using System.Linq;
using System.Collections.Generic;
using LudeonTK;
using UnityEngine;
using Verse;

namespace MSKF
{
    // Debug-only world-space overlay for the selected registered pawn.
    public sealed class FootprintOverlay : MapComponent
    {
        private static bool enabled;
        private bool playerEnabled;
        private Pawn tracked;
        private Vector3 previous;
        private Vector3 movement;
        private int lastMoveFrame;

        public FootprintOverlay(Map map) : base(map) { }

        [DebugAction("MSKF", "Toggle footprint overlay", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            enabled = !enabled;
            Log.Message("[MSKF] Footprint overlay " + (enabled ? "ON" : "OFF") + ". Select a registered pawn.");
        }

        internal static IEnumerable<Gizmo> BuildGizmos(Pawn pawn, CreatureProfileDef profile)
        {
            if (pawn.Map == null || FootprintCollision.RadiusFor(profile)==0) yield break;
            var overlay=pawn.Map.GetComponent<FootprintOverlay>();
            if (overlay==null) yield break;
            yield return CreatureGizmos.Toggle("MSKF_Footprint".Translate(),"MSKF_FootprintDesc".Translate(),
                "UI/Commands/ViewRange",()=>overlay.playerEnabled,()=>overlay.playerEnabled=!overlay.playerEnabled);
        }

        public override void MapComponentUpdate()
        {
            base.MapComponentUpdate();
            if (Find.CurrentMap != map || (!(enabled && Prefs.DevMode) && !playerEnabled))
            {
                tracked = null;
                return;
            }
            var pawn = Find.Selector.SingleSelectedThing as Pawn;
            if (pawn == null || !pawn.Spawned || pawn.Map != map || pawn.Dead)
            {
                tracked = null;
                return;
            }
            if (!(enabled && Prefs.DevMode) && !CreatureGizmos.TryProfile(pawn,out _)) { tracked=null; return; }
            var profile = DefDatabase<CreatureProfileDef>.AllDefsListForReading.FirstOrDefault(p => p.race == pawn.def);
            if (profile == null) { tracked = null; return; }
            var pos = pawn.DrawPos;
            var frame = Time.frameCount;
            if (tracked != pawn)
            {
                tracked = pawn;
                previous = pos;
                movement = Vector3.zero;
                lastMoveFrame = frame;
            }
            var delta = pos - previous;
            delta.y = 0f;
            previous = pos;
            if (delta.sqrMagnitude > 0.000001f)
            {
                movement = delta.normalized;
                lastMoveFrame = frame;
            }
            pos.y = AltitudeLayer.MetaOverlays.AltitudeFor();
            int rotation = pawn.Rotation.AsInt;
            if (rotation < 0 || rotation > 3) return;
            int radius = FootprintCollision.RadiusFor(profile);
            if (radius > 0)
            {
                var footprint = map.GetComponent<FootprintCollision>();
                var color = footprint != null && footprint.Active ? SimpleColor.Yellow : SimpleColor.White;
                float x0 = pawn.Position.x - radius, x1 = pawn.Position.x + radius + 1;
                float z0 = pawn.Position.z - radius, z1 = pawn.Position.z + radius + 1;
                for (int i = 0; i <= 2 * radius + 1; i++)
                {
                    GenDraw.DrawLineBetween(new Vector3(x0 + i, pos.y, z0), new Vector3(x0 + i, pos.y, z1), color, .025f);
                    GenDraw.DrawLineBetween(new Vector3(x0, pos.y, z0 + i), new Vector3(x1, pos.y, z0 + i), color, .025f);
                }
            }
            var front = rotation == 0 ? Vector3.forward : rotation == 1 ? Vector3.right :
                rotation == 2 ? Vector3.back : Vector3.left;
            Arrow(pos, front, 1.65f, SimpleColor.Red);
            // DrawPos displacement, not path destination. Expire after 12 rendered frames.
            if (frame - lastMoveFrame <= 12 && movement.sqrMagnitude > 0.5f)
                Arrow(pos, movement, 2.0f, SimpleColor.Green);
        }

        private static void Arrow(Vector3 from, Vector3 dir, float length, SimpleColor color)
        {
            var end = from + dir * length;
            var side = new Vector3(-dir.z, 0, dir.x) * .16f;
            GenDraw.DrawLineBetween(from, end, color, .05f);
            GenDraw.DrawLineBetween(end, end - dir * .25f + side, color, .05f);
            GenDraw.DrawLineBetween(end, end - dir * .25f - side, color, .05f);
        }
    }
}
