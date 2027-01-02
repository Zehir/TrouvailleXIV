namespace TrouvailleXIV.Localization;

/// <summary>The texts of the titles collection. Same rules as Loc.Strings.cs.</summary>
public static partial class Loc
{
    /// <summary>The type of a title the game writes before the name of the character.</summary>
    public static string TitlePrefix => T("Prefix", "Préfixe", "Präfix", "名前の前");

    /// <summary>The type of a title the game writes after the name of the character.</summary>
    public static string TitleSuffix => T("Suffix", "Suffixe", "Suffix", "名前の後");

    /// <summary>
    /// Under the button that stands for the count of the titles until the game client holds the
    /// titles obtained or the achievements earned: what opening the Achievements window changes.
    /// </summary>
    public static string TitlesNotLoadedHint => T(
        "The game only sends the titles obtained once its Achievements window, or the Titles list of its Character window, has been opened.\nUntil then, none is shown as owned.",
        "Le jeu n'envoie les titres obtenus qu'une fois sa fenêtre des hauts faits, ou la liste des titres de sa fenêtre du personnage, ouverte.\nD'ici là, aucun n'est affiché comme obtenu.",
        "Das Spiel sendet die erhaltenen Titel erst, wenn sein Errungenschaften-Fenster oder die Titelliste seines Charakter-Fensters geöffnet wurde.\nBis dahin wird keiner als erhalten angezeigt.",
        "ゲームはアチーブメントのウィンドウ、またはマイキャラクターの称号リストを開くまで取得した称号を送信しません。\nそれまでは、すべて未取得として表示されます。");
}
