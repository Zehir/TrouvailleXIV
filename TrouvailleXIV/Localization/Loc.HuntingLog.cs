namespace TrouvailleXIV.Localization;

/// <summary>The texts only the hunting log needs.</summary>
public static partial class Loc
{
    /// <summary>The column of the entry of the log a monster belongs to: "Gladiator 01".</summary>
    public static string ColumnLogEntry => T("Entry", "Entrée", "Eintrag", "項目");

    /// <summary>The column of the place a monster is found at: its zone, then the place inside it.</summary>
    public static string ColumnLocation => T("Location", "Emplacement", "Ort", "場所");

    // Teleporting to the aetheryte closest to a monster.

    public static string TeleportTo(string aetheryte) => T(
        $"Teleport to {aetheryte}",
        $"Se téléporter : {aetheryte}",
        $"Teleport: {aetheryte}",
        $"{aetheryte}へテレポ");

    /// <summary>Why a teleport was not made, when the game gives no reason of its own.</summary>
    public static string TeleportUnavailable => T(
        "Unable to teleport right now.",
        "Téléportation impossible pour le moment.",
        "Teleportieren ist im Moment nicht möglich.",
        "現在はテレポできません。");

    /// <summary>Why a teleport was not made: the Teleport window does not list the aetheryte.</summary>
    public static string TeleportNotAttuned => T(
        "You are not attuned to this aetheryte.",
        "Vous n'êtes pas lié à cette éthérite.",
        "Du bist nicht mit diesem Ätheryten verbunden.",
        "このエーテライトとは交感していません。");
}
