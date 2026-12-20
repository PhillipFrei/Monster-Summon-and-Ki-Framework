using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using Verse;

namespace MSKF
{
    // Extend the native affected-cell pass to a whole square ground footprint.
    // No new explosion, no synthetic DamageInfo and no body-part routing.
    public sealed class ExplosionFootprint : MapComponent
    {
        private bool active;
        private static bool installed;
        private static MethodInfo damageThing;
        private static readonly Type[] DamageArgs =
        {
            typeof(Explosion), typeof(Thing), typeof(List<Thing>), typeof(List<Thing>), typeof(IntVec3)
        };
        private static readonly Type[] CellArgs =
        {
            typeof(Explosion), typeof(IntVec3), typeof(List<Thing>), typeof(List<Thing>), typeof(bool)
        };
        private readonly Dictionary<ThingDef, int> radii = new Dictionary<ThingDef, int>();
        private readonly Dictionary<Type, bool> supportedWorkers = new Dictionary<Type, bool>();
        private readonly ConditionalWeakTable<Explosion, AreaHitClaims<Thing>> claims =
            new ConditionalWeakTable<Explosion, AreaHitClaims<Thing>>();

        // A per-map, per-tick candidate snapshot avoids scanning all ordinary pawns for
        // every affected blast cell. Each candidate's state and position are checked live.
        private Pawn[] candidates = Array.Empty<Pawn>();
        private int candidateTick = int.MinValue, candidateCount = -1;

        internal sealed class BlastScope
        {
            internal Map map;
            internal Pawn victim;
            internal DamageDef damage;
            internal Thing instigator;
        }
        [ThreadStatic] private static BlastScope current;

        public ExplosionFootprint(Map map) : base(map) { }

        [DebugAction("MSKF", "Toggle experimental explosion footprints", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state = Find.CurrentMap?.GetComponent<ExplosionFootprint>();
            if (state == null) return;
            state.radii.Clear();
            state.candidates = Array.Empty<Pawn>();
            state.candidateTick = int.MinValue;
            state.candidateCount = -1;
            if (state.active)
            {
                state.active = false;
                Log.Message("[MSKF] Explosion footprints OFF for this map.");
                return;
            }
            try
            {
                foreach (var profile in DefDatabase<CreatureProfileDef>.AllDefsListForReading)
                {
                    if (!profile.experimentalExplosionFootprint) continue;
                    int radius = FootprintCollision.RadiusFor(profile);
                    if (radius == 0)
                        throw new InvalidOperationException("Invalid explosion profile: " + profile.defName);
                    state.radii.Add(profile.race, radius);
                }
                if (state.radii.Count == 0)
                {
                    Log.Warning("[MSKF] No eligible explosion footprint profiles.");
                    return;
                }
                Ensure();
                state.active = true;
                Log.Message("[MSKF] Explosion footprints ON; one native exposure attempt per eligible monster per explosion.");
            }
            catch (Exception ex)
            {
                state.active = false;
                state.radii.Clear();
                Log.Error("[MSKF] Explosion footprint activation refused: " + ex);
            }
        }

        private static MethodInfo Require(string name, Type[] args)
        {
            var method = AccessTools.DeclaredMethod(typeof(DamageWorker), name, args);
            if (method == null || method.IsStatic || method.IsAbstract || method.ReturnType != typeof(void))
                throw new NotSupportedException("Unsupported DamageWorker." + name + " signature.");
            return method;
        }

        private static HarmonyMethod Patch(string name) =>
            new HarmonyMethod(typeof(ExplosionFootprint).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic));

        private static void Ensure()
        {
            if (installed) return;
            var affect = Require("ExplosionAffectCell", CellArgs);
            damageThing = Require("ExplosionDamageThing", DamageArgs);
            var harmony = new Harmony(FrameworkMod.PackageId + ".explosionfootprint");
            try
            {
                harmony.Patch(affect, prefix: Patch(nameof(BeforeCell)), postfix: Patch(nameof(AfterCell)));
                harmony.Patch(damageThing, prefix: Patch(nameof(BeforeNativeDamage)), finalizer: Patch(nameof(AfterNativeDamage)));
                installed = true;
                Log.Message("[MSKF] Native explosion affected-cell and damage context hooks installed.");
            }
            catch
            {
                harmony.Unpatch(affect, HarmonyPatchType.All, harmony.Id);
                harmony.Unpatch(damageThing, HarmonyPatchType.All, harmony.Id);
                throw;
            }
        }

        private bool Supports(DamageWorker worker)
        {
            var type = worker.GetType();
            if (supportedWorkers.TryGetValue(type, out bool ok)) return ok;
            // Do not impose single-exposure semantics on modded workers or overridden damage
            // dispatch, e.g. a native worker with special ExplosionDamageThing behavior.
            var implementation = AccessTools.Method(type, "ExplosionDamageThing", DamageArgs);
            ok = type.Assembly == typeof(DamageWorker).Assembly && implementation != null &&
                implementation.DeclaringType == typeof(DamageWorker);
            supportedWorkers[type] = ok;
            return ok;
        }

        private static ExplosionFootprint State(Explosion explosion)
        {
            if (!Prefs.DevMode || explosion == null || explosion.Map == null) return null;
            var state = explosion.Map.GetComponent<ExplosionFootprint>();
            return state != null && state.active ? state : null;
        }

