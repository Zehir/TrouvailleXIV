using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Game.Config;
using Dalamud.Game.Text.Evaluator;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using TrouvailleXIV.Collectables;
using TrouvailleXIV.Localization;
using TrouvailleXIV.UI;

namespace TrouvailleXIV.Windows;

/// <summary>
/// The collection browser: a top bar with search and filters that apply everywhere,
/// a sidebar with progress per collection, an overview, and three views per collection.
/// </summary>
public sealed class MainWindow : Window
{
    private enum Show { All, Owned, Missing }

    /// <summary>
    /// What Show becomes for the duties, in their words: Cleared is Owned and holds Completed,
    /// Unlocked and Locked are the two halves of Missing.
    /// </summary>
    private enum DutyShow { All, Completed, Cleared, Unlocked, Locked }

    private enum Trade { Any, Tradeable, Untradeable }

    private enum SortKey { Name, Owned, CardType, CardStars, LogEntry, Patch, Source, Tradeable, Where, DutyLoot, Contents, Prerequisites, Opens, Location, Progress, Currency, Vendor, Rank, Allowance, Level, Points, Duration, Availability, Id }

    /// <summary>What the lists show for one collection, under the current search and filters.</summary>
    private sealed class Slice
    {
        /// <summary>Items passing every filter except Owned/Missing: progress is measured on these.</summary>
        public int Total;
        public int Owned;

        /// <summary>Duties only: those of the total the character can enter, cleared or not.</summary>
        public int Unlocked;

        /// <summary>Duties only: those cleared whose loot is all owned.</summary>
        public int Completed;

        /// <summary>
        /// Duties only, null for the others: the parts of the one bar of the duties, each a share that holds the
        /// one before: completed, cleared, unlocked.
        /// </summary>
        public (float Fraction, Vector4 Color)[]? DutyParts;

        /// <summary>Achievements only: the achievement points of the total, and those of them that are earned.</summary>
        public int Points;
        public int PointsEarned;

        /// <summary>Counts the achievement points of the slice.</summary>
        public void CountPoints(List<Collectable> scope)
        {
            Points = scope.Sum(c => c.Points);
            PointsEarned = scope.Where(c => c.Owned).Sum(c => c.Points);
        }

        /// <summary>Counts the states of the duties of the slice, and makes the parts of their bar.</summary>
        public void CountDuties(List<Collectable> scope)
        {
            Unlocked = Math.Max(Owned, scope.Count(c => c.DutyUnlocked));
            Completed = scope.Count(DutyCompleted);
            DutyParts =
            [
                (Fraction(Completed, Total), Theme.Accent),
                (Fraction(Owned, Total), Theme.Good),
                (Fraction(Unlocked, Total), Theme.Secondary),
            ];
        }

        /// <summary>Items passing every filter, in the order of the collection: what the grid shows, and what is counted as shown.</summary>
        public List<Collectable> Visible = [];

        /// <summary>
        /// The rows of the table, in display order: each of those items under each of its sources
        /// that passes the filters, so an item with several sources has several rows.
        /// </summary>
        public List<Collectable> Rows { get; private set; } = [];

        /// <summary>
        /// For each row, the number of the run of rows of one item it is in, counted from the top:
        /// the rows of an item that follow each other are striped as one.
        /// </summary>
        public List<int> Runs { get; private set; } = [];

        public void SetRows(List<Collectable> rows)
        {
            Rows = rows;
            Runs = new List<int>(rows.Count);
            var run = -1;
            for (var i = 0; i < rows.Count; i++)
            {
                if (i == 0 || rows[i].Entry != rows[i - 1].Entry)
                    run++;
                Runs.Add(run);
            }
        }
    }

    private static readonly TimeSpan OwnedRefreshInterval = TimeSpan.FromSeconds(2);
    private static readonly Vector4 MissingTint = new(0.30f, 0.30f, 0.30f, 1f);
    private static readonly Vector4 LockedTint = new(0.16f, 0.16f, 0.16f, 1f);

    private const uint OverviewIcon = 85;

    /// <summary>The icon of the collection that holds every other one.</summary>
    private const uint AllIcon = 3;

    /// <summary>Main menu icons of the game, for the collections that have an entry there.</summary>
    private static readonly Dictionary<CollectionKind, uint> MenuIcons = new()
    {
        [CollectionKind.Mounts] = 58,
        [CollectionKind.Minions] = 59,
        [CollectionKind.TripleTriadCards] = 62, // Gold Saucer
        [CollectionKind.Emotes] = 9,
        [CollectionKind.OrchestrionRolls] = 67,
        [CollectionKind.FashionAccessories] = 86,
        [CollectionKind.Glasses] = 92,
        [CollectionKind.Bardings] = 49, // Companion
        [CollectionKind.FramerKits] = 88, // Portraits
        [CollectionKind.SightseeingLog] = 61,
        [CollectionKind.CraftingLog] = 22,
        [CollectionKind.GatheringLog] = 23,
        [CollectionKind.FishingLog] = 24,
        [CollectionKind.FishGuide] = 50,
        [CollectionKind.HuntingLog] = 21,
        [CollectionKind.BeastmasterBestiary] = 96,
        [CollectionKind.Duties] = 46, // Duty Finder
        [CollectionKind.BlueMagic] = 78,
        [CollectionKind.AetherCurrents] = 64,
        [CollectionKind.Quests] = 5, // Journal
        [CollectionKind.VariantDungeonRecords] = 91, // V&C Dungeon Finder
        [CollectionKind.Achievements] = 6,
        [CollectionKind.All] = AllIcon,
    };

    // Static, as the pieces shared by the views are: there is one window.
    private static Configuration configuration = null!;
    private readonly Task<CollectableCatalog> loading;
    private readonly Dictionary<CollectionKind, uint> kindIcons = [];
    private float gameUiScale = 1f;
    private readonly Dictionary<CollectionKind, Slice> slices = [];

    /// <summary>
    /// What the lists show for <see cref="CollectionKind.All"/>: the entries of every collection,
    /// one after the other in the order of the sidebar. Apart from <see cref="slices"/>, whose
    /// counts are added up: its entries are already counted there.
    /// </summary>
    private Slice allSlice = new();

    /// <summary>Where each collection comes in the sidebar: the order of the entries of <see cref="CollectionKind.All"/>.</summary>
    private readonly Dictionary<CollectionKind, int> kindRanks = [];

    /// <summary>The sections of the kinds the game cuts in several, and what the lists show for each.</summary>
    private readonly Dictionary<CollectionKind, IReadOnlyList<CollectionSection>> sectionsByKind = [];
    private readonly Dictionary<CollectionSection, Slice> sectionSlices = [];

    // The kinds whose table has a Patch or a Tradeable column: those where it would not be empty on every row.
    private IReadOnlySet<CollectionKind> kindsWithTradeable = new HashSet<CollectionKind>();

    // The kinds whose entries have places: their table has a Location column, and their rows are two lines high.
    private IReadOnlySet<CollectionKind> kindsWithPlaces = new HashSet<CollectionKind>();

    // The kinds with entries earned little by little: their table has a Progress column.
    private IReadOnlySet<CollectionKind> kindsWithProgress = new HashSet<CollectionKind>();

    // The kinds whose entries earn a currency of their own, and those with vendors: a column each.
    private IReadOnlySet<CollectionKind> kindsWithCurrency = new HashSet<CollectionKind>();
    private IReadOnlySet<CollectionKind> kindsWithVendors = new HashSet<CollectionKind>();
    private IReadOnlySet<CollectionKind> kindsWithSources = new HashSet<CollectionKind>();
    private IReadOnlyList<CollectionKind> kinds = [];

    /// <summary>The kinds shown, filed under their group: the tree of the sidebar and of the overview.</summary>
    private IReadOnlyList<(CollectionGroup Group, List<CollectionKind> Kinds)> groups = [];
    private IDisposable? themeScope;
    private DateTime nextOwnedRefresh = DateTime.MinValue;
    private bool dirty = true;

    /// <summary>The <see cref="OrchestrionDurations.Revision"/> the rows were last sorted with.</summary>
    private int durationsSorted;

    // What GatherBuddy last said when the rows were sorted on the availability, and when that was.
    private int availabilitySorted;
    private long availabilitySortedAt;

    // The item whose row was under the mouse on the last frame: its other rows are lit with it.
    private Collectable? hoveredEntry;

    // The item whose context menu is open, and whether it was asked for on this frame.
    private Collectable? contextItem;
    private bool openContextMenu;

    // Navigation.
    private CollectionKind? selected;

    /// <summary>The section of the selected collection the lists are narrowed to, null for the whole collection.</summary>
    private CollectionSection? selectedSection;

    private CollectionView view;
    private SortKey sortKey = SortKey.Id;
    private bool sortAscending = true;

    // Search and filters. They apply to every list in the window.
    private string search = string.Empty;
    private Show show = Show.All;

    /// <summary>What the duties are narrowed to. Each of the two is set with the other: see <see cref="SetShow"/>.</summary>
    private DutyShow dutyShow = DutyShow.All;

    /// <summary>The zones kept, by name, as <see cref="Collectable.Zones"/> names them. Empty: all of them.</summary>
    private readonly HashSet<string> zones = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the zone the character is in is kept too, whichever it is: it follows the character.</summary>
    private bool here;

    // Where the character is: the zone (TerritoryType row, 0 when logged out) and its name, the
    // instance once in a duty.
    private uint hereTerritory;
    private string hereZone = string.Empty;

    /// <summary>The groups of the Zone filter whose zones are unfolded, by name.</summary>
    private readonly HashSet<string> unfoldedZoneGroups = [];

    /// <summary>The sources kept. Empty: all of them.</summary>
    private readonly HashSet<SourceType> sources = [];
    /// <summary>
    /// The currencies kept, as the item of each (<see cref="Price.ItemId"/>). Empty: all of them.
    /// Only the currencies of the sources kept can be in it: see <see cref="DrawCurrencyFilter"/>.
    /// </summary>
    private readonly HashSet<uint> currencies = [];
    private Trade trade = Trade.Any;
    /// <summary>The expansions kept, numbered as <see cref="Collectable.Expansion"/>. Empty: all of them.</summary>
    private readonly HashSet<int> expansions = [];
    private string? cardType;

    /// <summary>
    /// The collections whose sections are the types of their entries: how a fish is caught, which
    /// class gathers an item. The whole collection has a Type column and a Type filter.
    /// </summary>
    private static readonly CollectionKind[] TypedKinds = [CollectionKind.FishGuide, CollectionKind.GatheringLog];

    /// <summary>The sections each of those collections, shown whole, is narrowed to by its Type filter. Empty: all of them.</summary>
    private readonly Dictionary<CollectionKind, HashSet<CollectionSection>> typesKept = TypedKinds.ToDictionary(k => k, _ => new HashSet<CollectionSection>());

    /// <summary>
    /// The collections kept where every collection is listed as one (<see cref="CollectionKind.All"/>).
    /// Empty: all of them. It narrows that list alone: each collection keeps what it holds.
    /// </summary>
    private readonly HashSet<CollectionKind> kindsKept = [];

    /// <summary>The collections shown, in the order of the sidebar: the order of the entries of every collection as one.</summary>
    private IReadOnlyList<CollectionKind> orderedKinds = [];
    private int cardStars;
    private bool excludePremium;
    private bool excludeTimeLimited;
    private bool excludeLegacy;
    private bool excludeUnknown;

