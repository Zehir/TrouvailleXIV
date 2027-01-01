namespace TrouvailleXIV.Localization;

/// <summary>The texts only the fishing log needs.</summary>
public static partial class Loc
{
    /// <summary>"Central Shroud - Lv. 5": where a fishing hole is, and the level of its fish.</summary>
    public static string FishingHoleDetail(string zone, int level)
    {
        var text = T($"Lv. {level}", $"Niv. {level}", $"St. {level}", $"Lv{level}");
        return zone.Length == 0 ? text : $"{zone} - {text}";
    }

    /// <summary>The same for the spearfishing grounds: "The Ruby Sea - Lv. 65 - Spearfishing".</summary>
    public static string SpearfishingGroundDetail(string zone, int level)
        => $"{FishingHoleDetail(zone, level)} - {T("Spearfishing", "Pêche au harpon", "Harpunenfischen", "刺突漁")}";
}
