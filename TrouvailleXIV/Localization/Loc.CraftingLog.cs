namespace TrouvailleXIV.Localization;

/// <summary>The texts only the crafting log needs.</summary>
public static partial class Loc
{
    /// <summary>
    /// "Carpenter - Lv.  50": the class, then the level of the recipe. The level is padded with
    /// spaces to three characters so that sorting the column as text also sorts the levels.
    /// </summary>
    public static string CraftingLogDetail(string className, int level)
    {
        var padded = level.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(3);
        return T($"{className} - Lv. {padded}", $"{className} - Niv. {padded}", $"{className} - St. {padded}", $"{className} - Lv {padded}");
    }
}
