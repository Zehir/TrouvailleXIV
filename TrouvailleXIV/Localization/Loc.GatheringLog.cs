namespace TrouvailleXIV.Localization;

/// <summary>The texts only the gathering log needs.</summary>
public static partial class Loc
{
    /// <summary>"Lv. 50", or "Lv. 50 (2 stars)" for the items above the level cap of their time.</summary>
    public static string GatheringLevel(int level, int stars)
    {
        var text = T($"Lv. {level}", $"Niv. {level}", $"St. {level}", $"Lv{level}");
        return stars > 0 ? $"{text} ({Stars(stars)})" : text;
    }
}
