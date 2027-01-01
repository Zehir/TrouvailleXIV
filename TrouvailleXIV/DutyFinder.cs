using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace TrouvailleXIV;

/// <summary>
/// Opens the Duty Finder of the game on a duty, the way the game's own links to a duty do. The
/// game shows the duty only once the character has unlocked it.
/// </summary>
internal static unsafe class DutyFinder
{
    /// <param name="duty">The ContentFinderCondition row of the duty.</param>
    public static void Open(uint duty)
    {
        var agent = AgentContentsFinder.Instance();
        if (agent == null)
            return;

        agent->OpenRegularDuty(duty);
    }

    /// <summary>The row of the MainCommand sheet that is "V&amp;C Dungeon Finder" in the main menu.</summary>
    private const uint VariantFinderCommand = 94;

    /// <summary>
    /// Opens the V&amp;C Dungeon Finder, where the variant dungeons are entered from, as its entry of
    /// the main menu does: the game refuses on its own while the character has not unlocked it.
    /// The window opens on the dungeon it showed last: nothing known selects one.
    /// </summary>
    public static void OpenVariant()
    {
        var ui = UIModule.Instance();
        if (ui == null)
            return;

        ui->ExecuteMainCommand(VariantFinderCommand);
    }
}
