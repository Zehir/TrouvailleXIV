using System.Linq;

namespace TrouvailleXIV;

/// <summary>
/// Opens the window Allagan Tools (https://github.com/Critical-Impact/InventoryTools) has on an
/// item: where it is held, what it is made of, where it comes from. The plugin gives no IPC for
/// it: the window is asked for through its own command, as the player would type it.
/// </summary>
internal static class AllaganTools
{
    /// <summary>The name Dalamud knows the plugin by, which is not the one it shows.</summary>
    private const string InternalName = "InventoryTools";

    /// <summary>Whether the plugin is there to take the request: installed, and loaded.</summary>
    public static bool Available
        => Plugin.PluginInterface.InstalledPlugins.Any(plugin => plugin.IsLoaded && plugin.InternalName == InternalName);

    /// <summary>Opens the window of the item. False when the plugin did not take the command.</summary>
    public static bool Open(uint itemId)
        => Plugin.CommandManager.ProcessCommand($"/moreinfo {itemId}");
}
