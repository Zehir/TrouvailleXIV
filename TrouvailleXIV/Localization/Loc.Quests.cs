namespace TrouvailleXIV.Localization;

/// <summary>The texts of the quests collection. Same rules as Loc.Strings.cs.</summary>
public static partial class Loc
{
    /// <summary>The level a quest asks for, at the end of where it stands in the journal: "Lv. 14".</summary>
    /// <summary>The section of the quests the journal of the game does not file.</summary>
    public static string QuestsUnfiled => T("Not in the Journal", "Hors journal", "Nicht im Tagebuch", "ジャーナル対象外");

    // Table columns.

    /// <summary>Header of the column that lists what a quest asks for before it can be taken.</summary>
    public static string ColumnPrerequisites => T("Prerequisites", "Prérequis", "Voraussetzungen", "受注条件");

    /// <summary>Header the Contents column has for the quests: what completing a quest gives.</summary>
    public static string ColumnRewards => T("Rewards", "Récompenses", "Belohnungen", "報酬");

    /// <summary>Header of the column that lists the quests a quest opens.</summary>
    public static string ColumnOpens => T("Opens", "Ouvre", "Eröffnet", "開放");

    /// <summary>Before the quests a quest asks for, when any one of them does.</summary>
    public static string QuestAnyOf => T("One of:", "L'une de :", "Eine von:", "いずれか:");

    /// <summary>After a reward a quest gives only if it is the one chosen.</summary>
    public static string QuestRewardChoice => T("choice", "au choix", "zur Wahl", "選択");

    /// <summary>Last line of a list of the tooltip cut short.</summary>
    public static string QuestMore(int count) => T($"and {count} more", $"et {count} de plus", $"und {count} weitere", $"他{count}件");

    public static string QuestLevel(int level) => T($"Lv. {level}", $"Niv. {level}", $"St. {level}", $"Lv{level}");
}
