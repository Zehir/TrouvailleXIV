using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV;

/// <summary>
/// Teleports to an aetheryte, as the Teleport window of the game does: the plugin asks the game
/// itself, and needs no other plugin for it. The game is only asked when the teleport can go
/// through, as it says nothing of one it refuses.
/// </summary>
internal static unsafe class Teleporter
{
    /// <summary>The Action row of Teleport: what the game is asked whether the character can use now.</summary>
    private const uint TeleportAction = 5;

    /// <summary>
    /// Asks for a teleport to an aetheryte (Aetheryte row). Null when the game took the request,
    /// else why it was not made, in the interface language.
    /// </summary>
    public static string? TryTeleport(uint aetheryte)
    {
        var telepo = Telepo.Instance();
        var actions = ActionManager.Instance();
        if (telepo == null || actions == null || !Plugin.ClientState.IsLoggedIn)
            return Loc.TeleportUnavailable;

        // The game names why an action cannot be used by a row of its log messages: in combat, in a duty...
        var status = actions->GetActionStatus(ActionType.Action, TeleportAction);
        if (status != 0)
        {
            var reason = Plugin.DataManager.GetExcelSheet<LogMessage>().GetRowOrDefault(status)?.Text.ExtractText() ?? string.Empty;
            return reason.Length > 0 ? reason : Loc.TeleportUnavailable;
        }

        // Only the aetherytes of the Teleport window can be teleported to: the ones the character is attuned to.
        telepo->UpdateAetheryteList();
        var listed = false;
        foreach (var destination in telepo->TeleportList)
            listed |= destination.AetheryteId == aetheryte;

        if (!listed)
            return Loc.TeleportNotAttuned;

        return telepo->Teleport(aetheryte, 0) ? null : Loc.TeleportUnavailable;
    }
}
