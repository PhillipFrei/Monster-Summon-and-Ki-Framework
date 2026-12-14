using System.Collections.Generic;
using Verse;

namespace MSKF
{
    internal static class PlayerAuraGizmos
    {
        private static readonly SuppressionMode[] modes={SuppressionMode.PsychicOnly,SuppressionMode.PsychicAndMagic,SuppressionMode.AllSupported};
        private static readonly string[] labels={"MSKF_AuraPsychic","MSKF_AuraMagic","MSKF_AuraAll"};
        private static readonly string[] icons={"UI/Commands/CancelPsychicRitual_Gizmo","UI/Commands/SetDarklight","UI/Commands/HoldFire"};

        internal static string LabelFor(SuppressionMode mode) => mode==SuppressionMode.Off ? "MSKF_AuraOff".Translate().ToString() :
            mode==SuppressionMode.PsychicOnly ? labels[0].Translate().ToString() :
            mode==SuppressionMode.PsychicAndMagic ? labels[1].Translate().ToString() : labels[2].Translate().ToString();

        internal static IEnumerable<Gizmo> Build(Pawn pawn,CreatureProfileDef profile)
        {
            if(profile.suppressionAura==null)yield break;
            string reason=CreatureAuraApi.Query(pawn,SuppressionMode.PsychicOnly).Reason;
            var current=PlayerAuraState.ModeFor(pawn);
            yield return CreatureGizmos.Action("MSKF_AuraOff".Translate(),"MSKF_AuraOffDesc".Translate(),
                "UI/Commands/Halt",()=>CreatureAuraApi.TrySetMode(pawn,SuppressionMode.Off),
                current==SuppressionMode.Off?"MSKF_AuraAlreadyOff".Translate().ToString():null);
            for(int i=0;i<modes.Length;i++)
            {
                var mode=modes[i];
                string description=(labels[i]+"Desc").Translate(profile.suppressionAura.radius);
                if(current==mode)
                {
                    if(!PlayerAuraState.IsFunctioning(pawn,out _,out _))
                        description+="\n\n"+"MSKF_AuraSuspended".Translate();
                    else
                    {
                        description+="\n\n"+"MSKF_AuraActive".Translate();
                        var feedback=pawn.Map.GetComponent<AuraFeedback>();
                        if(Find.Selector.SingleSelectedThing==pawn&&feedback!=null)
                        {
                            var snapshot=feedback.For(pawn,profile,mode);
                            if(snapshot!=null)description+="\n"+"MSKF_AuraAffected".Translate(snapshot.targets.Count,snapshot.abilities);
                        }
                    }
                }
                yield return CreatureGizmos.Toggle(labels[i].Translate(),
                    description,icons[i],
                    ()=>PlayerAuraState.ModeFor(pawn)==mode,
                    ()=>CreatureAuraApi.TrySetMode(pawn,PlayerAuraState.ModeFor(pawn)==mode?SuppressionMode.Off:mode),
                    current==mode?null:reason);
            }
        }
    }
}
