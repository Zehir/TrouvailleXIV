using System;
using System.Collections.Generic;
using Dalamud.Configuration;
using TrouvailleXIV.Collectables;

namespace TrouvailleXIV;

/// <summary>How the main window lays out the items of a collection.</summary>
public enum CollectionView { Icons, Table }

/// <summary>How a currency is shown in a price: its icon, its name, or the icon then the name.</summary>
public enum CurrencyDisplay { Icon, Name, Both }

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 0;

    /// <summary>The view last chosen in the main window, restored when the plugin loads.</summary>
    public CollectionView View { get; set; } = CollectionView.Icons;

    /// <summary>How the currency of a price is shown. The icon alone gives the name when hovered.</summary>
    public CurrencyDisplay CurrencyDisplay { get; set; } = CurrencyDisplay.Both;

    /// <summary>The groups of collections folded in the sidebar of the main window.</summary>
    public HashSet<CollectionGroup> CollapsedGroups { get; set; } = [];

    /// <summary>The collections whose sections are unfolded in the sidebar of the main window: several can be at once.</summary>
    public HashSet<CollectionKind> UnfoldedCollections { get; set; } = [];

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
