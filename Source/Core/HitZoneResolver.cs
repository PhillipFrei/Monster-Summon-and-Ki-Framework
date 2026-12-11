using System;
using UnityEngine;
using Verse;

namespace MSKF
{
    // Canonical zone coordinates face north; all units are map cells.
    public static class HitZoneResolver
    {
        public static Vector2 ToLocal(float dx, float dz, int rotation)
        {
            switch (rotation)
            {
                case 0: return new Vector2(dx, dz);
                case 1: return new Vector2(-dz, dx);
                case 2: return new Vector2(-dx, -dz);
                case 3: return new Vector2(dz, -dx);
                default: throw new ArgumentOutOfRangeException(nameof(rotation));
            }
        }

        public static Vector2 ToWorld(float x, float z, int rotation)
        {
            if (rotation < 0 || rotation > 3) throw new ArgumentOutOfRangeException(nameof(rotation));
            return ToLocal(x, z, (4 - rotation) % 4);
        }

        public static HitZoneSpec Resolve(CreatureProfileDef profile, float x, float z, out float score)
        {
            score = float.PositiveInfinity;
            HitZoneSpec best = null;
            if (profile == null || profile.hitZones == null || !float.IsFinite(x) || !float.IsFinite(z)) return null;
            foreach (var zone in profile.hitZones)
            {
                if (zone == null || !float.IsFinite(zone.radius) || zone.radius <= 0f) continue;
                float dx = x - zone.offsetX, dz = z - zone.offsetZ;
                float d = (dx * dx + dz * dz) / (zone.radius * zone.radius);
                if (d <= 1f && (d < score || (d == score && best != null &&
                    string.CompareOrdinal(zone.id, best.id) < 0)))
                {
                    best = zone;
                    score = d;
                }
            }
            return best;
        }

        public static HitZoneSpec ResolveApproach(CreatureProfileDef profile, float x, float z, out double contact)
        {
            return ResolveSegment(profile,x,z,0,0,out contact);
        }

        public static HitZoneSpec ResolveSegment(CreatureProfileDef profile,float sx,float sz,float ex,float ez,out double contact)
        {
            contact = double.PositiveInfinity;
            HitZoneSpec best = null;
            if (profile?.hitZones == null) return null;
            foreach (var zone in profile.hitZones)
            {
                if (zone == null || !HitRayMath.FirstContact(sx, sz, ex, ez,
                    zone.offsetX, zone.offsetZ, zone.radius, out double t)) continue;
                if (HitRayMath.Prefer(t, zone.id, contact, best?.id))
                { best = zone; contact = t; }
            }
            return best;
        }

        internal static void SelfTest()
        {
            var p = new CreatureProfileDef();
            p.hitZones.Add(new HitZoneSpec { id = "center", radius = 0.8f });
            p.hitZones.Add(new HitZoneSpec { id = "head", offsetZ = 0.8f, radius = 0.35f });
            p.hitZones.Add(new HitZoneSpec { id = "left", offsetX = -0.8f, radius = 0.4f });
            p.hitZones.Add(new HitZoneSpec { id = "right", offsetX = 0.8f, radius = 0.4f });
            var worldHead = new[] { new Vector2(0, .8f), new Vector2(.8f, 0), new Vector2(0, -.8f), new Vector2(-.8f, 0) };
            for (int r = 0; r < 4; r++)
            {
                var point = ToLocal(worldHead[r].x, worldHead[r].y, r);
                if (Resolve(p, point.x, point.y, out _ )?.id != "head") throw new InvalidOperationException("rotation " + r);
            }
            if (Resolve(p, 0, 0, out _)?.id != "center" ||
                Resolve(p, -.8f, 0, out _)?.id != "left" ||
                Resolve(p, .8f, 0, out _)?.id != "right" ||
                Resolve(p, 0, 2, out _) != null)
                throw new InvalidOperationException("zone center or miss");
            foreach (var zone in p.hitZones)
                for (int r = 0; r < 4; r++)
                {
                    var world = ToWorld(zone.offsetX, zone.offsetZ, r);
                    var local = ToLocal(world.x, world.y, r);
                    if (Math.Abs(local.x - zone.offsetX) > .0001f || Math.Abs(local.y - zone.offsetZ) > .0001f ||
                        Resolve(p, local.x, local.y, out _) != zone)
                        throw new InvalidOperationException("overlay round trip " + zone.id + "/" + r);
                }
            for (int r = 0; r < 4; r++)
            {
                var approach = ToWorld(0, 2, r);
                var local = ToLocal(approach.x, approach.y, r);
                if (ResolveApproach(p, local.x, local.y, out _)?.id != "head")
                    throw new InvalidOperationException("melee approach rotation " + r);
            }
            for (int r = 0; r < 4; r++)
            {
                var a = ToWorld(-3,0,r);
                var b = ToWorld(-.75f,0,r);
                var la = ToLocal(a.x,a.y,r);
                var lb = ToLocal(b.x,b.y,r);
                if (ResolveSegment(p,la.x,la.y,lb.x,lb.y,out _)?.id != "left")
                    throw new InvalidOperationException("projectile segment rotation " + r);
            }
            Log.Message("[MSKF] Projectile segment rotation self-test PASS: four directions.");
            Log.Message("[MSKF] Melee approach rotation self-test PASS: four directions.");
            Log.Message("[MSKF] Overlay geometry self-test PASS: 16 zone/rotation round trips.");
            Log.Message("[MSKF] Geometry self-test PASS: four rotations, torso, left, right, miss.");
        }
    }
}
