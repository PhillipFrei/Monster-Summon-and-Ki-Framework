using System;
using System.Linq;
using MSKF;

internal static class CreatureLifeTests
{
    internal static void Run()
    {
        var life = new CreatureLifeProfile();
        if (!life.UsesNativePolicies || !life.ConfigErrors().Any()) throw new Exception("Life profile defaults/empty nature");
        foreach (var nature in Enum.GetValues<CreatureNature>())
        {
            life.natures.Clear();
            life.natures.Add(nature);
            if (life.ConfigErrors().Any() || !life.HasNature(nature)) throw new Exception("Creature nature " + nature);
        }
        life.natures.Clear();
        life.natures.Add(CreatureNature.Magical);
        life.natures.Add(CreatureNature.Mechanical);
        life.nutrition = CreatureNutrition.None;
        life.energy = CreatureEnergy.None;
        life.healing = CreatureHealing.Repair;
        life.aging = CreatureAging.None;
        life.bleeding = CreatureBleeding.None;
        if (life.UsesNativePolicies || life.ConfigErrors().Any() ||
            !life.HasNature(CreatureNature.Magical) || !life.HasNature(CreatureNature.Mechanical) ||
            life.HasNature(CreatureNature.Biological)) throw new Exception("Mixed creature policies");
        life.natures.Add(CreatureNature.Magical);
        if (!life.ConfigErrors().Any()) throw new Exception("Duplicate nature accepted");
        life.natures.RemoveAt(2);
        life.energy = (CreatureEnergy)999;
        if (!life.ConfigErrors().Any()) throw new Exception("Invalid energy accepted");
        Console.WriteLine("Creature identity and life policy schema PASS");
    }
}
