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
    // Extend only an already-issued native fight job; never select a new enemy,
    // start a job from a patch, change think trees, or intercept ordinary orders.
    internal static class FlightCombatAI
    {
        private static readonly Dictionary<ThingDef,CreatureProfileDef> profiles =
            new Dictionary<ThingDef,CreatureProfileDef>();
        private sealed class Retry { internal int next; internal int groundNext; }
        private static readonly ConditionalWeakTable<Pawn,Retry> retries = new ConditionalWeakTable<Pawn,Retry>();
        private static JobDef flightDef, meleeDef;
        internal static bool IsReady { get; private set; }

        internal static IEnumerable<string> ConfigErrors(CreatureProfileDef p)
        {
            if (p.autonomousLowFlightCombat && (!LowFlightCollision.ValidProfile(p) || !FlightHealth.Configured(p)))
                yield return "autonomousLowFlightCombat requires scoped low-flight clearance and native flight health.";
        }

        internal static void Install(IEnumerable<CreatureProfileDef> definitions)
        {
            if (IsReady || !LowFlightCollision.IsReady || !FlightHealth.IsReady) return;
            foreach (var group in definitions.Where(p=>p.race!=null).GroupBy(p=>p.race))
            {
                if(group.Count()!=1) continue;
                var profile=group.Single();
                if(profile.autonomousLowFlightCombat&&!profile.ConfigErrors().Any()) profiles[group.Key]=profile;
            }
            if(profiles.Count==0)return;
            MethodInfo target=null;
            var harmony=new Harmony(FrameworkMod.PackageId+".flightcombat");
            try
            {
                target=AccessTools.DeclaredMethod(typeof(JobGiver_AIFightEnemy),"TryGiveJob",new[]{typeof(Pawn)});
                flightDef=DefDatabase<JobDef>.GetNamedSilentFail("MSKF_AutonomousLowFlight");
                meleeDef=DefDatabase<JobDef>.GetNamedSilentFail("MSKF_FlightAIMelee");
                if(target==null||target.IsStatic||target.IsAbstract||target.ReturnType!=typeof(Job)||flightDef==null||meleeDef==null)
                    throw new NotSupportedException("Native fight job or scoped flight AI JobDef unavailable.");
                MeleeReachHooks.Ensure();
                harmony.Patch(target,postfix:new HarmonyMethod(typeof(FlightCombatAI).GetMethod(nameof(AfterFightJob),
                    BindingFlags.Static|BindingFlags.NonPublic)));
                IsReady=true;
                Log.Message("[MSKF] Native combat job flight decisions ready: "+profiles.Count+" configured races.");
            }
            catch(Exception ex)
            {
                if(target!=null)harmony.Unpatch(target,HarmonyPatchType.All,harmony.Id);
                profiles.Clear();
                Log.Error("[MSKF] Flight combat AI unavailable; native jobs retained: "+ex);
            }
        }

        internal static bool IsFlightJob(Job job) => flightDef!=null && job?.def==flightDef;
        internal static bool IsMeleeJob(Job job) => meleeDef!=null && job?.def==meleeDef;

        internal static bool EligibleActor(Pawn pawn) =>
            IsReady && pawn!=null && profiles.ContainsKey(pawn.def) && pawn.Spawned && !pawn.Dead &&
            !pawn.Downed && MonsterAI.AllowsFlight(pawn) && pawn.CurJob?.playerForced!=true && pawn.flight!=null;

        internal static bool ValidEnemy(Pawn pawn,Pawn enemy) =>
            pawn!=null && enemy!=null && enemy!=pawn && enemy.Spawned && !enemy.Dead && !enemy.Downed &&
            pawn.Map!=null && enemy.Map==pawn.Map && pawn.HostileTo(enemy) &&
            !InvisibilityUtility.IsPsychologicallyInvisible(enemy);

        internal static bool AllowsGround(Pawn pawn,string ability)
        {
            if(!EligibleActor(pawn)||!profiles.TryGetValue(pawn.def,out var profile))return false;
            var status=PartAbilityRules.Evaluate(pawn,profile,ability,out _);
            return status==PartAbilityStatus.Available || status==PartAbilityStatus.NotConfigured;
        }

        internal static void GroundFailed(Pawn pawn)
        {
            if(pawn!=null)retries.GetValue(pawn,_=>new Retry()).groundNext=Find.TickManager.TicksGame+FlightCombatMath.RetryTicks;
        }

        private static bool CanLaunch(Pawn pawn) =>
            EligibleActor(pawn) && pawn.flight.CanEverFly && !pawn.flight.Flying && pawn.flight.CanFlyNow &&
            FlightHealth.Allows(pawn,out _) && LowFlightCollision.TakeoffClear(pawn.Map,pawn.Position,
                LowFlightCollision.Radius(pawn.def),pawn);

        private static bool SafeLanding(Pawn pawn,IntVec3 cell) =>
            cell.InBounds(pawn.Map) && pawn.Map.pawnDestinationReservationManager.CanReserve(cell,pawn,false) &&
            LowFlightCollision.NonCrushingLandingClear(pawn.Map,cell,LowFlightCollision.Radius(pawn.def),pawn);

        private static IntVec3 ChooseMeleeLanding(Pawn pawn,Pawn enemy)
        {
            var gate=pawn.Map.GetComponent<FootprintCollision>();
            if(gate==null)return IntVec3.Invalid;
            var a=pawn.Position; var b=enemy.Position;
            int ar=gate.RadiusFor(pawn),br=gate.RadiusFor(enemy);
            if(enemy.flight?.Flying==true)return IntVec3.Invalid;
            ushort[] airGrid=null;
            foreach(var c in FlightCombatMath.MeleeLandingCandidates(a.x,a.z,ar,b.x,b.z,br))
            {
                var cell=new IntVec3(c.x,0,c.z);
                if(!SafeLanding(pawn,cell))continue;
                if(MeleeReachMath.TryContact(c.x,c.z,ar,b.x,b.z,br,
                    (x,z)=>gate.ClearMeleeCell(new IntVec3(x,0,z),pawn,enemy),out _,out _,out _,out _) && LowFlightCollision.HasAirRoute(pawn,cell,
                        airGrid??(airGrid=LowFlightCollision.Build(pawn.Map,pawn))))
                    return cell;
            }
            return IntVec3.Invalid;
        }

        // Used only by native fight-job reachability preview, not ordinary
        // path requests. A valid landing without a legal approach is insufficient.
        internal static bool CanReachByFlight(Pawn pawn,Pawn enemy)
        {
            if(!CanLaunch(pawn)||!ValidEnemy(pawn,enemy)||enemy.flight?.Flying==true)return false;
            if(retries.TryGetValue(pawn,out var retry)&&Find.TickManager.TicksGame<retry.next)return false;
            return ChooseMeleeLanding(pawn,enemy).IsValid;
        }

        private static void AfterFightJob(Pawn __0,ref Job __result)
        {
            // Scoped early exit: no map scanning or health checks for normal races.
            var pawn=__0;
            if(__result==null||!EligibleActor(pawn)||__result.playerForced||
                pawn.flight.Flying||pawn.jobs?.curDriver is LowFlightJob)return;
            bool melee=__result.def==JobDefOf.AttackMelee;
            bool move=__result.def==JobDefOf.Goto&&!__result.targetA.HasThing;
            if(!melee&&!move)return;
            var enemy=(melee ? __result.targetA.Thing : pawn.mindState?.enemyTarget) as Pawn;
            if(!ValidEnemy(pawn,enemy))return;
            try
            {
                var retry=retries.GetValue(pawn,_=>new Retry());
                int now=Find.TickManager.TicksGame;
                if(now>=retry.next && pawn.flight.CanFlyNow)
                {
                    retry.next=now+FlightCombatMath.RetryTicks;
                    IntVec3 landing=IntVec3.Invalid;
                    if(!CanLaunch(pawn)) { /* native ground fallback below */ }
                    else if(melee)landing=ChooseMeleeLanding(pawn,enemy);
                    else
                    {
                        // Preserve the exact native ranged/ability positioning cell.
                        var c=__result.targetA.Cell;
                        if(FlightCombatMath.WorthFlight(FlightCombatMath.Distance(pawn.Position.x,pawn.Position.z,c.x,c.z)) &&
                            SafeLanding(pawn,c) && LowFlightCollision.HasAirRoute(pawn,c))landing=c;
                    }
                    if(landing.IsValid)
                    {
                        var replacement=JobMaker.MakeJob(flightDef,landing,enemy,enemy.Position);
                        retry.next=now+FlightCombatMath.SelectedRetryTicks;
                        Log.Message("[MSKF] Combat AI selected "+(melee?"melee approach":"native combat position")+
                            " flight: "+pawn.ThingID+" -> "+landing+" (native enemy "+enemy.ThingID+")");
                        var original=__result; __result=replacement; JobMaker.ReturnToPool(original);
                        return;
                    }
                }
                // Large flyers cannot use vanilla center-touch melee on the ground.
                // Reuse Alpha.8.1's single native strike with its existing bounded approach.
                if(melee && !GroundMeleeCombat.Pair(pawn,enemy) && LowFlightCollision.IsLarge(pawn) && enemy.flight?.Flying!=true &&
                    AllowsGround(pawn,"melee") && now>=retry.groundNext)
                {
                    var replacement=JobMaker.MakeJob(meleeDef,enemy,600,false);
                    var original=__result; __result=replacement; JobMaker.ReturnToPool(original);
                }
            }
            catch(Exception ex)
            {
                Log.Error("[MSKF] Flight combat decision failed; native job retained where possible: "+ex);
            }
        }
    }
}
