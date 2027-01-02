namespace TrouvailleXIV.Localization;

/// <summary>The texts only the fishing log needs.</summary>
public static partial class Loc
{
    /// <summary>"Lv. 5": the level of the fish of a fishing hole. Where it is is its place.</summary>
    public static string FishingHoleDetail(int level)
        => T($"Lv. {level}", $"Niv. {level}", $"St. {level}", $"Lv{level}");

    /// <summary>The same for the spearfishing grounds: "Lv. 65 - Spearfishing".</summary>
    public static string SpearfishingGroundDetail(int level)
        => $"{FishingHoleDetail(level)} - {T("Spearfishing", "Pêche au harpon", "Harpunenfischen", "刺突漁")}";
}
