using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MSKF
{
    // Persistent requested source mode, not a persistent target hediff.
    // Keyed by native pawn reference so travelling between maps retains the selection.
    public sealed class PlayerAuraRecord : IExposable
    {
        public SuppressionMode mode;
        public long expiry;
        public long cooldownUntil;
        public void ExposeData()
        {
            Scribe_Values.Look(ref mode,"mode",SuppressionMode.Off);
            Scribe_Values.Look(ref expiry,"expiry",0L);
            Scribe_Values.Look(ref cooldownUntil,"cooldownUntil",0L);
        }
    }

    public sealed class PlayerAuraState : GameComponent
    {
        private Dictionary<Pawn,PlayerAuraRecord> records = new Dictionary<Pawn,PlayerAuraRecord>();
        private List<Pawn> keys;
        private List<PlayerAuraRecord> values;
        public PlayerAuraState(Game game) { }

        private static PlayerAuraState CurrentState => Current.Game?.GetComponent<PlayerAuraState>();
        private static long Now => Find.TickManager?.TicksGame ?? 0;
        private static bool IsOn(PlayerAuraRecord record,long now) =>
            record!=null&&SuppressionMath.IsActive(record.mode,now,record.expiry);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref records,"mskfPlayerAuraSources",LookMode.Reference,LookMode.Deep,ref keys,ref values);
            if(Scribe.mode==LoadSaveMode.PostLoadInit&&records==null)
                records=new Dictionary<Pawn,PlayerAuraRecord>();
        }

        private static bool Profile(Pawn pawn,out CreatureProfileDef profile) =>
            CreatureGizmos.TryProfile(pawn,out profile)&&profile.suppressionAura!=null;

        internal static SuppressionMode ModeFor(Pawn pawn)
        {
            var state=CurrentState;
            if(state==null||state.records==null||!Profile(pawn,out _)||!state.records.TryGetValue(pawn,out var record)||!IsOn(record,Now))
                return SuppressionMode.Off;
            return record.mode;
        }

        // Reset only the requested pawn's cooldown. Do not refresh an active aura's expiry.
        internal static long DebugCooldown(Pawn pawn)
        {
            var state=CurrentState;
            if (pawn==null || state?.records==null || !state.records.TryGetValue(pawn,out var record) || record==null ||
                !Profile(pawn,out var profile)) return 0;
            long end=record.cooldownUntil;
            if(record.mode!=SuppressionMode.Off&&!IsOn(record,Now)&&record.expiry!=long.MaxValue)
                end=Math.Max(end,record.expiry+profile.suppressionAura.cooldownTicks);
            return ActiveMath.Remaining(end,Now);
        }

        internal static void DebugResetCooldown(Pawn pawn)
        {
            if(!Prefs.DevMode || Find.Selector.SingleSelectedThing!=pawn) return;
            var state=CurrentState;
            if(state?.records==null || !state.records.TryGetValue(pawn,out var record) || record==null) return;
            record.mode=SuppressionMath.ResetCooldownMode(record.mode,Now,record.expiry);
            record.cooldownUntil=0;
        }

        internal static string Unavailable(Pawn pawn)
        {
            if(!Profile(pawn,out var profile)||!pawn.Spawned) return "MSKF_AuraUnavailable".Translate();
            if(CurrentState?.records==null||!SuppressionNativeHooks.IsReady)return "MSKF_AuraHooksUnavailable".Translate();
            if(!SuppressionAura.Usable(pawn,profile,pawn.Map))return "MSKF_AuraCoreUnavailable".Translate();
            var state=CurrentState;
            if(state.records.TryGetValue(pawn,out var record)&&record!=null)
            {
                long now=Now;
                long until=record.cooldownUntil;
                if(record.mode!=SuppressionMode.Off&&!IsOn(record,now)&&record.expiry!=long.MaxValue)
                    until=Math.Max(until,record.expiry+profile.suppressionAura.cooldownTicks);
                if(now<until)return "MSKF_AuraCooldown".Translate();
            }
            return null;
        }

        internal static bool IsFunctioning(Pawn pawn,out CreatureProfileDef profile,out SuppressionMode mode)
        {
            mode=ModeFor(pawn);
            return Profile(pawn,out profile)&&mode!=SuppressionMode.Off&&SuppressionNativeHooks.IsReady&&
                SuppressionAura.Usable(pawn,profile,pawn.Map);
        }

        internal static bool CanRequest(Pawn pawn)=>pawn!=null&&pawn.Spawned&&CurrentState?.records!=null&&Profile(pawn,out _);

        internal static void Request(Pawn pawn,SuppressionMode requested)
        {
            var state=CurrentState;
            if(state==null||state.records==null||!Profile(pawn,out var profile)||!pawn.Spawned||
                requested<SuppressionMode.Off||requested>SuppressionMode.AllSupported)return;
            long now=Now;
            state.records.TryGetValue(pawn,out var record);
            if(requested==SuppressionMode.Off)
            {
                if(record!=null&&record.mode!=SuppressionMode.Off)
                {
                    record.cooldownUntil=(IsOn(record,now)?now:record.expiry)+profile.suppressionAura.cooldownTicks;
                    record.mode=SuppressionMode.Off;
                }
                Log.Message("[MSKF] Player aura OFF: "+pawn.ThingID);
                return;
            }
            string reason=Unavailable(pawn);
            if(reason!=null){Log.Warning("[MSKF] Player aura refused: "+reason);return;}
            if(record==null){record=new PlayerAuraRecord();state.records[pawn]=record;}
            if(!IsOn(record,now))
                record.expiry=SuppressionMath.Expiry(now,profile.suppressionAura.durationTicks);
            record.mode=requested;
            record.cooldownUntil=0;
            Log.Message("[MSKF] Player aura "+requested+" source="+pawn.ThingID+" radius="+profile.suppressionAura.radius);
            AuraDiagnostics.ReportSource(pawn);
        }

        internal static IEnumerable<(Pawn pawn,CreatureProfileDef profile,SuppressionMode mode)> ActiveOn(Map map)
        {
            var state=CurrentState;
            if(state==null||state.records==null||map==null||!SuppressionNativeHooks.IsReady)yield break;
            long now=Now;
            foreach(var pair in state.records)
            {
                var pawn=pair.Key;
                if(pawn==null||!pawn.Spawned||pawn.Map!=map||!IsOn(pair.Value,now)||
                    !Profile(pawn,out var profile)||!SuppressionAura.Usable(pawn,profile,map))continue;
                yield return (pawn,profile,pair.Value.mode);
            }
        }

        public override void GameComponentTick()
        {
            if(records==null||records.Count==0||Now%60!=0)return;
            long now=Now;
            foreach(var pair in records.ToArray())
            {
                var pawn=pair.Key;var record=pair.Value;
                if(pawn==null||pawn.Dead||pawn.Destroyed||pawn.Faction!=Faction.OfPlayer||record==null)
                {records.Remove(pawn);continue;}
                if(!Profile(pawn,out var profile)){records.Remove(pawn);continue;}
                if(record.mode!=SuppressionMode.Off&&!IsOn(record,now))
                {
                    record.cooldownUntil=record.expiry+profile.suppressionAura.cooldownTicks;
                    record.mode=SuppressionMode.Off;
                }
                if(record.mode==SuppressionMode.Off&&now>=record.cooldownUntil)records.Remove(pawn);
            }
        }
    }
}
