namespace TrouvailleXIV.Localization;

/// <summary>The texts only the sightseeing log needs.</summary>
public static partial class Loc
{
    /// <summary>"Central Thanalan - Emote: Lookout": where a vista is, and the emote to use there.</summary>
    public static string VistaDetail(string zone, string emote)
    {
        if (emote.Length == 0)
            return zone;

        var action = T($"Emote: {emote}", $"Emote : {emote}", $"Emote: {emote}", $"エモート: {emote}");
        return zone.Length == 0 ? action : $"{zone} - {action}";
    }
}
