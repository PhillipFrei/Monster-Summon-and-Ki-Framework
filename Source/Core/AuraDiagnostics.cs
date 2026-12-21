using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LudeonTK;
using RimWorld;
using Verse;

namespace MSKF
{
    // One bounded snapshot on a mode request, plus explicit DevMode inspections.
    // No extra per-tick map scan or ability execution. Diagnostic failures are isolated.
    public sealed class AuraDiagnostics : MapComponent
    {
        private const int MaxTargets=96, MaxAbilitiesPerTarget=64, MaxAbilityLines=512;
        private const int MaxGizmoEntries=1024;
        private readonly HashSet<string> reportedGizmos=new HashSet<string>();
        public AuraDiagnostics(Map map):base(map) { }

        [DebugAction("MSKF","Aura: Diagnose selected source",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void SelectedSource()
        {
            ReportSource(Find.Selector.SingleSelectedThing as Pawn);
        }

        private static string Identity(Pawn pawn) =>
            pawn==null?"null":pawn.ThingID+" race="+pawn.def.defName+" faction="+(pawn.Faction?.Name??"none");

        private static string Distance(Pawn a,Pawn b)
        {
            double x=(double)a.Position.x-b.Position.x,z=(double)a.Position.z-b.Position.z;
            return Math.Sqrt(x*x+z*z).ToString("0.00",CultureInfo.InvariantCulture);
        }

        internal static void ReportSource(Pawn source)
        {
            try
            {
                if(source==null||!source.Spawned||
                    (!PlayerAuraState.IsFunctioning(source,out var profile,out var mode)&&
                     !SuppressionAura.TryDebugSource(source,out profile,out mode)))
                { Log.Message("[MSKF] AURA DIAG SOURCE: no functioning selected source.");return; }
                var aura=profile.suppressionAura;
                var map=source.Map;
                var log=new StringBuilder("[MSKF] AURA DIAG SOURCE: ").Append(Identity(source))
                    .Append(" mode=").Append(mode).Append(" radius=").Append(aura.radius)
                    .Append(" cell=").Append(source.Position).Append(" hooks=").Append(SuppressionNativeHooks.IsReady);
                int nearby=0,hostile=0,hidden=0,shown=0,abilityLines=0,blocked=0,unclassified=0,checkedAbilities=0,omittedAbilities=0,omittedTargets=0;
                foreach(var target in map.mapPawns.AllPawnsSpawned)
                {
                    if(target==null||target==source||target.Dead||!target.Spawned||
                        !SuppressionMath.InRange(source.Position.x,source.Position.z,target.Position.x,target.Position.z,aura.radius))continue;
                    if(target.Position.Fogged(map)){hidden++;continue;}
                    nearby++;
                    var relation=SuppressionAura.Relation(source,target);
                    if(relation==SuppressionRelation.Hostile)hostile++;
                    if(shown>=MaxTargets){omittedTargets++;continue;}
                    shown++;
                    var abilities=target.abilities?.AllAbilitiesForReading;
                    log.Append("\n  TARGET ").Append(Identity(target)).Append(" relation=").Append(relation)
                        .Append(" distance=").Append(Distance(source,target))
                        .Append(" nativeAbilities=").Append(abilities==null?0:abilities.Count());
                    if(abilities==null)continue;
                    int targetLines=0;
                    foreach(var ability in abilities)
                    {
                        if(targetLines>=MaxAbilitiesPerTarget||abilityLines>=MaxAbilityLines){omittedAbilities++;continue;}
                        targetLines++;abilityLines++;checkedAbilities++;
                        string category=SuppressionNativeHooks.Category(ability,out string rejection);
                        if(category==null)unclassified++;
                        else rejection=SuppressionAura.MatchRejection(source,profile,mode,target,category,ability.def);
                        if(rejection==null)blocked++;
                        AppendAbility(log,ability,category,rejection);
                    }
                }
                log.Append("\n  SUMMARY visibleNearby=").Append(nearby).Append(" hostile=").Append(hostile)
                    .Append(" inspectedTargets=").Append(shown).Append(" inspectedAbilities=").Append(checkedAbilities)
                    .Append(" policyBlocked=").Append(blocked).Append(" unclassified=").Append(unclassified)
                    .Append(" omittedFoggedTargets=").Append(hidden).Append(" omittedTargets=").Append(omittedTargets)
                    .Append(" omittedAbilities=").Append(omittedAbilities)
                    .Append(" (policy snapshot, not proof of prevented execution; non-native ability stores not enumerated)");
                Log.Message(log.ToString());
            }
            catch(Exception ex){Log.Warning("[MSKF] AURA DIAG SOURCE failed: "+ex);}
        }

        private static void AppendAbility(StringBuilder log,Ability ability,string category,string rejection)
        {
            log.Append("\n    ABILITY ").Append(ability?.def?.defName??"null")
                .Append(" type=").Append(ability?.GetType().FullName??"null")
                .Append(" category=").Append(category??"UNCLASSIFIED")
                .Append(rejection==null?" POLICY_BLOCK":" NOT_BLOCKED: "+rejection);
        }

        internal static void ReportTarget(Pawn target)
        {
            try
            {
                if(target==null||!target.Spawned){Log.Message("[MSKF] AURA DIAG TARGET: no spawned pawn.");return;}
                var log=new StringBuilder("[MSKF] AURA DIAG TARGET: ").Append(Identity(target))
                    .Append(" cell=").Append(target.Position).Append(" hooks=").Append(SuppressionNativeHooks.IsReady);
                var sources=PlayerAuraState.ActiveOn(target.Map).Concat(SuppressionAura.DebugActiveOn(target.Map)).ToArray();
                log.Append(" activeSources=").Append(sources.Length);
                var abilities=target.abilities?.AllAbilitiesForReading;
                log.Append(" nativeAbilities=").Append(abilities==null?0:abilities.Count());
                foreach(var source in sources.Take(MaxTargets))
                    log.Append("\n  SOURCE ").Append(Identity(source.pawn)).Append(" mode=").Append(source.mode)
                        .Append(" distance=").Append(Distance(source.pawn,target)).Append(" radius=").Append(source.profile.suppressionAura.radius)
                        .Append(" relation=").Append(SuppressionAura.Relation(source.pawn,target));
                if(sources.Length>MaxTargets)log.Append("\n  Additional sources omitted: ").Append(sources.Length-MaxTargets);
                if(abilities!=null)
                {
                    int count=0;
                    foreach(var ability in abilities.Take(MaxAbilitiesPerTarget))
                    {
                        count++;
                        string category=SuppressionNativeHooks.Category(ability,out string rejection);
                        if(category!=null)
                        {
                            bool blocked=SuppressionAura.IsSuppressed(target,category,ability.def,out string reason);
                            rejection=blocked?null:"no matching functioning source";
                            AppendAbility(log,ability,category,rejection);
                            if(blocked)log.Append(" unionReason=").Append(reason);
                            foreach(var source in sources.Take(16))
                                log.Append("\n      ").Append(source.pawn.ThingID).Append(": ")
                                    .Append(SuppressionAura.MatchRejection(source.pawn,source.profile,source.mode,target,category,ability.def)??"POLICY_BLOCK");
                        }
                        else AppendAbility(log,ability,category,rejection);
                    }
                    if(abilities.Count()>count)log.Append("\n  Additional abilities omitted: ").Append(abilities.Count()-count);
                    if(sources.Length>16)log.Append("\n  Per-ability source details limited to 16; union query covers all sources.");
                }
                log.Append("\n  Policy result only; other ability stores and actual execution are separate.");
                Log.Message(log.ToString());
            }
            catch(Exception ex){Log.Warning("[MSKF] AURA DIAG TARGET failed: "+ex);}
        }

        // A genuine GizmoDisabled postfix changed false -> true. Log once per
        // caster/ability/reason on this map, with a hard memory/log cap.
        internal static void ReportGizmoBlock(Ability ability,string reason)
        {
            try
            {
                var state=ability?.pawn?.Map?.GetComponent<AuraDiagnostics>();
                if(state==null||state.reportedGizmos.Count>=MaxGizmoEntries)return;
                string key=ability.pawn.ThingID+"|"+ability.def.defName+"|"+reason;
                if(!state.reportedGizmos.Add(key))return;
                Log.Message("[MSKF] AURA GIZMO BLOCK: caster="+ability.pawn.ThingID+" ability="+ability.def.defName+
                    " type="+ability.GetType().FullName+" "+reason+" (UI restriction, not cast execution)");
            }
            catch(Exception ex){Log.ErrorOnce("[MSKF] Aura gizmo diagnostic unavailable: "+ex,1846419034);}
        }
    }
}
