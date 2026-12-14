using Verse;
namespace MSKF
{
    internal static class AbilitySaveState
    {
        internal static void Expose(AbilityLifecycle ledger,string prefix)
        {
            int id=ledger.JobId;string ability=ledger.Ability,reason=ledger.Reason;
            AbilityStage stage=ledger.Stage;
            Scribe_Values.Look(ref id,prefix+"Job",-1);
            Scribe_Values.Look(ref ability,prefix+"Ability");
            Scribe_Values.Look(ref stage,prefix+"Stage",AbilityStage.None);
            Scribe_Values.Look(ref reason,prefix+"Reason");
            if(Scribe.mode==LoadSaveMode.LoadingVars)ledger.Restore(id,ability,stage,reason);
        }
    }
}
