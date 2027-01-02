namespace TrouvailleXIV.Localization;

/// <summary>The texts of the duties collection. Same rules as Loc.Strings.cs.</summary>
public static partial class Loc
{
    // The four states of a duty.

    /// <summary>Cleared, and every collectable it holds is owned.</summary>
    public static string DutyCompleted => T("Completed", "Complétée", "Komplett", "コンプリート");

    /// <summary>Done once, whatever is left to collect in it.</summary>
    public static string DutyCleared => T("Cleared", "Conquise", "Abgeschlossen", "攻略済み");

    public static string DutyUnlocked => T("Unlocked", "Débloquée", "Freigeschaltet", "解放済み");

    public static string DutyLocked => T("Locked", "Verrouillée", "Gesperrt", "未解放");

    // Badges in the header of the collection, the legend of its bar: each count holds the one before.

    /// <summary>How many duties are cleared with everything they hold owned.</summary>
    public static string DutiesCompletedCount(int completed, int total) => T(
        $"{completed}/{total} completed",
        $"{completed}/{total} complétées",
        $"{completed}/{total} komplett",
        $"{completed}/{total} コンプリート");

    /// <summary>How many duties are cleared, completed or not.</summary>
    public static string DutiesClearedCount(int cleared, int total) => T(
        $"{cleared}/{total} cleared",
        $"{cleared}/{total} conquises",
        $"{cleared}/{total} abgeschlossen",
        $"{cleared}/{total} 攻略済み");

    /// <summary>How many duties can be entered, cleared or not.</summary>
    public static string DutiesUnlockedCount(int unlocked, int total) => T(
        $"{unlocked}/{total} unlocked",
        $"{unlocked}/{total} débloquées",
        $"{unlocked}/{total} freigeschaltet",
        $"{unlocked}/{total} 解放済み");

    // Choices of the pill that narrows the lists to a state, when the duties are the collection shown.

    public static string ShowDutiesAll => T("All", "Toutes", "Alle", "すべて");

    public static string ShowDutiesCompleted => T("Completed", "Complétées", "Komplett", "コンプリート");

    /// <summary>Cleared, completed or not.</summary>
    public static string ShowDutiesCleared => T("Cleared", "Conquises", "Abgeschlossen", "攻略済み");

    /// <summary>Those that can be entered and are not cleared.</summary>
    public static string ShowDutiesUnlocked => T("Unlocked", "Débloquées", "Freigeschaltet", "解放済み");

    /// <summary>Those that cannot be entered yet.</summary>
    public static string ShowDutiesLocked => T("Locked", "Verrouillées", "Gesperrt", "未解放");

    // Counts of the sidebar under each of those choices.

    public static string CountDutiesCompleted(int count) => T($"{count} completed", $"{count} complétées", $"{count} komplett", $"コンプリート {count}");

    public static string CountDutiesCleared(int count) => T($"{count} cleared", $"{count} conquises", $"{count} abgeschlossen", $"攻略済み {count}");

    public static string CountDutiesUnlocked(int count) => T($"{count} unlocked", $"{count} débloquées", $"{count} freigeschaltet", $"解放済み {count}");

    public static string CountDutiesLocked(int count) => T($"{count} locked", $"{count} verrouillées", $"{count} gesperrt", $"未解放 {count}");

    // Table columns.

    public static string ColumnLevel => T("Level", "Niveau", "Stufe", "レベル");

    public static string ColumnDutyState => T("State", "État", "Status", "状態");

    public static string ColumnDutyLoot => T("Collectables", "Butin de collection", "Sammelobjekte", "コレクション");

    /// <summary>Header of the column that lists what a coffer holds.</summary>
    public static string ColumnContents => T("Contents", "Contenu", "Inhalt", "内容");

    /// <summary>Heading of the tooltip's list of what a duty holds for the other collections.</summary>
    public static string DutyLoot(int owned, int total) => T(
        $"Collectables inside: {owned} / {total}",
        $"Butin de collection : {owned} / {total}",
        $"Sammelobjekte: {owned} / {total}",
        $"コレクション: {owned} / {total}");
}
