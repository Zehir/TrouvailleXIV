namespace TrouvailleXIV.Localization;

/// <summary>The texts only the blue magic spellbook needs.</summary>
public static partial class Loc
{
    /// <summary>"No. 25": the number of a spell in the spellbook.</summary>
    public static string SpellNumber(int number) => T($"No. {number}", $"N° {number}", $"Nr. {number}", $"No. {number}");
}
