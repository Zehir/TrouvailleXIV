using System;
using Dalamud.Configuration;

namespace TrouvailleXIV;

/// <summary>How the main window lays out the items of a collection.</summary>
public enum CollectionView { Icons, Table, BySource }

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 0;

    /// <summary>The view last chosen in the main window, restored when the plugin loads.</summary>
    public CollectionView View { get; set; } = CollectionView.Icons;

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
