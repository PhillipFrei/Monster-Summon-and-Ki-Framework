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
            if(state!=null&&state.sources.TryGetValue(pawn,out var entry))
                Log.Message("[MSKF] Aura source "+entry.mode+" radius="+entry.profile.suppressionAura.radius+
                    " functioning="+Usable(pawn,entry.profile,pawn.Map));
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
            }
            catch(Exception ex){Log.Error("[MSKF] Aura activation refused: "+ex);}
        }

        private static bool Usable(Pawn pawn,CreatureProfileDef profile,Map map)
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

        private static SuppressionRelation Relation(Pawn source,Pawn caster)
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

        internal static bool IsSuppressed(Pawn caster,string category,AbilityDef ability,out string reason)
        {
            reason="";
            if(!Prefs.DevMode||caster==null||!caster.Spawned||caster.Dead||
                !SuppressionMath.Blocks(SuppressionMode.AllSupported,category))return false;
            var state=caster.Map?.GetComponent<SuppressionAura>();
            if(state==null||state.sources.Count==0)return false;
            long now=Find.TickManager.TicksGame;
            try
            {
                // A race may explicitly be immune to a category. Ambiguous profiles do not grant immunity.
                var targetProfiles=DefDatabase<CreatureProfileDef>.AllDefsListForReading
                    .Where(p=>p.race==caster.def).Take(2).ToArray();
                if(targetProfiles.Length==1&&targetProfiles[0].suppressionImmuneCategories!=null&&
                    targetProfiles[0].suppressionImmuneCategories.Contains(category))return false;
                foreach(var pair in state.sources)
                {
                    var source=pair.Key;var entry=pair.Value;var aura=entry.profile.suppressionAura;
                    if(!SuppressionMath.IsLive(now,entry.expiry)||!SuppressionMath.Blocks(entry.mode,category)||
                        source==null||!source.Spawned||source.Map!=caster.Map||source.Dead||
                        !SuppressionMath.InRange(source.Position.x,source.Position.z,caster.Position.x,caster.Position.z,aura.radius)||
                        aura.excludedCategories.Contains(category)||(ability!=null&&aura.excludedAbilities.Contains(ability))||
                        !SuppressionMath.MatchesRelation(Relation(source,caster),aura.affectSelf,aura.affectHostile,
                            aura.affectAllied,aura.affectNeutral)||!Usable(source,entry.profile,caster.Map))continue;
                    reason="MSKF suppression aura ("+entry.mode+", "+category+")";
                    return true; // union of live matching sources, no stacking or target state
                }
            }
            catch(Exception ex)
            {
                state.sources.Clear();
                Log.Error("[MSKF] Aura evaluation failed; active sources cleared for this map: "+ex);
            }
            return false;
        }
    }
}
