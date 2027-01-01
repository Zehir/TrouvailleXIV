namespace TrouvailleXIV.Localization;

/// <summary>The texts of the quests collection. Same rules as Loc.Strings.cs.</summary>
public static partial class Loc
{
    /// <summary>The level a quest asks for, at the end of where it stands in the journal: "Lv. 14".</summary>
    /// <summary>The section of the quests the journal of the game does not file.</summary>
    public static string QuestsUnfiled => T("Not in the Journal", "Hors journal", "Nicht im Tagebuch", "ジャーナル対象外");

    public static string QuestLevel(int level) => T($"Lv. {level}", $"Niv. {level}", $"St. {level}", $"Lv{level}");
}
