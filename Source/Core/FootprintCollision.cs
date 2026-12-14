using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Experimental movement gate, NOT a pathfinding/thing-grid replacement.
    // Opt-in per map, not serialized. No game patch until first explicit activation.
    public sealed class FootprintCollision : MapComponent
    {
        internal readonly Dictionary<Pawn,Grip> grips=new Dictionary<Pawn,Grip>();
        internal bool Held(Pawn p)
        {
            if(!grips.TryGetValue(p,out var grip))return false;
            if(grip.Attached)return true;
            grips.Remove(p);return false;
        }
        private bool active;
        private static bool patchInstalled;
        private Pawn permittedTurn;
        private int permittedFacing=-1;
        private readonly Dictionary<ThingDef, CreatureProfileDef> radii = new Dictionary<ThingDef, CreatureProfileDef>();
        private readonly List<Pawn> registered = new List<Pawn>();
        private int cachedTick = int.MinValue;
        private readonly Dictionary<Pawn, int> lastLog = new Dictionary<Pawn, int>();

        public FootprintCollision(Map map) : base(map) { }

        internal bool DebugActive => active && Prefs.DevMode;
        internal bool Active => DebugActive || PlayerFootprintOrders.IsReady;

        internal static bool ValidGround(CreatureProfileDef profile) =>
            profile != null && profile.experimentalGroundCollision && profile.race != null &&
            profile.allowGround && !profile.allowLowFlight && !profile.allowHighFlight && !profile.allowJump &&
            RumpfRect.ValidSize(profile.collisionWidth,profile.collisionLength);

        // Legacy scalar consumers use a conservative OUTER radius only. Exact cell
        // tests must use Shape/Cells. A 1x1 pawn needs no expanded native collision.
        internal static int RadiusFor(CreatureProfileDef profile) => ValidGround(profile) ?
            RumpfRect.OuterRadius(profile.collisionWidth,profile.collisionLength) : 0;

        private bool TryGround(Pawn pawn,out CreatureProfileDef profile)
        {
            profile=null;
            if(pawn==null||pawn.Dead||pawn.Downed||!pawn.Spawned||pawn.Map!=map)return false;
            if(DebugActive&&radii.TryGetValue(pawn.def,out profile))return ValidGround(profile);
            return PlayerFootprintOrders.TryProfile(pawn.def,out profile)&&ValidGround(profile);
        }

        internal int RadiusFor(Pawn pawn)=>TryGround(pawn,out var p)?RadiusFor(p):0;
        internal bool IsThreeByThree(Pawn pawn)=>TryGround(pawn,out var p)&&p.collisionWidth==3&&p.collisionLength==3;
        // Read-only held lookup for availability; cleanup stays in execution path.
        internal bool IsHeld(Pawn p)=>p!=null&&grips.TryGetValue(p,out var grip)&&grip.Attached;
        internal bool NeedsFacing(Pawn pawn)=>TryGround(pawn,out var p)&&RumpfRect.NeedsFacing(p.collisionWidth,p.collisionLength);
        internal RumpfRect Shape(Pawn pawn,IntVec3 center,int facing)
        {
            if(TryGround(pawn,out var p))
                return facing>=0&&facing<4?RumpfRect.At(center.x,center.z,p.collisionWidth,p.collisionLength,facing):
                    SpawnEnvelope(p,center);
            return RumpfRect.At(center.x,center.z,1,1,0);
        }
        internal RumpfRect Shape(Pawn pawn)=>Shape(pawn,pawn.Position,pawn.Rotation.AsInt);
        internal IEnumerable<IntVec3> Cells(Pawn pawn)=>Shape(pawn).Cells().Select(c=>new IntVec3(c.x,0,c.z));
        internal static RumpfRect SpawnEnvelope(CreatureProfileDef profile,IntVec3 center)=>
            ValidGround(profile)?RumpfRect.AllFacings(center.x,center.z,profile.collisionWidth,profile.collisionLength):
            RumpfRect.At(center.x,center.z,1,1,0);

        [DebugAction("MSKF", "Toggle experimental footprint collision", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state = Find.CurrentMap?.GetComponent<FootprintCollision>();
            if (state == null) return;
            if (state.active)
            {
                state.active = false;
                state.registered.Clear();
                state.lastLog.Clear();
                state.cachedTick = int.MinValue;
                Log.Message("[MSKF] Map-wide debug footprint collision OFF; automatic player orders unchanged.");
                return;
            }
            try
            {
                state.radii.Clear();
                foreach (var profile in DefDatabase<CreatureProfileDef>.AllDefsListForReading)
                {
                    int r = RadiusFor(profile);
                    if (r > 0&&!profile.ConfigErrors().Any()) state.radii.Add(profile.race, profile);
                }
                if (state.radii.Count == 0) { Log.Warning("[MSKF] No eligible collision profiles."); return; }
                EnsurePatch();
                state.cachedTick = int.MinValue;
                state.active = true;
                Log.Message("[MSKF] Footprint collision ON for this map. Native paths unchanged; explicit footprint-route debug job available.");
            }
            catch (Exception ex)
            {
                state.active = false;
                Log.Error("[MSKF] Could not enable footprint collision: " + ex);
            }
        }

        [DebugAction("MSKF", "Move selected test creature here", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void MoveSelected()
        {
            var pawn = Find.Selector.SingleSelectedThing as Pawn;
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Downed || pawn.Map != Find.CurrentMap ||
                pawn.jobs == null || !DefDatabase<CreatureProfileDef>.AllDefsListForReading.Any(p => p.race == pawn.def))
            {
                Log.Warning("[MSKF] Select a living, standing registered creature first.");
                return;
            }
            if (!PartAbilityGate.Allows(pawn,"groundMove")) return;
            var pnt = UI.MouseMapPosition();
            var cell = new IntVec3(Mathf.FloorToInt(pnt.x), 0, Mathf.FloorToInt(pnt.z));
            if (!cell.InBounds(pawn.Map)) return;
            try
            {
                var job = JobMaker.MakeJob(JobDefOf.Goto, cell);
                pawn.jobs.StartJob(job, JobCondition.InterruptForced);
                Log.Message("[MSKF] Test move requested: " + cell);
            }
            catch (Exception ex) { Log.Error("[MSKF] Test move failed: " + ex); }
        }

        internal static void EnsurePatch()
        {
            if (patchInstalled) return;
            var type = typeof(Pawn_PathFollower);
            var method = AccessTools.Method(type, "TryEnterNextPathCell", Type.EmptyTypes);
            var pawnField = AccessTools.Field(type, "pawn");
            var nextField = AccessTools.Field(type, "nextCell");
            if (method == null || method.IsStatic || method.ReturnType != typeof(void) ||
                pawnField?.FieldType != typeof(Pawn) || nextField?.FieldType != typeof(IntVec3))
                throw new NotSupportedException("Unsupported path follower signature; no patch installed.");
            var prefix = typeof(FootprintCollision).GetMethod(nameof(BeforeEnter),
                BindingFlags.Static | BindingFlags.NonPublic);
            var harmony = new Harmony(FrameworkMod.PackageId + ".experimentalcollision");
            var rotation=AccessTools.PropertySetter(typeof(Thing),"Rotation");
            if(rotation==null||rotation.IsStatic||rotation.ReturnType!=typeof(void)||
                rotation.GetParameters().Length!=1||rotation.GetParameters()[0].ParameterType!=typeof(Rot4))
                throw new NotSupportedException("Unsupported native Thing.Rotation setter.");
            var turn=typeof(FootprintCollision).GetMethod(nameof(BeforeRotation),BindingFlags.Static|BindingFlags.NonPublic);
            try
            {
                harmony.Patch(method,prefix:new HarmonyMethod(prefix));
                harmony.Patch(rotation,prefix:new HarmonyMethod(turn));
                patchInstalled=true;
            }
            catch
            {
                harmony.Unpatch(method,HarmonyPatchType.All,harmony.Id);
                harmony.Unpatch(rotation,HarmonyPatchType.All,harmony.Id);
                throw;
            }
            Log.Message("[MSKF] Footprint movement hook installed.");
        }

        private static bool BeforeRotation(Thing __instance,Rot4 __0)
        {
            if(!(__instance is Pawn pawn)||!pawn.Spawned||pawn.Dead||pawn.Downed)return true;
            var state=pawn.Map?.GetComponent<FootprintCollision>();
            if(state==null||!state.Active||!state.NeedsFacing(pawn)||pawn.Rotation.AsInt==__0.AsInt)return true;
            // While executing an oriented edge, preserve the planned facing. Turns
            // are separate nodes executed when stationary; no native visual turn may
            // change the occupied rectangle during translation.
            if(pawn.jobs?.curDriver is ActiveJob roll&&roll.LocksRollFacing)return false;
            bool planned=pawn.jobs?.curDriver is FootprintPathJob move&&move.HasPlannedFacing||
                pawn.jobs?.curDriver is FootprintMeleeJob melee&&melee.HasPlannedFacing;
            if(planned&&(state.permittedTurn!=pawn||state.permittedFacing!=__0.AsInt))return false;
            try{return state.CanTurn(pawn,pawn.Position,pawn.Rotation.AsInt,__0.AsInt);}
            catch(Exception ex){Log.ErrorOnce("[MSKF] Rumpf rotation refused: "+ex,8764512);return false;}
        }

        private static bool BeforeEnter(Pawn_PathFollower __instance, Pawn ___pawn, IntVec3 ___nextCell)
        {
            if (___pawn == null || !___pawn.Spawned || ___pawn.Dead || ___pawn.Downed) return true;
            var state = ___pawn.Map?.GetComponent<FootprintCollision>();
            if (state == null || !state.Active || ___nextCell == ___pawn.Position) return true;
            if(state.Held(___pawn))return false;
            // Ordinary movers only interact with registered footprints. No ordinary
            // pawn-vs-pawn, building or terrain checks are replaced here.
            string reason;
            try
            {
                if(___pawn is ActivePawn anchored&&anchored.Anchored)reason="fortress";
                else if (___pawn.jobs?.curDriver is FootprintPathJob route && !route.PermitsStep(___nextCell))
                    reason = "native detour outside planned edge";
                else if (___pawn.jobs?.curDriver is FootprintMeleeJob melee && !melee.PermitsStep(___nextCell))
                    reason = "native detour outside melee approach edge";
                else if (!state.Blocked(___pawn, ___nextCell, out reason)) return true;
            }
            catch (Exception ex)
            {
                state.active = false;
                Log.Error("[MSKF] Footprint cell-entry check failed: " + ex);
                if(state.RadiusFor(___pawn)==0)return true;
                reason = "footprint check exception";
            }
            // Cancel this path instead of pretending the pawn entered the cell.
            __instance.StopDead();
            ___pawn.jobs?.curDriver?.Notify_PatherFailed();
            state.map.GetComponent<CreaturePerformance>()?.Block();
            state.ReportBlocked(___pawn, ___nextCell, reason);
            return false;
        }

        internal List<Pawn> Registered()
        {
            RefreshRegistered();
            return registered;
        }

        internal void InvalidateRegistry()=>cachedTick=int.MinValue;

        internal bool SpaceFree(IntVec3 center,int radius)=>SpaceFree(RumpfRect.At(center.x,center.z,2*radius+1,2*radius+1,0));
        internal bool SpaceFree(RumpfRect rect)
        {
            RefreshRegistered();
            if(!rect.Fits(map.Size.x,map.Size.z))return false;
            foreach(var other in registered)
                if(RadiusFor(other)>0&&rect.Overlap(Shape(other))>0)return false;
            foreach(var c in rect.Cells())
            {
                var cell=new IntVec3(c.x,0,c.z);
                if(!cell.Standable(map))return false;
                foreach(var thing in cell.GetThingList(map))
                    if(thing is Pawn||thing is Building||thing is RimWorld.Blueprint||thing is RimWorld.Frame)return false;
            }
            return true;
        }

        private void RefreshRegistered()
        {
            int tick = Find.TickManager.TicksGame;
            if (tick == cachedTick) return;
            cachedTick = tick;
            registered.Clear();
            map.GetComponent<CreaturePerformance>()?.Registry();
            if(DebugActive)
            {
                foreach(var pawn in map.mapPawns.AllPawnsSpawned)
                    if(RadiusFor(pawn)>0)registered.Add(pawn);
            }
            else PlayerFootprintOrders.CollectLarge(map,registered);
            if (lastLog.Count > 256) lastLog.Clear();
        }

        private void ReportBlocked(Pawn pawn, IntVec3 cell, string reason)
        {
            int tick = Find.TickManager.TicksGame;
            if (lastLog.TryGetValue(pawn, out int last) && tick >= last && tick - last < 120) return;
            lastLog[pawn] = tick;
            Log.Message("[MSKF] Footprint BLOCK: " + pawn.def.defName + " -> " + cell + " (" + reason + ")");
        }

        private bool Blocked(Pawn pawn, IntVec3 next, out string reason)
        {
            reason = null;
            return BlockedFrom(pawn, pawn.Position, next, out reason);
        }

        internal bool CanStep(Pawn pawn, IntVec3 from, IntVec3 next) =>
            CanStep(pawn,from,next,pawn.Rotation.AsInt);
        internal bool CanStep(Pawn pawn,IntVec3 from,IntVec3 next,int facing)=>
            Active&&RadiusFor(pawn)>0&&!BlockedFrom(pawn,from,next,facing,out _);

        internal bool ClearMeleeCell(IntVec3 cell, Pawn actor, Pawn victim)
        {
            if (!cell.InBounds(map)) return false;
            var terrain = cell.GetTerrain(map);
            if (terrain != null && terrain.passability == Traversability.Impassable) return false;
            foreach (var thing in cell.GetThingList(map))
            {
                if (thing == actor || thing == victim) continue;
                if (thing is Pawn other)
                { if (!other.Dead && !other.Downed) return false; }
                else if (thing is Building_Door door)
                { if (!door.Open) return false; }
                else if (thing.def.passability == Traversability.Impassable) return false;
            }
            return true;
        }

        internal bool CanStepForMelee(Pawn pawn, IntVec3 from, IntVec3 next)=>
            CanStepForMelee(pawn,from,next,pawn.Rotation.AsInt);

        internal bool CanStepForMelee(Pawn pawn,IntVec3 from,IntVec3 next,int facing)
        {
            if (!Active || BlockedFrom(pawn,from,next,facing,out _) || !ClearMeleeCell(next,pawn,null)) return false;
            if (from.x != next.x && from.z != next.z)
            {
                var a = new IntVec3(next.x,0,from.z);
                var b = new IntVec3(from.x,0,next.z);
                if (!ClearMeleeCell(a,pawn,null) || !ClearMeleeCell(b,pawn,null)) return false;
            }
            return true;
        }

        internal bool CanOccupy(Pawn pawn,IntVec3 cell)=>CanOccupy(pawn,cell,pawn.Rotation.AsInt);
        internal bool CanOccupy(Pawn pawn,IntVec3 cell,int facing)
        {
            RefreshRegistered();
            if(!Active||RadiusFor(pawn)==0||facing<0||facing>3)return false;
            var target=Shape(pawn,cell,facing);
            return !BlockedAt(pawn,null,target,true,out _);
        }

        internal bool CanOccupyAny(Pawn pawn,IntVec3 cell)
        {
            if(!NeedsFacing(pawn))return CanOccupy(pawn,cell);
            for(int f=0;f<4;f++)if(CanOccupy(pawn,cell,f))return true;
            return false;
        }

        internal bool CanTurn(Pawn pawn,IntVec3 center,int from,int to)
        {
            if(!Active||from<0||from>3||to<0||to>3)return false;
            if(from==to||!NeedsFacing(pawn))return true;
            RefreshRegistered();
            var old=Shape(pawn,center,from);
            // Discrete conservative turn envelope; no angular mesh simulation.
            var swept=old.Union(Shape(pawn,center,to));
            if((from+2)%4==to)
                swept=swept.Union(Shape(pawn,center,(from+1)%4)).Union(Shape(pawn,center,(from+3)%4));
            return !BlockedAt(pawn,old,swept,true,out _);
        }

        internal bool TryTurn(Pawn pawn,int facing)
        {
            if(pawn==null||pawn.pather?.Moving==true||!CanTurn(pawn,pawn.Position,pawn.Rotation.AsInt,facing))return false;
            permittedTurn=pawn;permittedFacing=facing;
            try
            {
                pawn.Rotation=new Rot4(facing);
                return pawn.Rotation.AsInt==facing;
            }
            finally{permittedTurn=null;permittedFacing=-1;}
        }

        private bool BlockedFrom(Pawn pawn,IntVec3 old,IntVec3 next,out string reason)=>
            BlockedFrom(pawn,old,next,pawn.Rotation.AsInt,out reason);

        private bool BlockedFrom(Pawn pawn,IntVec3 old,IntVec3 next,int facing,out string reason)
        {
            reason=null;
            RefreshRegistered();
            bool expanded=RadiusFor(pawn)>0;
            if(!expanded&&registered.Count==0)return false;
            if(expanded&&(Math.Abs(next.x-old.x)>1||Math.Abs(next.z-old.z)>1))
            {reason="nonadjacent footprint edge";return true;}
            var before=Shape(pawn,old,facing);
            // Both intermediate cardinal placements must fit the ENTIRE shape.
            if(old.x!=next.x&&old.z!=next.z&&
                (BlockedAt(pawn,before,Shape(pawn,new IntVec3(next.x,0,old.z),facing),expanded,out reason)||
                 BlockedAt(pawn,before,Shape(pawn,new IntVec3(old.x,0,next.z),facing),expanded,out reason)))return true;
            return BlockedAt(pawn,before,Shape(pawn,next,facing),expanded,out reason);
        }

        private bool BlockedAt(Pawn pawn,RumpfRect? previous,RumpfRect target,bool expanded,out string reason)
        {
            reason=null;
            foreach(var other in registered)
            {
                if(other==pawn||RadiusFor(other)==0)continue;
                var b=Shape(other);
                if(target.Overlap(b)>(previous.HasValue?previous.Value.Overlap(b):0))
                {reason="creature footprint";return true;}
            }
            if(!expanded)return false;
            // Hot search loop: no iterator allocation for each proposed placement.
            for(int x=target.MinX;x<=target.MaxX;x++)
            for(int z=target.MinZ;z<=target.MaxZ;z++)
            {
                // Preserve only existing overlaps, never introduce a new illegal cell.
                if(previous.HasValue&&previous.Value.Contains(x,z))continue;
                var cell=new IntVec3(x,0,z);
                if(!cell.InBounds(map)){reason="map edge";return true;}
                var terrain=cell.GetTerrain(map);
                if(terrain!=null&&terrain.passability==Traversability.Impassable)
                {reason="impassable terrain";return true;}
                foreach(var thing in cell.GetThingList(map))
                {
                    if(thing==pawn)continue;
                    if(thing is Pawn otherPawn)
                    {
                        if(!otherPawn.Dead&&!otherPawn.Downed){reason="standing pawn";return true;}
                    }
                    else if(thing is Building_Door door)
                    {
                        if(!door.Open){reason="closed door";return true;}
                    }
                    else if(thing.def.passability==Traversability.Impassable)
                    {reason="impassable thing";return true;}
                }
            }
            return false;
        }
    }
}
