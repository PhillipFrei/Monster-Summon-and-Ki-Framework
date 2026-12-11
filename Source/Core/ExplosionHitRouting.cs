using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using Verse;

namespace MSKF
{
    // Experimental extension of native affected-cell processing, not a second explosion.
    // One native damage attempt per registered creature per Explosion, shared with native dedup.
    public sealed class ExplosionHitRouting : MapComponent
    {
        private bool active;
        private static bool installed;
        private static MethodInfo damageThing;
        private static readonly Type[] DamageArgs = {
            typeof(Explosion),typeof(Thing),typeof(List<Thing>),typeof(List<Thing>),typeof(IntVec3)
        };
        private static readonly Type[] CellArgs = {
            typeof(Explosion),typeof(IntVec3),typeof(List<Thing>),typeof(List<Thing>),typeof(bool)
        };
        private readonly Dictionary<ThingDef,CreatureProfileDef> profiles =
            new Dictionary<ThingDef,CreatureProfileDef>();
        private readonly Dictionary<Type,bool> supportedWorkers=new Dictionary<Type,bool>();
        // Weak key: independent explosions remain independent; no serialized or permanent history.
        private readonly ConditionalWeakTable<Explosion,AreaHitClaims<Thing>> claims =
            new ConditionalWeakTable<Explosion,AreaHitClaims<Thing>>();

        public ExplosionHitRouting(Map map):base(map) { }

        [DebugAction("MSKF","Toggle experimental explosion hit zones",
            allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state=Find.CurrentMap?.GetComponent<ExplosionHitRouting>();
            if(state==null)return;
            state.profiles.Clear();
            if(state.active)
            { state.active=false; Log.Message("[MSKF] Explosion hit zones OFF."); return; }
            try
            {
                foreach(var p in DefDatabase<CreatureProfileDef>.AllDefsListForReading)
                    if(p.experimentalExplosionHitZones && p.race!=null && !p.ConfigErrors().Any())
                        state.profiles.Add(p.race,p);
                if(state.profiles.Count==0)
                { Log.Warning("[MSKF] No valid explosion profiles."); return; }
                Ensure();
                state.active=true;
                Log.Message("[MSKF] Explosion hit zones ON; one native damage attempt per creature per explosion.");
            }
            catch(Exception ex)
            { state.active=false;state.profiles.Clear();Log.Error("[MSKF] Explosion routing refused: "+ex); }
        }

        private static MethodInfo Require(string name,Type[] args)
        {
            var m=AccessTools.DeclaredMethod(typeof(DamageWorker),name,args);
            if(m==null||m.IsStatic||m.IsAbstract||m.ReturnType!=typeof(void))
                throw new NotSupportedException("Unsupported DamageWorker."+name+" signature.");
            return m;
        }
        private static HarmonyMethod Patch(string name) =>
            new HarmonyMethod(typeof(ExplosionHitRouting).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic));
        private static void Ensure()
        {
            if(installed)return;
            var affect=Require("ExplosionAffectCell",CellArgs);
            damageThing=Require("ExplosionDamageThing",DamageArgs);
            var harmony=new Harmony(FrameworkMod.PackageId+".experimentalexplosion");
            try
            {
                harmony.Patch(affect,prefix:Patch(nameof(BeforeCell)),postfix:Patch(nameof(AfterCell)));
                installed=true;
            }
            catch
            {
                harmony.Unpatch(affect,HarmonyPatchType.All,harmony.Id);
                throw;
            }
            Log.Message("[MSKF] Native explosion affected-cell hook installed.");
        }

        private bool Supports(DamageWorker worker)
        {
            var type=worker.GetType();
            if(supportedWorkers.TryGetValue(type,out bool ok))return ok;
            // Do not impose single-hit semantics on custom workers or overridden damage dispatch.
            var implementation=AccessTools.Method(type,"ExplosionDamageThing",DamageArgs);
            ok=type.Assembly==typeof(DamageWorker).Assembly && implementation!=null &&
                implementation.DeclaringType==typeof(DamageWorker);
            supportedWorkers[type]=ok;
            return ok;
        }

