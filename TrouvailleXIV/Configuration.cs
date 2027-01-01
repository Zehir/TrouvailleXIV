using System;
using Dalamud.Configuration;

namespace TrouvailleXIV;

/// <summary>How the main window lays out the items of a collection.</summary>
public enum CollectionView { Icons, Table, BySource }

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

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
