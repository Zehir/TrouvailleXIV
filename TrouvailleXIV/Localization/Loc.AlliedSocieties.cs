namespace TrouvailleXIV.Localization;

/// <summary>The texts only the allied societies need.</summary>
public static partial class Loc
{
    public static string ColumnCurrency => T("Currency", "Monnaie", "Währung", "通貨");

    public static string ColumnVendor => T("Vendor", "Vendeur", "Händler", "ショップ");

    /// <summary>The name of the rank the character has reached with the society.</summary>
    public static string ColumnRank => T("Rank", "Rang", "Rang", "ランク");

    /// <summary>"Rank 4: Friendly": the rank a quest leads to, when its number is hovered.</summary>
    public static string RankNamed(int rank, string name) => name.Length == 0
        ? T($"Rank {rank}", $"Rang {rank}", $"Rang {rank}", $"ランク{rank}")
        : T($"Rank {rank}: {name}", $"Rang {rank} : {name}", $"Rang {rank}: {name}", $"ランク{rank}: {name}");

    /// <summary>Badge in the header of the allied societies: the daily quests the character can still accept today.</summary>
    public static string DailyQuestsLeft(int left, int total) => T(
        $"{left}/{total} quests left today",
        $"{left}/{total} quêtes restantes aujourd'hui",
        $"{left}/{total} Aufträge heute übrig",
        $"本日の残り受注数 {left}/{total}");

    /// <summary>Badge in the header of the custom deliveries: the deliveries the character can still make this week.</summary>
    public static string WeeklyDeliveriesLeft(int left, int total) => T(
        $"{left}/{total} deliveries left this week",
        $"{left}/{total} livraisons restantes cette semaine",
        $"{left}/{total} Lieferungen diese Woche übrig",
        $"今週の残り納品数 {left}/{total}");

    /// <summary>
    /// Column of the allied societies and of the custom deliveries: what the entry still allows
    /// before the next reset, the daily quests of a society or the deliveries to a client.
    /// </summary>
    public static string ColumnQuota => T("Allowance", "Quota", "Kontingent", "残り回数");

    public static string ColumnDailyQuestsHint => T(
        "Daily quests this society still gives today",
        "Quêtes que ce peuple propose encore aujourd'hui",
        "Aufträge, die dieser Stamm heute noch vergibt",
        "本日この友好部族から受注できる残り回数");

    public static string ColumnDeliveriesHint => T(
        "Deliveries this client still takes this week",
        "Livraisons que ce client accepte encore cette semaine",
        "Lieferungen, die dieser Kunde diese Woche noch annimmt",
        "今週このお得意様に納品できる残り回数");

    /// <summary>"Quest: Hero's Day Off": the quest left to do to become an ally, after the name of the rank.</summary>
    public static string QuestToDo(string quest) => T($"Quest: {quest}", $"Quête : {quest}", $"Auftrag: {quest}", $"クエスト: {quest}");
}
