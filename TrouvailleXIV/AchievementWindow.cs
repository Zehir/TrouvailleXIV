using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace TrouvailleXIV;

/// <summary>
/// Opens the Achievements window of the game, which is what makes the game client ask the server
/// for the achievements the character has earned: the client does not hold them before.
/// </summary>
internal static unsafe class AchievementWindow
{
    /// <summary>The row of the MainCommand sheet that is "Achievements" in the main menu.</summary>
    private const uint AchievementsCommand = 6;

    /// <summary>Whether the game client holds the achievements the character has earned.</summary>
    public static bool Loaded => Plugin.UnlockState.IsAchievementListLoaded;

    /// <summary>
    /// Whether the game client holds what tells the titles obtained: the titles themselves, once
    /// the list of the titles of the Character window has been opened, or the achievements earned.
    /// </summary>
    public static bool TitlesLoaded => Plugin.UnlockState.IsTitleListLoaded || Loaded;

    /// <summary>Opens the window as its entry of the main menu does.</summary>
    public static void Open()
    {
        var ui = UIModule.Instance();
        if (ui == null)
            return;

        ui->ExecuteMainCommand(AchievementsCommand);
    }

    /// <summary>Opens the window on an achievement, the way the game's own links to an achievement do.</summary>
    /// <param name="achievement">The Achievement row.</param>
    public static void Open(uint achievement)
    {
        var agent = AgentAchievement.Instance();
        if (agent == null)
            return;

        agent->OpenById(achievement);
    }
}
