using System.Globalization;

namespace TrouvailleXIV.Localization;

/// <summary>The texts of the achievements collection. Same rules as Loc.Strings.cs.</summary>
public static partial class Loc
{
    /// <summary>Header of the column of the achievement points an achievement is worth.</summary>
    public static string ColumnPoints => T("Points", "Points", "Punkte", "ポイント");

    /// <summary>In the tooltip of an achievement: the points it is worth.</summary>
    public static string AchievementPoints(int points) => T($"{points} points", $"{points} points", $"{points} Punkte", $"{points}ポイント");

    /// <summary>In the header of the collection: the achievement points earned, out of those of the achievements counted.</summary>
    public static string AchievementPointsCount(int earned, int total)
    {
        var (have, all) = (earned.ToString("N0", CultureInfo.InvariantCulture), total.ToString("N0", CultureInfo.InvariantCulture));
        return T($"{have}/{all} points", $"{have}/{all} points", $"{have}/{all} Punkte", $"{have}/{all} ポイント");
    }

    /// <summary>A title an achievement gives, among its rewards.</summary>
    public static string AchievementTitle(string title) => T($"Title: {title}", $"Titre : {title}", $"Titel: {title}", $"称号: {title}");

    /// <summary>In the tooltip, the state of an achievement that is not earned.</summary>
    public static string NotCompleted => T("Not completed", "Non terminé", "Nicht abgeschlossen", "未達成");

    /// <summary>
    /// In the header of the collection, in place of the count, until the game client holds the
    /// achievements earned: a button that opens the Achievements window of the game.
    /// </summary>
    public static string AchievementsNotLoaded => T(
        "Not read yet: open the Achievements window",
        "Pas encore lus : ouvrir la fenêtre des hauts faits",
        "Noch nicht gelesen: Errungenschaften öffnen",
        "未取得: アチーブメントを開く");

    public static string AchievementsNotLoadedHint => T(
        "The game only sends the achievements earned once its Achievements window has been opened.\nUntil then, none is shown as completed.",
        "Le jeu n'envoie les hauts faits accomplis qu'une fois sa fenêtre des hauts faits ouverte.\nD'ici là, aucun n'est affiché comme terminé.",
        "Das Spiel sendet die erlangten Errungenschaften erst, wenn sein Errungenschaften-Fenster geöffnet wurde.\nBis dahin wird keine als abgeschlossen angezeigt.",
        "ゲームはアチーブメントのウィンドウを開くまで達成状況を送信しません。\nそれまでは、すべて未達成として表示されます。");

    /// <summary>Opens the Achievements window of the game on the achievement.</summary>
    public static string OpenInAchievements => T("Open in the Achievements window", "Ouvrir dans les hauts faits", "In den Errungenschaften öffnen", "アチーブメントで開く");
}
