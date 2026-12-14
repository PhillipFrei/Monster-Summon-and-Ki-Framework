namespace MSKF
{
    public enum AbilityStage { None, Accepted, WarmingUp, Executing, Succeeded, Failed, Cancelled }
    public enum AbilitySource { Manual, Autonomous }
    public enum AbilityBlock { None, InvalidDefinition, Control, Busy, Cooldown, Anchored, Anatomy, Suppressed, NoWound, NoMaterial, InvalidTarget, InvalidDestination, AutonomousDisabled, NativeRejected }

    // Pure state ledger. A terminal result cannot be overwritten by a duplicate
    // finish callback. The job ID isolates concurrent/replaced job callbacks.
    internal sealed class AbilityLifecycle
    {
        internal int JobId { get; private set; }=-1;
        internal AbilityStage Stage { get; private set; }
        internal string Ability { get; private set; }
        internal string Reason { get; private set; }
        internal bool Terminal=>Stage==AbilityStage.Succeeded||Stage==AbilityStage.Failed||Stage==AbilityStage.Cancelled;
        internal void Accept(int id,string ability)
        {JobId=id;Ability=ability;Stage=AbilityStage.Accepted;Reason=null;}
        internal bool Advance(int id,AbilityStage next,string reason=null)
        {
            if(id!=JobId||Terminal||next==AbilityStage.None||next==AbilityStage.Accepted)return false;
            if(next==AbilityStage.WarmingUp&&Stage!=AbilityStage.Accepted||
               next==AbilityStage.Executing&&Stage!=AbilityStage.WarmingUp||
               next==AbilityStage.Succeeded&&Stage!=AbilityStage.Executing)return false;
            Stage=next;Reason=reason;return true;
        }
    }
}
