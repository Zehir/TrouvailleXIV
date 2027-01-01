namespace TrouvailleXIV.Localization;

/// <summary>The texts only the aether currents need.</summary>
public static partial class Loc
{
    /// <summary>"Urqopacha - Field 3": a current found in the zone itself, numbered as the game's window has them.</summary>
    public static string AetherCurrentField(string zone, int number)
        => AetherCurrentName(zone, T($"Field {number}", $"Terrain {number}", $"Gebiet {number}", $"フィールド {number}"));

    /// <summary>"Urqopacha - Quest 2": a current a quest of the zone gives.</summary>
    public static string AetherCurrentQuest(string zone, int number)
        => AetherCurrentName(zone, T($"Quest {number}", $"Quête {number}", $"Auftrag {number}", $"クエスト {number}"));

    /// <summary>Where a current that no quest gives comes from: it is attuned to where it stands.</summary>
    public static string AetherCurrentInField => T("In the field", "Sur le terrain", "Im Gebiet", "フィールド");

    private static string AetherCurrentName(string zone, string current)
        => zone.Length == 0 ? current : $"{zone} - {current}";
}