        private static ExplosionHitRouting State(Explosion explosion)
        {
            if(!Prefs.DevMode || explosion==null || explosion.Map==null)return null;
            var s=explosion.Map.GetComponent<ExplosionHitRouting>();
            return s!=null && s.active?s:null;
        }

        private static bool ClearCell(Map map,IntVec3 cell)
        {
            if(!cell.InBounds(map) || cell.GetTerrain(map).passability==Traversability.Impassable)return false;
            foreach(var thing in cell.GetThingList(map))
            {
                if(thing is Building_Door door) { if(!door.Open)return false; }
                else if(!(thing is Pawn) && thing.def.passability==Traversability.Impassable)return false;
            }
            return true;
        }

        private static void BeforeCell(DamageWorker __instance,Explosion __0,IntVec3 __1,
            List<Thing> __2,out bool __state)
        {
            __state=false;
            var state=State(__0);
            if(state==null||__2==null)return;
            try
            {
                // Capture obstruction before the explosion can destroy it.
                __state=state.Supports(__instance) && ClearCell(__0.Map,__1);
            }
            catch(Exception ex)
            { state.active=false;Log.Error("[MSKF] Explosion routing disabled before cell: "+ex); }
        }

        private static HitZoneSpec Contact(CreatureProfileDef profile,Pawn pawn,IntVec3 cell)
        {
            int rotation=pawn.Rotation.AsInt;
            if(rotation<0 || rotation>3)return null;
            var pos=pawn.DrawPos;
            var local=HitZoneResolver.ToLocal(cell.x+.5f-pos.x,cell.z+.5f-pos.z,rotation);
            HitZoneSpec best=null;
            double score=double.PositiveInfinity;
            foreach(var zone in profile.hitZones)
            {
                if(zone==null || !AreaHitMath.IntersectsCell(local.x,local.y,zone.offsetX,zone.offsetZ,
                    zone.radius,out double candidate))continue;
                if(AreaHitMath.Prefer(candidate,zone.id,score,best?.id))
                { best=zone;score=candidate; }
            }
            return best;
        }

        private static void AfterCell(DamageWorker __instance,Explosion __0,IntVec3 __1,
            List<Thing> __2,List<Thing> __3,bool __state,bool __runOriginal)
        {
            if(!__state || !__runOriginal || __2==null)return;
            var state=State(__0);
            if(state==null)return;
            try
            {
                var map=__0.Map;
                if(!ClearCell(map,__1))return;
                var ledger=state.claims.GetValue(__0,_=>new AreaHitClaims<Thing>());
                // Snapshot to avoid invalidating map enumeration when the native worker kills a pawn.
                var candidates=map.mapPawns.AllPawnsSpawned.Where(p=>state.profiles.ContainsKey(p.def)).ToArray();
                foreach(var pawn in candidates)
                {
                    if(!state.active || !pawn.Spawned || pawn.Dead || pawn.Map!=map)continue;
                    // The native pass handles the center cell itself; never manufacture a second center attempt.
                    if(pawn.Position==__1 || __2.Contains(pawn) || (__3!=null && __3.Contains(pawn)))continue;
                    var zone=Contact(state.profiles[pawn.def],pawn,__1);
                    if(zone==null || !ledger.TryClaim(pawn,true,true,true,__2,__3))continue;
                    try
                    {
                        // Same native Explosion, cell, worker, damaged and ignored lists. No synthetic DamageInfo.
                        damageThing.Invoke(__instance,new object[]{__0,pawn,__2,__3,__1});
                    }
                    finally
                    {
                        // The policy is one attempt, not guaranteed injury. Keep later center/edge cells
                        // from repeating a completed or potentially partially completed native attempt.
                        if(!__2.Contains(pawn))__2.Add(pawn);
                    }
                    Log.Message("[MSKF] Explosion outer zone native attempt: "+pawn.def.defName+
                        " zone="+zone.id+" cell="+__1+" explosion="+__0.thingIDNumber);
                }
            }
            catch(Exception ex)
            {
                state.active=false;
                Log.Error("[MSKF] Explosion routing disabled; do not retry failed native attempt: "+ex);
            }
        }
    }
}
