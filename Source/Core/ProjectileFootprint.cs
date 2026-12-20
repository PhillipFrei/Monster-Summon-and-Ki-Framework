using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace MSKF
{
    // Exact vanilla Bullet only; no replacement of the flight loop, targeting,
    // projectile accuracy, native collision or native TakeDamage.
    public sealed class ProjectileFootprint : MapComponent
    {
        private bool active, endpointEnabled;
        private static bool installed;
        private static FieldInfo originField, destinationField, launcherField, intendedField, usedField, remainingTicksField;
        private static MethodInfo canHit;
        private readonly Dictionary<ThingDef, int> eligible = new Dictionary<ThingDef, int>();
        private readonly Dictionary<ThingDef, int> occupiedRadii = new Dictionary<ThingDef, int>();

        internal sealed class ImpactScope
        {
            internal Map map;
            internal Pawn victim;
            internal Thing launcher;
            internal DamageDef damageDef;
            internal float originX, originZ, destinationX, destinationZ;
            internal bool consumed;
        }

        [ThreadStatic] private static ImpactScope current;

        public ProjectileFootprint(Map map) : base(map) { }

        [DebugAction("MSKF", "Toggle experimental projectile footprints", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state = Find.CurrentMap?.GetComponent<ProjectileFootprint>();
            if (state == null) return;
            state.endpointEnabled = false;
            state.eligible.Clear();
            state.occupiedRadii.Clear();
            if (state.active)
            {
                state.active = false;
                Log.Message("[MSKF] Projectile footprints OFF for this map.");
                return;
            }
            try
            {
                foreach (var profile in DefDatabase<CreatureProfileDef>.AllDefsListForReading)
                {
                    int r = FootprintCollision.RadiusFor(profile);
                    if (r > 0) state.occupiedRadii.Add(profile.race, r);
                    if (!profile.experimentalProjectileFootprint) continue;
                    if (r == 0)
                        throw new InvalidOperationException("Invalid projectile profile: " + profile.defName);
                    state.eligible.Add(profile.race, r);
                }
                if (state.eligible.Count == 0)
                {
                    Log.Warning("[MSKF] No eligible projectile footprint profiles.");
                    return;
                }
                Ensure();
                state.active = true;
                Log.Message("[MSKF] Projectile footprints ON; flight direction available to directional combat; endpoint extension OFF.");
            }
            catch (Exception ex)
            {
                state.active = false;
                state.eligible.Clear();
                state.occupiedRadii.Clear();
                Log.Error("[MSKF] Projectile footprint activation refused: " + ex);
            }
        }

        [DebugAction("MSKF", "Toggle experimental projectile endpoint extension", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ToggleEndpoint()
        {
            var state = Find.CurrentMap?.GetComponent<ProjectileFootprint>();
            if (state == null || !state.active)
            {
                Log.Warning("[MSKF] Enable projectile footprints first.");
                return;
            }
            state.endpointEnabled = !state.endpointEnabled;
            Log.Message("[MSKF] Projectile endpoint extension " + (state.endpointEnabled ? "ON" : "OFF") + " for this map.");
        }

        private static FieldInfo RequireField(string name, Type type)
        {
            var field = AccessTools.Field(typeof(Projectile), name);
            if (field == null || field.IsStatic || field.FieldType != type)
                throw new NotSupportedException("Projectile field " + name + " unsupported.");
            return field;
        }

        private static MethodInfo Require(Type type, string name, Type result, params Type[] args)
        {
            var method = AccessTools.DeclaredMethod(type, name, args);
            if (method == null || method.IsStatic || method.IsAbstract || method.ReturnType != result)
                throw new NotSupportedException(type.FullName + "." + name + " unsupported.");
            return method;
        }

        private static HarmonyMethod Patch(string name) =>
            new HarmonyMethod(typeof(ProjectileFootprint).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic));

        private static void Ensure()
        {
            if (installed) return;
            originField = RequireField("origin", typeof(Vector3));
            destinationField = RequireField("destination", typeof(Vector3));
            launcherField = RequireField("launcher", typeof(Thing));
            intendedField = RequireField("intendedTarget", typeof(LocalTargetInfo));
            usedField = RequireField("usedTarget", typeof(LocalTargetInfo));
            remainingTicksField = RequireField("ticksToImpact", typeof(int));
            canHit = Require(typeof(Projectile), "CanHit", typeof(bool), typeof(Thing));
            var impact = Require(typeof(Bullet), "Impact", typeof(void), typeof(Thing), typeof(bool));
            var harmony = new Harmony(FrameworkMod.PackageId + ".projectilefootprint");
            try
            {
                harmony.Patch(impact, prefix: Patch(nameof(BeforeImpact)), finalizer: Patch(nameof(AfterImpact)));
                installed = true;
                Log.Message("[MSKF] Scoped vanilla bullet impact hook installed.");
            }
            catch
            {
                harmony.Unpatch(impact, HarmonyPatchType.All, harmony.Id);
                throw;
            }
        }

        private static bool Eligible(Pawn victim, ProjectileFootprint state, out int radius)
        {
            radius = 0;
            return victim != null && victim.Spawned && !victim.Dead && !victim.Downed &&
                victim.Map == state.map && state.eligible.TryGetValue(victim.def, out radius) &&
                radius >= 1 && radius <= 4;
        }

        private bool ClearEndpoint(IntVec3 cell, Pawn victim, Bullet bullet)
        {
            if (!cell.InBounds(map)) return false;
            var terrain = cell.GetTerrain(map);
            if (terrain == null || terrain.passability == Traversability.Impassable) return false;
            foreach (var thing in cell.GetThingList(map))
            {
                if (thing == victim || thing == bullet) continue;
                if (thing is Pawn other)
                {
                    if (!other.Dead) return false;
                    continue;
                }
                if (thing is Building_Door door)
                {
                    if (!door.Open) return false;
                    continue;
                }
                // Do not turn a failed native impact inside cover into a certain hit.
                if (thing.def.passability == Traversability.Impassable || thing.def.fillPercent > 0f)
                    return false;
            }
            // A second opted-in creature must not be bypassed just because its vanilla
            // center is in another cell. No new real hit is assigned to it.
            foreach (var other in map.mapPawns.AllPawnsSpawned)
            {
                if (other == victim || !other.Spawned || other.Map != map || other.Dead || other.Downed ||
                    !occupiedRadii.TryGetValue(other.def, out var r)) continue;
                if (FootprintMath.Contains(other.Position.x, other.Position.z, cell.x, cell.z, r))
                    return false;
            }
            return true;
        }

        private static bool DirectPhysical(DamageDef damage) =>
            damage != null && damage.harmsHealth && !damage.isExplosive && !damage.execution &&
            damage.Worker is DamageWorker_AddInjury &&
            (damage.armorCategory?.defName == "Sharp" || damage.armorCategory?.defName == "Blunt");

        private static void BeforeImpact(Bullet __instance, ref Thing __0, bool __1, out ImpactScope __state)
        {
            // Isolate every nested Bullet.Impact (also ineligible calls).
            __state = current;
            current = null;
            if (!Prefs.DevMode || __1 || __instance.GetType() != typeof(Bullet) || !__instance.Spawned) return;
            var state = __instance.Map?.GetComponent<ProjectileFootprint>();
            if (state == null || !state.active) return;

            try
            {
                var props = __instance.def.projectile;
                // The native DamageDef property honors damageDefOverride.
                var primary = __instance.DamageDef;
                if (props == null || props.flyOverhead || !DirectPhysical(primary)) return;
                var launcher = (Thing)launcherField.GetValue(__instance);
                if (launcher == null) return;
                var origin = (Vector3)originField.GetValue(__instance);
                var destination = (Vector3)destinationField.GetValue(__instance);
                // Reject unknown/degenerate flight bearings. The native ExactRotation
                // calculation also uses destination minus origin.
                if (ProjectileFootprintMath.FromFlight(origin.x, origin.z, destination.x, destination.z, 0)
                    == AttackSector.Unknown) return;

                Pawn victim = __0 as Pawn;
                bool promoted = false;
                if (__0 == null && state.endpointEnabled)
                {
                    var intended = (LocalTargetInfo)intendedField.GetValue(__instance);
                    var used = (LocalTargetInfo)usedField.GetValue(__instance);
                    victim = intended.Thing as Pawn;
                    if (!Eligible(victim, state, out int radius) || launcher == victim) return;
                    var end = __instance.ExactPosition;
                    if (!float.IsFinite(end.x) || !float.IsFinite(end.z)) return;
                    var cell = end.ToIntVec3();
                    // Only an empty explicit CELL endpoint at the completed trajectory.
                    // Never reassign a missed thing-target, mid-flight obstruction,
                    // existing native hit, shield, or unrelated pawn.
                    bool atTerminalCell = used.IsValid && !used.HasThing && cell == used.Cell &&
                        cell == __instance.Position &&
                        ProjectileFootprintMath.AtTerminal(end.x, end.z, destination.x, destination.z,
                            (int)remainingTicksField.GetValue(__instance));
                    bool outerCell = ProjectileFootprintMath.OuterCellInside(cell.x, cell.z,
                        victim.Position.x, victim.Position.z, radius);
                    bool clearCell = atTerminalCell && outerCell && state.ClearEndpoint(cell, victim, __instance);
                    bool nativeCanHit = clearCell && (bool)canHit.Invoke(__instance, new object[] { victim });
                    promoted = ProjectileFootprintMath.CanPromote(state.endpointEnabled, __1,
                        __0 != null, true, atTerminalCell, clearCell, nativeCanHit, outerCell);
                    if (!promoted) return;
                }
                else if (!Eligible(victim, state, out _) || launcher == victim) return;

                current = new ImpactScope
                {
                    map = state.map, victim = victim, launcher = launcher, damageDef = primary,
                    originX = origin.x, originZ = origin.z, destinationX = destination.x,
                    destinationZ = destination.z
                };
                if (promoted)
                {
                    Log.Message("[MSKF] Empty vanilla bullet endpoint inside " + victim.def.defName +
                        " footprint accepted; original Bullet.Impact used once.");
                    __0 = victim;
                }
            }
            catch (Exception ex)
            {
                current = null;
                state.active = false;
                state.endpointEnabled = false;
                Log.Error("[MSKF] Projectile footprints disabled for this map: " + ex);
            }
        }

        private static Exception AfterImpact(Exception __exception, ImpactScope __state)
        {
            current = __state;
            return __exception;
        }

        // A single matched primary packet may use the verified flight bearing. No
        // anatomical routing, extra TakeDamage call or separate amount adjustment.
        // Extra packets and all custom/unscoped damage retain Alpha.8 behavior.
        internal static bool TryConsumeDirection(Pawn victim, DamageInfo info, out AttackSector sector)
        {
            sector = AttackSector.Unknown;
            var scope = current;
            if (scope == null || scope.consumed || scope.victim != victim ||
                victim.Map != scope.map || info.Instigator != scope.launcher ||
                info.Def != scope.damageDef) return false;
            scope.consumed = true;
            sector = ProjectileFootprintMath.FromFlight(scope.originX, scope.originZ,
                scope.destinationX, scope.destinationZ, victim.Rotation.AsInt);
            return sector != AttackSector.Unknown;
        }
    }
}
