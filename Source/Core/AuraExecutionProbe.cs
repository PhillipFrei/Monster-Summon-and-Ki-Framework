using System;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace MSKF
{
    // Test-only effect; no damage, hediff, spawn, resource or faction change.
    public sealed class AuraProbeProperties : CompProperties_AbilityEffect
    {
        public AuraProbeProperties(){compClass=typeof(AuraProbeEffect);}
    }

    public sealed class AuraProbeEffect : CompAbilityEffect
    {
        internal int Calls { get; private set; }
        public override void Apply(LocalTargetInfo target,LocalTargetInfo dest)
        {
            Calls++;
            Log.Message("[MSKF] AURA PROBE EFFECT: "+parent.def.defName+" caster="+parent.pawn.ThingID);
        }
    }

    internal static class AuraExecutionProbe
    {
        private static readonly string[] Names={"MSKF_ProbePsychic","MSKF_ProbeMagic","MSKF_ProbeTechnology","MSKF_ProbeBiological","MSKF_ProbeSpecial"};

        [DebugAction("MSKF","Aura: Run execution probes on selected pawn",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Run()
        {
            if(!Prefs.DevMode)return;
            RunFor(Find.Selector.SingleSelectedThing as Pawn);
        }

        internal static void RunFor(Pawn pawn)
        {
            if(!Prefs.DevMode)return;
            if(pawn==null||!pawn.Spawned||pawn.Dead||pawn.Downed||!pawn.RaceProps.Humanlike||pawn.abilities==null)
            {Log.Warning("[MSKF] AURA PROBE refused: select a living standing humanlike pawn in a test save.");return;}
            if(!SuppressionNativeHooks.IsReady)
            {Log.Warning("[MSKF] AURA PROBE refused: native gates not installed.");return;}
            int passed=0,completed=0;
            foreach(string name in Names)
            {
                AbilityDef def=null;
                bool added=false;
                try
                {
                    def=DefDatabase<AbilityDef>.GetNamedSilentFail(name);
                    if(def==null||def.abilityClass!=typeof(Ability)||def.comps==null||
                        def.comps.Count!=1||!(def.comps[0] is AuraProbeProperties))
                    {Log.Warning("[MSKF] AURA PROBE refused: missing or altered test definition "+name);continue;}
                    // Only temporary test abilities. Never remove an existing pawn ability.
                    if(pawn.abilities.GetAbility(def,false)!=null)
                    {Log.Warning("[MSKF] AURA PROBE refused: pre-existing probe "+name);continue;}
                    pawn.abilities.GainAbility(def);added=true;
                    var ability=pawn.abilities.GetAbility(def,false);
                    if(ability==null||ability.GetType()!=typeof(Ability))
                    {Log.Warning("[MSKF] AURA PROBE refused: unexpected runtime ability "+name);continue;}
                    var effect=ability.EffectComps.OfType<AuraProbeEffect>().SingleOrDefault();
                    if(effect==null){Log.Warning("[MSKF] AURA PROBE refused: missing harmless effect "+name);continue;}
                    string category=SuppressionNativeHooks.Category(ability);
                    if(category==null){Log.Warning("[MSKF] AURA PROBE refused: unclassified "+name);continue;}
                    bool expectedBlock=SuppressionAura.IsSuppressed(pawn,category,def,out string policyReason);
                    bool disabled=ability.GizmoDisabled(out string gizmoReason);
                    int before=effect.Calls;
                    // Deliberately call the genuine patched native activation entry,
                    // bypassing UI, NOT the suppression hook. Test ability is harmless.
                    bool accepted=ability.Activate(new LocalTargetInfo(pawn),new LocalTargetInfo(pawn));
                    int calls=effect.Calls-before;
                    bool pass=expectedBlock?(!accepted&&calls==0):(accepted&&calls>0);
                    completed++;if(pass)passed++;
                    Log.Message("[MSKF] AURA PROBE "+(pass?"PASS":"FAIL")+": pawn="+pawn.ThingID+
                        " ability="+name+" category="+category+" expectedBlock="+expectedBlock+
                        " nativeGizmoDisabled="+disabled+" nativeActivate="+accepted+
                        " effectCalls="+calls+" policyReason="+policyReason+" gizmoReason="+gizmoReason);
                }
                catch(Exception ex){Log.Error("[MSKF] AURA PROBE error "+name+": "+ex);}
                finally
                {
                    if(added&&def!=null)
                        try{pawn.abilities.RemoveAbility(def);}
                        catch(Exception ex){Log.Error("[MSKF] AURA PROBE cleanup failed: "+ex);}
                }
            }
            Log.Message("[MSKF] AURA PROBE SUMMARY: "+passed+"/"+completed+" passed; expected 5 completed. "+
                "Direct native local Activate + effect counter only; real Psycast and verb timing tested separately.");
            Messages.Message("MSKF aura probes: "+passed+"/"+completed+" passed (5 expected). See log.",
                passed==5&&completed==5?MessageTypeDefOf.NeutralEvent:MessageTypeDefOf.RejectInput,false);
        }
    }
}
