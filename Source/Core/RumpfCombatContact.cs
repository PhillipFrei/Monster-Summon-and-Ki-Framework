using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MSKF
{
    // Separate from the archived anatomical routers: only body contact.
    // Native hits, armor, shields and DamageInfo.HitPart are never rewritten.
    internal static class RumpfCombatContact
    {
        internal static bool IsReady {get;private set;}
        private static readonly HashSet<ThingDef> races=new HashSet<ThingDef>();
        private static readonly ConditionalWeakTable<Explosion,AreaHitClaims<Thing>> claims=
            new ConditionalWeakTable<Explosion,AreaHitClaims<Thing>>();
        private static readonly Dictionary<Type,bool> workers=new Dictionary<Type,bool>();
        private static FieldInfo launcher, intended, used;
        private static MethodInfo canHit, damageThing;
        private static readonly Type[] DamageArgs={typeof(Explosion),typeof(Thing),typeof(List<Thing>),typeof(List<Thing>),typeof(IntVec3)};
        private static readonly Type[] CellArgs={typeof(Explosion),typeof(IntVec3),typeof(List<Thing>),typeof(List<Thing>),typeof(bool)};

        private static MethodInfo Require(Type t,string name,Type result,params Type[] args)
        {
            var m=AccessTools.DeclaredMethod(t,name,args);
            if(m==null||m.IsStatic||m.IsAbstract||m.ReturnType!=result)
                throw new NotSupportedException(t.FullName+"."+name);
            return m;
        }
        private static FieldInfo Field(string name,Type type)
        {
            var f=AccessTools.Field(typeof(Projectile),name);
            if(f==null||f.IsStatic||f.FieldType!=type)throw new NotSupportedException("Projectile."+name);
            return f;
        }
        private static HarmonyMethod Patch(string name)=>new HarmonyMethod(typeof(RumpfCombatContact)
            .GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic));
        internal static void Install(IEnumerable<CreatureProfileDef> profiles)
        {
            if(IsReady||!PlayerFootprintOrders.IsReady)return;
            foreach(var group in profiles.Where(p=>p.race!=null).GroupBy(p=>p.race))
            {
                if(group.Count()!=1)continue;
                var p=group.Single();
                if(p.rumpfCombatContact&&FootprintCollision.RadiusFor(p)>0&&!p.ConfigErrors().Any())races.Add(p.race);
            }
            if(races.Count==0)return;
            var harmony=new Harmony(FrameworkMod.PackageId+".rumpfcontact");
            MethodInfo bullet=null,cell=null;
            try
            {
                launcher=Field("launcher",typeof(Thing));
                intended=Field("intendedTarget",typeof(LocalTargetInfo));
                used=Field("usedTarget",typeof(LocalTargetInfo));
                canHit=Require(typeof(Projectile),"CanHit",typeof(bool),typeof(Thing));
                bullet=Require(typeof(Bullet),"Impact",typeof(void),typeof(Thing),typeof(bool));
                damageThing=Require(typeof(DamageWorker),"ExplosionDamageThing",typeof(void),DamageArgs);
                cell=Require(typeof(DamageWorker),"ExplosionAffectCell",typeof(void),CellArgs);
                harmony.Patch(bullet,prefix:Patch(nameof(BeforeBullet)));
                harmony.Patch(cell,prefix:Patch(nameof(BeforeCell)),postfix:Patch(nameof(AfterCell)));
                IsReady=true;
                Log.Message("[MSKF] Rumpf body contact hooks ready: "+races.Count+" races; native damage/parts.");
            }
            catch(Exception ex)
            {
                races.Clear();
                if(bullet!=null)harmony.Unpatch(bullet,HarmonyPatchType.All,harmony.Id);
                if(cell!=null)harmony.Unpatch(cell,HarmonyPatchType.All,harmony.Id);
                Log.Error("[MSKF] Rumpf contact unavailable; native hits unchanged: "+ex);
            }
        }

        private static bool Eligible(Pawn p,Map map,FootprintCollision state)=>
            p!=null&&p.Spawned&&!p.Dead&&!p.Downed&&p.Map==map&&races.Contains(p.def)&&state.RadiusFor(p)>0;

        private static bool Clear(Map map,IntVec3 c,Pawn allowed=null)
        {
            if(!c.InBounds(map)||c.GetTerrain(map).passability==Traversability.Impassable)return false;
            foreach(var t in c.GetThingList(map))
            {
                if(t==allowed)continue;
                if(t is Pawn pawn){if(allowed!=null&&!pawn.Dead)return false;continue;}
                if(t is Building_Door door){if(!door.Open)return false;}
                else if(t.def.passability==Traversability.Impassable)return false;
            }
            return true;
        }

        // Only a genuinely empty terminal cell of an exact vanilla Bullet can
        // become a hit on its intended expanded body. No flight interception,
        // new projectile, replacement of a real hit, or damage packet injection.
        private static void BeforeBullet(Bullet __instance,ref Thing __0,bool __1)
        {
            if(!IsReady||__0!=null||__1||__instance.GetType()!=typeof(Bullet)||!__instance.Spawned)return;
            try
            {
                var map=__instance.Map;var state=map.GetComponent<FootprintCollision>();
                var p=((LocalTargetInfo)intended.GetValue(__instance)).Pawn;
                var end=((LocalTargetInfo)used.GetValue(__instance));
                var c=__instance.ExactPosition.ToIntVec3();
                if(state==null||!state.Active||!Eligible(p,map,state)||launcher.GetValue(__instance)==p||
                    !ProjectileHitMath.CanPromote(true,__1,false,true,end.IsValid&&end.Cell==c,
                        Clear(map,c,p),(bool)canHit.Invoke(__instance,new object[]{p}),state.Shape(p).Contains(c.x,c.z)))return;
                __0=p;
                Log.Message("[MSKF] Native bullet empty endpoint contacts rumpf "+p.ThingID+" at "+c);
            }
            catch(Exception ex){IsReady=false;Log.Error("[MSKF] Rumpf bullet contact disabled: "+ex);}
        }

        private static void BeforeCell(DamageWorker __instance,Explosion __0,IntVec3 __1,List<Thing> __2,out bool __state)
        {
            __state=false;
            if(!IsReady||__0?.Map==null||__2==null)return;
            try
            {
                var type=__instance.GetType();
                if(!workers.TryGetValue(type,out bool supported))
                {
                    var implementation=AccessTools.Method(type,"ExplosionDamageThing",DamageArgs);
                    supported=type.Assembly==typeof(DamageWorker).Assembly&&implementation?.DeclaringType==typeof(DamageWorker);
                    workers[type]=supported;
                }
                // Only native workers which inherit the same native dispatch.
                __state=supported&&Clear(__0.Map,__1);
            }
            catch(Exception ex){IsReady=false;Log.Error("[MSKF] Rumpf explosion contact disabled: "+ex);}
        }

        private static void AfterCell(DamageWorker __instance,Explosion __0,IntVec3 __1,
            List<Thing> __2,List<Thing> __3,bool __state,bool __runOriginal)
        {
            if(!IsReady||!__state||!__runOriginal||__0?.Map==null||__2==null)return;
            try
            {
                var map=__0.Map;var state=map.GetComponent<FootprintCollision>();
                if(state==null||!state.Active||!Clear(map,__1))return;
                var ledger=claims.GetValue(__0,_=>new AreaHitClaims<Thing>());
                foreach(var p in state.Registered().ToArray())
                {
                    if(!Eligible(p,map,state)||p.Position==__1||!state.Shape(p).Contains(__1.x,__1.z)||
                        !ledger.TryClaim(p,true,true,true,__2,__3))continue;
                    try{damageThing.Invoke(__instance,new object[]{__0,p,__2,__3,__1});}
                    finally{if(!__2.Contains(p))__2.Add(p);}
                    Log.Message("[MSKF] Native explosion rumpf contact "+p.ThingID+" cell="+__1+" explosion="+__0.thingIDNumber);
                }
            }
            catch(Exception ex){IsReady=false;Log.Error("[MSKF] Rumpf explosion contact disabled; no retry: "+ex);}
        }
    }
}
