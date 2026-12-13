using System;

namespace MSKF
{
    // Exact package/def pairs audited against 1.7 XML. Never classify by substrings.
    public static class AbilityBindings
    {
        public static string Lookup(string package,string id)
        {
            if(string.Equals(package,"DombieTheZombie.Xenotypes.UIG",StringComparison.OrdinalIgnoreCase))
            {
                switch(id)
                {
                    case "UI_Leap":return "Biological";
                    case "UI_Nanite_Shield":case "UI_Salvation":return "Technology";
                    case "UI_Mind_Control":case "UI_Sensitivity_Transfer":return SuppressionMath.Psychic;
                }
            }
            if(string.Equals(package,"SuperheroGenesBase.Mod",StringComparison.OrdinalIgnoreCase))
            {
                switch(id)
                {
                    case "SHG_Distraction":case "SHG_StunningAttraction":case "SHG_UntouchableBeauty":
                    case "SHG_Narcissus":case "SHG_WaterBolt":case "SHG_FoamBlast":return "Biological";
                }
            }
            return null;
        }
    }
}
