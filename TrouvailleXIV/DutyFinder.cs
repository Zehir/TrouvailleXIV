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
}
