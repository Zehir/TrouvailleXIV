namespace TrouvailleXIV.Localization;

/// <summary>The texts only the allied societies need.</summary>
public static partial class Loc
{
    public static string ColumnCurrency => T("Currency", "Monnaie", "Währung", "通貨");

    public static string ColumnVendor => T("Vendor", "Vendeur", "Händler", "ショップ");

    /// <summary>"Quest: Hero's Day Off": the quest left to do to become an ally, after the name of the rank.</summary>
    public static string QuestToDo(string quest) => T($"Quest: {quest}", $"Quête : {quest}", $"Auftrag: {quest}", $"クエスト: {quest}");
}
