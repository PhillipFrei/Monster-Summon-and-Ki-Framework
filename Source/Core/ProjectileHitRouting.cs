using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace MSKF
{
    // Vanilla single-impact bullets only. Never replaces the projectile flight loop.
    // The impact-scoped damage prefix changes at most one matching primary packet.
    public sealed class ProjectileHitRouting : MapComponent
    {
        private bool active, endpointEnabled;
        private static bool installed;
        private static FieldInfo originField, launcherField, intendedField, usedField;
        private static MethodInfo canHit;
        private readonly Dictionary<ThingDef,CreatureProfileDef> profiles =
            new Dictionary<ThingDef,CreatureProfileDef>();

        internal sealed class ImpactScope
        {
            internal Pawn victim;
            internal Thing launcher;
            internal DamageDef damageDef;
            internal BodyPartRecord part;
            internal string description;
            internal bool consumed;
        }
        [ThreadStatic] private static ImpactScope current;

        public ProjectileHitRouting(Map map) : base(map) { }

        [DebugAction("MSKF","Toggle experimental projectile hit zones",
            allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state=Find.CurrentMap?.GetComponent<ProjectileHitRouting>();
            if(state==null)return;
            state.endpointEnabled=false;
            state.profiles.Clear();
            if(state.active)
            { state.active=false; Log.Message("[MSKF] Projectile hit zones OFF."); return; }
            try
            {
                foreach(var p in DefDatabase<CreatureProfileDef>.AllDefsListForReading)
                    if(p.experimentalProjectileHitZones && p.race!=null && !p.ConfigErrors().Any())
                        state.profiles.Add(p.race,p);
                if(state.profiles.Count==0)
                { Log.Warning("[MSKF] No valid projectile profiles."); return; }
                Ensure();
                state.active=true;
                Log.Message("[MSKF] Projectile hit zones ON; endpoint extension OFF.");
            }
            catch(Exception ex)
            { state.active=false; state.profiles.Clear(); Log.Error("[MSKF] Projectile routing refused: "+ex); }
        }

        [DebugAction("MSKF","Toggle experimental projectile endpoint extension",
            allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void ToggleEndpoint()
        {
            var state=Find.CurrentMap?.GetComponent<ProjectileHitRouting>();
            if(state==null || !state.active)
            { Log.Warning("[MSKF] Enable projectile hit zones first."); return; }
            state.endpointEnabled=!state.endpointEnabled;
            Log.Message("[MSKF] Projectile endpoint extension "+(state.endpointEnabled?"ON":"OFF"));
        }

        private static FieldInfo RequireField(string name,Type type)
        {
            var f=AccessTools.Field(typeof(Projectile),name);
            if(f==null || f.IsStatic || f.FieldType!=type)
                throw new NotSupportedException("Projectile field "+name+" unsupported.");
            return f;
        }
        private static MethodInfo Require(Type type,string name,Type result,params Type[] args)
        {
            var m=AccessTools.DeclaredMethod(type,name,args);
            if(m==null || m.IsStatic || m.IsAbstract || m.ReturnType!=result)
                throw new NotSupportedException(type.FullName+"."+name+" unsupported.");
            return m;
        }
        private static HarmonyMethod Patch(string name) =>
            new HarmonyMethod(typeof(ProjectileHitRouting).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic));
        private static void Ensure()
        {
            if(installed)return;
            originField=RequireField("origin",typeof(Vector3));
            launcherField=RequireField("launcher",typeof(Thing));
            intendedField=RequireField("intendedTarget",typeof(LocalTargetInfo));
            usedField=RequireField("usedTarget",typeof(LocalTargetInfo));
            canHit=Require(typeof(Projectile),"CanHit",typeof(bool),typeof(Thing));
            var impact=Require(typeof(Bullet),"Impact",typeof(void),typeof(Thing),typeof(bool));
            var damage=Require(typeof(Thing),"TakeDamage",typeof(DamageWorker.DamageResult),typeof(DamageInfo));
            var harmony=new Harmony(FrameworkMod.PackageId+".experimentalprojectile");
            try
            {
                harmony.Patch(impact,prefix:Patch(nameof(BeforeImpact)),finalizer:Patch(nameof(AfterImpact)));
                harmony.Patch(damage,prefix:Patch(nameof(BeforeDamage)));
                installed=true;
            }
            catch
            {
                harmony.Unpatch(impact,HarmonyPatchType.All,harmony.Id);
                harmony.Unpatch(damage,HarmonyPatchType.All,harmony.Id);
                throw;
            }
            Log.Message("[MSKF] Scoped vanilla bullet impact hooks installed.");
        }

        private static bool Eligible(Pawn victim,Map map,ProjectileHitRouting state,
            out CreatureProfileDef profile)
        {
            profile=null;
            return victim!=null && victim.Spawned && !victim.Dead && victim.Map==map &&
                victim.Rotation.AsInt>=0 && victim.Rotation.AsInt<=3 &&
                state.profiles.TryGetValue(victim.def,out profile);
        }

        private static bool ClearEndpoint(Map map,IntVec3 cell,Pawn victim)
        {
            if(!cell.InBounds(map) || cell.GetTerrain(map).passability==Traversability.Impassable) return false;
            foreach(var thing in cell.GetThingList(map))
            {
                if(thing==victim)continue;
                if(thing is Pawn other && !other.Dead)return false;
                if(thing is Building_Door door) { if(!door.Open)return false; }
                else if(thing.def.passability==Traversability.Impassable)return false;
            }
            return true;
        }

        private static void BeforeImpact(Bullet __instance,ref Thing __0,bool __1,out ImpactScope __state)
        {
            // Always isolate nested impacts, including ineligible impacts.
            __state=current;
            current=null;
            if(!Prefs.DevMode || __1 || __instance.GetType()!=typeof(Bullet) || !__instance.Spawned)return;
            var map=__instance.Map;
            var state=map?.GetComponent<ProjectileHitRouting>();
            if(state==null || !state.active)return;
            try
            {
                var launcher=(Thing)launcherField.GetValue(__instance);
                var origin=(Vector3)originField.GetValue(__instance);
                var end=__instance.ExactPosition;
                Pawn victim=__0 as Pawn;
                bool promoted=false;
                CreatureProfileDef profile;
                if(__0==null && state.endpointEnabled)
                {
                    var intended=(LocalTargetInfo)intendedField.GetValue(__instance);
                    var used=(LocalTargetInfo)usedField.GetValue(__instance);
                    victim=intended.Thing as Pawn;
                    if(!Eligible(victim,map,state,out profile) || launcher==victim)return;
                    var point=victim.DrawPos;
                    var local=HitZoneResolver.ToLocal(end.x-point.x,end.z-point.z,victim.Rotation.AsInt);
                    var zone=HitZoneResolver.Resolve(profile,local.x,local.y,out _);
                    var cell=end.ToIntVec3();
                    // No mid-flight interception or promotion of a real native hit.
                    // Native CanHit still decides eligibility (hit flags/friendly fire).
                    if(!ProjectileHitMath.CanPromote(true,__1,false,true,
                        used.IsValid && cell==used.Cell,
                        ClearEndpoint(map,cell,victim),
                        (bool)canHit.Invoke(__instance,new object[]{victim}),zone!=null))return;
                    promoted=true;
                }
                else if(!Eligible(victim,map,state,out profile) || victim==launcher)return;

                var pos=victim.DrawPos;
                int rot=victim.Rotation.AsInt;
                var startLocal=HitZoneResolver.ToLocal(origin.x-pos.x,origin.z-pos.z,rot);
                var endLocal=HitZoneResolver.ToLocal(end.x-pos.x,end.z-pos.z,rot);
                var hit=HitZoneResolver.ResolveSegment(profile,startLocal.x,startLocal.y,
                    endLocal.x,endLocal.y,out double t);
                if(hit==null)
                { Log.Message("[MSKF] Projectile geometry miss; native impact unchanged."); return; }
                var part=BodyPartMapping.Resolve(victim.def,hit);
                bool fallback=false;
                if(!Survives(victim,part))
                {
                    part=BodyPartMapping.Resolve(victim.def,profile.hitZones.FirstOrDefault(z=>z!=null && z.id=="torso"));
                    if(!Survives(victim,part))
                    { Log.Warning("[MSKF] Projectile zone "+hit.id+" missing; native impact unchanged."); return; }
                    fallback=true;
                }
                var primary=__instance.def.projectile?.damageDef;
                if(primary==null)return;
                current=new ImpactScope { victim=victim, launcher=launcher, damageDef=primary, part=part,
                    description="zone="+hit.id+" part="+part.Label+" facing="+rot+
                        " contact="+t.ToString("F3")+(fallback?" fallback=torso":"")+
                        (promoted?" endpoint-extension":" native-hit") };
                if(promoted)
                {
                    Log.Message("[MSKF] Empty native endpoint assigned to intended creature.");
                    __0=victim; // call the original Bullet.Impact exactly once
                }
            }
            catch(Exception ex)
            {
                current=null; state.active=false; state.endpointEnabled=false;
                Log.Error("[MSKF] Projectile routing disabled: "+ex);
            }
        }

        private static Exception AfterImpact(Exception __exception,ImpactScope __state)
        { current=__state; return __exception; }

        private static bool Survives(Pawn pawn,BodyPartRecord part) =>
            part!=null && pawn.health.hediffSet.GetNotMissingParts().Contains(part);

        private static void BeforeDamage(Thing __instance,ref DamageInfo __0)
        {
            var scope=current;
            if(scope==null || scope.consumed || __instance!=scope.victim ||
                __0.Instigator!=scope.launcher || __0.Def!=scope.damageDef)return;
            scope.consumed=true; // consume before any other damage hooks or reentry
            if(__0.HitPart!=null || !Survives(scope.victim,scope.part))return;
            __0.SetHitPart(scope.part);
            Log.Message("[MSKF] Projectile primary packet routed: "+scope.description);
        }
    }
}
