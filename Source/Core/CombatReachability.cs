using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Bridge native melee reachability to whole-body contact without replacing
    // target selection, regional reachability, or the native pathfinder.
    internal static class CombatReachability
    {
        private const int Budget=4000, CacheTicks=60;
        private sealed class Entry
        {
            internal Map map;
            internal IntVec3 from,to,contact;
            internal int tick;
            internal FootprintPathSearch.Status status;
        }
        private sealed class ActorCache
        {
            internal readonly Dictionary<int,Entry> entries=new Dictionary<int,Entry>();
        }
        private static readonly ConditionalWeakTable<Pawn,ActorCache> cache=
            new ConditionalWeakTable<Pawn,ActorCache>();
        [ThreadStatic] private static int fightDepth;
        private static bool ready;
        internal static void Install()
        {
            if(ready||!GroundMeleeCombat.IsReady)return;
            var harmony=new Harmony(FrameworkMod.PackageId+".combatReachability");
            MethodInfo reach=null,fight=null;
            try
            {
                reach=AccessTools.DeclaredMethod(typeof(Reachability),"CanReach",
                    new[]{typeof(IntVec3),typeof(LocalTargetInfo),typeof(PathEndMode),typeof(TraverseParms)});
                fight=AccessTools.DeclaredMethod(typeof(JobGiver_AIFightEnemy),"TryGiveJob",new[]{typeof(Pawn)});
                var mapField=AccessTools.Field(typeof(Reachability),"map");
                if(reach==null||reach.IsStatic||reach.ReturnType!=typeof(bool)||mapField?.FieldType!=typeof(Map)||
                    fight==null||fight.IsStatic||fight.ReturnType!=typeof(Job))
                    throw new NotSupportedException("Unsupported native combat reachability signatures.");
                harmony.Patch(fight,prefix:Patch(nameof(EnterFight)),finalizer:Patch(nameof(ExitFight)));
                harmony.Patch(reach,postfix:Patch(nameof(AfterReach)));
                ready=true;
                Log.Message("[MSKF] Native hostile melee reachability bridge installed.");
            }
            catch(Exception ex)
            {
                if(reach!=null)harmony.Unpatch(reach,HarmonyPatchType.All,harmony.Id);
                if(fight!=null)harmony.Unpatch(fight,HarmonyPatchType.All,harmony.Id);
                Log.Error("[MSKF] Combat reachability unavailable; native checks retained: "+ex);
            }
        }
        private static HarmonyMethod Patch(string name)=>new HarmonyMethod(
            typeof(CombatReachability).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic));
        private static void EnterFight(){fightDepth++;}
        private static Exception ExitFight(Exception __exception)
        { if(fightDepth>0)fightDepth--;return __exception; }

        private static Entry Preview(FootprintCollision gate,Pawn actor,Pawn target)
        {
            var entries=cache.GetValue(actor,_=>new ActorCache()).entries;
            int id=target.thingIDNumber,now=Find.TickManager.TicksGame;
            var map=actor.Map;
            if(entries.TryGetValue(id,out var old)&&old.map==map&&old.from==actor.Position&&
                old.to==target.Position&&now>=old.tick&&now-old.tick<CacheTicks)return old;
            if(!gate.SpendCombatPreview())return null;
            var entry=new Entry{map=map,from=actor.Position,to=target.Position,tick=now,contact=IntVec3.Invalid};
            int w=map.Size.x,h=map.Size.z,ar=gate.RadiusFor(actor),br=gate.RadiusFor(target);
            int start=entry.from.z*w+entry.from.x;
            var grid=gate.BuildMeleeClearance(actor,true);
            if(grid.Length!=checked(w*h))return null;
            entry.status=FootprintPathSearch.FindContact(w,h,start,entry.to.x,entry.to.z,ar+br+1,
                c=>grid[c]<FootprintClearance.BlockedCost &&
                    MeleeReachMath.TryContact(c%w,c/w,ar,entry.to.x,entry.to.z,br,
                        (x,z)=>gate.ClearMeleeCell(new IntVec3(x,0,z),actor,target),out _,out _,out _,out _),
                (a,b)=>FootprintClearance.CanStep(grid,w,h,a%w,a/w,b%w,b/w),Budget,out var route);
            if(entry.status==FootprintPathSearch.Status.Found)
            {
                int end=route.Count==0?start:route[route.Count-1];
                entry.contact=new IntVec3(end%w,0,end/w);
            }
            if(entries.Count>=16)entries.Clear();
            entries[id]=entry;
            return entry;
        }

        private static void AfterReach(Reachability __instance,Map ___map,IntVec3 __0,
            LocalTargetInfo __1,PathEndMode __2,TraverseParms __3,ref bool __result)
        {
            // No interception for jobs without a real pawn, remote reachability,
            // cell/structure targets, ranged modes, or unrelated native actors.
            if(!ready||(__2!=PathEndMode.Touch&&__2!=PathEndMode.ClosestTouch)||
                __3.mode!=TraverseMode.ByPawn||!(__1.Thing is Pawn target))return;
            var actor=__3.pawn;
            if(actor==null||actor.Position!=__0||actor.Map!=___map||actor.flight?.Flying==true)return;
            bool pair=GroundMeleeCombat.Pair(actor,target);
            bool flight=fightDepth>0&&FlightCombatAI.EligibleActor(actor)&&FlightCombatAI.ValidEnemy(actor,target)&&
                target.flight?.Flying!=true;
            if(!pair&&!flight)return;
            bool native=__result;
            try
            {
                var gate=___map.GetComponent<FootprintCollision>();
                if(gate==null)return;
                if(pair)
                {
                    if(!GroundMeleeCombat.AllowsPart(actor,"melee")){__result=false;return;}
                    var preview=Preview(gate,actor,target);
                    if(preview!=null && preview.status==FootprintPathSearch.Status.Found)
                    {
                        // A geometric route is not permission to ignore native
                        // region/danger rules. Re-enter only for a cell, not a pawn.
                        bool adjacent=preview.contact==actor.Position;
                        if(!adjacent&&!GroundMeleeCombat.AllowsPart(actor,"groundMove")){__result=false;return;}
                        if(adjacent||__instance.CanReach(__0,preview.contact,PathEndMode.OnCell,__3))
                        {__result=true;return;}
                        // Other native mod-specific restrictions may exist.
                        __result=native;
                    }
                    else if(preview!=null&&preview.status==FootprintPathSearch.Status.NoPath&&
                        !__3.canBashDoors&&!__3.canBashFences)
                        __result=false;
                    // Exhausted budget or native bash permissions => unknown, not proof of failure.
                }
                // A flight-only route is an option exclusively in native
                // autonomous combat evaluation; normal/manual checks never get
                // a fictitious ground route. No actual job starts here.
                if(!__result&&flight&&gate.SpendCombatPreview()&&FlightCombatAI.CanReachByFlight(actor,target))
                    __result=true;
            }
            catch(Exception ex)
            {
                __result=native;
                Log.Warning("[MSKF] Combat reachability preview failed; native result retained: "+ex.Message);
            }
        }
    }
}
