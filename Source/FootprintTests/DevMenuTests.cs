using System;
using System.Collections.Generic;
using MSKF;

internal static class DevMenuTests
{
    internal static void Run()
    {
        void Check(bool value) { if (!value) throw new Exception("AP31 cooldown regression"); }
        var a = new Dictionary<string,long>{{"Roll",1200},{"Repair",950}};
        var b = new Dictionary<string,long>{{"Roll",1800},{"Repair",1700}};
        ActiveMath.ResetCooldowns(a);
        Check(a.Count==0 && b.Count==2 && b["Roll"]==1800 && b["Repair"]==1700);
        ActiveMath.ResetCooldowns(a);
        Check(a.Count==0);
        ActiveMath.ResetCooldowns(null);
        foreach (var mode in new[]{SuppressionMode.PsychicOnly,SuppressionMode.PsychicAndMagic,SuppressionMode.AllSupported})
        {
            Check(SuppressionMath.ResetCooldownMode(mode,99,100)==mode);
            Check(SuppressionMath.ResetCooldownMode(mode,100,100)==SuppressionMode.Off);
            Check(SuppressionMath.ResetCooldownMode(mode,101,100)==SuppressionMode.Off);
            Check(SuppressionMath.ResetCooldownMode(mode,100,long.MaxValue)==mode);
        }
        Check(SuppressionMath.ResetCooldownMode(SuppressionMode.Off,99,100)==SuppressionMode.Off);
        Console.WriteLine("AP31 scoped cooldown dictionaries and aura expiry boundary PASS");
    }
}
