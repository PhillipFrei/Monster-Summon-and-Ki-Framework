using System.Collections.Generic;
using Verse;

namespace MSKF
{
    internal static class PlayerAuraGizmos
    {
        private static readonly SuppressionMode[] modes={SuppressionMode.PsychicOnly,SuppressionMode.PsychicAndMagic,SuppressionMode.AllSupported};
        private static readonly string[] labels={"MSKF_AuraPsychic","MSKF_AuraMagic","MSKF_AuraAll"};
        private static readonly string[] icons={"UI/Commands/CancelPsychicRitual_Gizmo","UI/Commands/SetDarklight","UI/Commands/HoldFire"};

        internal static IEnumerable<Gizmo> Build(Pawn pawn,CreatureProfileDef profile)
        {
            if(profile.suppressionAura==null)yield break;
            string reason=PlayerAuraState.Unavailable(pawn);
            var current=PlayerAuraState.ModeFor(pawn);
            yield return CreatureGizmos.Action("MSKF_AuraOff".Translate(),"MSKF_AuraOffDesc".Translate(),
                "UI/Commands/Halt",()=>PlayerAuraState.Request(pawn,SuppressionMode.Off),
                current==SuppressionMode.Off?"MSKF_AuraAlreadyOff".Translate().ToString():null);
            for(int i=0;i<modes.Length;i++)
            {
                var mode=modes[i];
                yield return CreatureGizmos.Toggle(labels[i].Translate(),
                    (labels[i]+"Desc").Translate(profile.suppressionAura.radius),icons[i],
                    ()=>PlayerAuraState.ModeFor(pawn)==mode,
                    ()=>PlayerAuraState.Request(pawn,PlayerAuraState.ModeFor(pawn)==mode?SuppressionMode.Off:mode),
                    current==mode?null:reason);
            }
        }
    }
}
