using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Reintegrates player control from the historical Alpha 14.7 on the new native
    // Goto / request-local clearance architecture, without the old movement job or hit routing.
    internal static class PlayerFootprintOrders
    {
        private static readonly Dictionary<ThingDef,CreatureProfileDef> profiles = new Dictionary<ThingDef,CreatureProfileDef>();
        private static JobDef meleeDef;
        internal static bool IsReady { get; private set; }

        internal static void Install(IEnumerable<CreatureProfileDef> definitions)
        {
            if (IsReady || !IndependentPlayerControl.IsReady) return;
            foreach (var group in definitions.Where(p=>p.race!=null).GroupBy(p=>p.race))
            {
                if (group.Count()!=1) continue;
                var profile=group.Single();
                if (profile.independentPlayerControl && FootprintCollision.RadiusFor(profile)>0 && !profile.ConfigErrors().Any())
                    profiles.Add(profile.race,profile);
            }
            if (profiles.Count==0) return;
            var harmony=new Harmony(FrameworkMod.PackageId+".playerfootprintorders");
            MethodInfo target=null;
            try
            {
                var type=typeof(Pawn_JobTracker);
                var field=AccessTools.Field(type,"pawn");
                var candidates=type.GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
                    .Where(m=>m.Name=="TryTakeOrderedJob" && m.ReturnType==typeof(bool) &&
                        m.GetParameters().Length>0 && m.GetParameters()[0].ParameterType==typeof(Job)).ToArray();
                if (field?.FieldType!=typeof(Pawn) || candidates.Length!=1)
                    throw new NotSupportedException("Unsupported native ordered job API.");
                target=candidates[0];
                meleeDef=DefDatabase<JobDef>.GetNamedSilentFail("MSKF_FootprintMelee");
                if(meleeDef==null) throw new NotSupportedException("Missing footprint melee job.");
                FootprintCollision.EnsurePatch();
                FootprintPathing.EnsurePatch();
                MeleeReachHooks.Ensure();
                harmony.Patch(target,prefix:new HarmonyMethod(typeof(PlayerFootprintOrders).GetMethod(nameof(BeforeOrder),
                    BindingFlags.Static|BindingFlags.NonPublic)));
                IsReady=true;
                Log.Message("[MSKF] Player footprint orders: native Goto plus perimeter melee.");
            }
            catch(Exception ex)
            {
                IsReady=false; profiles.Clear();
                if(target!=null) harmony.Unpatch(target,HarmonyPatchType.All,harmony.Id);
                Log.Error("[MSKF] Player footprint orders unavailable; native orders retained: "+ex);
            }
        }

        internal static int RadiusFor(ThingDef race) =>
            IsReady && race!=null && profiles.TryGetValue(race,out var p) ? FootprintCollision.RadiusFor(p):0;

        internal static bool IsPlayerActor(Pawn pawn) =>
            IsReady && pawn!=null && IndependentPlayerControl.CanIssueOrders(pawn) && pawn.Drafted && RadiusFor(pawn.def)>0;

        internal static bool IsPlayerJob(Pawn pawn)
        {
            var job=pawn?.jobs?.curJob;
            return IsReady && pawn!=null && RadiusFor(pawn.def)>0 && job!=null && job.playerForced &&
                (job.def==JobDefOf.Goto || job.def==meleeDef);
        }

        internal static bool AllowsPart(Pawn pawn,string id)
        {
            if (!IsPlayerActor(pawn) || !profiles.TryGetValue(pawn.def,out var profile)) return false;
            var status=PartAbilityRules.Evaluate(pawn,profile,id,out string reason);
            if(status==PartAbilityStatus.Available || status==PartAbilityStatus.NotConfigured) return true;
            Log.Message("[MSKF] Player footprint order blocked: "+id+" "+reason);
            return false;
        }

        private static bool BeforeOrder(Pawn ___pawn, Job __0, ref bool __result)
        {
            if(!IsPlayerActor(___pawn)||__0==null)return true;
            if(__0.def==JobDefOf.Goto && !__0.targetA.HasThing && __0.targetA.Cell.InBounds(___pawn.Map))
            {
                if(AllowsPart(___pawn,"groundMove"))return true;
                __result=false;return false;
            }
            if(__0.def==JobDefOf.AttackMelee && ___pawn.kindDef.canMeleeAttack && __0.targetA.Thing is Pawn victim && victim!=___pawn &&
                victim.Spawned && !victim.Dead && !victim.Downed && victim.Map==___pawn.Map && ___pawn.HostileTo(victim))
            {
                if(!AllowsPart(___pawn,"melee")){__result=false;return false;}
                if(GroundMeleeCombat.Pair(___pawn,victim)) return true; // unified StartJob adapter handles the native order
                __0.def=meleeDef;
                Log.Message("[MSKF] Player perimeter melee order: "+___pawn.ThingID+" -> "+victim.ThingID);
            }
            return true;
        }
    }
}
