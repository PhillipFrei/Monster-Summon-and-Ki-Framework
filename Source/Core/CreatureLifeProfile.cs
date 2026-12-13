using System;
using System.Collections.Generic;

namespace MSKF
{
    // AP29: Framework identity is separate from native RaceProperties.
    // These are declarative policies; non-native policies must not be used as
    // proof that native need/health/age behaviour has already been replaced.
    public enum CreatureNature { Biological, Magical, Mechanical, Undead }
    public enum CreatureNutrition { Native, None, Food }
    public enum CreatureEnergy { Native, None, Custom }
    public enum CreatureHealing { Native, None, Biological, Repair, Magical }
    public enum CreatureAging { Native, None, Biological }
    public enum CreatureBleeding { Native, None, Biological }

    public sealed class CreatureLifeProfile
    {
        public List<CreatureNature> natures = new List<CreatureNature>();
        public CreatureNutrition nutrition = CreatureNutrition.Native;
        public CreatureEnergy energy = CreatureEnergy.Native;
        public CreatureHealing healing = CreatureHealing.Native;
        public CreatureAging aging = CreatureAging.Native;
        public CreatureBleeding bleeding = CreatureBleeding.Native;

        public bool HasNature(CreatureNature nature) => natures != null && natures.Contains(nature);

        public bool UsesNativePolicies => nutrition == CreatureNutrition.Native && energy == CreatureEnergy.Native &&
            healing == CreatureHealing.Native && aging == CreatureAging.Native && bleeding == CreatureBleeding.Native;

        internal IEnumerable<string> ConfigErrors()
        {
            if (natures == null || natures.Count == 0)
                yield return "life profile requires at least one creature nature.";
            else
            {
                var seen = new HashSet<CreatureNature>();
                foreach (var nature in natures)
                    if (!Enum.IsDefined(typeof(CreatureNature), nature) || !seen.Add(nature))
                        yield return "invalid or duplicate creature nature: " + nature;
            }
            if (!Enum.IsDefined(typeof(CreatureNutrition), nutrition) ||
                !Enum.IsDefined(typeof(CreatureEnergy), energy) ||
                !Enum.IsDefined(typeof(CreatureHealing), healing) ||
                !Enum.IsDefined(typeof(CreatureAging), aging) ||
                !Enum.IsDefined(typeof(CreatureBleeding), bleeding))
                yield return "invalid life policy.";
        }
    }

}