        private static bool ClearCell(Map map, IntVec3 cell)
        {
            if (map == null || !cell.InBounds(map)) return false;
            var terrain = cell.GetTerrain(map);
            if (terrain == null || terrain.passability == Traversability.Impassable) return false;
            foreach (var thing in cell.GetThingList(map))
            {
                if (thing is Building_Door door)
                {
                    if (!door.Open) return false;
                }
                else if (!(thing is Pawn) &&
                    (thing.def.passability == Traversability.Impassable || thing.def.fillPercent >= 1f))
                    return false;
            }
            return true;
        }

        private bool Eligible(Pawn pawn, out int radius)
        {
            radius = 0;
            return pawn != null && pawn.Spawned && !pawn.Dead && !pawn.Downed &&
                pawn.Map == map && radii.TryGetValue(pawn.def, out radius) &&
                radius >= 1 && radius <= 4;
        }

        private Pawn[] Candidates()
        {
            int tick = Find.TickManager.TicksGame;
            var spawned = map.mapPawns.AllPawnsSpawned;
            int count = spawned.Count;
            if (candidateTick == tick && candidateCount == count) return candidates;
            var found = new List<Pawn>();
            foreach (var pawn in spawned)
                if (pawn != null && radii.ContainsKey(pawn.def)) found.Add(pawn);
            candidates = found.ToArray();
            candidateTick = tick;
            candidateCount = count;
            return candidates;
        }

        private static void BeforeCell(DamageWorker __instance, Explosion __0, IntVec3 __1,
            List<Thing> __2, out bool __state)
        {
            __state = false;
            var state = State(__0);
            if (state == null || __2 == null) return;
            try
            {
                // Capture obstruction before native damage can destroy it.
                __state = state.Supports(__instance) && ClearCell(__0.Map, __1);
            }
            catch (Exception ex)
            {
                state.active = false;
                Log.Error("[MSKF] Explosion footprints disabled before cell: " + ex);
            }
        }

        private static void AfterCell(DamageWorker __instance, Explosion __0, IntVec3 __1,
            List<Thing> __2, List<Thing> __3, bool __state, bool __runOriginal)
        {
            if (!__state || !__runOriginal || __2 == null) return;
            var state = State(__0);
            if (state == null) return;
            try
            {
                if (!ClearCell(__0.Map, __1)) return;
                var ledger = state.claims.GetValue(__0, _ => new AreaHitClaims<Thing>());
                // Snapshot candidate references so a native kill or mod callback cannot
                // invalidate a live map enumeration.
                foreach (var pawn in state.Candidates())
                {
                    if (!state.active || !state.Eligible(pawn, out int radius)) continue;
                    var center = pawn.Position;
                    if (!FootprintMath.OuterCellInside(__1.x, __1.z, center.x, center.z, radius)) continue;
                    // The native center-cell pass has priority if it already ran.
                    // Native ignored targets and prior exposure always win.
                    if (!ledger.TryClaim(pawn, true, true, true, __2, __3)) continue;
                    try
                    {
                        // Same native Explosion, affected cell, worker, damaged and ignored
                        // lists. This uses GetDamageAmountAt and GetArmorPenetrationAt(cell).
                        damageThing.Invoke(__instance, new object[] { __0, pawn, __2, __3, __1 });
                    }
                    finally
                    {
                        // Even a refused or partially executed attempt must not be repeated
                        // by a later outer cell or by the native center-cell pass.
                        if (!__2.Contains(pawn)) __2.Add(pawn);
                    }
                    Log.Message("[MSKF] Explosion outer footprint native attempt: " + pawn.def.defName +
                        " cell=" + __1 + " size=" + (radius * 2 + 1) + "x" + (radius * 2 + 1) +
                        " explosion=" + __0.thingIDNumber);
                }
            }
            catch (Exception ex)
            {
                state.active = false;
                Log.Error("[MSKF] Explosion footprints disabled; do not retry failed native attempt: " + ex);
            }
        }

        private static void BeforeNativeDamage(DamageWorker __instance, Explosion __0, Thing __1,
            out BlastScope __state)
        {
            // Isolate nested calls, including ones from other explosions or ordinary targets.
            __state = current;
            current = null;
            var state = State(__0);
            if (state == null || !(__1 is Pawn victim) || !state.Eligible(victim, out _)) return;
            try
            {
                if (!state.Supports(__instance)) return;
                current = new BlastScope
                {
                    map = state.map, victim = victim, damage = __0.damType, instigator = __0.instigator
                };
            }
            catch (Exception ex)
            {
                state.active = false;
                Log.Error("[MSKF] Explosion damage context disabled: " + ex);
            }
        }

        private static Exception AfterNativeDamage(Exception __exception, BlastScope __state)
        {
            current = __state;
            return __exception;
        }

        // Even when a native Explosion uses a non-explosive damage def, this direct
        // packet is an area hit. It must not be multiplied by Alpha.8 attacker bearing.
        internal static bool IsAreaDamage(Pawn victim, DamageInfo info)
        {
            var scope = current;
            return scope != null && scope.victim == victim && victim.Map == scope.map &&
                info.Def == scope.damage && info.Instigator == scope.instigator;
        }
    }
}
