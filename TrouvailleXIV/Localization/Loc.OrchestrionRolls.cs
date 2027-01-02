namespace TrouvailleXIV.Localization;

/// <summary>The texts only the orchestrion rolls need.</summary>
public static partial class Loc
{
    /// <summary>Column header: how long the music of the roll lasts, after the button that plays it.</summary>
    public static string ColumnDuration => T("Duration", "Durée", "Dauer", "再生時間");

    public static string PlayRoll => T("Play", "Écouter", "Abspielen", "再生");

    public static string StopRoll => T("Stop", "Arrêter", "Stoppen", "停止");

    /// <summary>In the player of the header, while no roll plays.</summary>
    public static string NothingPlaying => T("Nothing playing", "Aucune lecture", "Keine Wiedergabe", "再生していません");

    /// <summary>In the player of the header, when the name hovered is the music the game itself is playing.</summary>
    public static string GameMusic(string title) => T(
        $"Music of the game: {title}",
        $"Musique du jeu : {title}",
        $"Musik des Spiels: {title}",
        $"ゲームのBGM：{title}");

    /// <summary>In the player of the header: what a click on the name of the music does.</summary>
    public static string ShowInList => T("Click to show it in the list", "Cliquer pour l'afficher dans la liste", "Klicken, um es in der Liste anzuzeigen", "クリックでリストに表示");

    /// <summary>Why a roll cannot be played: the game plays one where the character stands.</summary>
    public static string PlayNeedsCharacter => T(
        "Log in with a character to play a roll",
        "Connectez-vous avec un personnage pour écouter un rouleau",
        "Melde dich mit einem Charakter an, um eine Notenrolle abzuspielen",
        "キャラクターでログインすると再生できます");

    /// <summary>A length of music: "3:25".</summary>
    public static string Duration(int seconds) => $"{seconds / 60}:{seconds % 60:00}";
}
