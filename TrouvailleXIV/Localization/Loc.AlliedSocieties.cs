namespace TrouvailleXIV.Localization;

/// <summary>The texts only the allied societies need.</summary>
public static partial class Loc
{
    public static string ColumnCurrency => T("Currency", "Monnaie", "Währung", "通貨");

    public static string ColumnVendor => T("Vendor", "Vendeur", "Händler", "ショップ");

    /// <summary>The name of the rank the character has reached with the society.</summary>
    public static string ColumnRank => T("Rank", "Rang", "Rang", "ランク");

    /// <summary>The quests to complete on the way to the highest rank, rank by rank.</summary>
    public static string ColumnQuests => T("Quests", "Quêtes", "Aufträge", "クエスト");

    /// <summary>"Rank 4: Friendly": the rank a quest leads to, when its number is hovered.</summary>
    public static string RankNamed(int rank, string name) => name.Length == 0
        ? T($"Rank {rank}", $"Rang {rank}", $"Rang {rank}", $"ランク{rank}")
        : T($"Rank {rank}: {name}", $"Rang {rank} : {name}", $"Rang {rank}: {name}", $"ランク{rank}: {name}");

    /// <summary>"Quest: Hero's Day Off": the quest left to do to become an ally, after the name of the rank.</summary>
    public static string QuestToDo(string quest) => T($"Quest: {quest}", $"Quête : {quest}", $"Auftrag: {quest}", $"クエスト: {quest}");
}
