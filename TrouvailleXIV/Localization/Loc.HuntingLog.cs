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

    public static string TeleporterNeeded => T(
        "Teleporting needs the Teleporter plugin, installed and enabled.",
        "La téléportation demande le plugin Teleporter, installé et activé.",
        "Zum Teleportieren muss das Plugin Teleporter installiert und aktiviert sein.",
        "テレポにはTeleporterプラグインの導入と有効化が必要です。");
}
