using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using UnityEngine;
using Verse;

namespace MSKF
{
    // Debug-only world-space overlay for the selected registered pawn.
    public sealed class HitZoneOverlay : MapComponent
    {
        private static bool enabled;
        private bool playerEnabled;
        private Pawn tracked;
        private Vector3 previous;
        private Vector3 movement;
        private int lastMoveFrame;

        public HitZoneOverlay(Map map) : base(map) { }

        [DebugAction("MSKF", "Toggle hit-zone overlay", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            enabled = !enabled;
            Log.Message("[MSKF] Hit-zone overlay " + (enabled ? "ON" : "OFF") + ". Select a registered pawn.");
        }

        internal static IEnumerable<Gizmo> BuildGizmos(Pawn pawn,CreatureProfileDef profile)
        {
            if(profile.hitZones==null||profile.hitZones.Count==0||pawn.Map==null)yield break;
            var overlay=pawn.Map.GetComponent<HitZoneOverlay>();
            if(overlay==null)yield break;
            yield return CreatureGizmos.Toggle("MSKF_HitZones".Translate(),"MSKF_HitZonesDesc".Translate(),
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
            if (!(enabled && Prefs.DevMode) && !CreatureGizmos.TryProfile(pawn,out _))
            { tracked=null; return; }
            var profile = DefDatabase<CreatureProfileDef>.AllDefsListForReading.FirstOrDefault(p => p.race == pawn.def);
            if (profile == null || profile.hitZones == null) { tracked = null; return; }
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
            foreach (var zone in profile.hitZones)
            {
                if (zone == null || !float.IsFinite(zone.radius) || zone.radius <= 0 ||
                    !float.IsFinite(zone.offsetX) || !float.IsFinite(zone.offsetZ)) continue;
                var offset = HitZoneResolver.ToWorld(zone.offsetX, zone.offsetZ, rotation);
                var center = pos + new Vector3(offset.x, 0, offset.y);
                var color = zone.id == "head" ? SimpleColor.Red : SimpleColor.White;
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI * 2f / 24f;
                    float b = (i + 1) * Mathf.PI * 2f / 24f;
                    GenDraw.DrawLineBetween(center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * zone.radius,
                        center + new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * zone.radius, color, 0.035f);
                }
            }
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
            var front = HitZoneResolver.ToWorld(0, 1, rotation);
            Arrow(pos, new Vector3(front.x, 0, front.y), 1.65f, SimpleColor.Red);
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
