using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Unity.Collections;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Uses RimWorld 1.7's own asynchronous pathfinder and request-local custom grid.
    // No global PathGrid mutations, replacement pathfinder, or saved state.
    internal static class FootprintPathing
    {
        private static bool attempted;
        private static bool installed;
        internal static bool IsReady => installed;

        // Owned arrays are immutable after publication. The native grid job reads them
        // asynchronously. Release ONLY after PathFinder completes its scheduled jobs
        // or finishes disposing the map. Do not release at request cancellation.
        private static readonly Dictionary<PathFinder, List<NativeArray<ushort>>> buffers =
            new Dictionary<PathFinder, List<NativeArray<ushort>>>();

        internal static bool EnsurePatch()
        {
            if (attempted) return installed;
            attempted = true;
            try
            {
                var type = typeof(PathFinder);
                var create = AccessTools.Method(type, "CreateRequest", new[]
                {
                    typeof(IntVec3), typeof(LocalTargetInfo), typeof(IntVec3?),
                    typeof(TraverseParms), typeof(PathFinderCostTuning?), typeof(PathEndMode),
                    typeof(Pawn), typeof(PathRequest.IPathGridCustomizer)
                });
                var complete = AccessTools.Method(type, "ForceCompleteScheduledJobs", Type.EmptyTypes);
                var dispose = AccessTools.Method(type, "Dispose", Type.EmptyTypes);
                var mapField = AccessTools.Field(type, "map");
                if (create == null || create.IsStatic || create.ReturnType != typeof(PathRequest) ||
                    complete == null || complete.IsStatic || complete.ReturnType != typeof(void) ||
                    dispose == null || dispose.IsStatic || dispose.ReturnType != typeof(void) ||
                    mapField?.FieldType != typeof(Map))
                    throw new NotSupportedException("Unsupported native pathfinder signature.");

                var harmony = new Harmony(FrameworkMod.PackageId + ".experimentalpathing");
                const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
                var cleanup = new HarmonyMethod(typeof(FootprintPathing).GetMethod(nameof(AfterComplete), flags));
                // Install cleanup before any patch can publish an owned buffer.
                harmony.Patch(complete, postfix: cleanup);
                harmony.Patch(dispose, postfix: cleanup);
                harmony.Patch(create, prefix: new HarmonyMethod(
                    typeof(FootprintPathing).GetMethod(nameof(BeforeCreate), flags)));
                installed = true;
                Log.Message("[MSKF] Native footprint path-request hook installed.");
            }
            catch (Exception ex)
            {
                Log.Warning("[MSKF] Native footprint pathing unavailable; cell-entry gate retained: " + ex);
            }
            return installed;
        }

        private static void BeforeCreate(PathFinder __instance, Map ___map,
            Pawn pawn, TraverseParms traverseParms, ref PathRequest.IPathGridCustomizer customizer)
        {
            if (!installed || customizer != null) return;
            pawn = pawn ?? traverseParms.pawn;
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Downed || pawn.Map != ___map) return;
            var state = ___map.GetComponent<FootprintCollision>();
            if (state == null) return;
            bool flight = LowFlightCollision.InFlight(pawn);
            bool small = !flight && state.NeedsSmallPathClearance(pawn);
            if (!flight && !small && (!state.PathingActiveFor(pawn) || state.RadiusFor(pawn) == 0)) return;
            customizer = new ClearanceCustomizer(__instance, state, pawn, flight, small);
        }

        private static void AfterComplete(PathFinder __instance)
        {
            if (!buffers.TryGetValue(__instance, out var owned)) return;
            buffers.Remove(__instance);
            foreach (var array in owned)
            {
                // A local struct copy owns the same underlying allocation.
                var buffer = array;
                if (buffer.IsCreated) buffer.Dispose();
            }
        }

        private static NativeArray<ushort> Publish(PathFinder owner, ushort[] values)
        {
            // If writing fails, dispose immediately; it has not been given to a job.
            var result = new NativeArray<ushort>(values.Length, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            try
            {
                for (int i = 0; i < values.Length; i++) result[i] = values[i];
                if (!buffers.TryGetValue(owner, out var owned))
                    buffers.Add(owner, owned = new List<NativeArray<ushort>>());
                owned.Add(result);
                return result;
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }

        private sealed class ClearanceCustomizer : PathRequest.IPathGridCustomizer
        {
            private readonly PathFinder owner;
            private readonly FootprintCollision state;
            private readonly Pawn pawn;
            private readonly bool flight, small;

            internal ClearanceCustomizer(PathFinder owner, FootprintCollision state, Pawn pawn, bool flight, bool small)
            {
                this.owner = owner;
                this.state = state;
                this.pawn = pawn;
                this.flight = flight;
                this.small = small;
            }

            public NativeArray<ushort> GetOffsetGrid()
            {
                // Called when the native grid job is parameterized, not on its worker thread.
                // The snapshot includes current obstacles at job scheduling time.
                Map map = pawn.Map;
                if (map == null || !pawn.Spawned || pawn.Dead || pawn.Downed ||
                    (flight ? !LowFlightCollision.InFlight(pawn) : small ? !state.NeedsSmallPathClearance(pawn) : !state.PathingActiveFor(pawn)))
                    return Publish(owner, Array.Empty<ushort>());
                try
                {
                    var values = flight ? LowFlightCollision.Build(map, pawn) : small ? state.BuildSmallPathClearance(pawn) : state.BuildPathClearance(pawn);
                    return Publish(owner, values);
                }
                catch (Exception ex)
                {
                    if (flight) Log.Error("[MSKF] Flight path clearance unavailable; live flight gate retained: " + ex);
                    else state.DisablePathing(ex);
                    // An empty grid is explicitly supported by the native pathfinder.
                    // Keep the separate movement gate in place if custom geometry fails.
                    return Publish(owner, Array.Empty<ushort>());
                }
            }
        }
    }
}
