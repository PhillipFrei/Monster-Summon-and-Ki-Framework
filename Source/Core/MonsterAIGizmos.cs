using System.Collections.Generic;
using Verse;

namespace MSKF
{
    internal static class MonsterAIGizmos
    {
        private static string Key(MonsterAIMode mode)=>"MSKF_AI_"+mode;
        private static string Icon(MonsterAIMode mode)=>mode==MonsterAIMode.HoldPosition?"UI/Commands/Halt":
            mode==MonsterAIMode.GroundCombat?"UI/Commands/AttackMelee":"UI/Commands/AnimalAttack";

        internal static IEnumerable<Gizmo> Build(Pawn pawn,CreatureProfileDef profile)
        {
            if(!MonsterAI.TryProfile(pawn,out _))yield break;
            bool enabled=MonsterAIState.Enabled(pawn);
            string description="MSKF_AI_ToggleDesc".Translate();
            if(enabled&&!pawn.Drafted)description+="\n\n"+"MSKF_AI_Undrafted".Translate();
            yield return CreatureGizmos.Toggle("MSKF_AI_Toggle".Translate(),description,"UI/Commands/Draft",
                ()=>MonsterAIState.Enabled(pawn),()=>MonsterAIState.RequestEnabled(pawn,!MonsterAIState.Enabled(pawn)));
            foreach(var selection in profile.aiModes)
            {
                var mode=selection;
                yield return CreatureGizmos.Toggle(Key(mode).Translate(),(Key(mode)+"Desc").Translate(),Icon(mode),
                    ()=>MonsterAIState.Mode(pawn,profile)==mode,()=>MonsterAIState.RequestMode(pawn,mode));
            }
        }
    }
}
