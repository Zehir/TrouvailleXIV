using System;
using System.Collections.Generic;
using Dalamud.Configuration;
using TrouvailleXIV.Collectables;

namespace TrouvailleXIV;

/// <summary>How the main window lays out the items of a collection.</summary>
public enum CollectionView { Icons, Table }

/// <summary>How a currency is shown in a price: its icon, its name, or the icon then the name.</summary>
public enum CurrencyDisplay { Icon, Name, Both }

/// <summary>
/// The filters of the main window, as they were last set, set again when the plugin loads. The
/// search is not among them. What the window keeps as its own types is kept here by number.
/// </summary>
[Serializable]
public class SavedFilters
{
    /// <summary>All, owned or missing, and what that is for the duties: the two go together.</summary>
    public int Show { get; set; }

    public int DutyShow { get; set; }

    /// <summary>Whether the zone the character is in is kept, whichever it is.</summary>
    public bool Here { get; set; }

    /// <summary>The zones kept, by name, in the language of the game.</summary>
    public List<string> Zones { get; set; } = [];

    public List<SourceType> Sources { get; set; } = [];

    /// <summary>The currencies kept, as the item of each.</summary>
    public List<uint> Currencies { get; set; } = [];

    public List<int> Expansions { get; set; } = [];

    public int Trade { get; set; }

    public string? CardType { get; set; }

    public int CardStars { get; set; }

    /// <summary>The sections the Type filter of a collection keeps, by their id.</summary>
    public Dictionary<CollectionKind, List<uint>> Types { get; set; } = [];

    /// <summary>The collections the Collection filter keeps, where every collection is listed as one.</summary>
    public List<CollectionKind> Collections { get; set; } = [];

    public bool ExcludePremium { get; set; }

    public bool ExcludeTimeLimited { get; set; }

    public bool ExcludeLegacy { get; set; }

    public bool ExcludeUnknown { get; set; }
}

/// <summary>The sort of a table: the column sorted on, by the name the window has of it, and the direction.</summary>
[Serializable]
public class SavedSort
{
    public string Key { get; set; } = string.Empty;

    public bool Ascending { get; set; } = true;
}

/// <summary>
/// A preset: what the window shows, kept under a name to be set again from the list of the top
/// bar. The collection and the section selected, the search, the filters and the sort of the table.
/// </summary>
[Serializable]
public class Preset
{
    public string Name { get; set; } = string.Empty;

    /// <summary>The collection selected, null for the overview.</summary>
    public CollectionKind? Selected { get; set; }

    /// <summary>The section of <see cref="Selected"/> the lists are narrowed to, by its id, null for the whole collection.</summary>
    public uint? SelectedSection { get; set; }

    public string Search { get; set; } = string.Empty;

    public SavedFilters Filters { get; set; } = new();

    /// <summary>The sort of the table of <see cref="Selected"/>, null for the overview and for a preset saved before the sort was kept: the sort is then left as it is.</summary>
    public SavedSort? Sort { get; set; }
}

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 0;

    /// <summary>The view last chosen in the main window, restored when the plugin loads.</summary>
    public CollectionView View { get; set; } = CollectionView.Icons;

    /// <summary>Whether the window used last is the minimal one: the one the command opens again.</summary>
    public bool Minimal { get; set; }

    /// <summary>The collection selected in the main window, null for the overview, selected again when the plugin loads.</summary>
    public CollectionKind? Selected { get; set; }

    /// <summary>The section of <see cref="Selected"/> the lists are narrowed to, by its id, null for the whole collection.</summary>
    public uint? SelectedSection { get; set; }

    /// <summary>The filters last set in the main window, set again when the plugin loads.</summary>
    public SavedFilters Filters { get; set; } = new();

    /// <summary>The presets saved from the top bar of the main window, in the order they were first saved in.</summary>
    public List<Preset> Presets { get; set; } = [];

    /// <summary>
    /// The sort of each table of the main window, by the name of the table: a collection has its
    /// own, and so has a collection shown whole with a Type column. A table not in it is sorted by number.
    /// </summary>
    public Dictionary<string, SavedSort> Sorts { get; set; } = [];

    /// <summary>How the currency of a price is shown. The icon alone gives the name when hovered.</summary>
    public CurrencyDisplay CurrencyDisplay { get; set; } = CurrencyDisplay.Both;

    /// <summary>The groups of collections folded in the sidebar of the main window.</summary>
    public HashSet<CollectionGroup> CollapsedGroups { get; set; } = [];

    /// <summary>The collections whose sections are unfolded in the sidebar of the main window: several can be at once.</summary>
    public HashSet<CollectionKind> UnfoldedCollections { get; set; } = [];

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
