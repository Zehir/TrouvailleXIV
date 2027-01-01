using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;

namespace TrouvailleXIV;

/// <summary>
/// Teleports through the Teleporter plugin (https://github.com/pohky/TeleporterPlugin), which
/// checks that the character can teleport and says why when it cannot.
/// </summary>
internal static class Teleporter
{
    private static ICallGateSubscriber<uint, byte, bool>? teleport;

    /// <summary>Asks for a teleport to an aetheryte. False when the Teleporter plugin is not there to take the request.</summary>
    public static bool TryTeleport(uint aetheryte)
    {
        try
        {
            teleport ??= Plugin.PluginInterface.GetIpcSubscriber<uint, byte, bool>("Teleport");
            teleport.InvokeFunc(aetheryte, 0);
            return true;
        }
        catch (IpcError)
        {
            return false;
        }
    }
}
