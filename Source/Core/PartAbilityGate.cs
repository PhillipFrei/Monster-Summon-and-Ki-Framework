using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Independent, map-local DevMode opt-in. No serialized state, no health/capacity overrides.
    public sealed class PartAbilityGate : MapComponent
    {
        private bool active;
        private static bool installed;
        private readonly Dictionary<ThingDef,CreatureProfileDef> profiles=new Dictionary<ThingDef,CreatureProfileDef>();
        private readonly Dictionary<Pawn,int> lastDenied=new Dictionary<Pawn,int>();

        // Exact framework Goto jobs only: native AI and player Goto jobs are not intercepted.
        private readonly Dictionary<Pawn, (Job job, int id)> moves = new Dictionary<Pawn, (Job, int)>();

        public PartAbilityGate(Map map):base(map) { }

        internal static void TrackMove(Pawn pawn,Job job)
        {
            var state=pawn.Map?.GetComponent<PartAbilityGate>();
            if(state==null||!state.active||!Prefs.DevMode||!state.profiles.ContainsKey(pawn.def))return;
            foreach(var stale in state.moves.Where(kv=>!kv.Key.Spawned||kv.Key.Map!=state.map||
                kv.Key.jobs?.curJob!=kv.Value.job||kv.Value.job.loadID!=kv.Value.id).Select(kv=>kv.Key).ToArray())
                state.moves.Remove(stale);
            if(pawn.jobs?.curJob==job)state.moves[pawn]=(job,job.loadID);
        }

        internal static bool IsTrackedMove(Pawn pawn)
        {
            var state=pawn.Map?.GetComponent<PartAbilityGate>();
            if(state==null||!state.active||!Prefs.DevMode||!state.moves.TryGetValue(pawn,out var tracked))return false;
            if(pawn.jobs?.curJob==tracked.job&&tracked.job.loadID==tracked.id)return true;
            state.moves.Remove(pawn);
            return false;
        }

        [DebugAction("MSKF","Toggle experimental part ability restrictions",
            allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Toggle()
        {
            var state=Find.CurrentMap?.GetComponent<PartAbilityGate>();
            if(state==null)return;
            state.active=false;
            if(state.profiles.Count!=0)
            {
                state.profiles.Clear();state.lastDenied.Clear();state.moves.Clear();
                Log.Message("[MSKF] Part ability restrictions OFF.");return;
            }
            try
            {
                foreach(var group in DefDatabase<CreatureProfileDef>.AllDefsListForReading
                    .Where(p=>p.race!=null).GroupBy(p=>p.race))
                {
                    if(group.Count()!=1)continue;
                    var p=group.Single();
                    if(p.partAbilityRules!=null&&p.partAbilityRules.Count>0&&!p.ConfigErrors().Any())
                        state.profiles.Add(p.race,p);
                }
                if(state.profiles.Count==0)
                {Log.Warning("[MSKF] No valid part ability profiles.");return;}
                FootprintCollision.EnsurePatch();
                Ensure();
                state.active=true;
                Log.Message("[MSKF] Part ability restrictions ON (explicit movement jobs and native melee cast).");
            }
            catch(Exception ex)
            {state.profiles.Clear();state.moves.Clear();Log.Error("[MSKF] Part ability restrictions refused: "+ex);}
        }

        [DebugAction("MSKF","Inspect selected creature part abilities",
            allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Inspect()
        {
            var pawn=Find.Selector.SingleSelectedThing as Pawn;
            if(pawn==null)return;
            var profiles=DefDatabase<CreatureProfileDef>.AllDefsListForReading
                .Where(p=>p.race==pawn.def&&p.partAbilityRules!=null&&p.partAbilityRules.Count>0).ToArray();
            if(profiles.Length!=1){Log.Message("[MSKF] No unique configured part ability profile.");return;}
            var profile=profiles[0];
            foreach(var rule in profile.partAbilityRules)
            {
                if(rule==null)continue;
                var status=PartAbilityRules.Evaluate(pawn,profile,rule.id,out string reason);
                Log.Message("[MSKF] Part ability "+rule.id+": "+status+" "+reason);
            }
        }

        internal static bool Allows(Pawn pawn,string id)
        {
            if(!Prefs.DevMode||pawn==null||!pawn.Spawned)return true;
            var state=pawn.Map?.GetComponent<PartAbilityGate>();
            if(state==null||!state.active||!state.profiles.TryGetValue(pawn.def,out var profile))return true;
            try
            {
                var status=PartAbilityRules.Evaluate(pawn,profile,id,out string reason);
                if(status==PartAbilityStatus.Available||status==PartAbilityStatus.NotConfigured)return true;
                int tick=Find.TickManager.TicksGame;
                if(state.lastDenied.Count>256)state.lastDenied.Clear();
                if(!state.lastDenied.TryGetValue(pawn,out int last)||tick<last||tick-last>=120)
                {
                    state.lastDenied[pawn]=tick;
                    Log.Message("[MSKF] Part ability BLOCK "+id+": "+reason);
                }
                return false;
            }
            catch(Exception ex)
            {
                Log.Error("[MSKF] Part ability evaluation failed; refusing this action: "+ex);
                return false;
            }
        }

        private static void Ensure()
        {
            if(installed)return;
            var method=AccessTools.DeclaredMethod(typeof(Verb_MeleeAttack),"TryCastShot",Type.EmptyTypes);
            if(method==null||method.IsStatic||method.IsAbstract||method.ReturnType!=typeof(bool))
                throw new NotSupportedException("Unsupported native melee cast signature.");
            var prefix=typeof(PartAbilityGate).GetMethod(nameof(BeforeMelee),BindingFlags.Static|BindingFlags.NonPublic);
            var harmony=new Harmony(FrameworkMod.PackageId+".experimentalpartabilities");
            try
            {
                harmony.Patch(method,prefix:new HarmonyMethod(prefix));
                installed=true;
            }
            catch
            {harmony.Unpatch(method,HarmonyPatchType.All,harmony.Id);throw;}
        }

        private static bool BeforeMelee(Verb_MeleeAttack __instance,ref bool __result)
        {
            if(Allows(__instance.CasterPawn,"melee"))return true;
            __result=false;
            return false;
        }
    }
}
