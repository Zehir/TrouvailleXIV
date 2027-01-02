using System.Linq;
using TrouvailleXIV.Collectables;

namespace TrouvailleXIV;

/// <summary>
/// Sends the player to gather an item with GatherBuddy (https://github.com/Ottermandias/GatherBuddy):
/// it marks the nearest node or fishing hole on the map, teleports to the nearest aetheryte and
/// puts the gear of the class on. The plugin has no window on one item, and no IPC that gathers:
/// it is asked through its own commands, as the player would type them.
/// </summary>
internal static class GatherBuddy
{
    /// <summary>The name Dalamud knows the plugin by.</summary>
    private const string InternalName = "GatherBuddy";

    /// <summary>Whether the plugin is there to take the request: installed, and loaded.</summary>
    public static bool Available
        => Plugin.PluginInterface.InstalledPlugins.Any(plugin => plugin.IsLoaded && plugin.InternalName == InternalName);

    /// <summary>
    /// Whether the entry is an item to gather: one of the gathering log, or a fish of the guide.
    /// Those of the fishing log are holes and grounds, which GatherBuddy does not take.
    /// </summary>
    public static bool CanGather(Collectable entry)
        => entry.Kind is CollectionKind.GatheringLog or CollectionKind.FishGuide;

    /// <summary>
    /// Asks for the item of the entry. The commands take a name and no id: the entry is named
    /// as its item is, in the language of the client, which is the one GatherBuddy looks in
    /// first. False when the plugin did not take the command.
    /// </summary>
    public static bool Gather(Collectable entry)
        => Plugin.CommandManager.ProcessCommand($"{(entry.Kind == CollectionKind.FishGuide ? "/gatherfish" : "/gather")} {entry.Name}");
}