    public MainWindow(Plugin plugin) : base("TrouvailleXIV##Main")
    {
        configuration = plugin.Configuration;
        view = Enum.IsDefined(configuration.View) ? configuration.View : CollectionView.Icons;

        // The minimal window, which takes the place of this one.
        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.CompressAlt,
            IconOffset = new Vector2(2, 1),
            Click = _ => plugin.ShowMinimalUi(),
            ShowTooltip = () => ImGui.SetTooltip(Loc.ViewMinimal),
        });

        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.Cog,
            IconOffset = new Vector2(2, 1),
            Click = _ => plugin.ToggleConfigUi(),
            ShowTooltip = () => ImGui.SetTooltip(Loc.Settings),
        });

        Size = new Vector2(940, 620);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(560, 380),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };

        // Reading the sheets takes a moment: keep it off the draw thread.
        loading = Task.Run(() => CollectableCatalog.Load(Plugin.DataManager, Plugin.Log));
    }

    private static float Scale => ImGuiHelpers.GlobalScale;

    /// <summary>Scale of the icons: they follow the UI resolution of the game when it is larger than Dalamud's.</summary>
    private float IconScale => Math.Max(Scale, gameUiScale);

    private string[]? showLabels;
    private string[]? dutyShowLabels;

    private int ExcludeCount => (excludePremium ? 1 : 0) + (excludeTimeLimited ? 1 : 0) + (excludeLegacy ? 1 : 0) + (excludeUnknown ? 1 : 0);

    private bool HasActiveFilters
        => search.Length > 0 || show != Show.All || here || zones.Count > 0 || sources.Count > 0 || currencies.Count > 0 || expansions.Count > 0 || trade != Trade.Any || cardType != null || typesKept.Values.Any(t => t.Count > 0) || kindsKept.Count > 0 || cardStars != 0 || ExcludeCount > 0;

    public override void PreDraw() => themeScope = Theme.Push();

    public override void PostDraw()
    {
        themeScope?.Dispose();
        themeScope = null;
    }

    public override void Draw()
    {
        using var content = Theme.PushContent();
        if (Prepare() is not { } catalog)
            return;

        DrawTopBar(catalog);
        Theme.Rule();

        // The sidebar sits on a panel of its own, with a tighter padding than the window.
        var sidebar = SidebarEntries();
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.Panel);
        ImGui.PushStyleColor(ImGuiCol.Border, Theme.LineSoft);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Theme.Px(6, 6));
        var sidebarShown = ImGui.BeginChild("##sidebar", new Vector2(SidebarWidth(sidebar), 0), true);
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(2);
        if (sidebarShown)
            DrawSidebar(sidebar);
        ImGui.EndChild();

        ImGui.SameLine();

        if (ImGui.BeginChild("##main", Vector2.Zero))
        {
            if (selected is { } kind)
                DrawCollection(kind);
            else
                DrawOverview();
        }

        ImGui.EndChild();
        DrawContextMenu();
    }

    /// <summary>
    /// What a window does before it draws: the catalog once it is loaded, with what the character
    /// owns read again and the lists made again when something changed. While there is no
    /// catalog, it says why in the window, and gives null.
    /// </summary>
    private CollectableCatalog? Prepare()
    {
        if (!loading.IsCompleted)
        {
            Theme.CenteredHint(Loc.Loading, FontAwesomeIcon.Hourglass);
            return null;
        }

        if (loading.IsFaulted)
        {
            Theme.CenteredHint(Loc.LoadingFailed, FontAwesomeIcon.ExclamationTriangle);
            return null;
        }

        var catalog = loading.Result;
        RestoreSession(catalog);
        RefreshOwned(catalog);
        RefreshHere();

        // The durations of the rolls are read in the background: a sort on them is done again once they are there.
        if (durationsSorted != OrchestrionDurations.Revision)
        {
            durationsSorted = OrchestrionDurations.Revision;
            dirty |= sortKey == SortKey.Duration;
        }

        if (dirty)
            Recompute(catalog);
        else
            SortOnAvailabilityAgain();

        return catalog;
    }

    /// <summary>Whether the selection and the filters of the last session have been set again.</summary>
    private bool sessionRestored;

    /// <summary>The filters as the configuration last had them, as one text: saved again when they differ.</summary>
    private string filtersSaved = string.Empty;

    /// <summary>
    /// Sets again, once the catalog is loaded, what was set when the plugin was last unloaded:
    /// the collection and the section selected, then the filters. A collection, a section or a
    /// card type the catalog no longer has is let go. The search is not kept.
    /// </summary>
    private void RestoreSession(CollectableCatalog catalog)
    {
        if (sessionRestored)
            return;

        sessionRestored = true;
        dirty = true;
        if (configuration.Selected is { } kind && (kind == CollectionKind.All || catalog.KindsPresent.Contains(kind)))
        {
            // A single section is not one the lists can be narrowed to: see Recompute.
            var sections = catalog.SectionsOf(kind);
            selected = kind;
            selectedSection = sections.Count < 2 || configuration.SelectedSection is not { } id ? null : sections.FirstOrDefault(section => section.Id == id);
        }

        ApplyFilters(configuration.Filters, catalog);
        filtersSaved = System.Text.Json.JsonSerializer.Serialize(CurrentFilters());
    }

    /// <summary>
    /// Sets the filters the configuration kept, over filters that are all clear. What the catalog
    /// no longer has is let go: a card type, a section, a collection.
    /// </summary>
    private void ApplyFilters(SavedFilters saved, CollectableCatalog catalog)
    {
        show = Enum.IsDefined((Show)saved.Show) ? (Show)saved.Show : Show.All;
        dutyShow = Enum.IsDefined((DutyShow)saved.DutyShow) ? (DutyShow)saved.DutyShow : DutyShow.All;
        here = saved.Here;
        zones.UnionWith(saved.Zones);
        sources.UnionWith(saved.Sources.Where(Enum.IsDefined));
        currencies.UnionWith(saved.Currencies);
        expansions.UnionWith(saved.Expansions);
        trade = Enum.IsDefined((Trade)saved.Trade) ? (Trade)saved.Trade : Trade.Any;
        cardType = saved.CardType != null && catalog.CardTypesPresent.Contains(saved.CardType) ? saved.CardType : null;
        cardStars = Math.Clamp(saved.CardStars, 0, 5);
        foreach (var (typed, ids) in saved.Types)
        {
            if (typesKept.TryGetValue(typed, out var types))
                types.UnionWith(catalog.SectionsOf(typed).Where(section => ids.Contains(section.Id)));
        }

        kindsKept.UnionWith(saved.Collections.Where(catalog.KindsPresent.Contains));
        excludePremium = saved.ExcludePremium;
        excludeTimeLimited = saved.ExcludeTimeLimited;
        excludeLegacy = saved.ExcludeLegacy;
        excludeUnknown = saved.ExcludeUnknown;
    }

    /// <summary>The filters as they are set, in the form the configuration keeps them in, each list in order.</summary>
    private SavedFilters CurrentFilters() => new()
    {
        Show = (int)show,
        DutyShow = (int)dutyShow,
        Here = here,
        Zones = [.. zones.Order(StringComparer.Ordinal)],
        Sources = [.. sources.Order()],
        Currencies = [.. currencies.Order()],
        Expansions = [.. expansions.Order()],
        Trade = (int)trade,
        CardType = cardType,
        CardStars = cardStars,
        Types = typesKept.Where(kept => kept.Value.Count > 0).OrderBy(kept => kept.Key).ToDictionary(kept => kept.Key, kept => kept.Value.Select(section => section.Id).Order().ToList()),
        Collections = [.. kindsKept.Order()],
        ExcludePremium = excludePremium,
        ExcludeTimeLimited = excludeTimeLimited,
        ExcludeLegacy = excludeLegacy,
        ExcludeUnknown = excludeUnknown,
    };

    /// <summary>
    /// Keeps the filters for the next session, when they are not the ones the configuration has.
    /// Asked each time the lists are made again, which every change of a filter leads to.
    /// </summary>
    private void SaveFilters()
    {
        var current = CurrentFilters();
        var text = System.Text.Json.JsonSerializer.Serialize(current);
        if (text == filtersSaved)
            return;

        filtersSaved = text;
        configuration.Filters = current;
        configuration.Save();
    }

    // ---------------------------------------------------------------- presets

    /// <summary>The preset the window is on, when what it shows is exactly what one of them holds. Read again with the lists.</summary>
    private Preset? currentPreset;

    /// <summary>
    /// The tables whose sort a preset set while they were not on screen to take it: a table keeps
    /// its own sort, the one its header shows, and is given the one kept the next time it is drawn.
    /// </summary>
    private readonly HashSet<string> sortsToPush = [];

    /// <summary>The name written in the list of the presets, to save one under.</summary>
    private string presetName = string.Empty;

    private Preset? MatchingPreset()
        => configuration.Presets.FirstOrDefault(preset => preset.Selected == selected && preset.SelectedSection == selectedSection?.Id && preset.Search == search
            && System.Text.Json.JsonSerializer.Serialize(preset.Filters) == filtersSaved && SortIs(preset.Sort));

    /// <summary>Whether the table of the collection selected is sorted as a preset holds. A preset without a sort holds any.</summary>
    private bool SortIs(SavedSort? sort)
        => sort == null || selected is not { } kind || (Enum.TryParse<SortKey>(sort.Key, out var key) && (key, sort.Ascending) == SortOf(kind));

    /// <summary>
    /// Keeps what the window shows under a name: the collection and the section selected, the
    /// search, the filters and the sort of the table. A preset that already has that name, whatever the case, is replaced.
    /// </summary>
    private void SavePreset(string name)
    {
        var preset = new Preset
        {
            Name = name,
            Selected = selected,
            SelectedSection = selectedSection?.Id,
            Search = search,
            Filters = CurrentFilters(),
            Sort = selected is { } kind && SortOf(kind) is var (key, ascending) ? new SavedSort { Key = key.ToString(), Ascending = ascending } : null,
        };
        var at = configuration.Presets.FindIndex(other => string.Equals(other.Name, name, StringComparison.CurrentCultureIgnoreCase));
        if (at >= 0)
            configuration.Presets[at] = preset;
        else
            configuration.Presets.Add(preset);

        configuration.Save();
        dirty = true;
    }

    /// <summary>
    /// Sets what a preset holds: its collection, selected as the sidebar does, then its search,
    /// its filters and the sort of its table in place of the ones set. A collection or a section the catalog no longer
    /// has is let go, as when a session is restored.
    /// </summary>
    private void ApplyPreset(Preset preset, CollectableCatalog catalog)
    {
        CollectionKind? kind = preset.Selected is { } kept && (kept == CollectionKind.All || catalog.KindsPresent.Contains(kept)) ? kept : null;
        CollectionSection? section = null;
        if (kind is { } shown && preset.SelectedSection is { } id)
        {
            var sections = catalog.SectionsOf(shown);
            section = sections.Count < 2 ? null : sections.FirstOrDefault(s => s.Id == id);
        }

        Select(kind, section);
        ResetFilters();
        search = preset.Search ?? string.Empty;
        ApplyFilters(preset.Filters ?? new SavedFilters(), catalog);

        // The sort is of the table of the collection: kept as its own, then given to the table once it is drawn.
        if (kind is { } sorted && preset.Sort is { } sort && Enum.TryParse<SortKey>(sort.Key, out _))
        {
            var table = TableId(sorted);
            configuration.Sorts[table] = new SavedSort { Key = sort.Key, Ascending = sort.Ascending };
            configuration.Save();
            sortsToPush.Add(table);
        }
    }

    /// <summary>
    /// The presets, as a pill at the end of the line of the search, lit and named after the
    /// preset the window is on. Its list has the presets, each with a button that deletes it on a Ctrl + click,
    /// then a field and a button to keep what the window shows under a name.
    /// </summary>
    private void DrawPresets(CollectableCatalog catalog)
    {
        if (!Theme.BeginFilterCombo("##presets", currentPreset?.Name ?? Loc.Presets, currentPreset != null))
            return;

        // Opened on a preset, the field has its name: saving replaces it.
        if (ImGui.IsWindowAppearing())
            presetName = currentPreset?.Name ?? string.Empty;

        ImGui.PushFont(UiBuilder.IconFont);
        var trash = FontAwesomeIcon.TrashAlt.ToIconString();
        var trashSize = ImGui.CalcTextSize(trash);
        ImGui.PopFont();

        var style = ImGui.GetStyle();
        var draw = ImGui.GetWindowDrawList();
        Preset? picked = null;
        Preset? deleted = null;
        for (var i = 0; i < configuration.Presets.Count; i++)
        {
            var preset = configuration.Presets[i];
            ImGui.PushID(i);
            var width = Math.Max(ImGui.CalcTextSize(preset.Name).X, ImGui.GetContentRegionAvail().X - trashSize.X - style.ItemSpacing.X);
            if (ImGui.Selectable(preset.Name, preset == currentPreset, ImGuiSelectableFlags.None, new Vector2(width, 0)))
                picked = preset;

            ImGui.SameLine();
            var pos = ImGui.GetCursorScreenPos();
            // Deleting cannot be undone: it takes Ctrl with the click.
            var ctrl = ImGui.GetIO().KeyCtrl;
            if (ImGui.InvisibleButton("##delete", new Vector2(trashSize.X, ImGui.GetTextLineHeight())) && ctrl)
                deleted = preset;
            var hovered = ImGui.IsItemHovered();
            ImGui.PushFont(UiBuilder.IconFont);
            draw.AddText(pos, Theme.U32(hovered && ctrl ? Theme.Warn : hovered ? Theme.Text : Theme.TextFaint), trash);
            ImGui.PopFont();
            if (hovered)
                ImGui.SetTooltip(Loc.PresetDelete);
            ImGui.PopID();
        }

        if (configuration.Presets.Count == 0)
            ImGui.TextColored(Theme.TextFaint, Loc.PresetsHint);

        ImGui.Separator();
        var name = presetName.Trim();
        var label = configuration.Presets.Any(preset => string.Equals(preset.Name, name, StringComparison.CurrentCultureIgnoreCase)) ? Loc.PresetReplace : Loc.PresetSave;
        ImGui.SetNextItemWidth(Theme.Px(200));
        var entered = ImGui.InputTextWithHint("##presetName", Loc.PresetNameHint, ref presetName, 60, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine();
        ImGui.BeginDisabled(name.Length == 0);
        var saved = Theme.GhostButton($"{label}###savePreset");
        ImGui.EndDisabled();
        if ((entered || saved) && name.Length > 0)
        {
            SavePreset(name);
            ImGui.CloseCurrentPopup();
        }

        if (picked != null)
        {
            ApplyPreset(picked, catalog);
        }
        else if (deleted != null)
        {
            configuration.Presets.Remove(deleted);
            configuration.Save();
            dirty = true;
        }

        ImGui.EndCombo();
    }

    // ---------------------------------------------------------------- data

    private void RefreshOwned(CollectableCatalog catalog)
    {
        if (DateTime.UtcNow < nextOwnedRefresh)
            return;

        nextOwnedRefresh = DateTime.UtcNow + OwnedRefreshInterval;
        RefreshGameUiScale();
        var loggedIn = Plugin.ClientState.IsLoggedIn;
        foreach (var c in catalog.All)
        {
            var owned = false;
            if (loggedIn)
            {
                try
                {
                    owned = c.IsUnlocked(Plugin.UnlockState);
                }
                catch (Exception)
                {
                    // Unlock data not available right now: count it as missing.
                }
            }

            if (owned != c.Owned)
            {
                c.Owned = owned;
                dirty = true;
            }

            if (c.IsDutyUnlocked is { } isDutyUnlocked)
            {
                // A completed duty is unlocked, whatever the client answers.
                var unlocked = owned;
                if (loggedIn && !owned)
                {
                    try
                    {
                        unlocked = isDutyUnlocked(Plugin.UnlockState);
                    }
                    catch (Exception)
                    {
                        // Same as above: count it as locked.
                    }
                }

                if (unlocked != c.DutyUnlocked)
                {
                    c.DutyUnlocked = unlocked;
                    dirty = true;
                }
            }
        }

        // Once every quest has its state: of the quests any one of which does, the one the source names.
        foreach (var c in catalog.All)
        {
            if (c.SourceQuestOptionEntries.Count == 0)
                continue;

            var entries = c.SourceQuestOptionEntries;
            var chosen = 0;
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i] is not { } quest)
                    continue;

                // One that is done ends the search; one in the journal is kept unless another is done.
                if (quest.Owned)
                {
                    chosen = i;
                    break;
                }

                if (chosen == 0 && i > 0 && loggedIn && QuestInProgress(quest) && entries[0] is not { Owned: true })
                    chosen = i;
            }

            var (questId, detail) = c.SourceQuestOptions[chosen];
            if (questId == c.SourceQuestId)
                continue;

            c.SourceQuestId = questId;
            c.SourceDetail = detail;
            c.SourceQuest = entries[chosen];
            dirty = true;
        }
    }

    /// <summary>Reads "UI Resolution" from the system configuration of the game: 100%, 150%, 200% or 300%.</summary>
    private void RefreshGameUiScale()
    {
        if (!Plugin.GameConfig.TryGet(SystemConfigOption.UiHighScale, out uint level))
            return;

        gameUiScale = level switch
        {
            1 => 1.5f,
            2 => 2f,
            3 => 3f,
            _ => 1f,
        };
    }

    /// <summary>The icon of a collection: its main menu icon, or the icon of its first item.</summary>
    private uint KindIcon(CollectionKind kind)
    {
        if (kindIcons.TryGetValue(kind, out var icon))
            return icon;

        if (!MenuIcons.TryGetValue(kind, out icon))
            icon = loading.Result.Of(kind).FirstOrDefault()?.IconId ?? 0;
        kindIcons[kind] = icon;
        return icon;
    }

    /// <summary>Follows the character from zone to zone: the lists change with it while the Here filter is on.</summary>
    private void RefreshHere()
    {
        var territory = Plugin.ClientState.IsLoggedIn ? (uint)Plugin.ClientState.TerritoryType : 0u;
        if (territory == hereTerritory)
            return;

        hereTerritory = territory;
        hereZone = territory == 0 ? string.Empty
            : Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>().GetRowOrDefault(territory)?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
        if (here)
            dirty = true;
    }

    /// <summary>
    /// Whether a source is found in one of the zones kept, the one the character is in among them
    /// when Here is: a duty entered from a zone counts for it, as its entrance is its place.
    /// </summary>
    private bool InZones(Collectable c)
    {
        foreach (var zone in c.Zones)
        {
            if (zones.Contains(zone) || (here && string.Equals(zone, hereZone, StringComparison.OrdinalIgnoreCase)))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether the search finds the entry: in its name, in a place of the source (Location: the
    /// zone, the NPC), or in a line of what it lists, what a quest asks for (Prerequisites) and
    /// what a quest gives or a coffer holds (Rewards, Contents). The places are of the source:
    /// of an entry with several, the rows of those found are kept alone, as for the Zone filter.
    /// </summary>
    private bool MatchesSearch(Collectable c)
    {
        bool Found(string text) => text.Contains(search, StringComparison.OrdinalIgnoreCase);
        var entry = c.Entry;
        return Found(c.Name) || c.Places.Any(place => Found(place.Name) || Found(place.Detail))
            || entry.Prerequisites.Any(link => Found(link.Name)) || entry.Contents.Any(held => Found(held.Name));
    }

    private bool InScope(Collectable c)
    {
        if ((here || zones.Count > 0) && !InZones(c))
            return false;
        if (excludePremium && c.Premium)
            return false;
        if (excludeTimeLimited && c.TimeLimited)
            return false;
        if (excludeLegacy && c.Legacy)
            return false;
        if (excludeUnknown && c.SourceType == SourceType.Unknown)
            return false;
        if (search.Length > 0 && !MatchesSearch(c))
            return false;
        if (sources.Count > 0 && !sources.Contains(c.SourceType))
            return false;
        if (currencies.Count > 0 && (c.Price == null || !currencies.Contains(c.Price.ItemId)))
            return false;
        if (expansions.Count > 0 && !expansions.Contains(c.Expansion))
            return false;
        if (trade != Trade.Any && (trade == Trade.Tradeable) != c.Tradeable)
            return false;

        if (c.Kind == CollectionKind.TripleTriadCards)
        {
            if (cardType != null && c.CardType != cardType)
                return false;
            if (cardStars != 0 && c.CardStars != cardStars)
                return false;
        }

        return true;
    }

    /// <summary>Whether the entry is of the state the lists are narrowed to: one of the two for most, one of the four for a duty.</summary>
    private bool Showing(Collectable c)
    {
        if (c.Kind != CollectionKind.Duties)
            return show == Show.All || c.Owned == (show == Show.Owned);

        return dutyShow switch
        {
            DutyShow.Completed => DutyCompleted(c),
            DutyShow.Cleared => c.Owned,
            DutyShow.Unlocked => !c.Owned && c.DutyUnlocked,
            DutyShow.Locked => !c.Owned && !c.DutyUnlocked,
            _ => true,
        };
    }

    /// <summary>Narrows every collection to a state, the duties to the one that stands for it.</summary>
    private void SetShow(Show value)
    {
        show = value;
        dutyShow = value switch
        {
            Show.Owned => DutyShow.Cleared,
            Show.Missing => DutyShow.Locked,
            _ => DutyShow.All,
        };
        dirty = true;
    }

    /// <summary>Narrows the duties to a state, the other collections to the one that holds it.</summary>
    private void SetDutyShow(DutyShow value)
    {
        dutyShow = value;
        show = value switch
        {
            DutyShow.Completed or DutyShow.Cleared => Show.Owned,
            DutyShow.Unlocked or DutyShow.Locked => Show.Missing,
            _ => Show.All,
        };
        dirty = true;
    }

    private void Recompute(CollectableCatalog catalog)
    {
        dirty = false;
        SaveFilters();
        currentPreset = MatchingPreset();

        // A kind with no entry at all has no slice: nothing in the window shows it.
        kinds = catalog.KindsPresent;
        groups = kinds.GroupBy(CollectionGroups.Of).OrderBy(g => g.Key).Select(g => (g.Key, g.ToList())).ToList();
        kindsWithTradeable = catalog.KindsWithTradeable;
        kindsWithPlaces = catalog.KindsWithPlaces;
        kindsWithProgress = catalog.KindsWithProgress;
        kindsWithCurrency = catalog.KindsWithCurrency;
        kindsWithVendors = catalog.KindsWithVendors;
        kindsWithSources = catalog.KindsWithSources;
        foreach (var kind in kinds)
        {
            // The filters are asked of each source of an entry: an entry is kept when one of them passes,
            // with a row for each that does, and is counted once.
            var rows = catalog.SourcesOf(kind).Where(InScope).ToList();
            if (show != Show.All)
                rows = rows.Where(Showing).ToList();
            var scope = catalog.Of(kind).Where(c => c.Sources.Any(InScope)).ToList();
            var visible = show == Show.All ? scope : scope.Where(Showing).ToList();

            // The Type filter narrows the whole collection to some of its sections: the sections
            // themselves, in the sidebar, keep what they hold.
            var (wholeRows, wholeScope, wholeVisible) = (rows, scope, visible);
            if (typesKept.TryGetValue(kind, out var types) && types.Count > 0)
            {
                bool Kept(Collectable c) => c.AllSections.Any(types.Contains);
                wholeRows = rows.Where(Kept).ToList();
                wholeScope = scope.Where(Kept).ToList();
                wholeVisible = visible.Where(Kept).ToList();
            }

            var slice = new Slice
            {
                Total = wholeScope.Count,
                Owned = wholeScope.Count(c => c.Owned),
                Visible = wholeVisible,
            };
            if (kind == CollectionKind.Duties)
                slice.CountDuties(scope);
            if (kind == CollectionKind.Achievements)
                slice.CountPoints(wholeScope);
            slice.SetRows(wholeRows);
            slices[kind] = slice;

            // A single section says no more than the collection does.
            var sections = catalog.SectionsOf(kind);
            if (sections.Count < 2)
                continue;

            sectionsByKind[kind] = sections;
            foreach (var section in sections)
            {
                var part = scope.Where(c => c.InSection(section)).ToList();
                var sectionSlice = new Slice
                {
                    Total = part.Count,
                    Owned = part.Count(c => c.Owned),
                    Visible = visible.Where(c => c.InSection(section)).ToList(),
                };
                if (kind == CollectionKind.Duties)
                    sectionSlice.CountDuties(part);
                if (kind == CollectionKind.Achievements)
                    sectionSlice.CountPoints(part);
                sectionSlice.SetRows(rows.Where(c => c.InSection(section)).ToList());
                sectionSlices[section] = sectionSlice;
            }
        }

        // Every collection as one: what each shows whole, one after the other in the order of the
        // sidebar, those its Collection filter keeps alone.
        orderedKinds = groups.SelectMany(g => g.Kinds).ToList();
        kindRanks.Clear();
        foreach (var kind in orderedKinds)
            kindRanks[kind] = kindRanks.Count;
        var ordered = kindsKept.Count == 0 ? orderedKinds : orderedKinds.Where(kindsKept.Contains).ToList();
        allSlice = new Slice
        {
            Total = ordered.Sum(k => slices[k].Total),
            Owned = ordered.Sum(k => slices[k].Owned),
            Visible = ordered.SelectMany(k => slices[k].Visible).ToList(),
        };
        allSlice.SetRows(ordered.SelectMany(k => slices[k].Rows).ToList());

        SortSelected();
    }

    /// <summary>What the lists show of a collection: the section selected in it, else the whole of it.</summary>
    private Slice Shown(CollectionKind kind)
        => kind == CollectionKind.All ? allSlice
            : selectedSection is { } section && section.Kind == kind && sectionSlices.TryGetValue(section, out var slice) ? slice : slices[kind];

    /// <summary>
    /// A sort on the availability does not hold: the windows open and end as time goes by, and
    /// GatherBuddy is asked of a few items per frame. It is done again once a second, and as soon
    /// as GatherBuddy says something else of an item.
    /// </summary>
    private void SortOnAvailabilityAgain()
    {
        if (sortKey != SortKey.Availability)
            return;

        if (availabilitySorted == GatherBuddy.Revision && Stopwatch.GetElapsedTime(availabilitySortedAt) < TimeSpan.FromSeconds(1))
            return;

        SortSelected();
    }

    /// <summary>
    /// Where the availability sorts an entry: what can be gathered now first, the window that ends
    /// the soonest ahead; then what comes up, the soonest ahead; then what can always be gathered,
    /// which is most entries; then what nothing is known of.
    /// </summary>
    private static (int Rank, long At) AvailabilityRank(Collectable c, DateTimeOffset now)
        => GatherBuddy.KnownUptime(c.GatheredItemId, now) switch
        {
            null => (3, 0),
            { Always: true } => (2, 0),
            { } open when open.OpenAt(now) => (0, open.End.UtcTicks),
            { } coming => (1, coming.Start.UtcTicks),
        };

    /// <summary>
    /// The name of the table of a collection: one per collection, which do not have the same
    /// columns. A whole collection with a Type column has one column more than its sections: a
    /// table of its own. The quests have a name of their own too: the widths are saved by the rank
    /// of the column, and those saved before Location came first are of other columns.
    /// </summary>
    private string TableId(CollectionKind kind)
        => $"##items{kind}{(TypedKinds.Contains(kind) && selectedSection?.Kind != kind ? "Types" : string.Empty)}{(kind == CollectionKind.Quests ? "LocationFirst" : string.Empty)}";

    /// <summary>The sort kept of the table of a collection: by number, the default, when none is, or when its column is no more.</summary>
    private (SortKey Key, bool Ascending) SortOf(CollectionKind kind)
        => configuration.Sorts.TryGetValue(TableId(kind), out var sort) && Enum.TryParse<SortKey>(sort.Key, out var key) ? (key, sort.Ascending) : (SortKey.Id, true);

    private void SortSelected()
    {
        if (selected is not { } kind || view != CollectionView.Table)
            return;

        // Each table has its own sort: the one of the table shown, whichever was shown before.
        (sortKey, sortAscending) = SortOf(kind);

        var now = DateTimeOffset.UtcNow;
        (availabilitySorted, availabilitySortedAt) = (GatherBuddy.Revision, Stopwatch.GetTimestamp());

        Comparison<Collectable> compare = sortKey switch
        {
            // The numbers are of a collection: where every collection is listed, each keeps its place among the others.
            SortKey.Id => (a, b) => a.Kind != b.Kind ? kindRanks.GetValueOrDefault(a.Kind).CompareTo(kindRanks.GetValueOrDefault(b.Kind)) : a.Id.CompareTo(b.Id),
            SortKey.Owned => (a, b) => OwnedRank(b).CompareTo(OwnedRank(a)),
            // The types that are sections in the order of the sections, an entry of two after those
            // of its first alone; the types that are a text, those of the cards, the categories of the achievements and where a title is written, by name.
            SortKey.CardType => (a, b) => a.CardType.Length == 0 && b.CardType.Length == 0
                ? ((a.Section?.Id ?? 0), a.OtherSections.Count).CompareTo(((b.Section?.Id ?? 0), b.OtherSections.Count))
                : Loc.Comparer.Compare(a.CardType, b.CardType),
            SortKey.CardStars => (a, b) => a.CardStars.CompareTo(b.CardStars),
            SortKey.LogEntry => (a, b) => a.Id.CompareTo(b.Id), // ids follow the logs, then their entries
            SortKey.Patch => (a, b) => (a.Patch ?? a.ExpansionWithoutPatch).CompareTo(b.Patch ?? b.ExpansionWithoutPatch),
            SortKey.Source => (a, b) => Loc.Comparer.Compare(Loc.Source(a.SourceType), Loc.Source(b.SourceType)),
            SortKey.Tradeable => (a, b) => b.Tradeable.CompareTo(a.Tradeable),
            // The quests of an allied society stand in Where for its text: the fewer left, the sooner.
            SortKey.Where => (a, b) => QuestsLeft(a) != QuestsLeft(b) ? QuestsLeft(a).CompareTo(QuestsLeft(b)) : Loc.Comparer.Compare(a.SourceText, b.SourceText),
            SortKey.Level => (a, b) => a.Level.CompareTo(b.Level),
            SortKey.Points => (a, b) => a.Points.CompareTo(b.Points),
            SortKey.Duration => (a, b) => a.Duration.CompareTo(b.Duration),
            SortKey.Availability => (a, b) => AvailabilityRank(a, now).CompareTo(AvailabilityRank(b, now)),
            SortKey.DutyLoot => (a, b) => a.DutyLoot.Count.CompareTo(b.DutyLoot.Count),
            SortKey.Contents => (a, b) => a.Contents.Count.CompareTo(b.Contents.Count),
            SortKey.Prerequisites => (a, b) => a.Prerequisites.Count.CompareTo(b.Prerequisites.Count),
            SortKey.Opens => (a, b) => a.Opens.Count.CompareTo(b.Opens.Count),
            SortKey.Location => (a, b) => Loc.Comparer.Compare(PlaceSortText(a.Places), PlaceSortText(b.Places)),
            SortKey.Progress => (a, b) => ProgressFraction(a).CompareTo(ProgressFraction(b)),
            SortKey.Currency => (a, b) => a.CurrencyHeld.CompareTo(b.CurrencyHeld),
            SortKey.Vendor => (a, b) => Loc.Comparer.Compare(PlaceSortText(a.Vendors), PlaceSortText(b.Vendors)),
            SortKey.Allowance => (a, b) => AllowanceLeft(a).CompareTo(AllowanceLeft(b)),
            SortKey.Rank => (a, b) => ProgressOf(a).Done.CompareTo(ProgressOf(b).Done),
            _ => (a, b) => Loc.Comparer.Compare(a.Name, b.Name),
        };

        // The sort keeps the order of the rows it finds equal: the rows of one item stay together,
        // its own source first, under a sort on what they share (its number, its name, its patch).
        var shown = Shown(kind);
        var list = shown.Rows;
        var sorted = sortAscending ? list.OrderBy(c => c, Comparer<Collectable>.Create(compare)) : list.OrderByDescending(c => c, Comparer<Collectable>.Create(compare));
        shown.SetRows(sorted.ToList());
    }

    /// <summary>How many times the entry can still be done before the next reset, -1 when nothing limits it or it is not open yet.</summary>
    private static int AllowanceLeft(Collectable c) => c.Allowance != null && ProgressOf(c).Done > 0 ? c.Allowance() : -1;

    /// <summary>Owned first; for duties, completed, then cleared, then unlocked before locked.</summary>
    private static int OwnedRank(Collectable c) => DutyCompleted(c) ? 3 : c.Owned ? 2 : c.DutyUnlocked ? 1 : 0;

    private void ResetFilters()
    {
        search = string.Empty;
        show = Show.All;
        dutyShow = DutyShow.All;
        here = false;
        zones.Clear();
        sources.Clear();
        currencies.Clear();
        expansions.Clear();
        trade = Trade.Any;
        cardType = null;
        foreach (var types in typesKept.Values)
            types.Clear();
        kindsKept.Clear();
        cardStars = 0;
        excludePremium = false;
        excludeTimeLimited = false;
        excludeLegacy = false;
        excludeUnknown = false;
        dirty = true;
    }

    // ---------------------------------------------------------------- top bar

    private void DrawTopBar(CollectableCatalog catalog)
    {
        // The presets close the line of the search: they hold it, with the collection and the filters.
        var presetsWidth = Theme.FilterComboWidth(currentPreset?.Name ?? Loc.Presets) + ImGui.GetStyle().ItemSpacing.X;
        ImGui.SetNextItemWidth(Math.Max(120 * Scale, ImGui.GetContentRegionAvail().X - presetsWidth));
        if (ImGui.InputTextWithHint("##search", Loc.SearchHint, ref search, 100))
            dirty = true;
        ImGui.SameLine();
        DrawPresets(catalog);

        // Second line: the filters, as pills lit once they filter something. Each one is as wide
        // as its text, and goes to the next line when the window is too narrow for it. Their entries
        // carry a mark: round where one is picked, square where several are.
        // On the duties, the choices are their states, in their words.
        if (selected == CollectionKind.Duties)
        {
            dutyShowLabels ??= Enum.GetValues<DutyShow>().Select(DutyShowLabel).ToArray();
            var dutyShowIndex = (int)dutyShow;
            if (Theme.Segmented("##dutyShow", ref dutyShowIndex, dutyShowLabels))
                SetDutyShow((DutyShow)dutyShowIndex);
        }
        else
        {
            showLabels ??= Enum.GetValues<Show>().Select(ShowLabel).ToArray();
            var showIndex = (int)show;
            if (Theme.Segmented("##show", ref showIndex, showLabels))
                SetShow((Show)showIndex);
        }

        // Where every collection is listed as one, the collections kept: several, under their
        // groups, as the tree of the sidebar. Its text is the collection kept, the group when
        // exactly its collections are, or how many.
        if (selected == CollectionKind.All)
        {
            var kindText = kindsKept.Count switch
            {
                0 => Loc.AllCollections,
                1 => Loc.Collection(kindsKept.First()),
                _ => groups.Where(g => g.Kinds.Count == kindsKept.Count && g.Kinds.All(kindsKept.Contains)).Select(g => Loc.Group(g.Group)).FirstOrDefault()
                    ?? Loc.CollectionCount(kindsKept.Count),
            };
            NextFilter(Theme.FilterComboWidth(kindText));
            if (Theme.BeginFilterCombo("##collections", kindText, kindsKept.Count > 0))
            {
                DrawCollectionOptions();
                ImGui.EndCombo();
            }
        }

        // The zones come right after it, since the two go together: what is missing, here.
        var zoneText = ZoneFilterText(catalog);
        NextFilter(Theme.FilterComboWidth(zoneText));
        if (Theme.BeginFilterCombo("##zone", zoneText, here || zones.Count > 0))
        {
            DrawZoneOptions(catalog);
            ImGui.EndCombo();
        }

        var sourceText = SourceFilterText(catalog);
        NextFilter(Theme.FilterComboWidth(sourceText));
        if (Theme.BeginFilterCombo("##source", sourceText, sources.Count > 0))
        {
            DrawSourceOptions(catalog);
            ImGui.EndCombo();
        }

        DrawCurrencyFilter(catalog);

        var expansionText = expansions.Count switch
        {
            0 => Loc.AllExpansions,
            1 => Loc.ExpansionFilter(expansions.First()),
            _ => Loc.ExpansionCount(expansions.Count),
        };
        NextFilter(Theme.FilterComboWidth(expansionText));
        if (Theme.BeginFilterCombo("##expansion", expansionText, expansions.Count > 0))
        {
            DrawFilterOptions(expansions, catalog.ExpansionsPresent, Loc.AllExpansions, Loc.ExpansionFilter);
            ImGui.EndCombo();
        }

        var tradeText = TradeLabel(trade);
        NextFilter(Theme.FilterComboWidth(tradeText));
        if (Theme.BeginFilterCombo("##trade", tradeText, trade != Trade.Any))
        {
            foreach (var option in Enum.GetValues<Trade>())
            {
                if (Theme.FilterOption(TradeLabel(option), trade == option, false, false))
                {
                    trade = option;
                    dirty = true;
                }
            }

            ImGui.EndCombo();
        }

        if (selected == CollectionKind.TripleTriadCards)
        {
            var typeText = cardType ?? Loc.AllCardTypes;
            NextFilter(Theme.FilterComboWidth(typeText));
            if (Theme.BeginFilterCombo("##cardType", typeText, cardType != null))
            {
                if (Theme.FilterOption(Loc.AllCardTypes, cardType == null, false, false))
                    SetFilter(ref cardType, null);
                foreach (var type in catalog.CardTypesPresent)
                {
                    if (Theme.FilterOption(type, cardType == type, false, false))
                        SetFilter(ref cardType, type);
                }

                ImGui.EndCombo();
            }

            var starsText = cardStars == 0 ? Loc.AllRarities : Loc.Stars(cardStars);
            NextFilter(Theme.FilterComboWidth(starsText));
            if (Theme.BeginFilterCombo("##cardStars", starsText, cardStars != 0))
            {
                if (Theme.FilterOption(Loc.AllRarities, cardStars == 0, false, false))
                {
                    cardStars = 0;
                    dirty = true;
                }

                for (var stars = 5; stars >= 1; stars--)
                {
                    if (Theme.FilterOption(Loc.Stars(stars), cardStars == stars, false, false))
                    {
                        cardStars = stars;
                        dirty = true;
                    }
                }

                ImGui.EndCombo();
            }
        }

        // The type of a fish or of a gathered item is its section: the filter is for the whole
        // collection, a section has one type alone. It takes several, as the Expansion filter does,
        // each with the icon of its section.
        if (selected is { } typed && selectedSection == null && typesKept.TryGetValue(typed, out var sectionTypes) && sectionsByKind.TryGetValue(typed, out var typeSections))
        {
            var typeText = sectionTypes.Count switch
            {
                0 => Loc.AllCardTypes,
                1 => sectionTypes.First().Name,
                _ => Loc.TypeCount(sectionTypes.Count),
            };
            NextFilter(Theme.FilterComboWidth(typeText));
            if (Theme.BeginFilterCombo("##sectionType", typeText, sectionTypes.Count > 0))
            {
                DrawFilterOptions(sectionTypes, typeSections, Loc.AllCardTypes, type => type.Name, type => type.IconId);
                ImGui.EndCombo();
            }
        }

        var excludeText = ExcludeCount > 0 ? Loc.ExcludeCount(ExcludeCount) : Loc.Exclude;
        NextFilter(Theme.FilterComboWidth(excludeText));
        if (Theme.BeginFilterCombo("##exclude", excludeText, ExcludeCount > 0))
        {
            ExcludeOption(Loc.ExcludePremium, ref excludePremium);
            ExcludeOption(Loc.ExcludeTimeLimited, ref excludeTimeLimited);
            ExcludeOption(Loc.ExcludeLegacy, ref excludeLegacy);
            ExcludeOption(Loc.ExcludeUnknownSource, ref excludeUnknown);
            ImGui.EndCombo();
        }

        // The reset button closes the row of the filters it clears.
        if (HasActiveFilters)
        {
            NextFilter(ImGui.CalcTextSize(Loc.Reset).X + (ImGui.GetStyle().FramePadding.X * 2));
            if (Theme.GhostButton($"{Loc.Reset}###reset"))
                ResetFilters();
        }

        if (!Plugin.ClientState.IsLoggedIn)
        {
            NextFilter(ImGui.CalcTextSize(Loc.LogInHint).X);
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Warn, Loc.LogInHint);
        }
    }

    /// <summary>The text of the Zone filter: Here alone, the zone kept, the group when exactly its zones are, or how many.</summary>
    private string ZoneFilterText(CollectableCatalog catalog)
    {
        if (zones.Count == 0)
            return here ? Loc.Here : Loc.AllZones;
        if (here)
            return Loc.ZoneCount(zones.Count + 1);
        if (zones.Count == 1)
            return zones.First();

        return NameOfKept(catalog.ZoneGroupsPresent) ?? Loc.ZoneCount(zones.Count);
    }

    /// <summary>The branch whose zones are exactly the ones kept, the highest in the tree, null when none is.</summary>
    private string? NameOfKept(IReadOnlyList<ZoneGroup> groups)
    {
        foreach (var group in groups)
        {
            if (group.AllZones.Count == zones.Count && zones.IsSupersetOf(group.AllZones))
                return group.Name;
            if (NameOfKept(group.Groups) is { } name)
                return name;
        }

        return null;
    }

    /// <summary>
    /// The entries of the Zone filter, check boxes all: Here, the zone the character is in, then a
    /// tree of the zones under their region or their kind of duty. A group is an entry that ticks
    /// all its zones at once, with a chevron before it that unfolds them. The list stays open.
    /// </summary>
    private void DrawZoneOptions(CollectableCatalog catalog)
    {
        var chevronWidth = ImGui.GetFontSize();

        // The entries without a chevron line up with those that have one.
        ImGui.Indent(chevronWidth);
        if (Theme.FilterOption(Loc.AllZones, !here && zones.Count == 0, true, true) && (here || zones.Count > 0))
        {
            here = false;
            zones.Clear();
            dirty = true;
        }

        if (Theme.FilterOption(hereZone.Length > 0 ? Loc.HereNamed(hereZone) : Loc.Here, here, true, true))
        {
            here = !here;
            dirty = true;
        }

        ImGui.Unindent(chevronWidth);
        ImGui.Separator();

        DrawZoneGroups(catalog.ZoneGroupsPresent, string.Empty);
    }

    /// <summary>
    /// The branches of one level of the tree of the Zone filter, each followed, once unfolded, by
    /// the branches under it then by its zones.
    /// </summary>
    /// <param name="path">The names of the branches above, which tell two branches of one name apart.</param>
    private void DrawZoneGroups(IReadOnlyList<ZoneGroup> groups, string path)
    {
        var chevronWidth = ImGui.GetFontSize();
        for (var index = 0; index < groups.Count; index++)
        {
            var group = groups[index];
            var key = $"{path}/{group.Name}";
            ImGui.PushID(index);
            var unfolded = unfoldedZoneGroups.Contains(key);
            var at = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton("##fold", new Vector2(chevronWidth, ImGui.GetTextLineHeight())))
            {
                if (!unfoldedZoneGroups.Remove(key))
                    unfoldedZoneGroups.Add(key);
            }

            var chevron = unfolded ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight;
            Theme.DrawIcon(
                ImGui.GetWindowDrawList(), new Vector2(MathF.Round(at.X + ((chevronWidth - Theme.IconWidth(chevron)) / 2)), at.Y),
                chevron, ImGui.IsItemHovered() ? Theme.Text : Theme.TextFaint);
            ImGui.SameLine(0, 0);

            var kept = group.AllZones.Count(zones.Contains);
            var all = kept == group.AllZones.Count;
            if (Theme.FilterOption(group.Name, all, true, true, partial: kept > 0))
            {
                if (all)
                    zones.ExceptWith(group.AllZones);
                else
                    zones.UnionWith(group.AllZones);
                dirty = true;
            }

            if (unfolded)
            {
                // The chevron of a branch goes under the mark of the one above, the mark of a zone under its label.
                ImGui.Indent(chevronWidth);
                ImGui.PushID("groups");
                DrawZoneGroups(group.Groups, key);
                ImGui.PopID();

                ImGui.Indent(Theme.FilterOptionIndent);
                for (var i = 0; i < group.Zones.Count; i++)
                {
                    var zone = group.Zones[i];
                    ImGui.PushID(i);
                    if (Theme.FilterOption(zone, zones.Contains(zone), true, true))
                    {
                        if (!zones.Remove(zone))
                            zones.Add(zone);
                        dirty = true;
                    }

                    ImGui.PopID();
                }

                ImGui.Unindent(chevronWidth + Theme.FilterOptionIndent);
            }

            ImGui.PopID();
        }
    }

    /// <summary>
    /// The entries of the Collection filter, as the tree of the sidebar: each group, an entry that
    /// picks all its collections at once, then its collections under it, each with its icon. A
    /// click keeps one entry alone; with Ctrl it is added or removed, and the list stays open.
    /// </summary>
    private void DrawCollectionOptions()
    {
        var adding = ImGui.GetIO().KeyCtrl;
        var boxes = adding || kindsKept.Count > 1;
        if (Theme.FilterOption(Loc.AllCollections, kindsKept.Count == 0, boxes, false) && kindsKept.Count > 0)
        {
            kindsKept.Clear();
            dirty = true;
        }

        foreach (var (group, members) in groups)
        {
            var kept = members.Count(kindsKept.Contains);
            var all = kept == members.Count;
            ImGui.PushID((int)group);
            if (Theme.FilterOption(Loc.Group(group), all, boxes, adding, partial: kept > 0))
            {
                // Alone, the group replaces the choice. With Ctrl it is added, or removed once whole.
                if (!adding)
                    kindsKept.Clear();
                if (adding && all)
                    kindsKept.ExceptWith(members);
                else
                    kindsKept.UnionWith(members);
                dirty = true;
            }

            ImGui.Indent(Theme.FilterOptionIndent);
            foreach (var kind in members)
            {
                ImGui.PushID((int)kind);
                var clicked = Theme.FilterOption(Loc.Collection(kind), kindsKept.Contains(kind), boxes, adding, KindIcon(kind));
                ImGui.PopID();
                if (clicked)
                    PickOption(kindsKept, kind, adding);
            }

            ImGui.Unindent(Theme.FilterOptionIndent);
            ImGui.PopID();
        }

        ImGui.Separator();
        ImGui.TextColored(Theme.TextFaint, Loc.MultiSelectHint);
    }

    /// <summary>
    /// The Currency filter, right after the Source filter: there only while the sources kept have
    /// entries with a price, with the currencies of those sources alone. A currency the sources
    /// kept no longer have is dropped from the choice. Its text is the currency kept, the category
    /// when exactly its currencies are, or how many.
    /// </summary>
    private void DrawCurrencyFilter(CollectableCatalog catalog)
    {
        var options = sources.Count == 0 ? [] : catalog.CurrenciesPresent.Where(o => o.Sources.Overlaps(sources)).ToList();
        if (currencies.RemoveWhere(id => options.All(o => o.ItemId != id)) > 0)
            dirty = true;
        if (options.Count == 0)
            return;

        var text = currencies.Count switch
        {
            0 => Loc.AllCurrencies,
            1 => options.First(o => o.ItemId == currencies.First()).Name,
            _ => options.GroupBy(o => o.Category).FirstOrDefault(c => c.Key.Length > 0 && c.Count() == currencies.Count && c.All(o => currencies.Contains(o.ItemId)))?.Key
                ?? Loc.CurrencyCount(currencies.Count),
        };
        NextFilter(Theme.FilterComboWidth(text));
        if (Theme.BeginFilterCombo("##currency", text, currencies.Count > 0))
        {
            DrawCurrencyOptions(options);
            ImGui.EndCombo();
        }
    }

    /// <summary>
    /// The entries of the Currency filter, as those of the Source filter: the groups of the
    /// currencies, each an entry that picks all its currencies at once, listed under it. A group
    /// of one currency is that currency alone.
    /// </summary>
    private void DrawCurrencyOptions(List<CurrencyOption> options)
    {
        var adding = ImGui.GetIO().KeyCtrl;
        var boxes = adding || currencies.Count > 1;
        if (Theme.FilterOption(Loc.AllCurrencies, currencies.Count == 0, boxes, false, 0u) && currencies.Count > 0)
        {
            currencies.Clear();
            dirty = true;
        }

        var id = 0;
        foreach (var category in options.GroupBy(o => o.Category))
        {
            var children = category.ToList();
            var grouped = children.Count > 1 && category.Key.Length > 0;
            if (grouped)
            {
                var items = children.Select(o => o.ItemId).ToList();
                var kept = items.Count(currencies.Contains);
                var all = kept == items.Count;
                ImGui.PushID(id++);
                var clicked = Theme.FilterOption(category.Key, all, boxes, adding, partial: kept > 0);
                ImGui.PopID();
                if (clicked)
                {
                    // Alone, the category replaces the choice. With Ctrl it is added, or removed once whole.
                    if (!adding)
                        currencies.Clear();
                    if (adding && all)
                        currencies.ExceptWith(items);
                    else
                        currencies.UnionWith(items);
                    dirty = true;
                }

                ImGui.Indent(Theme.FilterOptionIndent);
            }

            foreach (var option in children)
            {
                ImGui.PushID(id++);
                var clicked = Theme.FilterOption(option.Name, currencies.Contains(option.ItemId), boxes, adding, option.IconId);
                ImGui.PopID();
                if (clicked)
                    PickOption(currencies, option.ItemId, adding);
            }

            if (grouped)
                ImGui.Unindent(Theme.FilterOptionIndent);
        }

        ImGui.Separator();
        ImGui.TextColored(Theme.TextFaint, Loc.MultiSelectHint);
    }

    /// <summary>
    /// The entries of a filter that takes several values. A click keeps one value, as a radio button. With
    /// Ctrl held the entries turn into check boxes: a click adds or removes one, and the list stays open.
    /// A filter whose values have a game icon gives it with <paramref name="icon"/>.
    /// </summary>
    private void DrawFilterOptions<T>(HashSet<T> kept, IReadOnlyList<T> options, string allLabel, Func<T, string> label, Func<T, uint>? icon = null)
    {
        var adding = ImGui.GetIO().KeyCtrl;
        var boxes = adding || kept.Count > 1;
        if (Theme.FilterOption(allLabel, kept.Count == 0, boxes, false, icon != null ? 0u : null) && kept.Count > 0)
        {
            kept.Clear();
            dirty = true;
        }

        for (var i = 0; i < options.Count; i++)
        {
            var option = options[i];
            ImGui.PushID(i);
            var clicked = Theme.FilterOption(label(option), kept.Contains(option), boxes, adding, icon?.Invoke(option));
            ImGui.PopID();
            if (clicked)
                PickOption(kept, option, adding);
        }

        ImGui.Separator();
        ImGui.TextColored(Theme.TextFaint, Loc.MultiSelectHint);
    }

    /// <summary>A click on an entry of a filter that takes several values: it alone is kept, or with Ctrl it is added or removed.</summary>
    private void PickOption<T>(HashSet<T> kept, T option, bool adding)
    {
        if (!adding)
        {
            kept.Clear();
            kept.Add(option);
        }
        else if (!kept.Remove(option))
        {
            kept.Add(option);
        }

        dirty = true;
    }

    /// <summary>The text of the Source filter: the source kept, the group when exactly its sources are, or how many.</summary>
    private string SourceFilterText(CollectableCatalog catalog)
    {
        if (sources.Count == 0)
            return Loc.AllSources;
        if (sources.Count == 1)
            return Loc.Source(sources.First());

        foreach (var (group, children) in catalog.SourceGroupsPresent)
        {
            if (children.Count == sources.Count && sources.IsSupersetOf(children))
                return Loc.Group(group);
        }

        return Loc.SourceCount(sources.Count);
    }

    /// <summary>
    /// The entries of the Source filter, as <see cref="DrawFilterOptions"/> but with the groups first: each
    /// one is an entry that picks all its sources at once, listed under it. Then the sources that stand alone.
    /// </summary>
    private void DrawSourceOptions(CollectableCatalog catalog)
    {
        var adding = ImGui.GetIO().KeyCtrl;
        var boxes = adding || sources.Count > 1;
        if (Theme.FilterOption(Loc.AllSources, sources.Count == 0, boxes, false, 0u) && sources.Count > 0)
        {
            sources.Clear();
            dirty = true;
        }

        var id = 0;
        foreach (var (group, children) in catalog.SourceGroupsPresent)
        {
            var kept = children.Count(sources.Contains);
            var all = kept == children.Count;
            ImGui.PushID(id++);
            var clicked = Theme.FilterOption(Loc.Group(group), all, boxes, adding, partial: kept > 0);
            ImGui.PopID();
            if (clicked)
            {
                // Alone, the group replaces the choice. With Ctrl it is added, or removed once whole.
                if (!adding)
                    sources.Clear();
                if (adding && all)
                    sources.ExceptWith(children);
                else
                    sources.UnionWith(children);
                dirty = true;
            }

            ImGui.Indent(Theme.FilterOptionIndent);
            foreach (var source in children)
                SourceOption(source, id++, boxes, adding);
            ImGui.Unindent(Theme.FilterOptionIndent);
        }

        if (catalog.SourceGroupsPresent.Count > 0)
            ImGui.Separator();
        foreach (var source in catalog.UngroupedSourceTypesPresent)
            SourceOption(source, id++, boxes, adding);

        ImGui.Separator();
        ImGui.TextColored(Theme.TextFaint, Loc.MultiSelectHint);
    }

    private void SourceOption(SourceType source, int id, bool boxes, bool adding)
    {
        ImGui.PushID(id);
        var clicked = Theme.FilterOption(Loc.Source(source), sources.Contains(source), boxes, adding, Theme.SourceIcon(source));
        ImGui.PopID();
        if (clicked)
            PickOption(sources, source, adding);
    }

    /// <summary>An entry of the exclusions: a check box, and the list stays open to tick the others.</summary>
    private void ExcludeOption(string label, ref bool excluded)
    {
        if (!Theme.FilterOption(label, excluded, true, true))
            return;

        excluded = !excluded;
        dirty = true;
    }

    /// <summary>Places the next filter after the previous one, or on a new line when it does not fit.</summary>
    private static void NextFilter(float width)
    {
        ImGui.SameLine();
        if (ImGui.GetContentRegionAvail().X < width)
            ImGui.NewLine();
    }

    private void SetFilter(ref string? field, string? value)
    {
        field = value;
        dirty = true;
    }

    private static string TradeLabel(Trade option) => option switch
    {
        Trade.Tradeable => Loc.OnlyTradeable,
        Trade.Untradeable => Loc.OnlyUntradeable,
        _ => Loc.AnyTradeability,
    };

    private static string ShowLabel(Show option) => option switch
    {
        Show.Owned => Loc.ShowOwned,
        Show.Missing => Loc.ShowMissing,
        _ => Loc.ShowAll,
    };

    private static string DutyShowLabel(DutyShow option) => option switch
    {
        DutyShow.Completed => Loc.ShowDutiesCompleted,
        DutyShow.Cleared => Loc.ShowDutiesCleared,
        DutyShow.Unlocked => Loc.ShowDutiesUnlocked,
        DutyShow.Locked => Loc.ShowDutiesLocked,
        _ => Loc.ShowDutiesAll,
    };

    private static string PatchLabel(decimal? patch) => patch?.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>The Patch cell: "6.4", "3.x" when only the expansion is known, empty when nothing is.</summary>
    private static string PatchCell(Collectable item)
        => item.Patch != null ? PatchLabel(item.Patch) : item.ExpansionWithoutPatch != 0 ? $"{item.ExpansionWithoutPatch}.x" : string.Empty;

    // ---------------------------------------------------------------- sidebar

    // Metrics of a sidebar line, shared by its drawing and by the width of the sidebar.
    private static float SidebarPad => 6 * Scale;

    private static float SidebarBarHeight => 3 * Scale;

    private static float SidebarLineHeight => ImGui.GetTextLineHeight() + (3 * Scale) + SidebarBarHeight + (SidebarPad * 2);

    /// <summary>What a child of a group is pushed to the right by.</summary>
    private static float SidebarIndent => 20 * Scale;

    /// <summary>How far the sections of a collection stand to the right of it.</summary>
    private static float SidebarSectionIndent => 12 * Scale;

    private static float SidebarGroupHeight => ImGui.GetTextLineHeight() + (SidebarPad * 2);

    /// <summary>
    /// A line of the sidebar: the overview (no group, no kind), a group (no kind), a collection of
    /// a group, or a section of a collection.
    /// </summary>
    private readonly record struct SidebarLine(CollectionGroup? Group, CollectionKind? Kind, string Label, string Count, float Fraction, bool Dimmed, CollectionSection? Section = null, (float Fraction, Vector4 Color)[]? Parts = null);

    private string SidebarCount(int owned, int total, int visible) => show switch
    {
        Show.Owned => Loc.CountOwned(visible),
        Show.Missing => Loc.CountMissing(visible),
        _ => $"{owned}/{total}",
    };

    /// <summary>The count of a line of the duties, in the words of the state they are narrowed to.</summary>
    private string SidebarDutyCount(Slice slice) => dutyShow switch
    {
        DutyShow.Completed => Loc.CountDutiesCompleted(slice.Visible.Count),
        DutyShow.Cleared => Loc.CountDutiesCleared(slice.Visible.Count),
        DutyShow.Unlocked => Loc.CountDutiesUnlocked(slice.Visible.Count),
        DutyShow.Locked => Loc.CountDutiesLocked(slice.Visible.Count),
        _ => $"{slice.Owned}/{slice.Total}",
    };

    /// <summary>
    /// The sidebar's lines: the overview, then each group followed by its collections, each
    /// followed by its sections. The collections of a folded group and the sections of a
    /// collection that is not selected are there too: the sidebar is as wide whatever it shows.
    /// </summary>
    private List<SidebarLine> SidebarEntries()
    {
        var owned = slices.Values.Sum(s => s.Owned);
        var total = slices.Values.Sum(s => s.Total);
        var entries = new List<SidebarLine>
        {
            new(null, null, Loc.Overview, $"{Percent(owned, total)}%", Fraction(owned, total), false),
            new(null, CollectionKind.All, Loc.Collection(CollectionKind.All), SidebarCount(allSlice.Owned, allSlice.Total, allSlice.Visible.Count), Fraction(allSlice.Owned, allSlice.Total), allSlice.Visible.Count == 0),
        };

        foreach (var (group, members) in groups)
        {
            var groupOwned = members.Sum(k => slices[k].Owned);
            var groupTotal = members.Sum(k => slices[k].Total);
            var groupVisible = members.Sum(k => slices[k].Visible.Count);
            entries.Add(new(group, null, Loc.Group(group), SidebarCount(groupOwned, groupTotal, groupVisible), Fraction(groupOwned, groupTotal), groupVisible == 0));

            foreach (var kind in members)
            {
                var slice = slices[kind];
                entries.Add(new(group, kind, Loc.Collection(kind), kind == CollectionKind.Duties ? SidebarDutyCount(slice) : SidebarCount(slice.Owned, slice.Total, slice.Visible.Count), Fraction(slice.Owned, slice.Total), slice.Visible.Count == 0, Parts: slice.DutyParts));

                foreach (var section in sectionsByKind.GetValueOrDefault(kind) ?? [])
                {
                    var part = sectionSlices[section];
                    entries.Add(new(group, kind, section.Name, kind == CollectionKind.Duties ? SidebarDutyCount(part) : SidebarCount(part.Owned, part.Total, part.Visible.Count), Fraction(part.Owned, part.Total), part.Visible.Count == 0, section, part.DutyParts));
                }
            }
        }

        return entries;
    }

    /// <summary>Wide enough for the icon, the longest name and its count side by side, whatever the language.</summary>
    private static float SidebarWidth(List<SidebarLine> entries)
    {
        var icon = SidebarLineHeight - (SidebarPad * 2);
        var line = 0f;
        foreach (var entry in entries)
        {
            var text = ImGui.CalcTextSize(entry.Label).X + ImGui.CalcTextSize(entry.Count).X + (14 * Scale);
            var lead = entry.Section != null ? SidebarIndent + SidebarSectionIndent + icon : entry.Kind != null && entry.Group != null ? SidebarIndent + icon : entry.Group != null ? ImGui.GetFontSize() : icon;
            line = Math.Max(line, (SidebarPad * 3) + lead + text);
        }

        return Math.Max(230 * Scale, line + (Theme.Px(6) * 2) + ImGui.GetStyle().ScrollbarSize);
    }

    private void DrawSidebar(List<SidebarLine> entries)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Theme.Px(8, 2));
        foreach (var entry in entries)
        {
            if (entry.Group is not { } group)
            {
                if (entry.Kind is not { } ungrouped)
                {
                    if (SidebarEntry(OverviewIcon, entry.Label, entry.Count, "overview", entry.Fraction, selected == null, false))
                        Select(null);
                    continue;
                }

                // The collection of every other one, under no group, right after the overview.
                if (SidebarEntry(KindIcon(ungrouped), entry.Label, entry.Count, ungrouped.ToString(), entry.Fraction, selected == ungrouped, entry.Dimmed))
                    Select(ungrouped);

                // The two stand apart from the collections.
                Theme.Rule();
                continue;
            }

            var collapsed = configuration.CollapsedGroups.Contains(group);
            if (entry.Kind is not { } kind)
            {
                // Folded over the collection on screen, the group is what shows where the user is.
                var holdsSelection = collapsed && selected is { } s && s != CollectionKind.All && CollectionGroups.Of(s) == group;
                if (SidebarGroup(entry.Label, entry.Count, group.ToString(), collapsed, holdsSelection, entry.Dimmed))
                    ToggleGroup(group);
                continue;
            }

            if (collapsed)
                continue;

            // The sections of a collection show under it while it is unfolded, a step to the right of
            // it: their icon, for those that have one, then their name. Several collections can be
            // unfolded at once, selected or not.
            if (entry.Section is { } section)
            {
                if (!configuration.UnfoldedCollections.Contains(kind))
                    continue;

                ImGui.Indent(SidebarIndent + SidebarSectionIndent);
                if (SidebarEntry(section.IconId, entry.Label, entry.Count, $"{kind}.{section.Id}", entry.Fraction, selectedSection == section, entry.Dimmed, entry.Parts))
                    Select(kind, section);
                ImGui.Unindent(SidebarIndent + SidebarSectionIndent);
                continue;
            }

            // A collection with sections has a chevron in the margin its indent leaves, inside its
            // line, as a group has: the line starts at the margin. A click on the chevron folds or
            // unfolds its sections and selects nothing: another collection can stay on screen. A
            // click on the rest of the line opens the collection, its sections unfolded, then folds
            // or unfolds them once it is the one on screen.
            var hasSections = sectionsByKind.ContainsKey(kind);
            var whole = selected == kind && selectedSection == null;
            FontAwesomeIcon? chevron = !hasSections ? null : configuration.UnfoldedCollections.Contains(kind) ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight;
            if (!hasSections)
                ImGui.Indent(SidebarIndent);
            if (SidebarEntry(KindIcon(kind), entry.Label, entry.Count, kind.ToString(), entry.Fraction, whole, entry.Dimmed, entry.Parts, chevron))
            {
                if (hasSections && (whole || ImGui.GetMousePos().X < ImGui.GetItemRectMin().X + SidebarIndent))
                    ToggleSections(kind);
                else
                    Select(kind);
            }

            if (!hasSections)
                ImGui.Unindent(SidebarIndent);
        }

        ImGui.PopStyleVar();
    }

    private void Select(CollectionKind? kind, CollectionSection? section = null)
    {
        selected = kind;
        selectedSection = section;
        dirty = true;

        // Kept from a session to the next: the minimal window opens on it.
        if (configuration.Selected != kind || configuration.SelectedSection != section?.Id)
        {
            configuration.Selected = kind;
            configuration.SelectedSection = section?.Id;
            configuration.Save();
        }

        // A collection with sections opens with them unfolded.
        if (kind is { } opened && sectionsByKind.ContainsKey(opened) && configuration.UnfoldedCollections.Add(opened))
            configuration.Save();

        // A collection opened from the overview shows in the sidebar too.
        if (kind is { } k && k != CollectionKind.All && configuration.CollapsedGroups.Remove(CollectionGroups.Of(k)))
            configuration.Save();
    }

    /// <summary>Folds or unfolds the sections of a collection in the sidebar. The state is kept from a session to the next.</summary>
    private static void ToggleSections(CollectionKind kind)
    {
        if (!configuration.UnfoldedCollections.Remove(kind))
            configuration.UnfoldedCollections.Add(kind);
        configuration.Save();
    }

    private static void ToggleGroup(CollectionGroup group)
    {
        if (!configuration.CollapsedGroups.Remove(group))
            configuration.CollapsedGroups.Add(group);
        configuration.Save();
    }

    /// <summary>The line of a group: a chevron, its name and the count of its collections together. A click folds or unfolds it.</summary>
    private static bool SidebarGroup(string label, string count, string id, bool collapsed, bool active, bool dimmed)
    {
        var pad = SidebarPad;
        var size = new Vector2(ImGui.GetContentRegionAvail().X, SidebarGroupHeight);
        var pos = ImGui.GetCursorScreenPos();

        if (dimmed)
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * 0.4f);

        var clicked = ImGui.InvisibleButton($"##group{id}", size);
        var hovered = ImGui.IsItemHovered();

        var draw = ImGui.GetWindowDrawList();
        if (hovered)
            draw.AddRectFilled(pos, pos + size, Theme.U32(Theme.SurfaceHover, 0.7f), Theme.Px(6));

        var textY = MathF.Round(pos.Y + pad);
        var slot = ImGui.GetFontSize();
        var chevron = collapsed ? FontAwesomeIcon.ChevronRight : FontAwesomeIcon.ChevronDown;
        var chevronX = MathF.Round(pos.X + pad + ((slot - Theme.IconWidth(chevron)) / 2));
        Theme.DrawIcon(draw, new Vector2(chevronX, textY), chevron, active ? Theme.Accent : Theme.TextFaint);

        var countSize = ImGui.CalcTextSize(count);
        draw.AddText(new Vector2(MathF.Round(pos.X + (pad * 2) + slot), textY), Theme.U32(active ? Theme.AccentBright : hovered ? Theme.Text : Theme.TextMuted), label);
        draw.AddText(new Vector2(MathF.Round(pos.X + size.X - pad - countSize.X), textY), Theme.U32(Theme.TextFaint), count);

        if (dimmed)
            ImGui.PopStyleVar();

        return clicked;
    }

    private static bool SidebarEntry(uint icon, string label, string count, string id, float fraction, bool active, bool dimmed, (float Fraction, Vector4 Color)[]? parts = null, FontAwesomeIcon? chevron = null)
    {
        var pad = SidebarPad;
        var barHeight = SidebarBarHeight;
        var size = new Vector2(ImGui.GetContentRegionAvail().X, SidebarLineHeight);
        var pos = ImGui.GetCursorScreenPos();
        var iconSize = size.Y - (pad * 2);

        // A line with a chevron starts a step to the left of the others: the chevron takes the room their indent leaves.
        var lead = chevron != null ? SidebarIndent : 0f;
        var left = pos.X + lead + (pad * 2) + iconSize;
        var right = pos.X + size.X - pad;

        if (dimmed)
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * 0.4f);

        var clicked = ImGui.InvisibleButton($"##nav{id}", size);
        var hovered = ImGui.IsItemHovered();

        var draw = ImGui.GetWindowDrawList();
        if (active)
        {
            // The selected line: a tinted background and a bar of the accent color on its left edge,
            // after the chevron when it has one: the bars of the collections line up.
            draw.AddRectFilled(pos, pos + size, Theme.U32(Theme.Secondary, 0.14f), Theme.Px(6));
            draw.AddRectFilled(new Vector2(pos.X + lead, pos.Y + pad), new Vector2(pos.X + lead + Theme.Px(3), pos.Y + size.Y - pad), Theme.U32(Theme.Accent), Theme.Px(2));
        }
        else if (hovered)
        {
            draw.AddRectFilled(pos, pos + size, Theme.U32(Theme.SurfaceHover, 0.7f), Theme.Px(6));
        }

        if (chevron is { } glyph)
        {
            var at = new Vector2(
                MathF.Round(pos.X + ((lead - Theme.IconWidth(glyph)) / 2)),
                MathF.Round(pos.Y + ((size.Y - ImGui.GetTextLineHeight()) / 2)));
            Theme.DrawIcon(draw, at, glyph, active ? Theme.Accent : hovered ? Theme.Text : Theme.TextFaint);
        }

        if (GameIcon(icon) is { } texture)
            draw.AddImage(texture, new Vector2(pos.X + lead + pad, pos.Y + pad), new Vector2(pos.X + lead + pad + iconSize, pos.Y + pad + iconSize), Vector2.Zero, Vector2.One, Theme.U32(Vector4.One));

        var textY = MathF.Round(pos.Y + pad - Scale);
        var countSize = ImGui.CalcTextSize(count);
        draw.AddText(new Vector2(MathF.Round(left), textY), Theme.U32(active ? Theme.AccentBright : Theme.Text), label);
        draw.AddText(new Vector2(MathF.Round(right - countSize.X), textY), Theme.U32(Theme.TextMuted), count);

        var barMin = new Vector2(left, pos.Y + size.Y - pad - barHeight);
        // The duties have the bar of their header: a part for each of their states.
        if (parts != null)
            Theme.DrawStackedBar(draw, barMin, new Vector2(right, barMin.Y + barHeight), parts);
        else
            Theme.DrawBar(draw, barMin, new Vector2(right, barMin.Y + barHeight), fraction);

        if (dimmed)
            ImGui.PopStyleVar();

        return clicked;
    }

    // ---------------------------------------------------------------- overview

    private void DrawOverview()
    {
        var owned = slices.Values.Sum(s => s.Owned);
        var total = slices.Values.Sum(s => s.Total);
        var complete = slices.Values.Count(s => s.Total > 0 && s.Owned == s.Total);
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var available = ImGui.GetContentRegionAvail().X;

        // The figures of the whole, on three cards filling the line.
        var cardWidth = MathF.Floor((available - (spacing * 2)) / 3);
        Theme.StatCard(Loc.Progress, $"{Percent(owned, total)}%", $"{owned} / {total}", Theme.ProgressColor(Fraction(owned, total)), cardWidth);
        ImGui.SameLine();
        Theme.StatCard(Loc.ShowMissing, (total - owned).ToString(), Loc.OutOf(total), Theme.Bad, cardWidth);
        ImGui.SameLine();
        Theme.StatCard(Loc.CompleteCollections, $"{complete} / {kinds.Count}", Loc.CollectionsWord, Theme.Accent, cardWidth);

        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextMuted);
        ImGui.TextWrapped(HasActiveFilters
            ? Loc.ItemsMatchingFilters(total)
            : Loc.ItemsInCollections(total, kinds.Count));
        ImGui.PopStyleColor();

        var pad = 10 * Scale;
        var gap = 6 * Scale;
        var barHeight = Theme.LabelledBarHeight;
        var line = ImGui.GetTextLineHeight();
        var tileHeight = (pad * 2) + (line * 2) + barHeight + (gap * 2);
        var tileIcon = tileHeight - (pad * 2);

        // A tile must hold its icon, then the longest collection name and its percentage on one line.
        var widestName = kinds.Count == 0 ? 0f : kinds.Max(kind => ImGui.CalcTextSize(Loc.Collection(kind)).X);
        var minTileWidth = Math.Max(250 * Scale, tileIcon + widestName + ImGui.CalcTextSize("100%").X + (pad * 3) + (spacing * 2));
        var columns = Math.Max(1, (int)((available + spacing) / (minTileWidth + spacing)));
        var tileSize = new Vector2(MathF.Floor((available - (spacing * (columns - 1))) / columns), tileHeight);

        foreach (var (group, members) in groups)
        {
            // The name of the group and its share, above its tiles.
            var groupOwned = members.Sum(k => slices[k].Owned);
            var groupTotal = members.Sum(k => slices[k].Total);
            ImGui.Dummy(new Vector2(0, 4 * Scale));
            ImGui.TextColored(Theme.TextMuted, Loc.Group(group));
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextFaint, $"{Percent(groupOwned, groupTotal)}%");

            var index = 0;
            foreach (var kind in members)
                DrawTileButton(kind, index++ % columns != 0, tileSize);
        }
    }

    /// <summary>The tile of a collection on the overview, as a button that opens it.</summary>
    private void DrawTileButton(CollectionKind kind, bool sameLine, Vector2 tileSize)
    {
        var slice = slices[kind];
        if (sameLine)
            ImGui.SameLine();

        var dimmed = slice.Visible.Count == 0;
        if (dimmed)
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * 0.4f);

        var pos = ImGui.GetCursorScreenPos();
        if (ImGui.InvisibleButton($"##tile{kind}", tileSize))
            Select(kind);
        var hovered = ImGui.IsItemHovered();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        DrawTile(kind, slice, pos, tileSize, hovered);

        if (dimmed)
            ImGui.PopStyleVar();
    }

    /// <summary>A collection on the overview: icon, name, percentage, progress bar with its counts and status, on a card.</summary>
    private void DrawTile(CollectionKind kind, Slice slice, Vector2 pos, Vector2 size, bool hovered)
    {
        var pad = 10 * Scale;
        var gap = 6 * Scale;
        var barHeight = Theme.LabelledBarHeight;
        var radius = Theme.Px(6);
        var line = ImGui.GetTextLineHeight();
        var max = pos + size;
        var iconSize = size.Y - (pad * 2);
        var fraction = Fraction(slice.Owned, slice.Total);
        var complete = slice.Total > 0 && slice.Owned == slice.Total;

        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(pos, max, Theme.U32(hovered ? Theme.SurfaceHover : Theme.Surface, hovered ? 1f : 0.8f), radius);
        draw.AddRect(pos, max, Theme.U32(hovered ? Theme.Accent : Theme.Line, hovered ? 0.6f : 0.8f), radius);
        if (complete)
            draw.AddRectFilled(new Vector2(pos.X + radius, pos.Y), new Vector2(max.X - radius, pos.Y + Theme.Px(2)), Theme.U32(Theme.Accent, 0.9f));

        if (GameIcon(KindIcon(kind)) is { } texture)
            draw.AddImage(texture, new Vector2(pos.X + pad, pos.Y + pad), new Vector2(pos.X + pad + iconSize, pos.Y + pad + iconSize), Vector2.Zero, Vector2.One, Theme.U32(Vector4.One));

        var left = MathF.Round(pos.X + (pad * 2) + iconSize);
        var right = max.X - pad;
        var y = MathF.Round(pos.Y + pad);

        var percent = $"{Percent(slice.Owned, slice.Total)}%";
        draw.AddText(new Vector2(left, y), Theme.U32(Theme.Text), Loc.Collection(kind));
        draw.AddText(new Vector2(MathF.Round(right - ImGui.CalcTextSize(percent).X), y), Theme.U32(complete ? Theme.AccentBright : Theme.Text), percent);

        y += MathF.Round(line + gap);
        var barMin = new Vector2(left, y);
        var barMax = new Vector2(right, y + barHeight);
        var counts = $"{slice.Owned} / {slice.Total}";
        if (slice.DutyParts is { } parts)
            Theme.DrawStackedBar(draw, barMin, barMax, parts, counts);
        else
            Theme.DrawBar(draw, barMin, barMax, fraction, counts);

        y += MathF.Round(barHeight + gap);
        var status = complete ? Loc.Complete : show == Show.Owned ? Loc.CountOwned(slice.Owned) : Loc.CountMissing(slice.Total - slice.Owned);
        draw.AddText(new Vector2(left, y), Theme.U32(complete ? Theme.Accent : Theme.TextFaint), status);
    }

    // ---------------------------------------------------------------- one collection

    private void DrawCollection(CollectionKind kind)
    {
        var slice = Shown(kind);
        var section = selectedSection is { } narrowed && narrowed.Kind == kind ? narrowed : null;
        var shown = slice.Visible.Count;
        var fraction = Fraction(slice.Owned, slice.Total);
        var style = ImGui.GetStyle();

        // The header: icon and title in the big font, badges, then the views on the right.
        // Each part is centred on the height of the line.
        float titleHeight;
        using (Theme.PushBigFont())
            titleHeight = ImGui.GetTextLineHeight();

        var frame = ImGui.GetFrameHeight();
        var rowHeight = Math.Max(titleHeight, frame);
        var startY = ImGui.GetCursorPosY();
        void Place(float height) => ImGui.SetCursorPosY(startY + MathF.Round((rowHeight - height) / 2));

        Place(titleHeight);
        Icon(section is { IconId: not 0 } ? section.IconId : KindIcon(kind), titleHeight, Vector4.One);
        ImGui.SameLine();
        Place(titleHeight);
        using (Theme.PushBigFont())
            ImGui.TextUnformatted(section == null ? Loc.Collection(kind) : $"{Loc.Collection(kind)} - {section.Name}");

        // The duties have three counts, each within the next: completed, cleared, unlocked. Their badges are
        // the legend of the bar under the header, which has a part in the color of each.
        var duties = kind == CollectionKind.Duties;
        var collected = duties ? Loc.DutiesCompletedCount(slice.Completed, slice.Total) : Loc.CollectedCount(slice.Owned, slice.Total);
        var badgeHeight = Theme.BadgeSize(collected).Y;
        ImGui.SameLine();
        Place(badgeHeight);

        // The game client holds the achievements earned only once its own window has been opened: until
        // then the count would be wrong, and a button that opens that window stands for it.
        // The titles follow: without the list of the titles, a title is known by its achievement.
        var achievements = kind == CollectionKind.Achievements;
        var titles = kind == CollectionKind.Titles;
        if (Plugin.ClientState.IsLoggedIn && ((achievements && !AchievementWindow.Loaded) || (titles && !AchievementWindow.TitlesLoaded)))
        {
            if (Theme.BadgeButton("##openAchievements", Loc.AchievementsNotLoaded, Theme.Warn))
                AchievementWindow.Open();
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(titles ? Loc.TitlesNotLoadedHint : Loc.AchievementsNotLoadedHint);
        }
        else
        {
            Theme.Badge(collected, duties ? Theme.Accent : Theme.ProgressColor(fraction));
            if (achievements)
            {
                // The achievement points earned, as the window of the game counts them.
                ImGui.SameLine();
                Place(badgeHeight);
                Theme.Badge(Loc.AchievementPointsCount(slice.PointsEarned, slice.Points), Theme.Secondary);
            }
        }

        // The rolls have a player right after their count: what is playing, and the button that plays or stops it.
        if (kind == CollectionKind.OrchestrionRolls)
        {
            ImGui.SameLine(0, style.ItemSpacing.X * 2);
            DrawPlayer(slice, startY + MathF.Round((rowHeight - frame) / 2));
        }

        if (duties)
        {
            ImGui.SameLine();
            Place(badgeHeight);
            Theme.Badge(Loc.DutiesClearedCount(slice.Owned, slice.Total), Theme.Good);
            ImGui.SameLine();
            Place(badgeHeight);
            Theme.Badge(Loc.DutiesUnlockedCount(slice.Unlocked, slice.Total), Theme.Secondary);
        }

        // What the game still lets the character do before the next reset, whatever the entry.
        var allowance = !Plugin.ClientState.IsLoggedIn ? null : kind switch
        {
            CollectionKind.AlliedSocieties => Loc.DailyQuestsLeft(AlliedSocietyState.DailyQuestsLeft(), AlliedSocietyState.DailyQuests),
            CollectionKind.CustomDeliveries => Loc.WeeklyDeliveriesLeft(CustomDeliveryState.WeeklyDeliveriesLeft(), CustomDeliveryState.WeeklyDeliveries),
            _ => null,
        };
        if (allowance != null)
        {
            ImGui.SameLine();
            Place(badgeHeight);
            Theme.Badge(allowance, Theme.Secondary);
        }

        if (shown != slice.Total)
        {
            ImGui.SameLine();
            Place(badgeHeight);
            Theme.Badge(Loc.CountShown(shown), Theme.Secondary);
        }

        // The window of GatherBuddy, while it is loaded, from the collections it has a tab on.
        if (GatherBuddy.HasTab(kind) && GatherBuddy.Available)
        {
            ImGui.SameLine();
            Place(badgeHeight);
            if (Theme.BadgeButton("##openGatherBuddy", Loc.GatherBuddyName, Theme.Accent))
                GatherBuddy.Open(kind);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(Loc.OpenGatherBuddy);

            // The tab is picked once the window is drawn, which may be a frame or two after the click.
            GatherBuddy.SelectWantedTab();
        }

        // Right-aligned on the title's line, or on a line of their own when the title leaves no room.
        var buttons = (frame * 2) + style.ItemSpacing.X;
        var buttonsY = startY + MathF.Round((rowHeight - frame) / 2);
        var nextY = startY + rowHeight + style.ItemSpacing.Y;
        ImGui.SameLine();
        if (ImGui.GetContentRegionAvail().X < buttons)
        {
            ImGui.NewLine();
            buttonsY = nextY;
            nextY += frame + style.ItemSpacing.Y;
            ImGui.SetCursorPosY(buttonsY);
        }
        else
        {
            ImGui.SetCursorPos(new Vector2(ImGui.GetWindowContentRegionMax().X - buttons, buttonsY));
        }

        if (Theme.IconButton("##viewIcons", FontAwesomeIcon.Th, Loc.ViewIcons, view == CollectionView.Icons))
            SetView(CollectionView.Icons);
        ImGui.SameLine();
        ImGui.SetCursorPosY(buttonsY);
        if (Theme.IconButton("##viewTable", FontAwesomeIcon.List, Loc.ViewTable, view == CollectionView.Table))
            SetView(CollectionView.Table);

        ImGui.SetCursorPosY(nextY);
        if (slice.DutyParts is { } parts)
            Theme.StackedBar(ImGui.GetContentRegionAvail().X, 4 * Scale, parts);
        else
            Theme.ProgressBar(fraction, ImGui.GetContentRegionAvail().X, 4 * Scale);

        if (shown == 0)
        {
            Theme.CenteredHint(Loc.NothingMatches, FontAwesomeIcon.Search);
            return;
        }

        // The table has columns for what the tooltip of an entry then leaves out. Not the one of
        // every collection as one, which has the shared columns alone.
        fullTooltip = view != CollectionView.Table || kind == CollectionKind.All;
        switch (view)
        {
            case CollectionView.Icons:
                DrawIcons(slice.Visible);
                break;
            case CollectionView.Table:
                DrawTable(kind, slice);
                break;
        }
    }

    /// <summary>How wide the player of the rolls writes what is playing, before scaling.</summary>
    private const float PlayerWidth = 250;

    /// <summary>The roll the player shows: the one playing, else the last one played from here.</summary>
    private Collectable? playerRoll;

    /// <summary>
    /// The player of the orchestrion rolls, in the header of the collection, after the count: a button that stops
    /// the roll playing, or plays one when none is, then the name of the roll and how far into it
    /// the music is, out of how long it lasts, with a line under them that fills as it plays.
    /// While nothing plays, the button plays the roll played last, else the first of the list,
    /// and the name is the music the game itself is playing, when the Orchestrion plugin names it.
    /// </summary>
    private void DrawPlayer(Slice slice, float y)
    {
        // The rolls are shown: time to read how long each lasts.
        var rolls = loading.Result.Of(CollectionKind.OrchestrionRolls);
        OrchestrionDurations.Read(rolls);

        var playing = RollPlayer.Playing;
        var shown = playing != 0 ? playing : RollPlayer.Last;
        if (playerRoll?.Id != shown)
            playerRoll = shown == 0 ? null : rolls.FirstOrDefault(roll => roll.Id == shown);

        var next = playerRoll ?? slice.Rows.FirstOrDefault()?.Entry;
        ImGui.SetCursorPosY(y);
        PlayButton("##player", playing != 0 ? playing : next?.Id ?? 0, playing != 0);
        ImGui.SameLine();
        ImGui.SetCursorPosY(y);

        var size = new Vector2(Theme.Px(PlayerWidth), ImGui.GetFrameHeight());
        var min = ImGui.GetCursorScreenPos();
        ImGui.Dummy(size);
        var draw = ImGui.GetWindowDrawList();
        var line = MathF.Max(1f, MathF.Round(2 * Scale));
        var textY = min.Y + MathF.Round((size.Y - line - ImGui.GetTextLineHeight()) / 2);

        // How far into the music, out of how long it lasts: the music starts again once it is over.
        var duration = playing != 0 ? playerRoll?.Duration ?? 0 : 0;
        var elapsed = RollPlayer.Elapsed is { } since ? (int)since.TotalSeconds : -1;
        if (elapsed >= 0 && duration > 0)
            elapsed %= duration;
        var time = playing == 0 ? string.Empty
            : elapsed >= 0 && duration > 0 ? $"{Loc.Duration(elapsed)} / {Loc.Duration(duration)}"
            : elapsed >= 0 ? Loc.Duration(elapsed)
            : duration > 0 ? Loc.Duration(duration) : string.Empty;
        var timeWidth = time.Length > 0 ? ImGui.CalcTextSize(time).X : 0f;
        if (time.Length > 0)
            draw.AddText(new Vector2(min.X + size.X - timeWidth, textY), Theme.U32(Theme.TextMuted), time);

        // With no roll playing, the music of the game itself, when the Orchestrion plugin is there to name it.
        var ambient = playing != 0 ? string.Empty : OrchestrionPlugin.CurrentTitle;
        var name = playing != 0 ? playerRoll?.Name ?? string.Empty : ambient.Length > 0 ? ambient : Loc.NothingPlaying;
        var room = size.X - (time.Length > 0 ? timeWidth + ImGui.GetStyle().ItemSpacing.X : 0f);

        // The music of the game that is a roll has the icon of that roll before its name, dimmed when the roll is not owned.
        var nameX = min.X;
        if (playing == 0 && CurrentRoll() is { } roll && GameIcon(roll.IconId) is { } icon)
        {
            var side = ImGui.GetTextLineHeight();
            draw.AddImage(icon, new Vector2(nameX, textY), new Vector2(nameX + side, textY + side), Vector2.Zero, Vector2.One, ImGui.GetColorU32(roll.Owned ? Vector4.One : MissingTint));
            nameX += side + DetailGap;
            room -= side + DetailGap;
        }

        draw.AddText(new Vector2(nameX, textY), Theme.U32(playing != 0 ? Theme.Text : Theme.TextMuted), Truncated(name, room));
        if (ImGui.IsItemHovered())
        {
            // A click on the name goes to the roll of that music in the list, when it has one.
            var target = CurrentRoll();
            var hint = playing != 0 ? name : ambient.Length > 0 ? Loc.GameMusic(ambient) : string.Empty;
            if (target != null)
            {
                hint = $"{hint}\n{Loc.ShowInList}";
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                if (ImGui.IsItemClicked())
                    scrollTo = target;
            }

            if (hint.Length > 0)
                ImGui.SetTooltip(hint);
        }

        // The line under them, filled as far as the music is.
        var bottom = min.Y + size.Y;
        draw.AddRectFilled(new Vector2(min.X, bottom - line), new Vector2(min.X + size.X, bottom), Theme.U32(Theme.LineSoft));
        if (elapsed >= 0 && duration > 0)
            draw.AddRectFilled(new Vector2(min.X, bottom - line), new Vector2(min.X + (size.X * elapsed / duration), bottom), Theme.U32(Theme.Accent));
    }

    /// <summary>The entry the lists are to scroll to when they are next drawn: the roll of the music playing, asked for from the player.</summary>
    private Collectable? scrollTo;

    // The roll of the music the game itself plays, found by its title: kept while the title does not change.
    private string ambientTitle = string.Empty;
    private Collectable? ambientRoll;

    /// <summary>The rolls by what two spellings of a name share, in the interface language and in English: see <see cref="TitleKey"/>.</summary>
    private Dictionary<string, Collectable>? rollsByTitle;

    /// <summary>What two spellings of one title share: its letters and its digits, in lower case.</summary>
    private static string TitleKey(string title)
        => new(title.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    /// <summary>
    /// The roll of the music playing: the roll being played, else the roll named as the music
    /// the game itself plays. The Orchestrion plugin gives that music its titles, in the
    /// interface language and in English, and a roll is found by its name in either, whatever
    /// the case and the punctuation. Null when nothing plays, or when no roll has that name.
    /// </summary>
    private Collectable? CurrentRoll()
    {
        var rolls = loading.Result.Of(CollectionKind.OrchestrionRolls);
        var playing = RollPlayer.Playing;
        if (playing != 0)
            return playerRoll?.Id == playing ? playerRoll : rolls.FirstOrDefault(roll => roll.Id == playing);

        var title = OrchestrionPlugin.CurrentTitle;
        if (title == ambientTitle)
            return ambientRoll;

        if (rollsByTitle == null)
        {
            // The name of a roll in the interface language first, then its English one.
            rollsByTitle = [];
            var english = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Orchestrion>(Dalamud.Game.ClientLanguage.English);
            foreach (var roll in rolls)
                rollsByTitle.TryAdd(TitleKey(roll.Name), roll);
            foreach (var roll in rolls)
                rollsByTitle.TryAdd(TitleKey(english.GetRowOrDefault(roll.Id)?.Name.ExtractText() ?? string.Empty), roll);
            rollsByTitle.Remove(string.Empty);
        }

        ambientTitle = title;
        ambientRoll = OrchestrionPlugin.CurrentTitles.Select(t => rollsByTitle.GetValueOrDefault(TitleKey(t))).FirstOrDefault(roll => roll != null);
        return ambientRoll;
    }

    /// <summary>The button that plays a roll, or stops it when it is the one playing. It does nothing while no character is logged in.</summary>
    private static void PlayButton(string id, uint roll, bool playing)
    {
        var available = RollPlayer.Available && roll != 0;
        var hint = playing ? Loc.StopRoll : RollPlayer.Available ? Loc.PlayRoll : Loc.PlayNeedsCharacter;
        if (Theme.IconButton(id, playing ? FontAwesomeIcon.Stop : FontAwesomeIcon.Play, hint, playing) && available)
            RollPlayer.Toggle(roll);
    }

    private void SetView(CollectionView value)
    {
        if (view != value)
        {
            configuration.View = value;
            configuration.Save();
        }

        view = value;
        dirty = true;
    }

    private void DrawIcons(List<Collectable> items)
    {
        if (!ImGui.BeginChild("##icons", Vector2.Zero))
        {
            ImGui.EndChild();
            return;
        }

        var size = 44 * IconScale;
        var cell = size + (6 * Scale);
        var columns = Math.Max(1, (int)(ImGui.GetContentRegionAvail().X / cell));
        var rows = (items.Count + columns - 1) / columns;
        var draw = ImGui.GetWindowDrawList();

        // Only the rows on screen are drawn: some collections have hundreds of icons.
        var origin = ImGui.GetCursorPos();

        // The roll of the music playing is ringed, and is what the player of the header scrolls to.
        var current = selected == CollectionKind.OrchestrionRolls ? CurrentRoll() : null;
        if (scrollTo is { } target)
        {
            scrollTo = null;
            var at = items.IndexOf(target);
            if (at >= 0)
                ImGui.SetScrollY(Math.Max(0f, ((at / columns) * cell) - ((ImGui.GetWindowHeight() - cell) / 2)));
        }

        var firstRow = Math.Max(0, (int)(ImGui.GetScrollY() / cell));
        var lastRow = Math.Min(rows, (int)((ImGui.GetScrollY() + ImGui.GetWindowHeight()) / cell) + 1);
        for (var row = firstRow; row < lastRow; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var index = (row * columns) + column;
                if (index >= items.Count)
                    break;

                ImGui.SetCursorPos(new Vector2(origin.X + (column * cell), origin.Y + (row * cell)));
                Icon(items[index], size, dimIfMissing: true);
                if (items[index] == current)
                    draw.AddRect(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), Theme.U32(Theme.Accent, 0.7f), Theme.Px(4), ImDrawFlags.None, Theme.Px(2));

                if (ImGui.IsItemHovered())
                {
                    draw.AddRect(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), Theme.U32(Theme.Accent), Theme.Px(4), ImDrawFlags.None, Theme.Px(2));
                    Tooltip(items[index]);
                    ContextMenuOnRightClick(items[index]);
                }
            }
        }

        ImGui.SetCursorPos(new Vector2(origin.X, origin.Y + (rows * cell)));
        ImGui.Dummy(Vector2.One);
        ImGui.EndChild();
    }

    /// <summary>The title of the minimal window: the collection it shows, then how much of it is owned.</summary>
    internal string MinimalTitle
    {
        get
        {
            if (selected is not { } kind || !loading.IsCompletedSuccessfully || (kind != CollectionKind.All && !slices.ContainsKey(kind)))
                return "TrouvailleXIV";

            var slice = Shown(kind);
            var name = selectedSection is { } section && section.Kind == kind ? section.Name : Loc.Collection(kind);
            return $"{name} - {slice.Owned}/{slice.Total}";
        }
    }

    /// <summary>How wide the filters of the minimal window are, before scaling.</summary>
    private const float MinimalFiltersWidth = 460;

    /// <summary>
    /// The filters of the minimal window, which has no room for them: a right click on its title
    /// bar opens, under the mouse, the search and the filters of the top bar of the main window.
    /// They are the same filters: what is set here is set there.
    /// </summary>
    private void DrawMinimalFilters(CollectableCatalog catalog)
    {
        // The title bar is the top of the window, as tall as a frame.
        var top = ImGui.GetWindowPos().Y;
        var mouse = ImGui.GetMousePos().Y;
        if (ImGui.IsMouseReleased(ImGuiMouseButton.Right) && ImGui.IsWindowHovered() && mouse >= top && mouse < top + ImGui.GetFrameHeight())
            ImGui.OpenPopup("##minimalFilters");

        ImGui.SetNextWindowSize(new Vector2(Theme.Px(MinimalFiltersWidth), 0));
        if (!ImGui.BeginPopup("##minimalFilters"))
            return;

        DrawCollectionPicker();
        DrawTopBar(catalog);
        ImGui.EndPopup();
    }

    /// <summary>
    /// The collection the lists show, as a combo, for the minimal window, which has no sidebar:
    /// the collections under the name of their group, each with its icon and its count, its
    /// sections a step to the right under it. Picking one selects it as the sidebar does.
    /// </summary>
    private void DrawCollectionPicker()
    {
        var preview = selected is not { } shown ? Loc.MinimalNoCollection
            : selectedSection is { } narrowed && narrowed.Kind == shown ? $"{Loc.Collection(shown)} - {narrowed.Name}" : Loc.Collection(shown);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        if (!ImGui.BeginCombo("##collection", preview, ImGuiComboFlags.HeightLarge))
            return;

        var iconSize = ImGui.GetTextLineHeight();
        var step = iconSize + ImGui.GetStyle().ItemInnerSpacing.X;

        // A line: the icon, when it has one, the name, then the count, fainter.
        bool Line(string id, uint iconId, string name, string count, bool current, float indent)
        {
            var at = ImGui.GetCursorPos();
            var picked = ImGui.Selectable(id, current);
            if (current && ImGui.IsWindowAppearing())
                ImGui.SetScrollHereY();
            var next = ImGui.GetCursorPos();
            ImGui.SetCursorPos(new Vector2(at.X + indent, at.Y));
            if (iconId != 0)
            {
                Icon(iconId, iconSize, Vector4.One);
                ImGui.SameLine(0, ImGui.GetStyle().ItemInnerSpacing.X);
            }

            ImGui.TextUnformatted(name);
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextFaint, count);
            ImGui.SetCursorPos(next);
            return picked;
        }

        // Every collection as one comes first, under no group.
        if (Line($"##pick{CollectionKind.All}", KindIcon(CollectionKind.All), Loc.Collection(CollectionKind.All), $"{allSlice.Owned}/{allSlice.Total}", selected == CollectionKind.All, 0f))
            Select(CollectionKind.All);

        foreach (var (group, members) in groups)
        {
            ImGui.TextColored(Theme.TextMuted, Loc.Group(group));
            foreach (var kind in members)
            {
                var slice = slices[kind];
                if (Line($"##pick{kind}", KindIcon(kind), Loc.Collection(kind), $"{slice.Owned}/{slice.Total}", selected == kind && selectedSection == null, 0f))
                    Select(kind);

                foreach (var section in sectionsByKind.GetValueOrDefault(kind) ?? [])
                {
                    var part = sectionSlices[section];
                    if (Line($"##pick{kind}section{section.Id}", section.IconId, section.Name, $"{part.Owned}/{part.Total}", selectedSection == section, step))
                        Select(kind, section);
                }
            }
        }

        ImGui.EndCombo();
    }

    // The rows of the table the minimal window last made its list from, and that list: one line per entry.
    private List<Collectable>? minimalOf;
    private List<Collectable> minimalRows = [];

    /// <summary>
    /// The content of the minimal window: the entries of the collection the main window is on,
    /// under its filters and in the order of its table, one per line whatever its sources: a
    /// small icon, dimmed when not owned, then the name. Everything else is in the tooltip of
    /// the entry, which the whole line opens; a right click opens its menu.
    /// </summary>
    internal void DrawMinimal()
    {
        using var content = Theme.PushContent();
        if (Prepare() is not { } catalog)
            return;

        // Before anything else: the filters are also what brings back a list they have emptied.
        DrawMinimalFilters(catalog);

        // Opened from the overview: there is no collection to list yet.
        if (selected is not { } kind)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(Theme.TextMuted, Loc.MinimalNoCollectionHint);
            ImGui.PopTextWrapPos();
            return;
        }

        var slice = Shown(kind);
        if (slice.Visible.Count == 0)
        {
            Theme.CenteredHint(Loc.NothingMatches, FontAwesomeIcon.Search);
            return;
        }

        // The rows of an entry are one here: the first the sort put on top stands for it.
        if (!ReferenceEquals(minimalOf, slice.Rows))
        {
            minimalOf = slice.Rows;
            var seen = new HashSet<Collectable>(ReferenceEqualityComparer.Instance);
            minimalRows = slice.Rows.Select(row => row.Entry).Where(seen.Add).ToList();
        }

        // No column here: the tooltip holds what the table has columns for.
        fullTooltip = true;
        var items = minimalRows;
        var iconSize = MathF.Round(ImGui.GetTextLineHeight() + (4 * Scale));
        var textOffset = (iconSize - ImGui.GetTextLineHeight()) / 2;
        var gap = ImGui.GetStyle().ItemInnerSpacing.X;

        // The tooltip is drawn once the lines are, out of their tighter spacing.
        Collectable? hovered = null;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, MathF.Round(2 * Scale)));
        if (ImGui.BeginChild("##minimal", Vector2.Zero))
        {
            // Only the lines on screen are drawn.
            var clipper = ImGui.ImGuiListClipper();
            clipper.Begin(items.Count);
            while (clipper.Step())
            {
                for (var index = clipper.DisplayStart; index < clipper.DisplayEnd; index++)
                {
                    var item = items[index];
                    var at = ImGui.GetCursorPos();

                    // The line itself is what the mouse is over: the icon and the name are drawn on it.
                    ImGui.Selectable($"##line{index}", false, ImGuiSelectableFlags.None, new Vector2(0, iconSize));
                    if (ImGui.IsItemHovered())
                    {
                        hovered = item;
                        ContextMenuOnRightClick(item);
                    }

                    var next = ImGui.GetCursorPos();
                    ImGui.SetCursorPos(at);
                    Icon(item, iconSize, dimIfMissing: true);
                    ImGui.SameLine(0, gap);
                    ImGui.SetCursorPosY(at.Y + textOffset);
                    var name = Truncated(item.Name, ImGui.GetContentRegionAvail().X);
                    if (item.QuestId != 0)
                        QuestName(item, name, interactive: false);
                    else
                        ImGui.TextColored(item.Owned ? Theme.Text : Theme.TextMuted, name);
                    ImGui.SetCursorPos(next);
                }
            }

            clipper.End();
            clipper.Destroy();
        }

        ImGui.EndChild();
        ImGui.PopStyleVar();
        if (hovered != null)
            Tooltip(hovered);
        DrawContextMenu();
    }

    // The least the last column of the table, the one that stretches, is worth, before scaling.
    private const float MinLastColumnWidth = 280;

    /// <summary>Where the last column of each table starts, from the left of the table: the width of the columns before it.</summary>
    private readonly Dictionary<CollectionKind, float> lastColumnStart = [];

    /// <summary>How much of its opacity a row keeps of what the row above it already shows: the same item, under another source.</summary>
    private const float RepeatedAlpha = 0.4f;

    private void DrawTable(CollectionKind kind, Slice slice)
    {
        var items = slice.Rows;

        // Every collection as one (CollectionKind.All) has the columns they all have, then Source:
        // what else is tested below on the kind of the table is false for it, and no set of kinds holds it.
        var cards = kind == CollectionKind.TripleTriadCards;
        var duties = kind == CollectionKind.Duties;

        // The type of a fish or of a gathered item is the section it is filed under: a column for
        // the whole collection only, as every row of a section would say the same.
        var hasTypes = TypedKinds.Contains(kind) && selectedSection?.Kind != kind;

        // The coffers count the collectables they hold as the duties do, then list everything they hold.
        var coffers = kind == CollectionKind.Coffers;

        // The quests list what each asks for, gives and opens, the second in the column the coffers list what they hold in.
        var quests = kind == CollectionKind.Quests;

        // The achievements have their points, what each gives, in the column the quests list their rewards in, and their category as their type.
        var achievements = kind == CollectionKind.Achievements;

        // The titles have where each is written, before or after the name of the character, as their type.
        var titles = kind == CollectionKind.Titles;
        // The sizing policy is named: the default one changes with ScrollX, which would reset the widths.
        var flags = ImGuiTableFlags.Sortable | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.Resizable | ImGuiTableFlags.SizingFixedFit;
        var huntingLog = kind == CollectionKind.HuntingLog;

        // The allied societies name their rank in a column of its own, right after the patch.
        var alliedSocieties = kind == CollectionKind.AlliedSocieties;
        var customDeliveries = kind == CollectionKind.CustomDeliveries;

        // The orchestrion rolls can be played: how long each lasts, after its button.
        var rolls = kind == CollectionKind.OrchestrionRolls;

        // When an item can be gathered, which GatherBuddy alone knows: no column without it.
        var hasAvailability = (kind is CollectionKind.FishGuide or CollectionKind.GatheringLog) && GatherBuddy.Available;
        var now = DateTimeOffset.UtcNow;

        // A source that is the same on every row of the collection, whatever the filters, is not worth a column.
        // Neither is the one of a duty: its kind is already the icon of its row.
        // Every collection as one has it: the sources differ from a collection to the next.
        var hasSource = kind == CollectionKind.All || (!duties && kindsWithSources.Contains(kind));

        // What is left before the next reset: the quests of the day for a society, the deliveries of the week for a client.
        var hasAllowance = alliedSocieties || customDeliveries;

        // A column that would be empty on every row of the collection is left out. Not Patch, which
        // every collection has, right after the name: its cells are empty where nothing dates the entry.
        var hasTradeable = kindsWithTradeable.Contains(kind);
        var hasProgress = kindsWithProgress.Contains(kind);
        var hasCurrency = !huntingLog && kindsWithCurrency.Contains(kind);

        // The vendors go before Where, which the hunting log does not have.
        var hasVendors = !huntingLog && kindsWithVendors.Contains(kind);

        // The hunting log always has its Location column, as its last one. The others have it before Where.
        var hasLocation = !huntingLog && kindsWithPlaces.Contains(kind);

        // The quests have it before their three lists: where to go to take the quest comes first.
        var locationFirst = quests && hasLocation;
        var columns = 5 + (alliedSocieties ? 1 : 0) + (hasAllowance ? 1 : 0) + (hasSource ? 1 : 0) + (cards ? 2 : 0) + (hasTypes ? 1 : 0) + (duties ? 2 : 0) + (coffers ? 2 : 0) + (quests ? 3 : 0) + (achievements ? 3 : 0) + (titles ? 1 : 0) + (huntingLog ? 1 : 0) + (rolls ? 1 : 0) + (hasAvailability ? 1 : 0) + (hasTradeable ? 1 : 0) + (hasProgress ? 1 : 0) + (hasCurrency ? 1 : 0) + (hasLocation ? 1 : 0) + (hasVendors ? 1 : 0);

        // One table per collection: they do not have the same columns.
        // When the window is too narrow for the columns, the table scrolls sideways rather than squeeze
        // them: it is then as wide as the columns before the last, measured on the frame before, plus
        // the least its last column, the one that stretches, is worth. The icon and the name stay in place.
        var innerWidth = 0f;
        if (lastColumnStart.TryGetValue(kind, out var fixedWidth))
        {
            var needed = fixedWidth + Theme.Px(MinLastColumnWidth) + ImGui.GetStyle().CellPadding.X;
            if (needed > ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ScrollbarSize)
            {
                flags |= ImGuiTableFlags.ScrollX;
                innerWidth = needed;
            }
        }

        if (!ImGui.BeginTable(TableId(kind), columns, flags, Vector2.Zero, innerWidth))
            return;

        var iconSize = 28 * IconScale;
        ImGui.TableSetupScrollFreeze(innerWidth > 0 ? 2 : 0, 1);

        // The columns are counted as they are set up: the one of the sort kept is the one to give the table a sort set from a preset.
        var tableId = TableId(kind);
        var pushed = sortsToPush.Contains(tableId) ? SortOf(kind) : ((SortKey Key, bool Ascending)?)null;
        var (columnsSet, pushedColumn) = (0, -1);
        void Column(string label, ImGuiTableColumnFlags columnFlags, float width, SortKey key)
        {
            if (pushed?.Key == key)
                pushedColumn = columnsSet;
            columnsSet++;
            ImGui.TableSetupColumn(label, columnFlags, width, (uint)key);
        }

        // The icon column sorts on the internal number of the entry, the order of the game's own lists: the default sort.
        Column("#", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize | ImGuiTableColumnFlags.DefaultSort, iconSize, SortKey.Id);
        // Only the last column stretches: ImGui then gives a resized column its new width and pushes the ones
        // to its right, the last one taking up the difference. A stretch column further left would make every
        // column after it trade its width with its neighbour instead.
        Column($"{Loc.ColumnName}###name", ImGuiTableColumnFlags.WidthFixed, Theme.Px(240), SortKey.Name);
        Column($"{Loc.ColumnPatch}###patch", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Patch);
        if (alliedSocieties)
            Column($"{Loc.ColumnRank}###rank", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Rank);

        // How far the entry is comes right before whether it is done.
        if (hasProgress)
            Column($"{Loc.Progress}###progress", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Progress);

        // The level a duty is entered at, right before its state.
        if (duties)
            Column($"{Loc.ColumnLevel}###level", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Level);

        // The points an achievement is worth, right before whether it is earned.
        if (achievements)
            Column($"{Loc.ColumnPoints}###points", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Points);

        // Whether the entry is owned: a check, or for a duty its state, which also tells unlocked from locked.
        // What is earned little by little is completed rather than owned. A place of the fishing log
        // is not: the log records it at its first catch, whatever its progress says of its fish.
        // A coffer is not owned either: it is completed once all it holds for the collections is owned.
        // Neither is an achievement.
        Column($"{(duties ? Loc.ColumnDutyState : coffers || achievements || (hasProgress && kind != CollectionKind.FishingLog) ? Loc.Completed : Loc.Owned)}###owned", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Owned);
        // What the entry still allows before the next reset, right after whether its ranks are done.
        if (hasAllowance)
            Column($"{Loc.ColumnQuota}###allowance", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Allowance);

        if (duties || coffers)
        {
            Column($"{Loc.ColumnDutyLoot}###dutyLoot", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.DutyLoot);
        }

        // Where a quest is taken, then what it asks for, gives and opens, in that order: the third is the column of what a coffer holds, under another header.
        if (locationFirst)
            Column($"{Loc.ColumnLocation}###location", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Location);
        if (quests)
            Column($"{Loc.ColumnPrerequisites}###prerequisites", ImGuiTableColumnFlags.WidthFixed, Theme.Px(QuestLinksWidth), SortKey.Prerequisites);
        if (coffers || quests || achievements)
            Column($"{(coffers ? Loc.ColumnContents : Loc.ColumnRewards)}###contents", ImGuiTableColumnFlags.WidthFixed, Theme.Px(coffers ? ContentsWidth : RewardsWidth), SortKey.Contents);
        if (quests)
            Column($"{Loc.ColumnOpens}###opens", ImGuiTableColumnFlags.WidthFixed, Theme.Px(QuestLinksWidth), SortKey.Opens);

        if (cards || hasTypes || achievements || titles)
            Column($"{Loc.ColumnCardType}###cardType", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.CardType);
        if (cards)
            Column($"{Loc.ColumnRarity}###rarity", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.CardStars);

        if (huntingLog)
            Column($"{Loc.ColumnLogEntry}###logEntry", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.LogEntry);

        if (rolls)
            Column($"{Loc.ColumnDuration}###duration", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Duration);

        // As wide as its longest text: the cells change as time goes by, and fill in as GatherBuddy answers.
        if (hasAvailability)
            Column($"{Loc.ColumnAvailability}###availability", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize(Loc.AvailableFor(new TimeSpan(23, 59, 0))).X, SortKey.Availability);

        if (hasSource)
            Column($"{Loc.ColumnSource}###source", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Source);
        if (hasTradeable)
            Column($"{Loc.ColumnTradeable}###tradeable", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Tradeable);

        // The hunting log has its progress and its places in columns of their own, which leaves
        // nothing for Where: the places are its last column, the one that stretches.
        if (huntingLog)
        {
            Column($"{Loc.ColumnLocation}###location", ImGuiTableColumnFlags.WidthStretch, 3f, SortKey.Location);
        }
        else
        {
            if (hasLocation && !locationFirst)
                Column($"{Loc.ColumnLocation}###location", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Location);
            if (hasCurrency)
                Column($"{Loc.ColumnCurrency}###currency", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Currency);
            if (hasVendors)
                Column($"{Loc.ColumnVendor}###vendor", ImGuiTableColumnFlags.WidthFixed, 0f, SortKey.Vendor);

            // The allied societies trade Source for Rank: the count of columns is the same.
            Column($"{Loc.ColumnWhere}###where", ImGuiTableColumnFlags.WidthStretch, 3f, SortKey.Where);
        }

        ImGui.TableHeadersRow();

        if (pushed is { } given)
        {
            sortsToPush.Remove(tableId);
            if (pushedColumn >= 0)
                ImGuiP.TableSetColumnSortDirection(pushedColumn, given.Ascending ? ImGuiSortDirection.Ascending : ImGuiSortDirection.Descending, false);
        }

        var specs = ImGui.TableGetSortSpecs();
        if (specs.SpecsCount > 0)
        {
            // Each table keeps its own sort, and says it changed only when its header is clicked.
            // The sort of the table on screen is compared with the one kept of it, on every frame:
            // the one kept is what the rows are sorted by, here and in the minimal window.
            var key = (SortKey)specs.Specs.ColumnUserID;
            var ascending = specs.Specs.SortDirection != ImGuiSortDirection.Descending;
            if (specs.SpecsDirty || (key, ascending) != SortOf(kind))
            {
                configuration.Sorts[TableId(kind)] = new SavedSort { Key = key.ToString(), Ascending = ascending };
                configuration.Save();
                specs.SpecsDirty = false;
                dirty = true; // re-sorted on the next frame
            }
        }

        // A row is as tall as its icon, or as the source where that takes two lines (the places).
        // Everything in it is centred on that height.
        var detailHeight = SourceDetailHeight(kind);
        var content = Math.Max(iconSize, detailHeight);
        var iconOffset = (content - iconSize) / 2;
        var textOffset = Math.Max(0f, (content - ImGui.GetTextLineHeight()) / 2);
        var badgeOffset = Math.Max(0f, (content - Theme.BadgeSize(string.Empty).Y) / 2);
        var buttonOffset = Math.Max(0f, (content - ImGui.GetFrameHeight()) / 2);
        var playing = rolls ? RollPlayer.Playing : 0;

        // Every row of a collection is as tall as the others: enough to know which one is under the mouse.
        var cellPadding = ImGui.GetStyle().CellPadding.Y;
        var rowHeight = content + (cellPadding * 2);
        var mouseY = ImGui.IsWindowHovered(ImGuiHoveredFlags.ChildWindows) ? ImGui.GetMousePos().Y : float.MinValue;

        // The header stays in place over the rows that scroll under it: the mouse is on it, not on them.
        if (mouseY < ImGui.GetWindowPos().Y + ImGui.GetTextLineHeight() + (cellPadding * 2))
            mouseY = float.MinValue;

        // The stripes go by item, not by row: the rows of one item that follow each other are one block.
        var stripe = ImGui.GetColorU32(ImGuiCol.TableRowBg);
        var stripeAlt = ImGui.GetColorU32(ImGuiCol.TableRowBgAlt);

        // What a row repeats of the row above is drawn fainter, while this is on.
        var faded = false;
        var fullAlpha = ImGui.GetStyle().Alpha;
        void Fade(bool on)
        {
            if (on == faded)
                return;

            if (on)
                ImGui.PushStyleVar(ImGuiStyleVar.Alpha, fullAlpha * RepeatedAlpha);
            else
                ImGui.PopStyleVar();
            faded = on;
        }

        // The roll of the music playing is lit, and is what the player of the header scrolls to: its
        // first row, brought to the middle of the table.
        var current = rolls ? CurrentRoll() : null;
        if (scrollTo is { } target)
        {
            scrollTo = null;
            for (var index = 0; index < items.Count; index++)
            {
                if (items[index].Entry != target)
                    continue;

                var header = ImGui.GetTextLineHeight() + (cellPadding * 2);
                ImGui.SetScrollY(Math.Max(0f, (index * rowHeight) - ((ImGui.GetWindowHeight() - header - rowHeight) / 2)));
                break;
            }
        }

        // GatherBuddy is asked of every row, on screen or not, a few per frame: a sort on the
        // availability needs them all, and a window that ends is asked again.
        if (hasAvailability)
        {
            foreach (var row in items)
                GatherBuddy.UptimeOf(row.GatheredItemId, now);
        }

        // Only the rows on screen are drawn. The clipper measures the first row and takes the others to be as tall.
        Collectable? hoveredNow = null;
        var clipper = ImGui.ImGuiListClipper();
        clipper.Begin(items.Count);
        while (clipper.Step())
        {
            for (var index = clipper.DisplayStart; index < clipper.DisplayEnd; index++)
            {
                var item = items[index];
                var entry = item.Entry;

                // The same item as the row above, under another of its sources.
                var repeated = index > 0 && items[index - 1].Entry == entry;
                ImGui.TableNextRow();
                ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, slice.Runs[index] % 2 == 0 ? stripe : stripeAlt);

                // The rows of one item have the same ids without this.
                // Neither do two entries of two collections with the same number.
                using var kindId = ImRaii.PushId((int)item.Kind);
                using var rowId = ImRaii.PushId(item.SourceNumber);
                ImGui.TableNextColumn();
                var rowTop = ImGui.GetCursorScreenPos().Y - cellPadding;
                if (mouseY >= rowTop && mouseY < rowTop + rowHeight)
                {
                    ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, Theme.U32(Theme.Secondary, 0.12f));
                    ContextMenuOnRightClick(item);
                    hoveredNow = entry;
                }
                else if (entry == hoveredEntry)
                {
                    // Another row of the item under the mouse, wherever the sort put it.
                    ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, Theme.U32(Theme.Secondary, 0.06f));
                }
                else if (entry == current)
                {
                    // The roll of the music playing.
                    ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, Theme.U32(Theme.Accent, 0.10f));
                }

                Fade(repeated);
                CentredOnIcon(iconOffset);
                Icon(item, iconSize, dimIfMissing: true);
                if (ImGui.IsItemHovered())
                {
                    Fade(false);
                    Tooltip(item);
                    Fade(repeated);

                    // The icon of a duty is a button: a click opens the Duty Finder on it.
                    if (item.Kind == CollectionKind.Duties && HasDutyFinder(item, true))
                    {
                        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                        if (ImGui.IsItemClicked())
                            OpenDutyFinder(item);
                    }
                }

                ImGui.TableNextColumn();
                CentredOnIcon(textOffset);
                if (item.QuestId != 0)
                {
                    QuestName(item, item.Name, interactive: true);
                }
                else
                {
                    ImGui.TextUnformatted(item.Name);

                    // An entry an item unlocks: its name opens the tooltip of that item. The icon keeps the one of the entry.
                    // An item to gather, while GatherBuddy is loaded: the tooltip of the entry, which then lists its next windows.
                    if (item.ItemId != 0 && ImGui.IsItemHovered())
                    {
                        Fade(false);
                        ItemTooltip(item.ItemId);
                    }
                    else if (item.GatheredItemId != 0 && ImGui.IsItemHovered() && GatherBuddy.Available)
                    {
                        Fade(false);
                        Tooltip(item);
                    }
                }

                // What follows the name is of the row, not of the item: never fainter.
                Fade(false);
                if (item.SourceCount > 1)
                {
                    // Which of the sources of the item the row is: "2/3". Hovering it lists them all.
                    ImGui.SameLine(0, 6 * Scale);
                    Theme.Badge($"{item.SourceNumber}/{item.SourceCount}", Theme.Secondary);
                    if (ImGui.IsItemHovered())
                        SourcesTooltip(entry);
                }

                if (item.TimeLimited)
                {
                    // An hourglass after the name of an entry whose source is time limited.
                    ImGui.SameLine(0, 6 * Scale);
                    Theme.Icon(FontAwesomeIcon.HourglassHalf, Theme.Warn);
                    if (ImGui.IsItemHovered())
                        ImGui.SetTooltip(Loc.TimeLimited);
                }

                Fade(repeated);

                ImGui.TableNextColumn();
                CentredOnIcon(textOffset);
                ImGui.TextUnformatted(PatchCell(item));

                if (alliedSocieties)
                {
                    ImGui.TableNextColumn();
                    CentredOnIcon(textOffset);
                    ImGui.TextUnformatted(item.RankName);
                }

                if (hasProgress)
                {
                    ImGui.TableNextColumn();
                    if (item.Progress != null)
                    {
                        CentredOnIcon(textOffset);
                        DrawProgress(item, fill: true);
                    }
                }

                if (duties)
                {
                    ImGui.TableNextColumn();
                    CentredOnIcon(textOffset);
                    ImGui.TextUnformatted(item.Level.ToString());
                }

                if (achievements)
                {
                    ImGui.TableNextColumn();
                    if (item.Points > 0)
                    {
                        CentredOnIcon(textOffset);
                        ImGui.TextUnformatted(item.Points.ToString());
                    }
                }

                ImGui.TableNextColumn();
                if (duties)
                {
                    // The state of the duty, then how much of what it holds is owned, as a bar.
                    CentredOnIcon(badgeOffset);
                    DutyStateBadge(item);
                    ImGui.TableNextColumn();
                    if (item.DutyLoot.Count > 0)
                    {
                        CentredOnIcon(textOffset);
                        DrawProgress(item.DutyLoot.Count(c => c.Owned), item.DutyLoot.Count, fill: true);
                    }
                }
                else if (item.Kind == CollectionKind.Duties)
                {
                    // A duty among the entries of every collection: its state alone.
                    CentredOnIcon(badgeOffset);
                    DutyStateBadge(item);
                }
                else if (item.Owned)
                {
                    CentredOnIcon(textOffset);
                    Theme.Icon(FontAwesomeIcon.Check, Theme.Good);
                }

                if (coffers)
                {
                    // How much of what the coffer holds for the collections is owned, as a bar, then all it holds.
                    ImGui.TableNextColumn();
                    if (item.DutyLoot.Count > 0)
                    {
                        CentredOnIcon(textOffset);
                        DrawProgress(item.DutyLoot.Count(c => c.Owned), item.DutyLoot.Count, fill: true);
                    }

                    // The list is of the item, but it is not text a row could repeat fainter: it scrolls on its own.
                    Fade(false);
                    ImGui.TableNextColumn();
                    DrawContentsBox(item, Math.Max(1f, ImGui.GetContentRegionAvail().X), content);
                    Fade(repeated);
                }

                if (locationFirst)
                {
                    Fade(false);
                    ImGui.TableNextColumn();
                    PlaceBlock.DrawCell(item.Places, $"place{item.Kind}{item.Id}", content);
                }

                if (quests)
                {
                    // What the quest asks for, gives and opens: three lists, each a box that scrolls on its own. An empty one is an empty cell.
                    Fade(false);
                    ImGui.TableNextColumn();
                    if (entry.Prerequisites.Count > 0)
                        DrawQuestLinksBox("prerequisites", entry, entry.Prerequisites, entry.AnyPrerequisite, Math.Max(1f, ImGui.GetContentRegionAvail().X), content);
                    ImGui.TableNextColumn();
                    if (entry.Contents.Count > 0)
                        DrawContentsBox(entry, Math.Max(1f, ImGui.GetContentRegionAvail().X), content);
                    ImGui.TableNextColumn();
                    if (entry.Opens.Count > 0)
                        DrawQuestLinksBox("opens", entry, entry.Opens, any: false, Math.Max(1f, ImGui.GetContentRegionAvail().X), content);
                    Fade(repeated);
                }

                if (achievements)
                {
                    // What the achievement gives, its title and its item: an empty cell for most.
                    ImGui.TableNextColumn();
                    if (entry.Contents.Count > 0)
                        DrawContentsBox(entry, Math.Max(1f, ImGui.GetContentRegionAvail().X), content);

                    // Its category, as the Achievements window of the game names it.
                    ImGui.TableNextColumn();
                    CentredOnIcon(textOffset);
                    ImGui.TextUnformatted(item.CardType);
                }

                if (titles)
                {
                    // Where the game writes the title: before or after the name of the character.
                    ImGui.TableNextColumn();
                    CentredOnIcon(textOffset);
                    ImGui.TextUnformatted(item.CardType);
                }

                if (hasAllowance)
                {
                    // Empty until the society is met, or the deliveries to the client are open.
                    ImGui.TableNextColumn();
                    if (AllowanceLeft(item) is >= 0 and var left)
                    {
                        CentredOnIcon(textOffset);
                        ImGui.TextColored(left > 0 ? Theme.Good : Theme.TextMuted, $"{left} / {item.AllowanceGoal}");
                        if (ImGui.IsItemHovered())
                            ImGui.SetTooltip(alliedSocieties ? Loc.ColumnDailyQuestsHint : Loc.ColumnDeliveriesHint);
                    }
                }

                if (hasTypes)
                {
                    // The icon of each section of the entry, as tall as the text, then its name.
                    ImGui.TableNextColumn();
                    var following = false;
                    foreach (var type in item.AllSections)
                    {
                        if (following)
                            ImGui.SameLine(0, ImGui.GetStyle().ItemSpacing.X);
                        else
                            CentredOnIcon(textOffset);
                        following = true;
                        if (type.IconId != 0)
                        {
                            Icon(type.IconId, ImGui.GetTextLineHeight(), Vector4.One);
                            ImGui.SameLine(0, ImGui.GetStyle().ItemInnerSpacing.X);
                        }

                        ImGui.TextUnformatted(type.Name);
                    }
                }

                if (cards)
                {
                    ImGui.TableNextColumn();
                    CentredOnIcon(textOffset);
                    ImGui.TextUnformatted(item.CardType);
                    ImGui.TableNextColumn();
                    CentredOnIcon(textOffset);
                    ImGui.TextUnformatted(item.CardStars.ToString());
                }

                if (huntingLog)
                {
                    ImGui.TableNextColumn();
                    CentredOnIcon(textOffset);
                    ImGui.TextUnformatted(item.LogEntry);
                }

                if (rolls)
                {
                    // The button that plays the roll, or stops it, then how long it lasts.
                    ImGui.TableNextColumn();
                    var top = ImGui.GetCursorPosY();
                    CentredOnIcon(buttonOffset);
                    PlayButton($"##play{item.Id}", item.Id, playing == item.Id);
                    if (item.Duration > 0)
                    {
                        ImGui.SameLine();
                        ImGui.SetCursorPosY(top + textOffset);
                        ImGui.TextUnformatted(Loc.Duration(item.Duration));
                    }
                }

                if (hasAvailability)
                {
                    // Empty while GatherBuddy has not answered, and for an item it does not know.
                    ImGui.TableNextColumn();
                    if (GatherBuddy.UptimeOf(item.GatheredItemId, now) is { } uptime)
                    {
                        CentredOnIcon(textOffset);
                        if (uptime.Always)
                            ImGui.TextColored(Theme.TextMuted, Loc.AlwaysAvailable);
                        else if (uptime.OpenAt(now))
                            ImGui.TextColored(Theme.Good, Loc.AvailableFor(uptime.End - now));
                        else
                            ImGui.TextUnformatted(Loc.AvailableIn(uptime.Start - now));

                        // What GatherBuddy says of the fish is why it is up or not: its hours, its weather.
                        if (GatherBuddy.HasFishTooltip(item) && ImGui.IsItemHovered())
                        {
                            Fade(false);
                            GatherBuddy.DrawFishTooltip(item.GatheredItemId);
                            Fade(repeated);
                        }
                    }
                }

                if (hasSource)
                {
                    Fade(false);
                    ImGui.TableNextColumn();
                    CentredOnIcon(iconOffset);
                    SourceIcon(item.SourceType, iconSize);
                }

                if (hasTradeable)
                {
                    Fade(repeated);
                    ImGui.TableNextColumn();
                    CentredOnIcon(textOffset);
                    if (item.Tradeable)
                        Theme.Icon(FontAwesomeIcon.Check, Theme.TextMuted);
                }

                // From here on, the source of the row.
                Fade(false);

                if (huntingLog)
                {
                    ImGui.TableNextColumn();
                    lastColumnStart[kind] = ImGui.GetCursorPosX();
                    PlaceBlock.DrawCell(item.Places, $"place{item.Kind}{item.Id}", content);
                    continue;
                }

                if (hasLocation && !locationFirst)
                {
                    ImGui.TableNextColumn();
                    PlaceBlock.DrawCell(item.Places, $"place{item.Kind}{item.Id}", content);
                }

                if (hasCurrency)
                {
                    ImGui.TableNextColumn();
                    if (item.Currency != null)
                    {
                        CentredOnIcon(textOffset);
                        DrawCurrency(item.Currency);
                    }
                }

                if (hasVendors)
                {
                    ImGui.TableNextColumn();
                    PlaceBlock.DrawCell(item.Vendors, $"vendor{item.Kind}{item.Id}", content);
                }

                ImGui.TableNextColumn();
                lastColumnStart[kind] = ImGui.GetCursorPosX();
                if (item.QuestSteps.Count > 0)
                {
                    // The quests to complete rank by rank stand for the text of the source. The box
                    // takes the whole width of the column, no more: its scroll bar follows the edge,
                    // and the names too long for it are cut.
                    DrawQuestSteps(item, Math.Max(1f, ImGui.GetContentRegionAvail().X), content);
                    continue;
                }

                if (item.SourceLines is { } lines)
                {
                    // The destinations of a voyage or the retainer ventures, one per line, stand for the text of the source.
                    DrawSourceLinesBox(item, lines, Math.Max(1f, ImGui.GetContentRegionAvail().X), content);
                    continue;
                }

                if (item.SourceItems.Count > 0)
                {
                    // The treasure maps, one per line, stand for the text of the source.
                    DrawSourceItemsBox(item, Math.Max(1f, ImGui.GetContentRegionAvail().X), content);
                    continue;
                }

                if (item.SourceQuestOptionEntries.Count > 1)
                {
                    // The quests any one of which does, one per line, stand for the text of the source.
                    DrawSourceQuestsBox(item, Math.Max(1f, ImGui.GetContentRegionAvail().X), content);
                    continue;
                }

                if (item.Kind is CollectionKind.Achievements or CollectionKind.Titles)
                {
                    // What the achievement asks for is a sentence: it takes the lines the row has.
                    DrawWrappedDetail(item, Math.Max(1f, ImGui.GetContentRegionAvail().X), content);

                    // The achievement of a title is an entry of its own: its tooltip says the rest of it.
                    if (item.Entry.SourceAchievement is { } giver && ImGui.IsItemHovered())
                        Tooltip(giver);
                    continue;
                }

                // The places have their own column: only the text of the source is left here.
                CentredOnIcon(textOffset);
                DrawSourceText(item, interactive: true);
            }
        }

        clipper.End();
        clipper.Destroy();
        ImGui.EndTable();
        hoveredEntry = hoveredNow;
    }

    /// <summary>The tooltip of the "2/3" of a row: every source of the item, as the tooltip of the item shows them.</summary>
    private static void SourcesTooltip(Collectable entry)
    {
        ImGui.BeginTooltip();
        ImGui.TextColored(Theme.TextMuted, Loc.SourceCount(entry.SourceCount));
        foreach (var source in entry.Sources)
        {
            ImGui.Separator();
            TooltipSource(source);
        }

        ImGui.EndTooltip();
    }

    // ---------------------------------------------------------------- shared pieces

    private static void Icon(Collectable item, float size, bool dimIfMissing)
    {
        // A locked duty is darker than one that is only left to complete, and carries a padlock.
        var locked = dimIfMissing && item.Kind == CollectionKind.Duties && !item.Owned && !item.DutyUnlocked;
        Icon(item.IconId, size, locked ? LockedTint : dimIfMissing && !item.Owned ? MissingTint : Vector4.One);
        if (!locked)
            return;

        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var glyph = ImGui.GetTextLineHeight();
        Theme.DrawIcon(ImGui.GetWindowDrawList(), new Vector2(MathF.Round(max.X - glyph), MathF.Round(max.Y - glyph)), FontAwesomeIcon.Lock, Theme.TextMuted);
    }

    /// <summary>The badge of a source: its game icon, then its name, in its colour.</summary>
    private static void SourceBadge(SourceType source)
        => Theme.Badge(Loc.Source(source), Theme.SourceColor(source), Theme.SourceIcon(source));

    /// <summary>The source in the table: its game icon alone, as big as the icon of the entry. Its name is in its tooltip.</summary>
    private static void SourceIcon(SourceType source, float size)
    {
        Icon(Theme.SourceIcon(source), size, Vector4.One);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Loc.Source(source));
    }

    /// <summary>A duty cleared whose loot is all owned: nothing is left to do in it. One that holds none is completed once cleared.</summary>
    private static bool DutyCompleted(Collectable duty)
        => duty.Owned && duty.DutyLoot.All(c => c.Owned);

    /// <summary>Locked, unlocked, cleared, or completed (cleared with all its loot owned): the four states of a duty.</summary>
    private static void DutyStateBadge(Collectable duty)
    {
        if (DutyCompleted(duty))
            Theme.Badge(Loc.DutyCompleted, Theme.Accent);
        else if (duty.Owned)
            Theme.Badge(Loc.DutyCleared, Theme.Good);
        else if (duty.DutyUnlocked)
            Theme.Badge(Loc.DutyUnlocked, Theme.Secondary);
        else
            Theme.Badge(Loc.DutyLocked, Theme.Bad);
    }

    private static void Icon(uint iconId, float size, Vector4 tint)
    {
        if (GameIcon(iconId) is { } texture)
            ImGui.Image(texture, new Vector2(size), Vector2.Zero, Vector2.One, tint);
        else
            ImGui.Dummy(new Vector2(size));
    }

    private static ImTextureID? GameIcon(uint iconId)
        => iconId != 0 && Plugin.TextureProvider.TryGetFromGameIcon(new GameIconLookup(iconId), out var texture)
            ? texture.GetWrapOrEmpty().Handle
            : null;

    private static float DetailGap => 4 * Scale;

    /// <summary>What the Location column sorts on: the first place, its zone then the place inside it.</summary>
    private static string PlaceSortText(IReadOnlyList<Place> places)
        => places.Count > 0 ? $"{places[0].Name}\n{places[0].Detail}" : string.Empty;

    /// <summary>The room <see cref="DrawSourceText"/> takes, 0 when the source has no text.</summary>
    private static float SourceTextWidth(Collectable item, bool interactive)
        => item.SourceSpot != null ? PlaceBlock.SpotWidth(item.SourceSpotLabel, interactive) : (HasSourceButton(item, interactive) ? PlaceBlock.IconSize + DetailGap : 0f)
            + (item.Price != null ? PricedDetailWidth(item, interactive)
                : item.SourceDetail.Length > 0 ? ImGui.CalcTextSize(item.SourceDetail).X + QuestIconWidth(item) : 0f);

    private static bool HasDutyFinder(Collectable item, bool interactive)
        => interactive && (item.FinderDuty != 0 || item.VariantDungeon);

    private static bool HasRecipe(Collectable item, bool interactive)
        => interactive && item.SourceRecipe != 0;

    /// <summary>Whether the source is a button: a duty the Duty Finder opens on, or a recipe the crafting log opens on.</summary>
    private static bool HasSourceButton(Collectable item, bool interactive)
        => (item.Kind != CollectionKind.Duties && HasDutyFinder(item, interactive)) || HasRecipe(item, interactive);

    /// <summary>
    /// The text of a source, on one line: its detail, and its price when it has one. Where it can
    /// be clicked, a source that is a duty has the icon of its kind first, and a click on the icon
    /// or on the detail opens the Duty Finder. A source that is a recipe has the icon of the class
    /// that crafts it, and a click opens the crafting log.
    /// </summary>
    private static void DrawSourceText(Collectable item, bool interactive)
    {
        // An entry that is its own place (an aetheryte): what it is and where it stands are one
        // link, with the flag of the map after it, that puts the flag there and opens the map.
        if (item.SourceSpot is { } spot)
        {
            PlaceBlock.DrawSpot(spot, item.SourceSpotLabel, $"spot{item.Kind}{item.Id}", interactive);
            return;
        }

        if (HasSourceButton(item, interactive))
        {
            // Taller than the line of text: centred on it, like the aetheryte of a place.
            var top = ImGui.GetCursorPosY();
            ImGui.SetCursorPosY(top - MathF.Round((PlaceBlock.IconSize - ImGui.GetTextLineHeight()) / 2));
            // The detail is part of the button. A price, which a duty is not expected to have, stays apart.
            SourceButton(item, item.Price == null ? item.SourceDetail : string.Empty);
            if (item.Price == null)
                return;

            ImGui.SameLine(0, DetailGap);
            ImGui.SetCursorPosY(top);
        }

        if (item.Price != null)
        {
            DrawPricedDetail(item, interactive);
        }
        else if (item.SourceDetail.Length > 0)
        {
            if (item.SourceQuest is { } quest)
                DrawQuestDetail(item, quest, interactive);
            else if (item.UnlockDuty is { } previous)
                DrawDutyDetail(previous, item.SourceDetail, interactive);
            else
                ImGui.TextColored(Theme.TextMuted, item.SourceDetail);
        }
    }

    /// <summary>
    /// The text of a source that is a sentence, what an achievement asks for, in a cell: wrapped
    /// on as many lines as the row holds, centred in it, and cut past them. The tooltip of the
    /// entry has it whole.
    /// </summary>
    private static void DrawWrappedDetail(Collectable item, float width, float height)
    {
        var size = ImGui.CalcTextSize(item.SourceDetail, false, width);
        if (size.Y <= height)
        {
            CentredOnIcon(MathF.Round((height - size.Y) / 2));
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            ImGui.TextColored(Theme.TextMuted, item.SourceDetail);
            ImGui.PopTextWrapPos();
            return;
        }

        // A box as tall as the row cuts what goes past it: the rows are all as tall as each other.
        if (ImGui.BeginChild($"##detail{item.Kind}{item.Id}", new Vector2(width, height), false, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse))
        {
            ImGui.PushTextWrapPos(width);
            ImGui.TextColored(Theme.TextMuted, item.SourceDetail);
            ImGui.PopTextWrapPos();
        }

        ImGui.EndChild();
    }

    /// <summary>
    /// The room between two lines of a cell that lists things one under the other: the treasure
    /// maps, the destinations of a voyage, the retainer ventures, the quests of a society.
    /// </summary>
    private static float LineGap => MathF.Round(3 * Scale);

    /// <summary>
    /// The items a source starts from in a cell, the treasure maps: its lines in a box as tall as
    /// the row and as wide as the column, which scrolls on its own when the maps are more than it
    /// holds. Fewer lines than the row is tall are centred in it.
    /// </summary>
    private static void DrawSourceItemsBox(Collectable item, float width, float height)
    {
        // A little room between the lines: the icons, as tall as the text, would touch.
        var gap = LineGap;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, gap));
        if (ImGui.BeginChild($"##from{item.Kind}{item.Id}", new Vector2(width, height)))
        {
            var spare = height - (item.SourceItems.Count * ImGui.GetTextLineHeight()) - ((item.SourceItems.Count - 1) * gap);
            if (spare > 0)
                ImGui.SetCursorPosY(MathF.Round(spare / 2));
            DrawSourceItems(item, interactive: true);
        }

        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    // The width the Contents column starts with, and how many of its lines a row of the coffers shows at once.
    private const float ContentsWidth = 340;
    private const int ContentsLines = 5;
    // The widths the columns of the quests start with, and how many lines a row of the quests shows at once.
    private const float RewardsWidth = 260;
    private const float QuestLinksWidth = 220;
    private const int QuestLines = 3;

    // How many lines a row of the achievements shows at once: its title and its item, what it asks for on two lines.
    // The rows of the titles are as high: the achievement and what it asks for.
    private const int AchievementLines = 2;

    // How many lines of each list of a quest its tooltip shows: the rest is counted.
    private const int TooltipQuestLines = 8;

    /// <summary>
    /// What a coffer holds, or what a quest gives, in a cell: one item per line, in a box as tall
    /// as the row and as wide as the column, which scrolls on its own when the items are more than
    /// it shows. Fewer lines than the row is tall are centred in it. See <see cref="DrawContentsLine"/>.
    /// </summary>
    private static void DrawContentsBox(Collectable holder, float width, float height)
    {
        // A little room between the lines: the icons, as tall as the text, would touch.
        var gap = LineGap;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, gap));
        if (ImGui.BeginChild($"##contents{holder.Kind}{holder.Id}", new Vector2(width, height)))
        {
            var count = holder.Contents.Count;
            var spare = height - (count * ImGui.GetTextLineHeight()) - ((count - 1) * gap);
            if (spare > 0)
                ImGui.SetCursorPosY(MathF.Round(spare / 2));

            var leadWidth = ContentsLeadWidth(holder);
            foreach (var held in holder.Contents)
                DrawContentsLine(holder, held, leadWidth, interactive: true);
        }

        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    /// <summary>What is written before the icon of a line: how often a coffer gives the item, how many a quest gives when more than one.</summary>
    private static string ContentsLead(Collectable holder, CofferItem held)
        => holder.Kind == CollectionKind.Coffers ? Odds(held.Probability)
            : held.Count > 1 ? held.Count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : string.Empty;

    /// <summary>
    /// The room the leads of the lines take, so the icons line up: that of the widest odds for a
    /// coffer, whatever it holds; that of the largest amount for a quest, none when it gives one of each.
    /// </summary>
    private static float ContentsLeadWidth(Collectable holder)
        => holder.Kind == CollectionKind.Coffers ? ImGui.CalcTextSize(Odds(99.99f)).X
            : holder.Contents.Max(held => ImGui.CalcTextSize(ContentsLead(holder, held)).X);

    /// <summary>
    /// A line of what a coffer holds or a quest gives: its lead, right-aligned in a column of its
    /// own (see <see cref="ContentsLead"/>), its icon, its name, "choice" after a reward to choose,
    /// then, for what unlocks an entry of a collection, whether that entry is owned. Where it can
    /// be hovered, the icon or the name opens the tooltip of the entry, or of the item when it
    /// unlocks none, a right click opens the menu of the item, as on a currency, and a name too
    /// long for the room left is cut.
    /// </summary>
    private static void DrawContentsLine(Collectable holder, CofferItem held, float leadWidth, bool interactive)
    {
        if (leadWidth > 0)
        {
            var lead = ContentsLead(holder, held);
            var left = ImGui.GetCursorPosX();
            ImGui.SetCursorPosX(left + leadWidth - ImGui.CalcTextSize(lead).X);
            ImGui.TextColored(Theme.TextMuted, lead);
            ImGui.SameLine(left + leadWidth + (DetailGap * 2));
        }

        var hovered = false;
        if (held.IconId != 0)
        {
            Icon(held.IconId, CurrencyIconSize, Vector4.One);
            hovered = ImGui.IsItemHovered();
            ImGui.SameLine(0, DetailGap);
        }

        // A plain item is written fainter than one a collection has an entry for.
        var tail = held.Optional ? Loc.QuestRewardChoice : string.Empty;
        var room = ImGui.GetContentRegionAvail().X - (held.Entry != null ? ImGui.GetTextLineHeight() + DetailGap : 0f)
            - (tail.Length > 0 ? ImGui.CalcTextSize(tail).X + DetailGap : 0f);
        ImGui.TextColored(held.Entry != null ? Theme.Text : Theme.TextMuted, interactive ? Truncated(held.Name, room) : held.Name);
        hovered |= ImGui.IsItemHovered();
        if (tail.Length > 0)
        {
            ImGui.SameLine(0, DetailGap);
            ImGui.TextColored(Theme.TextFaint, tail);
        }

        if (held.Entry is { } entry)
        {
            ImGui.SameLine(0, DetailGap);
            Theme.Icon(entry.Owned ? FontAwesomeIcon.Check : FontAwesomeIcon.Times, entry.Owned ? Theme.Good : Theme.Bad);
        }

        if (!interactive || !hovered)
            return;

        if (held.Entry != null)
            Tooltip(held.Entry);
        else if (!ItemTooltip(held.ItemId))
            ImGui.SetTooltip(held.Name);

        // A right click opens the menu of the item in place of the one of the row, as on a currency.
        if (ImGui.IsMouseReleased(ImGuiMouseButton.Right))
            currencyRightClicked = (held.Name, held.ItemId);
    }

    /// <summary>
    /// What a quest asks for, or the quests it opens, in a cell: one per line, in a box as tall as
    /// the row and as wide as the column, which scrolls on its own when they are more than it
    /// holds. Fewer lines than the row is tall are centred in it. "One of:" comes first when any
    /// one of the quests asked for does.
    /// </summary>
    private static void DrawQuestLinksBox(string id, Collectable quest, IReadOnlyList<QuestLink> links, bool any, float width, float height)
    {
        var gap = LineGap;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, gap));
        if (ImGui.BeginChild($"##{id}{quest.Id}", new Vector2(width, height)))
        {
            var count = links.Count + (any ? 1 : 0);
            var spare = height - (count * ImGui.GetTextLineHeight()) - ((count - 1) * gap);
            if (spare > 0)
                ImGui.SetCursorPosY(MathF.Round(spare / 2));

            if (any)
                ImGui.TextColored(Theme.TextFaint, Loc.QuestAnyOf);
            foreach (var link in links)
                DrawQuestLink(link, interactive: true);
        }

        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    /// <summary>
    /// A line of what a quest asks for or opens. A quest is drawn as any quest name is, after the
    /// icon of its kind: colored by its state, and where it can be clicked a link to the journal.
    /// A duty is drawn as the duty to clear before another is: colored by its state, a link to
    /// the Duty Finder. Anything else is plain text. Hovering a line opens the tooltip of its entry.
    /// </summary>
    private static void DrawQuestLink(QuestLink link, bool interactive)
    {
        if (link.Entry is { Kind: CollectionKind.Duties } duty)
        {
            DrawDutyDetail(duty, link.Name, interactive);
            return;
        }

        var hovered = false;
        if (link.IconId != 0)
        {
            Icon(link.IconId, CurrencyIconSize, Vector4.One);
            hovered = ImGui.IsItemHovered();
            ImGui.SameLine(0, DetailGap);
        }

        if (link.Entry is { QuestId: not 0 } quest)
        {
            hovered |= QuestName(quest, link.Name, interactive);
            if (interactive && hovered)
            {
                Tooltip(quest);
                QuestContextMenuOnRightClick(quest);
            }

            return;
        }

        ImGui.TextColored(Theme.TextMuted, interactive ? Truncated(link.Name, ImGui.GetContentRegionAvail().X) : link.Name);
        hovered |= ImGui.IsItemHovered();
        if (interactive && hovered && link.Entry != null)
            Tooltip(link.Entry);
    }

    /// <summary>
    /// In the tooltip of a quest: what it asks for, what it gives and the quests it opens, each
    /// under its heading, the ones the table has a column for. A long list is cut short, and says
    /// how many lines are left.
    /// </summary>
    private static void TooltipQuestLinks(Collectable quest)
    {
        void Heading(string text)
        {
            ImGui.Separator();
            ImGui.TextColored(Theme.TextMuted, text);
        }

        void More(int count)
        {
            if (count > TooltipQuestLines)
                ImGui.TextColored(Theme.TextFaint, Loc.QuestMore(count - TooltipQuestLines));
        }

        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, LineGap));
        if (quest.Prerequisites.Count > 0)
        {
            Heading(quest.AnyPrerequisite ? $"{Loc.ColumnPrerequisites} - {Loc.QuestAnyOf}" : Loc.ColumnPrerequisites);
            foreach (var link in quest.Prerequisites.Take(TooltipQuestLines))
                DrawQuestLink(link, interactive: false);
            More(quest.Prerequisites.Count);
        }

        if (quest.Contents.Count > 0)
        {
            Heading(Loc.ColumnRewards);
            var leadWidth = ContentsLeadWidth(quest);
            foreach (var held in quest.Contents.Take(TooltipQuestLines))
                DrawContentsLine(quest, held, leadWidth, interactive: false);
            More(quest.Contents.Count);
        }

        if (quest.Opens.Count > 0)
        {
            Heading(Loc.ColumnOpens);
            foreach (var link in quest.Opens.Take(TooltipQuestLines))
                DrawQuestLink(link, interactive: false);
            More(quest.Opens.Count);
        }

        ImGui.PopStyleVar();
    }

    /// <summary>How often a coffer gives an item: "12.5 %". Empty when it is not known.</summary>
    private static string Odds(float probability)
        => probability > 0 ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{probability:0.##} %") : string.Empty;

    /// <summary>
    /// The quests any one of which does (the quests that unlock a duty), in a cell: one per line, in a
    /// box as tall as the row and as wide as the column, which scrolls on its own when they are more
    /// than it holds. The ones the character has completed come first, then the ones in the journal:
    /// what shows without scrolling says whether the source is done. Each is drawn as a quest Where
    /// names is: its icon, then its name, colored and clickable.
    /// </summary>
    private static void DrawSourceQuestsBox(Collectable item, float width, float height)
    {
        var gap = LineGap;
        var options = item.SourceQuestOptions
            .Select((option, i) => (option.Detail, Quest: item.SourceQuestOptionEntries[i]))
            // The quests a character can only complete one of are one entry of the quests collection: one line.
            .GroupBy(o => (object?)o.Quest ?? o.Detail).Select(g => g.First())
            .OrderByDescending(o => o.Quest is { Owned: true })
            .ThenByDescending(o => o.Quest != null && QuestInProgress(o.Quest))
            .ToList();

        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, gap));
        if (ImGui.BeginChild($"##quests{item.Kind}{item.Id}", new Vector2(width, height)))
        {
            var spare = height - (options.Count * ImGui.GetTextLineHeight()) - ((options.Count - 1) * gap);
            if (spare > 0)
                ImGui.SetCursorPosY(MathF.Round(spare / 2));

            foreach (var (detail, quest) in options)
            {
                if (quest == null)
                {
                    ImGui.TextColored(Theme.TextMuted, Truncated(detail, ImGui.GetContentRegionAvail().X));
                    continue;
                }

                var hovered = false;
                if (quest.IconId != 0)
                {
                    Icon(quest.IconId, CurrencyIconSize, Vector4.One);
                    hovered |= ImGui.IsItemHovered();
                    ImGui.SameLine(0, DetailGap);
                }

                hovered |= QuestName(quest, detail, interactive: true);
                if (hovered)
                {
                    Tooltip(quest);
                    QuestContextMenuOnRightClick(quest);
                }
            }
        }

        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    /// <summary>
    /// The items a source starts from, the treasure maps, one per line: its icon then its name.
    /// Where it can be hovered, either opens the tooltip of the item, a right click on either
    /// opens its menu, and a name too long for the room left is cut.
    /// </summary>
    private static void DrawSourceItems(Collectable item, bool interactive)
    {
        foreach (var from in item.SourceItems)
        {
            var hovered = false;
            if (from.IconId != 0)
            {
                Icon(from.IconId, CurrencyIconSize, Vector4.One);
                hovered |= ImGui.IsItemHovered();
                ImGui.SameLine(0, DetailGap);
            }

            ImGui.TextColored(Theme.TextMuted, interactive ? Truncated(from.Name, ImGui.GetContentRegionAvail().X) : from.Name);
            hovered |= ImGui.IsItemHovered();
            if (!interactive || !hovered)
                continue;
            if (!ItemTooltip(from.ItemId, from.Contents))
                ImGui.SetTooltip(from.Name);

            // A right click opens the menu of the item in place of the one of the row, as on a currency.
            if (ImGui.IsMouseReleased(ImGuiMouseButton.Right))
                currencyRightClicked = (from.Name, from.ItemId);
        }
    }

    /// <summary>What <see cref="DrawQuestDetail"/> adds to the width of the detail: the icon of the quest and the room around it.</summary>
    private static float QuestIconWidth(Collectable item)
        => item.SourceQuest is { IconId: not 0 } ? CurrencyIconSize + (DetailGap * (item.SourceQuestAt > 0 ? 2 : 1))
            : item.SourceQuest == null && item.UnlockDuty is { IconId: not 0 } ? CurrencyIconSize + DetailGap : 0f;

    /// <summary>Whether the quest is in the journal of the character: accepted, not completed yet.</summary>
    private static bool QuestInProgress(Collectable quest) => !quest.Owned && QuestJournal.Accepted(quest.QuestIds) != 0;

    /// <summary>
    /// A detail that names a quest the quests collection holds: the icon of the kind of quest
    /// right before its name, whatever the state of the quest. Hovering the icon or the name opens the tooltip of the quest, with what the
    /// journal says of it and where its NPC stands: a tooltip cannot open another. The name is
    /// drawn by <see cref="QuestName"/>: a click on it opens the journal.
    /// </summary>
    private static void DrawQuestDetail(Collectable item, Collectable quest, bool interactive)
    {
        var detail = item.SourceDetail;
        var at = Math.Clamp(item.SourceQuestAt, 0, detail.Length);
        var hovered = false;
        if (at > 0)
        {
            ImGui.TextColored(Theme.TextMuted, detail[..at].TrimEnd());
            ImGui.SameLine(0, DetailGap);
        }

        if (quest.IconId != 0)
        {
            Icon(quest.IconId, CurrencyIconSize, Vector4.One);
            hovered |= ImGui.IsItemHovered();
            ImGui.SameLine(0, DetailGap);
        }

        hovered |= QuestName(quest, detail[at..], interactive);
        if (interactive && hovered)
        {
            Tooltip(quest);
            QuestContextMenuOnRightClick(quest);
        }
    }

    /// <summary>
    /// A detail that names the duty to clear before another opens: the icon of its kind, then its
    /// name in the color of its state, green once cleared, light blue while it can be entered, red
    /// while it is locked. Hovering either opens the tooltip of that duty; where it can be clicked,
    /// a click on the name opens the Duty Finder on it.
    /// </summary>
    private static void DrawDutyDetail(Collectable duty, string text, bool interactive)
    {
        var hovered = false;
        if (duty.IconId != 0)
        {
            Icon(duty.IconId, CurrencyIconSize, Vector4.One);
            hovered |= ImGui.IsItemHovered();
            ImGui.SameLine(0, DetailGap);
        }

        var color = duty.Owned ? Theme.QuestCompleted : duty.DutyUnlocked ? Theme.QuestInProgress : Theme.QuestNotStarted;
        ImGui.TextColored(color, interactive ? Truncated(text, ImGui.GetContentRegionAvail().X) : text);
        var named = ImGui.IsItemHovered();
        hovered |= named;
        if (interactive && named && duty.FinderDuty != 0)
        {
            // Underlined under the mouse, as a link: the name can be clicked.
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            ImGui.GetWindowDrawList().AddLine(new Vector2(min.X, max.Y), max, Theme.U32(color));
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            if (ImGui.IsItemClicked())
                OpenDutyFinder(duty);
        }

        if (interactive && hovered)
            Tooltip(duty);
    }

    /// <summary>
    /// The name of a quest, in the color of its state: green once completed, light blue while it is in the
    /// journal of the character, red when it is not started.
    /// Where it can be clicked, a click opens the journal of the game on the quest. True when the
    /// mouse is over it.
    /// </summary>
    private static bool QuestName(Collectable quest, string text, bool interactive)
    {
        var color = quest.Owned ? Theme.QuestCompleted : QuestInProgress(quest) ? Theme.QuestInProgress : Theme.QuestNotStarted;

        // In a cell, a name too long for the room left is cut, with "..." at its end. A tooltip is as wide as it needs.
        ImGui.TextColored(color, interactive ? Truncated(text, ImGui.GetContentRegionAvail().X) : text);
        var hovered = ImGui.IsItemHovered();
        if (interactive && hovered && quest.QuestId != 0)
        {
            // Underlined under the mouse, as a link: the name can be clicked.
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            ImGui.GetWindowDrawList().AddLine(new Vector2(min.X, max.Y), max, Theme.U32(color));
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            if (ImGui.IsItemClicked())
                QuestJournal.Open(QuestToOpen(quest));
        }

        return hovered;
    }

    /// <summary>How many of the quests on the way to the highest rank the character has yet to complete.</summary>
    private static int QuestsLeft(Collectable item) => item.QuestSteps.Sum(step => step.Quests.Count(quest => !quest.Owned));

    /// <summary>The room the widest rank number of an entry takes.</summary>
    private static float QuestRankWidth(Collectable item)
        => item.QuestSteps.Count == 0 ? 0f : item.QuestSteps.Max(step => ImGui.CalcTextSize(step.Rank.ToString()).X);

    /// <summary>
    /// The quests to complete on the way to the highest rank, one per line, in a box as tall as
    /// the row that scrolls on its own: the number of the rank a quest leads to, the icon of its
    /// kind, then its name, drawn as any quest name
    /// is. The box opens on the first quest left to do. Hovering a number names its rank;
    /// hovering a quest opens its tooltip.
    /// </summary>
    /// <param name="width">The width of the box: that of the column, so the scroll bars line up on its right.</param>
    private static void DrawQuestSteps(Collectable item, float width, float height)
    {
        // A little room between the lines, as in every cell that lists things one under the other.
        var line = ImGui.GetTextLineHeight() + LineGap;
        var numberWidth = QuestRankWidth(item);
        var nameAt = numberWidth + DetailGap + CurrencyIconSize + DetailGap;

        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, LineGap));
        if (ImGui.BeginChild($"##questSteps{item.Kind}{item.Id}", new Vector2(width, height)))
        {
            var index = 0;
            var firstLeft = -1;
            foreach (var step in item.QuestSteps)
            {
                var numbered = false;
                foreach (var quest in step.Quests)
                {
                    if (firstLeft < 0 && !quest.Owned)
                        firstLeft = index;
                    index++;

                    // The number of the rank, before the first of its quests only, its digits lined up on the right.
                    var left = ImGui.GetCursorPosX();
                    if (!numbered)
                    {
                        numbered = true;
                        var number = step.Rank.ToString();
                        ImGui.SetCursorPosX(left + numberWidth - ImGui.CalcTextSize(number).X);
                        ImGui.TextColored(Theme.TextFaint, number);
                        if (ImGui.IsItemHovered())
                            ImGui.SetTooltip(Loc.RankNamed(step.Rank, step.RankName));
                        ImGui.SameLine(0, 0);
                    }

                    ImGui.SetCursorPosX(left + numberWidth + DetailGap);
                    var hovered = false;
                    if (quest.IconId is var icon and not 0)
                    {
                        Icon(icon, CurrencyIconSize, Vector4.One);
                        hovered = ImGui.IsItemHovered();
                        ImGui.SameLine(0, 0);
                    }

                    ImGui.SetCursorPosX(left + nameAt);
                    hovered |= QuestName(quest, quest.Name, interactive: true);
                    if (hovered)
                    {
                        Tooltip(quest);
                        QuestContextMenuOnRightClick(quest);
                    }
                }
            }

            // Opened on the first quest left to do, the last line when none is.
            if (ImGui.IsWindowAppearing())
                ImGui.SetScrollY(Math.Max(0f, Math.Min(firstLeft < 0 ? index : firstLeft, index - MathF.Floor(height / line)) * line));
        }

        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    /// <summary>
    /// A source written on several lines in a cell: its lines in a box as tall as the row and as
    /// wide as the column, which scrolls on its own when the lines are more than it holds. Fewer
    /// lines than the row is tall are centred in it.
    /// </summary>
    private static void DrawSourceLinesBox(Collectable item, SourceLines source, float width, float height)
    {
        // A little room between the lines, as in every cell that lists things one under the other.
        var gap = LineGap;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, gap));
        if (ImGui.BeginChild($"##lines{item.Kind}{item.Id}", new Vector2(width, height)))
        {
            var spare = height - (source.Lines.Count * ImGui.GetTextLineHeight()) - ((source.Lines.Count - 1) * gap);
            if (spare > 0)
                ImGui.SetCursorPosY(MathF.Round(spare / 2));
            DrawSourceLines(source, interactive: true);
        }

        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    /// <summary>
    /// A source written on several lines, the lowest ranks or levels first: a voyage, one
    /// destination per line; a retainer venture, one venture per line. The icon of the source,
    /// which stands for its kind and names it when hovered, what the line asks for (the rank of
    /// the vessel, the level of the retainer), lined up on the right, its group, fainter (the map of
    /// a submarine), its name (the sector, the venture), the names lined up, then its tail, fainter
    /// (the class and the chance). In a cell, what is too long for the room left is cut.
    /// </summary>
    private static void DrawSourceLines(SourceLines source, bool interactive)
    {
        var iconWidth = source.IconId != 0 ? CurrencyIconSize + DetailGap : 0f;
        var leadWidth = source.Lines.Max(l => ImGui.CalcTextSize(l.Lead).X);
        var gap = DetailGap * 2;

        // Lines that ask for nothing have no column to keep for it.
        var groupOffset = leadWidth > 0 ? leadWidth + gap : 0f;
        var groupWidth = source.Lines.Max(l => ImGui.CalcTextSize(l.Group).X);
        var nameOffset = groupOffset + (groupWidth > 0 ? groupWidth + gap : 0f);
        foreach (var line in source.Lines)
        {
            var left = ImGui.GetCursorPosX();
            if (source.IconId != 0)
            {
                Icon(source.IconId, CurrencyIconSize, Vector4.One);
                if (interactive && ImGui.IsItemHovered())
                    ImGui.SetTooltip(source.Name);
                ImGui.SameLine(0, 0);
                left += iconWidth;
            }

            if (line.Lead.Length > 0)
            {
                ImGui.SetCursorPosX(left + leadWidth - ImGui.CalcTextSize(line.Lead).X);
                ImGui.TextColored(Theme.TextFaint, line.Lead);
                ImGui.SameLine(0, 0);
            }

            if (line.Group.Length > 0)
            {
                ImGui.SetCursorPosX(left + groupOffset);
                ImGui.TextColored(Theme.TextFaint, line.Group);
                ImGui.SameLine(0, 0);
            }

            ImGui.SetCursorPosX(left + nameOffset);
            ImGui.TextColored(Theme.TextMuted, interactive ? Truncated(line.Name, ImGui.GetContentRegionAvail().X) : line.Name);
            if (line.Tail.Length == 0)
                continue;

            // The tail after the name, as long as some room is left for it.
            ImGui.SameLine(0, gap);
            var room = ImGui.GetContentRegionAvail().X;
            if (!interactive)
                ImGui.TextColored(Theme.TextFaint, line.Tail);
            else if (room > ImGui.CalcTextSize(Ellipsis).X)
                ImGui.TextColored(Theme.TextFaint, Truncated(line.Tail, room));
            else
                ImGui.NewLine();
        }
    }

    private const string Ellipsis = "...";

    /// <summary>The text when it fits in the width, else its start, as much of it as fits, followed by "...".</summary>
    private static string Truncated(string text, float width)
    {
        if (width <= 0 || ImGui.CalcTextSize(text).X <= width)
            return text;

        // The longest start that fits with its "...", found by halving.
        var (fits, tooLong) = (0, text.Length);
        while (tooLong - fits > 1)
        {
            var middle = (fits + tooLong) / 2;
            if (ImGui.CalcTextSize(text[..middle].TrimEnd() + Ellipsis).X <= width)
                fits = middle;
            else
                tooLong = middle;
        }

        return text[..fits].TrimEnd() + Ellipsis;
    }

    /// <summary>The quest the journal opens on: of the quests an entry stands for, the one the character has accepted, else the first.</summary>
    private static uint QuestToOpen(Collectable quest)
        => QuestJournal.Accepted(quest.QuestIds) is var accepted and not 0 ? accepted : quest.QuestId;

    /// <summary>
    /// The tallest source of a collection: the lists draw only the rows on screen, which have to
    /// be as tall as each other. Two lines where entries have places, with the room two lines that
    /// follow each other have between them, one elsewhere. Two as well where every collection is
    /// listed as one: what Where lists of some entries shows two lines without scrolling.
    /// </summary>
    private float SourceDetailHeight(CollectionKind kind)
        => kind == CollectionKind.Coffers ? (ImGui.GetTextLineHeight() * ContentsLines) + (LineGap * (ContentsLines - 1))
            : kind == CollectionKind.Quests ? (ImGui.GetTextLineHeight() * QuestLines) + (LineGap * (QuestLines - 1))
            : kind is CollectionKind.Achievements or CollectionKind.Titles ? (ImGui.GetTextLineHeight() * AchievementLines) + (LineGap * (AchievementLines - 1))
            : kind == CollectionKind.All || kindsWithPlaces.Contains(kind) ? (ImGui.GetTextLineHeight() * 2) + LineGap : ImGui.GetTextLineHeight();

    /// <summary>The icon of a currency: as high as the line of text it sits in.</summary>
    private static float CurrencyIconSize => ImGui.GetTextLineHeight();

    /// <summary>
    /// A source with a price, cut as the currency setting asks: the text before the icon of the
    /// currency (the detail and the amount, or the whole price when no icon is shown), whether
    /// the icon is shown, and the name of the currency after it.
    /// </summary>
    private static (string Before, bool Icon, string After) PricedDetailParts(Collectable item, bool interactive)
        => PriceParts(item, interactive, item.SourceDetail.Length > 0 ? $"{item.SourceDetail} - " : string.Empty);

    /// <summary>A price cut as <see cref="PricedDetailParts"/> says, after a lead written before the amount.</summary>
    private static (string Before, bool Icon, string After) PriceParts(Collectable item, bool interactive, string lead)
    {
        var price = item.Price!;

        // A tooltip cannot be hovered: there, the name an icon would give on hover is written out.
        var display = configuration.CurrencyDisplay;
        if (display == CurrencyDisplay.Icon && !interactive)
            display = CurrencyDisplay.Both;

        return display == CurrencyDisplay.Name || price.IconId == 0
            ? (lead + price.Text, false, string.Empty)
            : (lead + price.Amount, true, display == CurrencyDisplay.Both ? price.Currency : string.Empty);
    }

    private static float PricedDetailWidth(Collectable item, bool interactive)
    {
        var (before, icon, after) = PricedDetailParts(item, interactive);
        var width = ImGui.CalcTextSize(before).X;
        if (icon)
            width += DetailGap + CurrencyIconSize;
        if (after.Length > 0)
            width += DetailGap + ImGui.CalcTextSize(after).X;
        return width;
    }

    /// <summary>The detail of a source, then its price: the amount, the icon of the currency, which gives its name when hovered, and that name where asked.</summary>
    private static void DrawPricedDetail(Collectable item, bool interactive)
        => DrawPrice(item, interactive, item.SourceDetail.Length > 0 ? $"{item.SourceDetail} - " : string.Empty);

    /// <summary>A price after a lead: the lead and the amount, the icon of the currency, and its name where asked.</summary>
    private static void DrawPrice(Collectable item, bool interactive, string lead)
    {
        var (before, icon, after) = PriceParts(item, interactive, lead);
        ImGui.TextColored(Theme.TextMuted, before);
        if (!icon)
            return;

        ImGui.SameLine(0, DetailGap);
        Icon(item.Price!.IconId, CurrencyIconSize, Vector4.One);
        if (interactive && ImGui.IsItemHovered())
            CurrencyTooltip(item.Price);

        if (after.Length > 0)
        {
            ImGui.SameLine(0, DetailGap);
            ImGui.TextColored(Theme.TextMuted, after);
            if (interactive && ImGui.IsItemHovered())
                CurrencyTooltip(item.Price);
        }
    }

    /// <summary>
    /// What hovering a currency shows: the tooltip of the item, or its name alone when the
    /// currency is not an item.
    /// </summary>
    private static void CurrencyTooltip(Price currency)
    {
        if (currency.ItemId == 0 || !ItemTooltip(currency.ItemId))
            ImGui.SetTooltip(currency.Currency);

        // A right click opens the menu of the currency in place of the one of the row.
        if (ImGui.IsMouseReleased(ImGuiMouseButton.Right))
            currencyRightClicked = (currency.Currency, currency.ItemId);
    }

    // The currency, or the item a source starts from, a right click was on: its name and its Item row, 0 when it is not an item.
    private static (string Name, uint ItemId)? currencyRightClicked;
    private (string Name, uint ItemId)? contextCurrency;

    /// <summary>
    /// The menu a right click on a currency, or on an item a source starts from (a treasure map,
    /// a card pack), opens: its name to copy and, when it is an item, a
    /// link to it in the chat log, where only the player sees it. Drawn once, by the window, as
    /// the menu of an entry is.
    /// </summary>
    private void DrawCurrencyContextMenu()
    {
        if (currencyRightClicked is { } clicked)
        {
            // The row under the mouse has asked for its own menu: the currency takes its place.
            contextCurrency = clicked;
            currencyRightClicked = null;
            openContextMenu = false;
            ImGui.OpenPopup("##currencyContext");
        }

        if (contextCurrency is not { } currency)
            return;

        if (!ImGui.BeginPopup("##currencyContext"))
        {
            contextCurrency = null;
            return;
        }

        ImGui.TextColored(Theme.TextMuted, currency.Name);
        ImGui.Separator();

        if (ImGui.MenuItem(Loc.CopyName))
            ImGui.SetClipboardText(currency.Name);

        if (currency.ItemId != 0 && ImGui.MenuItem(Loc.LinkInChat))
            Plugin.ChatGui.Print(SeString.CreateItemLink(currency.ItemId, false));

        AllaganToolsMenuItem(currency.ItemId);
        ImGui.EndPopup();
    }

    /// <summary>What the tooltip of an item shows of it that does not change, read from the game data once.</summary>
    /// <param name="Flags">"Unique", "Untradable", in the game's own words, side by side.</param>
    /// <param name="Price">What a vendor gives for it, or that none buys it, in the game's own words: "Sells for 1 gil".</param>
    private sealed record ItemSummary(string Name, uint IconId, string Category, string Description, string Flags, string Price, uint StackSize);

    private static readonly Dictionary<uint, ItemSummary?> ItemSummaries = [];

    // Rows of the Addon sheet the item tooltip of the game takes its words from.
    private const uint AddonSellsFor = 484;
    private const uint AddonUnique = 494;
    private const uint AddonUntradable = 495;
    private const uint AddonUnsellable = 503;
    private const uint AddonHeldOfStack = 569;

    /// <summary>A text of the Addon sheet, with its numbers filled in: "Sells for 1 gil". Empty when the game cannot write it.</summary>
    private static string AddonText(uint row, params uint[] numbers)
    {
        try
        {
            var parameters = numbers.Select(number => new SeStringParameter(number)).ToArray();
            return SourceFinder.Clean(Plugin.SeStringEvaluator.EvaluateFromAddon(row, parameters).ExtractText());
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private static ItemSummary? SummaryOf(uint itemId)
    {
        if (ItemSummaries.TryGetValue(itemId, out var summary))
            return summary;

        if (Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Item>().GetRowOrDefault(itemId) is { } row && row.Name.ExtractText() is { Length: > 0 } name)
        {
            var flags = new List<string>();
            if (row.IsUnique)
                flags.Add(AddonText(AddonUnique));
            if (row.IsUntradable)
                flags.Add(AddonText(AddonUntradable));

            summary = new ItemSummary(
                Loc.Capitalized(name), row.Icon,
                row.ItemUICategory.ValueNullable?.Name.ExtractText() ?? string.Empty,
                SourceFinder.Clean(row.Description.ExtractText()),
                string.Join("   ", flags.Where(flag => flag.Length > 0)),
                row.PriceLow > 0 ? AddonText(AddonSellsFor, row.PriceLow) : AddonText(AddonUnsellable),
                row.StackSize);
        }

        ItemSummaries[itemId] = summary;
        return summary;
    }

    /// <summary>
    /// The tooltip of an item of the game the window names without it being an entry (a
    /// currency), laid out as the one the game has: its icon and its name; its category, with on
    /// the right how many the character holds out of a stack; under a line, what the game says of
    /// it, whether it is unique or untradable, and what a vendor gives for it. The words are the
    /// game's own (the Addon sheet). The game's own tooltip cannot be used: the game draws it
    /// under the windows of the plugins. False when the item is not in the sheet.
    /// The contents are the entries found in the item, the cards of a card pack: listed last,
    /// each with its icon and whether it is owned.
    /// </summary>
    private static bool ItemTooltip(uint itemId, IReadOnlyList<Collectable>? contents = null)
    {
        if (SummaryOf(itemId) is not { } summary)
            return false;

        ImGui.BeginTooltip();
        var width = TooltipTextWidth * Scale;
        var left = ImGui.GetCursorPosX();

        // The name, centred on the icon.
        var iconSize = 40 * Scale;
        var top = ImGui.GetCursorPosY();
        Icon(summary.IconId, iconSize, Vector4.One);
        ImGui.SameLine();
        ImGui.SetCursorPosY(top + MathF.Round((iconSize - ImGui.GetTextLineHeight()) / 2));
        ImGui.TextUnformatted(summary.Name);
        ImGui.SetCursorPosY(top + iconSize + ImGui.GetStyle().ItemSpacing.Y);

        // The category, and on the right how many are held: "836/999 (Total: 836)".
        ImGui.TextUnformatted(summary.Category);
        var (held, total) = AlliedSocietyState.HeldAndTotal(itemId);
        var count = AddonText(AddonHeldOfStack, (uint)held, summary.StackSize, (uint)total);
        if (count.Length == 0)
            count = $"{held}/{summary.StackSize}";
        ImGui.SameLine(Math.Max(left + width - ImGui.CalcTextSize(count).X, ImGui.GetCursorPosX() + ImGui.CalcTextSize(summary.Category).X + DetailGap));
        ImGui.TextUnformatted(count);

        // A line as wide as the text, whatever the tooltip holds.
        ImGui.Separator();
        ImGui.Dummy(new Vector2(width, 0));

        ImGui.PushTextWrapPos(left + width);
        if (summary.Description.Length > 0)
            ImGui.TextUnformatted(summary.Description);
        if (summary.Flags.Length > 0)
            ImGui.TextColored(Theme.TextMuted, summary.Flags);
        if (summary.Price.Length > 0)
        {
            ImGui.Spacing();
            ImGui.TextUnformatted(summary.Price);
        }

        ImGui.PopTextWrapPos();
        if (contents is { Count: > 0 })
            DutyLootList(contents, withKind: false);
        ImGui.EndTooltip();
        return true;
    }

    /// <summary>
    /// How much of its currency the character holds: the amount, then the currency as its icon,
    /// which gives its name when hovered, its name, or both, as the prices are shown.
    /// </summary>
    private static void DrawCurrency(Price currency)
    {
        var display = configuration.CurrencyDisplay;
        if (display == CurrencyDisplay.Name || currency.IconId == 0)
        {
            ImGui.TextColored(Theme.TextMuted, currency.Text);
            return;
        }

        ImGui.TextColored(Theme.TextMuted, currency.Amount);
        ImGui.SameLine(0, DetailGap);
        Icon(currency.IconId, CurrencyIconSize, Vector4.One);
        if (ImGui.IsItemHovered())
            CurrencyTooltip(currency);

        if (display == CurrencyDisplay.Both)
        {
            ImGui.SameLine(0, DetailGap);
            ImGui.TextColored(Theme.TextMuted, currency.Currency);
            if (ImGui.IsItemHovered())
                CurrencyTooltip(currency);
        }
    }

    /// <summary>From the row of a class (ClassJob) to its framed icon.</summary>
    private const uint ClassIconOffset = 62100;

    /// <summary>
    /// The icon of the kind of duty (dungeon, trial, raid...), then a text, as one button: a click
    /// on either opens the Duty Finder on the duty. For a source that is a recipe, the icon is the
    /// one of the class that crafts it, and a click opens the crafting log on the recipe.
    /// </summary>
    private static void SourceButton(Collectable item, string text)
    {
        var recipe = !HasDutyFinder(item, true) && item.SourceRecipe != 0;
        var iconId = recipe && item.SourceRecipeJob != 0 ? ClassIconOffset + item.SourceRecipeJob : Theme.SourceIcon(item.SourceType);

        var icon = new Vector2(PlaceBlock.IconSize);
        var size = icon;
        if (text.Length > 0)
            size.X += DetailGap + ImGui.CalcTextSize(text).X;

        var pos = ImGui.GetCursorScreenPos();
        ImGui.PushID($"sourceButton{item.Kind}{item.Id}");
        var clicked = ImGui.InvisibleButton("##sourceButton", size);
        ImGui.PopID();

        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        if (GameIcon(iconId) is { } texture)
            draw.AddImage(texture, pos, pos + icon, Vector2.Zero, Vector2.One, Theme.U32(Vector4.One, hovered ? 1f : 0.75f));

        if (text.Length > 0)
        {
            var at = new Vector2(pos.X + icon.X + DetailGap, pos.Y + MathF.Round((icon.Y - ImGui.GetTextLineHeight()) / 2));
            draw.AddText(at, Theme.U32(hovered ? Theme.Text : Theme.TextMuted), text);
        }

        if (hovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip(recipe ? Loc.OpenInCraftingLog : item.VariantDungeon ? Loc.OpenVariantFinder : Loc.OpenInDutyFinder);
        }

        if (!clicked)
            return;

        if (recipe)
            RecipeLog.Open(item.SourceRecipe);
        else
            OpenDutyFinder(item);
    }

    /// <summary>Opens the window the duty of the item is entered from: the V&amp;C Dungeon Finder for a variant dungeon, else the Duty Finder.</summary>
    private static void OpenDutyFinder(Collectable item)
    {
        if (item.VariantDungeon)
            DutyFinder.OpenVariant();
        else
            DutyFinder.Open(item.FinderDuty);
    }

    /// <summary>Opens the context menu of the item under the mouse when the right button is let go.</summary>
    private void ContextMenuOnRightClick(Collectable item)
    {
        if (!ImGui.IsMouseReleased(ImGuiMouseButton.Right))
            return;

        contextItem = item;
        openContextMenu = true;
    }

    /// <summary>
    /// A right click on a quest a row shows, its icon or its name, opens the context menu of that
    /// quest in place of the one of the row: its name to copy, the journal and the link in the chat. The quest is kept until the menu is drawn, after the rows: the
    /// row under the mouse has asked for its own menu by then.
    /// </summary>
    private static void QuestContextMenuOnRightClick(Collectable quest)
    {
        if (ImGui.IsMouseReleased(ImGuiMouseButton.Right))
            questRightClicked = quest;
    }

    private static Collectable? questRightClicked;

    /// <summary>
    /// The menu a right click on an item opens: what can be done with it. Drawn once, by the
    /// window: the lists draw only the rows on screen, and the menu outlives a scroll.
    /// </summary>
    private void DrawContextMenu()
    {
        DrawCurrencyContextMenu();

        if (questRightClicked is { } clicked)
        {
            contextItem = clicked;
            openContextMenu = true;
            questRightClicked = null;
        }

        if (openContextMenu)
        {
            ImGui.OpenPopup("##itemContext");
            openContextMenu = false;
        }

        if (contextItem is not { } item)
            return;

        if (!ImGui.BeginPopup("##itemContext"))
        {
            contextItem = null;
            return;
        }

        ImGui.TextColored(Theme.TextMuted, item.Name);
        ImGui.Separator();

        if (ImGui.MenuItem(Loc.CopyName))
            ImGui.SetClipboardText(item.Name);

        if (Summoner.CanSummon(item) && ImGui.MenuItem(Loc.Summon))
            Summoner.Summon(item);

        // An orchestrion roll can be played: the grid view has this menu alone for it.
        if (item.Kind == CollectionKind.OrchestrionRolls && RollPlayer.Available && ImGui.MenuItem(RollPlayer.Playing == item.Id ? Loc.StopRoll : Loc.PlayRoll))
            RollPlayer.Toggle(item.Id);

        if (HasDutyFinder(item, true) && ImGui.MenuItem(item.VariantDungeon ? Loc.OpenVariantFinder : Loc.OpenInDutyFinder))
            OpenDutyFinder(item);

        if (item.SourceRecipe != 0 && ImGui.MenuItem(Loc.OpenInCraftingLog))
            RecipeLog.Open(item.SourceRecipe);

        // Only what an item unlocks can be linked: the game links items, not mounts or emotes.
        if (item.ItemId != 0 && ImGui.MenuItem(Loc.LinkInChat))
            Plugin.ChatGui.Print(SeString.CreateItemLink(item.ItemId, false));

        AllaganToolsMenuItem(item.ItemId);

        // GatherBuddy has no window on an item: what it offers is to go and gather it.
        if (GatherBuddy.CanGather(item) && GatherBuddy.Available && ImGui.MenuItem(Loc.GatherWithGatherBuddy))
            GatherBuddy.Gather(item);

        // The quest of the row: the entry itself in the quests collection, else the quest its source names.
        if ((item.QuestId != 0 ? item : item.SourceQuest) is { QuestId: not 0 } linked)
        {
            if (ImGui.MenuItem(Loc.OpenInJournal))
                QuestJournal.Open(QuestToOpen(linked));

            if (ImGui.MenuItem(Loc.LinkQuestInChat))
                QuestJournal.Link(linked.QuestId, linked.Name);
        }

        if (item.AchievementId != 0 && ImGui.MenuItem(Loc.OpenInAchievements))
            AchievementWindow.Open(item.AchievementId);

        PlaceMenuItems(item);
        ImGui.EndPopup();
    }

    /// <summary>
    /// In a menu, the window Allagan Tools has on the item. Nothing without an item, nor when
    /// the plugin is not installed or not loaded.
    /// </summary>
    private static void AllaganToolsMenuItem(uint itemId)
    {
        if (itemId != 0 && AllaganTools.Available && ImGui.MenuItem(Loc.OpenInAllaganTools))
            AllaganTools.Open(itemId);
    }

    /// <summary>
    /// In the menu of an entry, what its places allow, those of Location then those of Vendor: a
    /// teleport to each aetheryte they are reached from, once each, then the map on each spot
    /// (an NPC, an aether current, the aetheryte itself). Nothing for an entry without a place.
    /// </summary>
    private static void PlaceMenuItems(Collectable item)
    {
        var places = item.Places.Concat(item.Vendors).ToList();
        if (places.Count == 0 && item.SourceSpot == null)
            return;

        var separated = false;
        void Separate()
        {
            if (!separated)
                ImGui.Separator();
            separated = true;
        }

        foreach (var place in places.Where(p => p.AetheryteId != 0).DistinctBy(p => p.AetheryteId))
        {
            Separate();
            if (ImGui.MenuItem(Loc.TeleportTo(place.AetheryteName)))
                PlaceBlock.Teleport(place);
        }

        if (item.SourceSpot is { } own)
        {
            Separate();
            if (ImGui.MenuItem(Loc.ShowOnMap(item.SourceSpotLabel)))
                PlaceBlock.ShowOnMap(own);
        }

        foreach (var place in places)
        {
            if (place.Spot is not { } spot || place.Detail.Length == 0)
                continue;

            Separate();
            if (ImGui.MenuItem(Loc.ShowOnMap(place.Detail)))
                PlaceBlock.ShowOnMap(spot);
        }
    }

    /// <summary>How far the character is with an item earned little by little, and the text saying so: "2/3".</summary>
    private static (int Done, string Label) ProgressOf(Collectable item)
    {
        var done = 0;
        if (Plugin.ClientState.IsLoggedIn)
        {
            try
            {
                done = Math.Clamp(item.Progress?.Invoke() ?? 0, 0, item.ProgressGoal);
            }
            catch (Exception)
            {
                // Not available right now: shown as not started.
            }
        }

        return (done, $"{done}/{item.ProgressGoal}");
    }

    /// <summary>The share done of an item earned little by little, 0 for the others: what the Progress column sorts on.</summary>
    private static float ProgressFraction(Collectable item)
        => item.Progress == null ? 0f : Fraction(ProgressOf(item).Done, item.ProgressGoal);

    private static float ProgressWidth(string label) => Theme.LabelledBarWidth(label, 72 * Scale);

    private static float ProgressWidth(Collectable item) => ProgressWidth(ProgressOf(item).Label);

    /// <summary>A bar one line of text high, with its figures written on it.</summary>
    /// <param name="fill">
    /// Alone in its column, the bar takes the whole width of it. The layout is still told the width the bar
    /// needs, not the one it is drawn at: the column would otherwise never get narrower again.
    /// </param>
    private static void DrawProgress(Collectable item, bool fill = false)
    {
        var (done, label) = ProgressOf(item);
        DrawProgress(done, item.ProgressGoal, label, fill);
    }

    /// <summary>The same bar for a count that is not the progress of an entry: the loot of a duty owned, "2/5".</summary>
    private static void DrawProgress(int done, int goal, bool fill = false)
        => DrawProgress(done, goal, $"{done}/{goal}", fill);

    private static void DrawProgress(int done, int goal, string label, bool fill)
    {
        var needed = ProgressWidth(label);
        var width = fill ? Math.Max(needed, ImGui.GetContentRegionAvail().X) : needed;
        var height = Theme.LabelledBarHeight;
        var pos = ImGui.GetCursorScreenPos();
        Theme.DrawBar(ImGui.GetWindowDrawList(), pos, pos + new Vector2(width, height), Fraction(done, goal), label);
        ImGui.Dummy(new Vector2(needed, height));
    }

    /// <summary>Moves the text about to be drawn down, so it sits in the middle of the icon of its row.</summary>
    private static void CentredOnIcon(float offset) => ImGui.SetCursorPosY(ImGui.GetCursorPosY() + offset);

    /// <summary>How wide the description runs in the tooltip before it wraps, before scaling.</summary>
    private const float TooltipTextWidth = 340;

    /// <summary>How tall the large picture may be in the tooltip, before scaling.</summary>
    private const float TooltipImageHeight = 256;

    /// <summary>The state of a quest, in its own words: completed, in progress while it is in the journal of the character, or not started.</summary>
    private static void QuestStateBadge(Collectable quest)
    {
        if (quest.Owned)
            Theme.Badge(Loc.QuestCompleted, Theme.QuestCompleted);
        else if (QuestInProgress(quest))
            Theme.Badge(Loc.QuestInProgress, Theme.QuestInProgress);
        else
            Theme.Badge(Loc.QuestNotStarted, Theme.QuestNotStarted);
    }

    /// <summary>
    /// In the tooltip of an item to gather: what the sheets say limits a fish, then its next
    /// windows as GatherBuddy gives them, one per line, in the time of the computer: "14:20 - 14:43",
    /// then how long it stays open or how long until it opens. Nothing without GatherBuddy but
    /// what the sheets say.
    /// </summary>
    private static void TooltipAvailability(Collectable item)
    {
        var now = DateTimeOffset.UtcNow;
        var windows = GatherBuddy.KnownUptimes(item.GatheredItemId, now).ToList();
        if (windows.Count == 0 && !item.HoursRestricted && !item.WeatherRestricted)
            return;

        ImGui.Separator();
        if (item.HoursRestricted || item.WeatherRestricted)
            ImGui.TextColored(Theme.Warn, Loc.FishRestricted(item.HoursRestricted, item.WeatherRestricted));

        foreach (var window in windows)
        {
            if (window.Always)
            {
                ImGui.TextColored(Theme.TextMuted, Loc.AlwaysAvailable);
                break;
            }

            ImGui.TextUnformatted(Loc.TimeRange(window.Start, window.End));
            ImGui.SameLine();
            if (window.OpenAt(now))
                ImGui.TextColored(Theme.Good, Loc.AvailableFor(window.End - now));
            else
                ImGui.TextColored(Theme.TextMuted, Loc.AvailableIn(window.Start - now));
        }
    }

    private static void Tooltip(Collectable item)
    {
        ImGui.BeginTooltip();

        // The item in full color, its name and whether it is owned.
        Icon(item.IconId, 48 * Scale, Vector4.One);
        ImGui.SameLine();
        ImGui.BeginGroup();
        ImGui.TextUnformatted(item.Name);
        if (item.Kind == CollectionKind.Duties)
            DutyStateBadge(item);
        else if (item.QuestId != 0)
            QuestStateBadge(item);
        else if (item.Kind == CollectionKind.Achievements)
            Theme.Badge(item.Owned ? Loc.Completed : Loc.NotCompleted, item.Owned ? Theme.Good : Theme.Bad);
        else
            Theme.Badge(item.Owned ? Loc.Owned : Loc.NotOwned, item.Owned ? Theme.Good : Theme.Bad);

        // The patch next to the state, or the expansion when the patch is not known.
        var patch = item.Patch != null ? Loc.PatchNumber(PatchLabel(item.Patch))
            : item.Expansion != 0 ? Loc.Expansion(item.Expansion) : string.Empty;
        // The state, then the patch and the other attributes, as badges side by side.
        void Attribute(string label, Vector4 color)
        {
            ImGui.SameLine(0, 4 * Scale);
            Theme.Badge(label, color);
        }

        if (patch.Length > 0)
            Attribute(patch, Theme.Secondary);
        if (item.CardStars > 0)
            Attribute($"{item.CardType}, {Loc.Stars(item.CardStars)}", Theme.TextMuted);
        if (item.Kind == CollectionKind.Achievements)
        {
            Attribute(item.CardType, Theme.TextMuted);
            if (item.Points > 0)
                Attribute(Loc.AchievementPoints(item.Points), Theme.TextMuted);
        }

        if (item.Kind == CollectionKind.Titles)
            Attribute(item.CardType, Theme.TextMuted);
        if (fullTooltip && TypedKinds.Contains(item.Kind))
        {
            foreach (var type in item.AllSections)
                Attribute(type.Name, Theme.TextMuted);
        }

        if (item.LogEntry.Length > 0)
            Attribute(item.LogEntry, Theme.TextMuted);
        if (item.Duration > 0)
            Attribute(Loc.Duration(item.Duration), Theme.TextMuted);
        if (item.Tradeable)
            Attribute(Loc.Tradeable, Theme.Good);
        if (item.Entry.Sources.All(source => source.TimeLimited))
            Attribute(Loc.TimeLimited, Theme.Warn);
        if (item.Unobtainable)
            Attribute(Loc.NoLongerObtainable, Theme.Bad);

        ImGui.EndGroup();

        // What the game says of it, wrapped: the tooltip would otherwise be as wide as its longest sentence.
        if (item.Description.Length > 0)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + (TooltipTextWidth * Scale));
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextMuted);
            ImGui.TextUnformatted(item.Description);
            ImGui.PopStyleColor();
            ImGui.PopTextWrapPos();
        }

        if (item.GatheredItemId != 0)
            TooltipAvailability(item);

        ImGui.Separator();

        // Every source of the entry, its own first, a line between two: the grid has this tooltip alone to show them.
        foreach (var source in item.Entry.Sources)
        {
            if (source != item.Entry)
                ImGui.Separator();
            TooltipSource(source);
        }

        // Where the table is not there to show them: what its other columns hold. All a coffer
        // holds then stands for the collectables among it.
        if (fullTooltip)
            TooltipColumns(item.Entry);

        if (item.DutyLoot.Count > 0 && !(fullTooltip && item.Kind == CollectionKind.Coffers))
            DutyLootList(item.DutyLoot);

        // What a quest asks for, gives and opens, and what an achievement gives: the grid has this tooltip alone to show them.
        if (item.Kind is CollectionKind.Quests or CollectionKind.Achievements)
            TooltipQuestLinks(item.Entry);

        if (item.ImageId != 0)
            TooltipImage(item.ImageId);

        ImGui.EndTooltip();
    }

    /// <summary>Whether the tooltip of an entry also holds what the table has columns for: in the views without those columns.</summary>
    private static bool fullTooltip;

    /// <summary>The most lines a list of <see cref="TooltipColumns"/> shows before it is cut short.</summary>
    private const int TooltipColumnLines = 20;

    /// <summary>
    /// In the tooltip, in the views without the columns of the table: what those columns hold
    /// that the tooltip otherwise leaves out. What the entry still allows before the next reset
    /// and the currency held, the vendors, the quests to complete rank by rank, all a coffer
    /// holds. A long list is cut short, and says how many lines are left.
    /// </summary>
    private static void TooltipColumns(Collectable item)
    {
        void Heading(string text)
        {
            ImGui.Separator();
            ImGui.TextColored(Theme.TextMuted, text);
        }

        void More(int count)
        {
            if (count > TooltipColumnLines)
                ImGui.TextColored(Theme.TextFaint, Loc.QuestMore(count - TooltipColumnLines));
        }

        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, LineGap));
        var left = AllowanceLeft(item);
        if (left >= 0 || item.Currency != null)
            ImGui.Separator();

        if (left >= 0)
        {
            ImGui.TextColored(Theme.TextMuted, Loc.ColumnQuota);
            ImGui.SameLine();
            ImGui.TextColored(left > 0 ? Theme.Good : Theme.TextMuted, $"{left} / {item.AllowanceGoal}");
        }

        if (item.Currency is { } currency)
        {
            // Nothing can be hovered here: the name an icon would give on hover is written out.
            ImGui.TextColored(Theme.TextMuted, Loc.ColumnCurrency);
            ImGui.SameLine();
            if (currency.IconId == 0)
            {
                ImGui.TextUnformatted(currency.Text);
            }
            else
            {
                ImGui.TextUnformatted(currency.Amount);
                ImGui.SameLine(0, DetailGap);
                Icon(currency.IconId, CurrencyIconSize, Vector4.One);
                ImGui.SameLine(0, DetailGap);
                ImGui.TextUnformatted(currency.Currency);
            }
        }

        if (item.Vendors.Count > 0)
        {
            Heading(Loc.ColumnVendor);
            foreach (var place in item.Vendors)
                PlaceBlock.Draw(place, string.Empty, interactive: false);
        }

        if (item.QuestSteps.Count > 0)
        {
            Heading(Loc.Collection(CollectionKind.Quests));
            var numberWidth = QuestRankWidth(item);
            var shown = 0;
            foreach (var step in item.QuestSteps)
            {
                var numbered = false;
                foreach (var quest in step.Quests)
                {
                    if (shown++ >= TooltipColumnLines)
                        continue;

                    // The number of the rank, before the first of its quests only, as in the cell.
                    var start = ImGui.GetCursorPosX();
                    if (!numbered)
                    {
                        numbered = true;
                        var number = step.Rank.ToString();
                        ImGui.SetCursorPosX(start + numberWidth - ImGui.CalcTextSize(number).X);
                        ImGui.TextColored(Theme.TextFaint, number);
                        ImGui.SameLine(0, 0);
                    }

                    ImGui.SetCursorPosX(start + numberWidth + DetailGap);
                    if (quest.IconId is var icon and not 0)
                    {
                        Icon(icon, CurrencyIconSize, Vector4.One);
                        ImGui.SameLine(0, 0);
                    }

                    ImGui.SetCursorPosX(start + numberWidth + DetailGap + CurrencyIconSize + DetailGap);
                    QuestName(quest, quest.Name, interactive: false);
                }
            }

            More(shown);
        }

        if (item.Kind == CollectionKind.Coffers && item.Contents.Count > 0)
        {
            Heading(item.DutyLoot.Count > 0 ? Loc.DutyLoot(item.DutyLoot.Count(c => c.Owned), item.DutyLoot.Count) : Loc.ColumnContents);
            var leadWidth = ContentsLeadWidth(item);
            foreach (var held in item.Contents.Take(TooltipColumnLines))
                DrawContentsLine(item, held, leadWidth, interactive: false);
            More(item.Contents.Count);
        }

        ImGui.PopStyleVar();
    }

    /// <summary>
    /// In the tooltip: where the item comes from, its progress, the text of the source and its
    /// places. Each goes next to the one before while the line is no wider than the description,
    /// and under it otherwise: the table puts them all on one line, which a tooltip has no room for.
    /// </summary>
    private static void TooltipSource(Collectable item)
    {
        var right = ImGui.GetCursorPosX() + (TooltipTextWidth * Scale);
        SourceBadge(item.SourceType);

        void Flow(float width, float gap)
        {
            ImGui.SameLine(0, gap);
            if (ImGui.GetCursorPosX() + width > right)
                ImGui.NewLine();
        }

        var spacing = ImGui.GetStyle().ItemSpacing.X;

        // The level a duty is entered at, which the table has a column for.
        if (item.Level > 0)
        {
            var level = Loc.QuestLevel(item.Level);
            Flow(ImGui.CalcTextSize(level).X, spacing);
            ImGui.TextColored(Theme.TextMuted, level);
        }

        if (item.Progress != null)
        {
            Flow(ProgressWidth(item), spacing);
            DrawProgress(item);
        }

        var textWidth = item.SourceLines != null ? 0f : SourceTextWidth(item, interactive: false);
        if (item.SourceLines is { } lines)
        {
            // The kind of voyage or of venture after the badge, as nothing can be hovered here, then every line on a line of its own.
            // The lines of a quest, which say where the journal files it, have no kind to name.
            if (lines.Name.Length > 0)
            {
                Flow(ImGui.CalcTextSize(lines.Name).X, spacing);
                ImGui.TextColored(Theme.TextMuted, lines.Name);
            }

            DrawSourceLines(lines, interactive: false);
        }
        else if (item.SourceItems.Count > 0)
        {
            // The places, the treasure dungeons, after the badge, then the treasure maps, each on a line of its own.
            DrawPlaces();
            DrawSourceItems(item, interactive: false);
            return;
        }
        else if (textWidth > 0)
        {
            // A text longer than a whole line wraps like the description.
            Flow(textWidth, spacing);
            ImGui.PushTextWrapPos(right);
            if (ImGui.GetCursorPosX() + textWidth > right && item.Price != null && item.SourceDetail.Length > 0)
            {
                // Too long for one line: the detail wraps alone, and the price goes whole under it.
                // Left on the same line, the name of the currency would wrap in what little room
                // is left after the icon.
                ImGui.TextColored(Theme.TextMuted, item.SourceDetail);
                DrawPrice(item, interactive: false, lead: string.Empty);
            }
            else
            {
                DrawSourceText(item, interactive: false);
            }

            ImGui.PopTextWrapPos();
        }

        DrawPlaces();

        void DrawPlaces()
        {
            foreach (var place in item.Places)
            {
                Flow(PlaceBlock.Width(place, interactive: false), PlaceBlock.Gap);
                PlaceBlock.Draw(place, string.Empty, interactive: false);
            }
        }
    }

    /// <summary>
    /// In the tooltip: the large picture of the item, no wider than the description and no taller
    /// than <see cref="TooltipImageHeight"/>, under a line. Nothing is drawn until the picture is loaded.
    /// </summary>
    private static void TooltipImage(uint imageId)
    {
        if (!Plugin.TextureProvider.TryGetFromGameIcon(new GameIconLookup(imageId), out var texture)
            || texture.GetWrapOrDefault() is not { Width: > 0, Height: > 0 } wrap)
            return;

        // Pictures come square, wide or tall: each is fitted in the same box, never enlarged past it.
        var fit = Math.Min(TooltipTextWidth * Scale / wrap.Width, TooltipImageHeight * Scale / wrap.Height);
        ImGui.Separator();
        ImGui.Image(wrap.Handle, new Vector2(MathF.Round(wrap.Width * fit), MathF.Round(wrap.Height * fit)));
    }

    /// <summary>
    /// In the tooltip of a duty: the collectables it holds, each with its icon and whether it is owned,
    /// then its collection. Also the cards of a card pack, in the tooltip of the pack, without their collection: all are cards.
    /// </summary>
    private static void DutyLootList(IReadOnlyList<Collectable> loot, bool withKind = true)
    {
        ImGui.Separator();
        ImGui.TextColored(Theme.TextMuted, Loc.DutyLoot(loot.Count(c => c.Owned), loot.Count));

        var iconSize = ImGui.GetTextLineHeight() + (4 * Scale);
        var textOffset = (iconSize - ImGui.GetTextLineHeight()) / 2;
        foreach (var c in loot)
        {
            Icon(c.IconId, iconSize, c.Owned ? Vector4.One : MissingTint);
            ImGui.SameLine();
            CentredOnIcon(textOffset);
            Theme.Icon(c.Owned ? FontAwesomeIcon.Check : FontAwesomeIcon.Times, c.Owned ? Theme.Good : Theme.Bad);
            ImGui.SameLine();
            CentredOnIcon(textOffset);
            ImGui.TextColored(c.Owned ? Theme.Text : Theme.TextMuted, c.Name);
            if (!withKind)
                continue;

            ImGui.SameLine();
            CentredOnIcon(textOffset);
            ImGui.TextColored(Theme.TextFaint, Loc.Collection(c.Kind));
        }
    }

    private static float Fraction(int owned, int total) => total == 0 ? 0f : (float)owned / total;

    private static int Percent(int owned, int total) => total == 0 ? 0 : (int)Math.Round(100.0 * owned / total);
}
