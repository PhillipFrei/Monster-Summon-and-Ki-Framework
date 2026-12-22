using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Policy layer, not a second think tree. Reuses vanilla fight selection only
    // when an opted-in drafted player pawn would otherwise receive Wait_Combat.
    internal static class MonsterAI
    {
        private static readonly Dictionary<ThingDef,CreatureProfileDef> profiles=
            new Dictionary<ThingDef,CreatureProfileDef>();
        private sealed class Proposed { internal int id; }
        private static readonly ConditionalWeakTable<Job,Proposed> proposed=
            new ConditionalWeakTable<Job,Proposed>();
        private sealed class WaitRetry { internal int until; }
        private static readonly ConditionalWeakTable<Pawn,WaitRetry> retries=
            new ConditionalWeakTable<Pawn,WaitRetry>();
        [ThreadStatic] private static int implicitFlightDepth;
        private static NativeFight nativeFight;
        internal static bool IsReady { get; private set; }

        private sealed class NativeFight : JobGiver_AIFightEnemies
        {
            internal NativeFight()
            {
                // Use the ordinary NPC mech search/keep radii from native 1.7.
                targetAcquireRadius=30f;targetKeepRadius=35f;chaseTarget=true;
            }
            internal Job Evaluate(Pawn pawn)=>base.TryGiveJob(pawn);
        }

        internal static IEnumerable<string> ConfigErrors(CreatureProfileDef p)
        {
            if(p.aiModes==null||p.aiModes.Count==0)yield break;
            if(p.race==null||!p.HasExpectedBody||!p.allowGround)
                yield return "AI mode list requires a bound ground-capable race.";
            if(p.aiModes.Distinct().Count()!=p.aiModes.Count||
                p.aiModes.Any(m=>!Enum.IsDefined(typeof(MonsterAIMode),m)))
                yield return "AI modes must be distinct and valid.";
            if(!p.aiModes.Contains(p.defaultAIMode)||p.defaultAIMode==MonsterAIMode.HoldPosition)
                yield return "NPC default AI mode must be an available active combat mode.";
            if(p.aiModes.Contains(MonsterAIMode.MobileCombat)&&
                (!p.allowLowFlight||!p.autonomousLowFlightCombat))
                yield return "MobileCombat requires configured autonomous low flight.";
        }

        internal static bool TryProfile(Pawn pawn,out CreatureProfileDef profile)
        {
            profile=null;
            return IsReady&&pawn!=null&&profiles.TryGetValue(pawn.def,out profile);
        }

        internal static bool AllowsFlight(Pawn pawn)
        {
            if(pawn==null)return false;
            // Non-opted-in third-party definitions keep Alpha.15.4 behaviour.
            if(!profiles.TryGetValue(pawn.def,out var profile))return !pawn.Drafted;
            if(!IsReady)return pawn.Faction!=Faction.OfPlayer&&!pawn.Drafted;
            if(!MonsterAIState.Enabled(pawn)||MonsterAIState.Mode(pawn,profile)!=MonsterAIMode.MobileCombat||
                pawn.InMentalState)return false;
            // NPCs follow their own native duties; player drafted autonomy is opt-in.
            return pawn.Faction==Faction.OfPlayer||!pawn.Drafted;
        }

        internal static void Install(IEnumerable<CreatureProfileDef> definitions)
        {
            if(IsReady)return;
            foreach(var group in definitions.Where(p=>p.race!=null).GroupBy(p=>p.race))
            {
                if(group.Count()!=1)continue;
                var profile=group.Single();
                if(profile.aiModes?.Count>0&&!profile.ConfigErrors().Any())profiles[group.Key]=profile;
            }
            if(profiles.Count==0)return;
            var harmony=new Harmony(FrameworkMod.PackageId+".monsterAI");
            var patched=new List<MethodInfo>();
            try
            {
                var orders=AccessTools.DeclaredMethod(typeof(JobGiver_Orders),"TryGiveJob",new[]{typeof(Pawn)});
                var starts=typeof(Pawn_JobTracker).GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
                    .Where(m=>m.Name=="StartJob"&&m.ReturnType==typeof(void)&&m.GetParameters().Length>0&&
                        m.GetParameters()[0].ParameterType==typeof(Job)).ToArray();
                var notify=AccessTools.DeclaredMethod(typeof(Pawn_FlightTracker),"Notify_JobStarted",new[]{typeof(Job)});
                var canFly=AccessTools.DeclaredMethod(typeof(Pawn_FlightTracker),"get_CanFlyNow",Type.EmptyTypes);
                if(orders==null||orders.IsStatic||orders.ReturnType!=typeof(Job)||starts.Length!=1||
                    AccessTools.Field(typeof(Pawn_JobTracker),"pawn")?.FieldType!=typeof(Pawn)||
                    AccessTools.Field(typeof(Pawn_FlightTracker),"pawn")?.FieldType!=typeof(Pawn)||
                    notify==null||notify.IsStatic||notify.ReturnType!=typeof(void)||
                    canFly==null||canFly.IsStatic||canFly.ReturnType!=typeof(bool))
                    throw new NotSupportedException("Native drafted orders/flight API differs from RimWorld 1.7.");
                nativeFight=new NativeFight();
                patched.Add(orders);harmony.Patch(orders,postfix:Patch(nameof(AfterOrders)));
                patched.Add(starts[0]);harmony.Patch(starts[0],postfix:Patch(nameof(AfterStart)));
                // Vanilla Wait_Combat/AttackMelee/AttackStatic jobs may take off
                // automatically. For these explicit flight profiles, require MSKF's
                // safe low-flight driver for new job-triggered takeoffs.
                patched.Add(notify);harmony.Patch(notify,prefix:Patch(nameof(BeforeFlightJob)),
                    finalizer:Patch(nameof(AfterFlightJob)));
                patched.Add(canFly);harmony.Patch(canFly,postfix:Patch(nameof(AfterCanFly)));
                IsReady=true;
                Log.Message("[MSKF] Monster AI policy and drafted-idle bridge installed: "+profiles.Count+" races.");
            }
            catch(Exception ex)
            {
                foreach(var method in patched)harmony.Unpatch(method,HarmonyPatchType.All,harmony.Id);
                Log.Error("[MSKF] Monster AI control unavailable; native orders retained: "+ex);
            }
        }

        private static HarmonyMethod Patch(string name)=>new HarmonyMethod(
            typeof(MonsterAI).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic));

        private static bool DraftedIdleEligible(Pawn pawn)
        {
            return TryProfile(pawn,out var profile)&&pawn.Faction==Faction.OfPlayer&&pawn.Spawned&&pawn.Drafted&&
                !pawn.Dead&&!pawn.Downed&&!pawn.InMentalState&&pawn.CurJob?.playerForced!=true&&
                pawn.needs?.energy?.IsLowEnergySelfShutdown!=true&&
                (pawn.IsColonyMechPlayerControlled||pawn.IsColonistPlayerControlled)&&
                MonsterAIState.Enabled(pawn)&&MonsterAIState.Mode(pawn,profile)!=MonsterAIMode.HoldPosition;
        }

        private static void AfterOrders(Pawn __0,ref Job __result)
        {
            var pawn=__0;
            // Queue handling and emergency duties occur earlier in native tree.
            // Replace only the draft idle wait, never a concrete player order.
            if(__result?.def!=JobDefOf.Wait_Combat||__result.playerForced||!DraftedIdleEligible(pawn))return;
            if(pawn.jobs?.curDriver is LowFlightJob||pawn.flight?.Flying==true)return;
            var retry=retries.GetValue(pawn,_=>new WaitRetry());
            int now=Find.TickManager.TicksGame;
            if(!MonsterAIState.Owns(pawn)&&now<retry.until)return;
            try
            {
                var decision=nativeFight.Evaluate(pawn);
                if(decision==null){retry.until=now+60;return;}
                if(decision.playerForced||decision.def==JobDefOf.Wait_Combat||decision.def==JobDefOf.Wait)
                {
                    JobMaker.ReturnToPool(decision);
                    retry.until=now+60;return;
                }
                proposed.GetValue(decision,_=>new Proposed()).id=decision.loadID;
                var original=__result;__result=decision;JobMaker.ReturnToPool(original);
                retry.until=0;
            }
            catch(Exception ex)
            {
                retry.until=now+180;
                Log.Warning("[MSKF] Drafted monster AI decision failed; native wait retained: "+ex.Message);
            }
        }

        private static void AfterStart(Pawn ___pawn,Job __0)
        {
            if(__0==null||!proposed.TryGetValue(__0,out var marker))return;
            proposed.Remove(__0);
            if(IsReady&&marker.id==__0.loadID&&___pawn?.CurJob==__0)
                MonsterAIState.RecordStarted(___pawn,__0);
        }

        private static void BeforeFlightJob(Pawn ___pawn,Job __0,out bool __state)
        {
            __state=IsReady&&___pawn!=null&&TryProfile(___pawn,out var p)&&
                p.autonomousLowFlightCombat&&__0?.def!=null&&__0.def.driverClass!=typeof(LowFlightJob);
            if(__state)implicitFlightDepth++;
        }
        private static Exception AfterFlightJob(Exception __exception,bool __state)
        {
            if(__state&&implicitFlightDepth>0)implicitFlightDepth--;
            return __exception;
        }
        private static void AfterCanFly(Pawn ___pawn,ref bool __result)
        {
            if(implicitFlightDepth>0&&TryProfile(___pawn,out var profile)&&profile.autonomousLowFlightCombat)
                __result=false;
        }
    }
}
