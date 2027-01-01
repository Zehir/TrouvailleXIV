namespace TrouvailleXIV.Localization;

/// <summary>The texts of the duties collection. Same rules as Loc.Strings.cs.</summary>
public static partial class Loc
{
    /// <summary>Where a duty stands: "Dungeons - Lv. 24", with the content type as the game names it.</summary>
    public static string DutyDetail(string contentType, int level) => T(
        $"{contentType} - Lv. {level}",
        $"{contentType} - Niv. {level}",
        $"{contentType} - St. {level}",
        $"{contentType} - Lv{level}");

    // The three states of a duty.

    public static string DutyCompleted => T("Completed", "Terminée", "Abgeschlossen", "攻略済み");

    public static string DutyUnlocked => T("Unlocked", "Débloquée", "Freigeschaltet", "解放済み");

    public static string DutyLocked => T("Locked", "Verrouillée", "Gesperrt", "未解放");

    /// <summary>Badge in the header of the collection: how many duties can be entered.</summary>
    public static string DutiesUnlockedCount(int unlocked, int total) => T(
        $"{unlocked}/{total} unlocked",
        $"{unlocked}/{total} débloquées",
        $"{unlocked}/{total} freigeschaltet",
        $"{unlocked}/{total} 解放済み");

    // Table columns.

    public static string ColumnDutyState => T("State", "État", "Status", "状態");

    public static string ColumnDutyLoot => T("Collectables", "Butin de collection", "Sammelobjekte", "コレクション");

    /// <summary>Heading of the tooltip's list of what a duty holds for the other collections.</summary>
    public static string DutyLoot(int owned, int total) => T(
        $"Collectables inside: {owned} / {total}",
        $"Butin de collection : {owned} / {total}",
        $"Sammelobjekte: {owned} / {total}",
        $"コレクション: {owned} / {total}");
}
