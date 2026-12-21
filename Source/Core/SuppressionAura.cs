using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace MSKF
{
    // Query-time suppression: no hediff, no persistent target flag, no stale effect
    // when the source moves/dies or a target leaves the radius.
    public sealed class SuppressionAura : MapComponent
    {
        private sealed class Entry
        {
            internal CreatureProfileDef profile;
            internal SuppressionMode mode;
            internal long expiry;
        }
        private readonly Dictionary<Pawn,Entry> sources=new Dictionary<Pawn,Entry>();
        private readonly Dictionary<Pawn,long> cooldowns=new Dictionary<Pawn,long>();

        public SuppressionAura(Map map):base(map) { }

        [DebugAction("MSKF","Aura: OFF",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Off()=>SetSelected(SuppressionMode.Off);
        [DebugAction("MSKF","Aura: Psycasts only",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Psychic()=>SetSelected(SuppressionMode.PsychicOnly);
        [DebugAction("MSKF","Aura: Psycasts and magic",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Magic()=>SetSelected(SuppressionMode.PsychicAndMagic);
        [DebugAction("MSKF","Aura: All supported specials",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void All()=>SetSelected(SuppressionMode.AllSupported);

        [DebugAction("MSKF","Inspect selected pawn suppression",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Inspect()
        {
            var pawn=Find.Selector.SingleSelectedThing as Pawn;
            if(pawn==null)return;
            var state=pawn.Map?.GetComponent<SuppressionAura>();
            var playerMode=PlayerAuraState.ModeFor(pawn);
            if(playerMode!=SuppressionMode.Off)
                Log.Message("[MSKF] Persistent player aura source "+playerMode+" functioning="+
                    PlayerAuraState.IsFunctioning(pawn,out _,out _));
            if(state!=null&&state.sources.TryGetValue(pawn,out var entry))
                Log.Message("[MSKF] Aura source "+entry.mode+" radius="+entry.profile.suppressionAura.radius+
                    " functioning="+Usable(pawn,entry.profile,pawn.Map));
            AuraDiagnostics.ReportTarget(pawn);
            foreach(string category in new[]{SuppressionMath.Psychic,SuppressionMath.Magic,SuppressionMath.NativeSpecial,
                "Technology","Biological","Summoning","Movement",SuppressionMath.NormalWeapon,SuppressionMath.NormalMovement})
            {
                bool blocked=IsSuppressed(pawn,category,out string reason);
                Log.Message("[MSKF] Suppression "+category+": "+(blocked?"BLOCK "+reason:"available by aura policy"));
            }
        }

        private static void SetSelected(SuppressionMode mode)
        {
            var pawn=Find.Selector.SingleSelectedThing as Pawn;
            var map=Find.CurrentMap;
            var state=map?.GetComponent<SuppressionAura>();
            if(!Prefs.DevMode||state==null||pawn==null||pawn.Map!=map||!pawn.Spawned)return;
            if(CreatureGizmos.TryProfile(pawn,out var owned)&&owned.suppressionAura!=null)
            {
                state.sources.Remove(pawn); state.cooldowns.Remove(pawn);
                PlayerAuraState.Request(pawn,mode); return;
            }
            try
            {
                if(mode==SuppressionMode.Off)
                {state.Remove(pawn,Find.TickManager.TicksGame);Log.Message("[MSKF] Aura OFF.");return;}
                var profiles=DefDatabase<CreatureProfileDef>.AllDefsListForReading
                    .Where(p=>p.race==pawn.def&&p.suppressionAura!=null).ToArray();
                if(profiles.Length!=1||profiles[0].ConfigErrors().Any()||!Usable(pawn,profiles[0],map))
                {Log.Warning("[MSKF] No valid functioning aura profile on selected pawn.");return;}
                SuppressionNativeHooks.Ensure();
                state.Set(pawn,profiles[0],mode,Find.TickManager.TicksGame);
                AuraDiagnostics.ReportSource(pawn);
            }
            catch(Exception ex){Log.Error("[MSKF] Aura activation refused: "+ex);}
        }

        internal static bool TryDebugSource(Pawn pawn,out CreatureProfileDef profile,out SuppressionMode mode)
        {
            profile=null; mode=SuppressionMode.Off;
            if(!Prefs.DevMode||!SuppressionNativeHooks.IsReady||pawn==null||!pawn.Spawned||CreatureGizmos.TryProfile(pawn,out _))return false;
            var state=pawn.Map.GetComponent<SuppressionAura>();
            if(state==null||!state.sources.TryGetValue(pawn,out var entry)||
                !SuppressionMath.IsActive(entry.mode,Find.TickManager.TicksGame,entry.expiry)||
                !Usable(pawn,entry.profile,pawn.Map))return false;
            profile=entry.profile;mode=entry.mode;return true;
        }

        internal static IEnumerable<(Pawn pawn,CreatureProfileDef profile,SuppressionMode mode)> DebugActiveOn(Map map)
        {
            if(!Prefs.DevMode||map==null||!SuppressionNativeHooks.IsReady)yield break;
            var state=map.GetComponent<SuppressionAura>();
            if(state==null)yield break;
            foreach(var pair in state.sources)
                if(TryDebugSource(pair.Key,out var profile,out var mode))
                    yield return (pair.Key,profile,mode);
        }

        internal static bool Usable(Pawn pawn,CreatureProfileDef profile,Map map)
        {
            if(pawn==null||!pawn.Spawned||pawn.Map!=map||pawn.Dead||pawn.Downed)return false;
            string requirement=profile.suppressionAura.requiredPartAbility;
            return string.IsNullOrEmpty(requirement)||
                PartAbilityRules.Evaluate(pawn,profile,requirement,out _)==PartAbilityStatus.Available;
        }

        private void Set(Pawn pawn,CreatureProfileDef profile,SuppressionMode mode,long now)
        {
            if(sources.TryGetValue(pawn,out var old))
            {
                if(SuppressionMath.IsLive(now,old.expiry))
                {old.mode=mode;Log.Message("[MSKF] Aura mode "+mode+" (expiry unchanged).");return;}
                Remove(pawn,old.expiry);
            }
            if(cooldowns.TryGetValue(pawn,out long until)&&now<until)
            {Log.Warning("[MSKF] Aura cooldown: "+(until-now)+" ticks.");return;}
            cooldowns.Remove(pawn);
            sources[pawn]=new Entry {profile=profile,mode=mode,
                expiry=SuppressionMath.Expiry(now,profile.suppressionAura.durationTicks)};
            Log.Message("[MSKF] Aura "+mode+" radius="+profile.suppressionAura.radius);
        }

        private void Remove(Pawn pawn,long now)
        {
            if(!sources.TryGetValue(pawn,out var entry))return;
            sources.Remove(pawn);
            int duration=entry.profile.suppressionAura.cooldownTicks;
            if(duration>0)cooldowns[pawn]=now+duration;
        }

        public override void MapComponentTick()
        {
            if(sources.Count==0&&cooldowns.Count==0)return;
            if(!Prefs.DevMode){sources.Clear();cooldowns.Clear();return;}
            long now=Find.TickManager.TicksGame;
            if(now%60!=0)return;
            foreach(var pair in sources.ToArray())
            {
                var pawn=pair.Key;
                if(pawn==null||!pawn.Spawned||pawn.Map!=map||pawn.Dead)
                {sources.Remove(pawn);cooldowns.Remove(pawn);}
                else if(!SuppressionMath.IsLive(now,pair.Value.expiry))
                    Remove(pawn,pair.Value.expiry);
                // Downed or damaged source is immediately ineffective in query; can recover.
            }
            foreach(var pair in cooldowns.ToArray())
                if(pair.Key==null||!pair.Key.Spawned||pair.Key.Map!=map||pair.Key.Dead||now>=pair.Value)
                    cooldowns.Remove(pair.Key);
        }

        internal static SuppressionRelation Relation(Pawn source,Pawn caster)
        {
            if(source==caster)return SuppressionRelation.Self;
            if(source.HostileTo(caster))return SuppressionRelation.Hostile;
            if(source.Faction!=null&&caster.Faction!=null&&
                (source.Faction==caster.Faction||source.Faction.RelationKindWith(caster.Faction)==FactionRelationKind.Ally))
                return SuppressionRelation.Allied;
            return SuppressionRelation.Neutral;
        }

        // Public adapter API: caller must classify its own supported special ability and
        // actually honor the result before execution. Ordinary weapons/movement must not use a special category.
        public static bool IsSuppressed(Pawn caster,string category,out string reason)
            => IsSuppressed(caster,category,null,out reason);

        internal static bool Immune(Pawn caster, string category)
        {
            var profiles=DefDatabase<CreatureProfileDef>.AllDefsListForReading
                .Where(p=>p.race==caster.def).Take(2).ToArray();
            return profiles.Length==1&&profiles[0].suppressionImmuneCategories!=null&&
                profiles[0].suppressionImmuneCategories.Contains(category);
        }

        // Shared by native execution, adapter API and selected-source diagnostics.
        internal static bool Matches(Pawn source,CreatureProfileDef profile,SuppressionMode mode,
            Pawn caster,string category,AbilityDef ability)
        {
            return MatchRejection(source,profile,mode,caster,category,ability)==null;
        }

        // Null means the SAME live policy matches. The diagnostic does not invent a
        // second interpretation of range, faction, immunity or mode.
        internal static string MatchRejection(Pawn source,CreatureProfileDef profile,SuppressionMode mode,
            Pawn caster,string category,AbilityDef ability)
        {
            if(caster==null||!caster.Spawned||caster.Dead)return "target unavailable";
            if(profile?.suppressionAura==null)return "no aura profile";
            if(!SuppressionMath.Blocks(mode,category))return "category not covered by mode";
            if(!Usable(source,profile,caster.Map))return "source not functioning on target map";
            var aura=profile.suppressionAura;
            if(!SuppressionMath.InRange(source.Position.x,source.Position.z,caster.Position.x,caster.Position.z,aura.radius))return "outside radius";
            if(aura.excludedCategories.Contains(category))return "excluded category";
            if(ability!=null&&aura.excludedAbilities.Contains(ability))return "excluded ability";
            if(!SuppressionMath.MatchesRelation(Relation(source,caster),aura.affectSelf,aura.affectHostile,
                aura.affectAllied,aura.affectNeutral))return "faction/relation excluded";
            if(Immune(caster,category))return "target profile immune";
            return null;
        }

        internal static bool IsSuppressed(Pawn caster,string category,AbilityDef ability,out string reason)
        {
            reason="";
            if(caster==null||!caster.Spawned||caster.Dead||
                !SuppressionMath.Blocks(SuppressionMode.AllSupported,category))return false;
            try
            {
                foreach(var source in PlayerAuraState.ActiveOn(caster.Map))
                {
                    if(!Matches(source.pawn,source.profile,source.mode,caster,category,ability))continue;
                    reason="MSKF_AuraBlocked".Translate(PlayerAuraGizmos.LabelFor(source.mode),category).ToString();
                    return true;
                }
                var state=caster.Map?.GetComponent<SuppressionAura>();
                if(!Prefs.DevMode||!SuppressionNativeHooks.IsReady||state==null||state.sources.Count==0)return false;
                long now=Find.TickManager.TicksGame;
                foreach(var pair in state.sources)
                {
                    var entry=pair.Value;
                    if(!SuppressionMath.IsLive(now,entry.expiry)||CreatureGizmos.TryProfile(pair.Key,out _)||
                        !Matches(pair.Key,entry.profile,entry.mode,caster,category,ability))continue;
                    reason="MSKF_AuraBlocked".Translate(PlayerAuraGizmos.LabelFor(entry.mode),category).ToString();
                    return true;
                }
            }
            catch(Exception ex)
            {
                Log.ErrorOnce("[MSKF] Aura evaluation failed: "+ex, 1846419031);
            }
            return false;
        }
    }
}
