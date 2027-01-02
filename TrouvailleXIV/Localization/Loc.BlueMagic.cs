namespace TrouvailleXIV.Localization;

/// <summary>The texts only the blue magic spellbook needs.</summary>
public static partial class Loc
{
    /// <summary>"No. 25": the number of a spell in the spellbook.</summary>
    public static string SpellNumber(int number) => T($"No. {number}", $"N° {number}", $"Nr. {number}", $"No. {number}");

    /// <summary>"The Masked Carnivale No. 20": a stage of the Masked Carnivale, which the game names by its number.</summary>
    public static string CarnivaleStage(string carnivale, uint stage) => T($"{carnivale} No. {stage}", $"{carnivale} n° {stage}", $"{carnivale} Nr. {stage}", $"{carnivale} No. {stage}");
}
