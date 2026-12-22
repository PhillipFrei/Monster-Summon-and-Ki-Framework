using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    // Persistent requested player policy; NPCs never need saved control records.
    public enum MonsterAIMode { HoldPosition, GroundCombat, MobileCombat }

    public sealed class MonsterAIRecord : IExposable
    {
        public bool enabled;
        public MonsterAIMode mode=MonsterAIMode.GroundCombat;
        public int activeJob=-1;
        public void ExposeData()
        {
            Scribe_Values.Look(ref enabled,"enabled",false);
            Scribe_Values.Look(ref mode,"mode",MonsterAIMode.GroundCombat);
            Scribe_Values.Look(ref activeJob,"activeJob",-1);
        }
    }

    public sealed class MonsterAIState : GameComponent
    {
        private Dictionary<Pawn,MonsterAIRecord> records=new Dictionary<Pawn,MonsterAIRecord>();
        private List<Pawn> keys;
        private List<MonsterAIRecord> values;
        public MonsterAIState(Game game) { }
        private static MonsterAIState State=>Current.Game?.GetComponent<MonsterAIState>();
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref records,"mskfMonsterAI",LookMode.Reference,LookMode.Deep,ref keys,ref values);
            if(Scribe.mode==LoadSaveMode.PostLoadInit&&records==null)records=new Dictionary<Pawn,MonsterAIRecord>();
        }

        private static MonsterAIRecord Record(Pawn pawn)
        {
            return pawn!=null&&State?.records!=null&&State.records.TryGetValue(pawn,out var record)?record:null;
        }

        private static MonsterAIRecord EnsureRecord(Pawn pawn,CreatureProfileDef profile)
        {
            var state=State;
            if(state?.records==null)return null;
            if(!state.records.TryGetValue(pawn,out var record)||record==null)
                state.records[pawn]=record=new MonsterAIRecord{mode=profile.defaultAIMode};
            return record;
        }

        internal static bool Enabled(Pawn pawn)
        {
            if(!MonsterAI.TryProfile(pawn,out _))return false;
            return pawn.Faction!=Faction.OfPlayer||Record(pawn)?.enabled==true;
        }

        internal static MonsterAIMode Mode(Pawn pawn,CreatureProfileDef profile)
        {
            var record=pawn.Faction==Faction.OfPlayer?Record(pawn):null;
            return record!=null&&profile.aiModes.Contains(record.mode)?record.mode:profile.defaultAIMode;
        }

        internal static bool Owns(Pawn pawn)
        {
            var record=Record(pawn);
            return record!=null&&record.activeJob>=0&&pawn?.CurJob!=null&&
                pawn.CurJob.loadID==record.activeJob&&!pawn.CurJob.playerForced;
        }

        internal static void RecordStarted(Pawn pawn,Job job)
        {
            if(pawn?.Faction!=Faction.OfPlayer||job==null||job.playerForced||!MonsterAI.TryProfile(pawn,out var p))return;
            var record=EnsureRecord(pawn,p);
            if(record!=null)record.activeJob=job.loadID;
        }

        internal static void ForgetStarted(Pawn pawn,Job job)
        {
            var record=Record(pawn);
            if(record!=null&&job!=null&&record.activeJob==job.loadID)record.activeJob=-1;
        }

        private static bool CanChange(Pawn pawn,out CreatureProfileDef profile)
        {
            profile=null;
            return pawn!=null&&pawn.Spawned&&!pawn.Dead&&pawn.Faction==Faction.OfPlayer&&
                MonsterAI.TryProfile(pawn,out profile)&&State?.records!=null;
        }

        internal static void RequestEnabled(Pawn pawn,bool enabled)
        {
            if(!CanChange(pawn,out var profile))return;
            var record=EnsureRecord(pawn,profile);
            if(record.enabled==enabled)return;
            record.enabled=enabled;
            RefreshCurrent(pawn);
        }

        internal static void RequestMode(Pawn pawn,MonsterAIMode mode)
        {
            if(!CanChange(pawn,out var profile)||!profile.aiModes.Contains(mode))return;
            var record=EnsureRecord(pawn,profile);
            if(record.mode==mode)return;
            record.mode=mode;
            if(record.enabled)RefreshCurrent(pawn);
        }

        private static void RefreshCurrent(Pawn pawn)
        {
            if(pawn.jobs==null||pawn.Downed||pawn.InMentalState)return;
            // Do not tear down a controlled airborne job. Its live target/AI guard
            // hands control to the existing safe/emergency landing controller.
            if(pawn.jobs.curDriver is LowFlightJob)return;
            var current=pawn.CurJob;
            if(current==null||current.playerForced)return;
            // Only interrupt a job issued by OUR drafted-idle bridge, or a vanilla
            // drafted wait. Never interrupt work, queued or explicit player jobs.
            if(Owns(pawn)||pawn.Drafted&&current.def==JobDefOf.Wait_Combat)
            {
                ForgetStarted(pawn,current);
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced,true,true);
            }
        }

        public override void GameComponentTick()
        {
            if(records==null||records.Count==0||Find.TickManager.TicksGame%60!=0)return;
            foreach(var pair in records.ToArray())
            {
                var pawn=pair.Key;var record=pair.Value;
                if(pawn==null||pawn.Dead||pawn.Destroyed||pawn.Faction!=Faction.OfPlayer||record==null||
                    !MonsterAI.TryProfile(pawn,out _)){records.Remove(pawn);continue;}
                // On undraft/off/downing, stop only a tracked drafted attack.
                // Flights must land through their own controller, not forced cleanup.
                if(Owns(pawn)&&!(pawn.jobs?.curDriver is LowFlightJob)&&
                    (!pawn.Drafted||!record.enabled||pawn.Downed||pawn.InMentalState))
                {
                    record.activeJob=-1;
                    if(pawn.Spawned&&!pawn.Downed&&!pawn.InMentalState&&pawn.jobs!=null)
                        pawn.jobs.EndCurrentJob(JobCondition.InterruptForced,true,true);
                }
            }
        }
    }
}
