using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Game.Config;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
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

    private enum Trade { Any, Tradeable, Untradeable }

    private enum SortKey { Name, Owned, CardType, CardStars, LogEntry, Patch, Source, Tradeable, Where, DutyLoot, Location, Progress, Id }

    /// <summary>What the lists show for one collection, under the current search and filters.</summary>
    private sealed class Slice
    {
        /// <summary>Items passing every filter except Owned/Missing: progress is measured on these.</summary>
        public int Total;
        public int Owned;

        /// <summary>Duties only: those of the total the character can enter, completed or not.</summary>
        public int Unlocked;

        /// <summary>Items passing every filter, in display order.</summary>
        public List<Collectable> Visible = [];
    }

    /// <summary>One source of the "By source" view: the visible items of the collection that come from it.</summary>
    private sealed class SourceGroup
    {
        public SourceType Type;
        public int Owned;
        public List<Collectable> Items = [];
    }

    private static readonly TimeSpan OwnedRefreshInterval = TimeSpan.FromSeconds(2);
    private static readonly Vector4 MissingTint = new(0.30f, 0.30f, 0.30f, 1f);
    private static readonly Vector4 LockedTint = new(0.16f, 0.16f, 0.16f, 1f);

    private const uint OverviewIcon = 85;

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
    };

    // Static, as the pieces shared by the views are: there is one window.
    private static Configuration configuration = null!;
    private readonly Task<CollectableCatalog> loading;
    private readonly Dictionary<CollectionKind, uint> kindIcons = [];
    private float gameUiScale = 1f;
    private readonly Dictionary<CollectionKind, Slice> slices = [];

    // The kinds whose table has a Patch or a Tradeable column: those where it would not be empty on every row.
    private IReadOnlySet<CollectionKind> kindsWithPatch = new HashSet<CollectionKind>();
    private IReadOnlySet<CollectionKind> kindsWithTradeable = new HashSet<CollectionKind>();

    // The kinds whose entries have places: their table has a Location column, and their rows are two lines high.
    private IReadOnlySet<CollectionKind> kindsWithPlaces = new HashSet<CollectionKind>();
    private readonly List<SourceGroup> sourceGroups = [];
    private IReadOnlyList<CollectionKind> kinds = [];
    private readonly HashSet<SourceType> collapsedSources = [];
    private IDisposable? themeScope;
    private DateTime nextOwnedRefresh = DateTime.MinValue;
    private bool dirty = true;

    // The item whose context menu is open, and whether it was asked for on this frame.
    private Collectable? contextItem;
    private bool openContextMenu;

    // Navigation.
    private CollectionKind? selected;
    private CollectionView view;
    private SortKey sortKey = SortKey.Id;
    private bool sortAscending = true;

    // Search and filters. They apply to every list in the window.
    private string search = string.Empty;
    private Show show = Show.All;
    /// <summary>The sources kept. Empty: all of them.</summary>
    private readonly HashSet<SourceType> sources = [];
    private Trade trade = Trade.Any;
    /// <summary>The expansions kept, numbered as <see cref="Collectable.Expansion"/>. Empty: all of them.</summary>
    private readonly HashSet<int> expansions = [];
    private string? cardType;
    private int cardStars;
    private bool excludePremium;
    private bool excludeTimeLimited;
    private bool excludeUnknown;

    public MainWindow(Plugin plugin) : base("TrouvailleXIV##Main")
    {
        configuration = plugin.Configuration;
        view = Enum.IsDefined(configuration.View) ? configuration.View : CollectionView.Icons;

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

    private int ExcludeCount => (excludePremium ? 1 : 0) + (excludeTimeLimited ? 1 : 0) + (excludeUnknown ? 1 : 0);

    private bool HasActiveFilters
        => search.Length > 0 || show != Show.All || sources.Count > 0 || expansions.Count > 0 || trade != Trade.Any || cardType != null || cardStars != 0 || ExcludeCount > 0;

    public override void PreDraw() => themeScope = Theme.Push();

    public override void PostDraw()
    {
        themeScope?.Dispose();
        themeScope = null;
    }

    public override void Draw()
    {
        using var content = Theme.PushContent();

        if (!loading.IsCompleted)
        {
            Theme.CenteredHint(Loc.Loading, FontAwesomeIcon.Hourglass);
            return;
        }

        if (loading.IsFaulted)
        {
            Theme.CenteredHint(Loc.LoadingFailed, FontAwesomeIcon.ExclamationTriangle);
            return;
        }

        var catalog = loading.Result;
        RefreshOwned(catalog);
        if (dirty)
            Recompute(catalog);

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

    private bool InScope(Collectable c)
    {
        if (excludePremium && c.Premium)
            return false;
        if (excludeTimeLimited && c.TimeLimited)
            return false;
        if (excludeUnknown && c.SourceType == SourceType.Unknown)
            return false;
        if (search.Length > 0 && !c.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            return false;
        if (sources.Count > 0 && !sources.Contains(c.SourceType))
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

    private void Recompute(CollectableCatalog catalog)
    {
        dirty = false;

        // A kind with no entry at all has no slice: nothing in the window shows it.
        kinds = catalog.KindsPresent;
        kindsWithPatch = catalog.KindsWithPatch;
        kindsWithTradeable = catalog.KindsWithTradeable;
        kindsWithPlaces = catalog.KindsWithPlaces;
        foreach (var kind in kinds)
        {
            var scope = catalog.Of(kind).Where(InScope).ToList();
            var slice = new Slice
            {
                Total = scope.Count,
                Owned = scope.Count(c => c.Owned),
                Unlocked = kind == CollectionKind.Duties ? scope.Count(c => c.DutyUnlocked) : 0,
                Visible = show == Show.All ? scope : scope.Where(c => c.Owned == (show == Show.Owned)).ToList(),
            };
            slices[kind] = slice;
        }

        SortSelected();
        GroupSelected();
    }

    private void SortSelected()
    {
        if (selected is not { } kind || view != CollectionView.Table)
            return;

        Comparison<Collectable> compare = sortKey switch
        {
            SortKey.Id => (a, b) => a.Id.CompareTo(b.Id),
            SortKey.Owned => (a, b) => OwnedRank(b).CompareTo(OwnedRank(a)),
            SortKey.CardType => (a, b) => Loc.Comparer.Compare(a.CardType, b.CardType),
            SortKey.CardStars => (a, b) => a.CardStars.CompareTo(b.CardStars),
            SortKey.LogEntry => (a, b) => a.Id.CompareTo(b.Id), // ids follow the logs, then their entries
            SortKey.Patch => (a, b) => (a.Patch ?? a.ExpansionWithoutPatch).CompareTo(b.Patch ?? b.ExpansionWithoutPatch),
            SortKey.Source => (a, b) => Loc.Comparer.Compare(Loc.Source(a.SourceType), Loc.Source(b.SourceType)),
            SortKey.Tradeable => (a, b) => b.Tradeable.CompareTo(a.Tradeable),
            SortKey.Where => (a, b) => Loc.Comparer.Compare(a.SourceText, b.SourceText),
            SortKey.DutyLoot => (a, b) => a.DutyLoot.Count.CompareTo(b.DutyLoot.Count),
            SortKey.Location => (a, b) => Loc.Comparer.Compare(PlaceSortText(a), PlaceSortText(b)),
            SortKey.Progress => (a, b) => ProgressFraction(a).CompareTo(ProgressFraction(b)),
            _ => (a, b) => Loc.Comparer.Compare(a.Name, b.Name),
        };

        var list = slices[kind].Visible;
        var sorted = sortAscending ? list.OrderBy(c => c, Comparer<Collectable>.Create(compare)) : list.OrderByDescending(c => c, Comparer<Collectable>.Create(compare));
        slices[kind].Visible = sorted.ToList();
    }

    /// <summary>Owned first, then, for duties, unlocked before locked.</summary>
    private static int OwnedRank(Collectable c) => c.Owned ? 2 : c.DutyUnlocked ? 1 : 0;

    /// <summary>Groups the selected collection by source for the "By source" view, the largest source first.</summary>
    private void GroupSelected()
    {
        sourceGroups.Clear();
        if (selected is not { } kind || view != CollectionView.BySource)
            return;

        var groups = new List<SourceGroup>();
        var byType = new Dictionary<SourceType, SourceGroup>();
        foreach (var item in slices[kind].Visible)
        {
            if (!byType.TryGetValue(item.SourceType, out var group))
            {
                group = new SourceGroup { Type = item.SourceType };
                byType[item.SourceType] = group;
                groups.Add(group);
            }

            group.Items.Add(item);
            if (item.Owned)
                group.Owned++;
        }

        sourceGroups.AddRange(groups.OrderByDescending(g => g.Items.Count));
    }

    private void ResetFilters()
    {
        search = string.Empty;
        show = Show.All;
        sources.Clear();
        expansions.Clear();
        trade = Trade.Any;
        cardType = null;
        cardStars = 0;
        excludePremium = false;
        excludeTimeLimited = false;
        excludeUnknown = false;
        dirty = true;
    }

    // ---------------------------------------------------------------- top bar

    private void DrawTopBar(CollectableCatalog catalog)
    {
        var spacing = ImGui.GetStyle().ItemSpacing.X;

        // The room of the reset button is kept free, so the search box does not move when it shows up.
        var resetWidth = ImGui.CalcTextSize(Loc.Reset).X + (ImGui.GetStyle().FramePadding.X * 2);
        ImGui.SetNextItemWidth(Math.Max(120 * Scale, ImGui.GetContentRegionAvail().X - resetWidth - spacing));
        if (ImGui.InputTextWithHint("##search", Loc.SearchHint, ref search, 100))
            dirty = true;

        if (HasActiveFilters)
        {
            ImGui.SameLine();
            if (Theme.GhostButton($"{Loc.Reset}###reset"))
                ResetFilters();
        }

        // Second line: the filters, as pills lit once they filter something. Each one is as wide
        // as its text, and goes to the next line when the window is too narrow for it. Their entries
        // carry a mark: round where one is picked, square where several are.
        showLabels ??= Enum.GetValues<Show>().Select(ShowLabel).ToArray();
        var showIndex = (int)show;
        if (Theme.Segmented("##show", ref showIndex, showLabels))
        {
            show = (Show)showIndex;
            dirty = true;
        }

        var sourceText = sources.Count switch
        {
            0 => Loc.AllSources,
            1 => Loc.Source(sources.First()),
            _ => Loc.SourceCount(sources.Count),
        };
        NextFilter(Theme.FilterComboWidth(sourceText));
        if (Theme.BeginFilterCombo("##source", sourceText, sources.Count > 0))
        {
            DrawFilterOptions(sources, catalog.SourceTypesPresent, Loc.AllSources, Loc.Source);
            ImGui.EndCombo();
        }

        var expansionText = expansions.Count switch
        {
            0 => Loc.AllExpansions,
            1 => Loc.Expansion(expansions.First()),
            _ => Loc.ExpansionCount(expansions.Count),
        };
        NextFilter(Theme.FilterComboWidth(expansionText));
        if (Theme.BeginFilterCombo("##expansion", expansionText, expansions.Count > 0))
        {
            DrawFilterOptions(expansions, catalog.ExpansionsPresent, Loc.AllExpansions, Loc.Expansion);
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

        var excludeText = ExcludeCount > 0 ? Loc.ExcludeCount(ExcludeCount) : Loc.Exclude;
        NextFilter(Theme.FilterComboWidth(excludeText));
        if (Theme.BeginFilterCombo("##exclude", excludeText, ExcludeCount > 0))
        {
            ExcludeOption(Loc.ExcludePremium, ref excludePremium);
            ExcludeOption(Loc.ExcludeTimeLimited, ref excludeTimeLimited);
            ExcludeOption(Loc.ExcludeUnknownSource, ref excludeUnknown);
            ImGui.EndCombo();
        }

        if (!Plugin.ClientState.IsLoggedIn)
        {
            NextFilter(ImGui.CalcTextSize(Loc.LogInHint).X);
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Warn, Loc.LogInHint);
        }
    }

    /// <summary>
    /// The entries of a filter that takes several values. A click keeps one value, as a radio button. With
    /// Ctrl held the entries turn into check boxes: a click adds or removes one, and the list stays open.
    /// </summary>
    private void DrawFilterOptions<T>(HashSet<T> kept, IReadOnlyList<T> options, string allLabel, Func<T, string> label)
    {
        var adding = ImGui.GetIO().KeyCtrl;
        var boxes = adding || kept.Count > 1;
        if (Theme.FilterOption(allLabel, kept.Count == 0, boxes, false) && kept.Count > 0)
        {
            kept.Clear();
            dirty = true;
        }

        for (var i = 0; i < options.Count; i++)
        {
            var option = options[i];
            ImGui.PushID(i);
            var clicked = Theme.FilterOption(label(option), kept.Contains(option), boxes, adding);
            ImGui.PopID();
            if (!clicked)
                continue;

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

        ImGui.Separator();
        ImGui.TextColored(Theme.TextFaint, Loc.MultiSelectHint);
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

    private static string PatchLabel(decimal? patch) => patch?.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>The Patch cell: "6.4", "3.x" when only the expansion is known, empty when nothing is.</summary>
    private static string PatchCell(Collectable item)
        => item.Patch != null ? PatchLabel(item.Patch) : item.ExpansionWithoutPatch != 0 ? $"{item.ExpansionWithoutPatch}.x" : string.Empty;

    // ---------------------------------------------------------------- sidebar

    // Metrics of a sidebar line, shared by its drawing and by the width of the sidebar.
    private static float SidebarPad => 6 * Scale;

    private static float SidebarBarHeight => 3 * Scale;

    private static float SidebarLineHeight => ImGui.GetTextLineHeight() + (3 * Scale) + SidebarBarHeight + (SidebarPad * 2);

    /// <summary>The sidebar's lines: the overview (no kind), then one per collection.</summary>
    private List<(CollectionKind? Kind, string Label, string Count)> SidebarEntries()
    {
        var owned = slices.Values.Sum(s => s.Owned);
        var total = slices.Values.Sum(s => s.Total);
        var entries = new List<(CollectionKind? Kind, string Label, string Count)> { (null, Loc.Overview, $"{Percent(owned, total)}%") };

        foreach (var kind in kinds)
        {
            var slice = slices[kind];
            var count = show switch
            {
                Show.Owned => Loc.CountOwned(slice.Visible.Count),
                Show.Missing => Loc.CountMissing(slice.Visible.Count),
                _ => $"{slice.Owned}/{slice.Total}",
            };
            entries.Add((kind, Loc.Collection(kind), count));
        }

        return entries;
    }

    /// <summary>Wide enough for the icon, the longest name and its count side by side, whatever the language.</summary>
    private static float SidebarWidth(List<(CollectionKind? Kind, string Label, string Count)> entries)
    {
        var icon = SidebarLineHeight - (SidebarPad * 2);
        var text = entries.Max(e => ImGui.CalcTextSize(e.Label).X + ImGui.CalcTextSize(e.Count).X);
        var line = (SidebarPad * 3) + icon + text + (14 * Scale);
        return Math.Max(230 * Scale, line + (Theme.Px(6) * 2) + ImGui.GetStyle().ScrollbarSize);
    }

    private void DrawSidebar(List<(CollectionKind? Kind, string Label, string Count)> entries)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Theme.Px(8, 2));
        foreach (var (kind, label, count) in entries)
        {
            var owned = kind is { } k ? slices[k].Owned : slices.Values.Sum(s => s.Owned);
            var total = kind is { } t ? slices[t].Total : slices.Values.Sum(s => s.Total);
            var dimmed = kind is { } d && slices[d].Visible.Count == 0;
            var icon = kind is { } i ? KindIcon(i) : OverviewIcon;
            if (SidebarEntry(icon, label, count, kind?.ToString() ?? "overview", Fraction(owned, total), selected == kind, dimmed))
                Select(kind);

            // The overview stands apart from the collections.
            if (kind == null)
                Theme.Rule();
        }

        ImGui.PopStyleVar();
    }

    private void Select(CollectionKind? kind)
    {
        selected = kind;
        dirty = true;
        GroupSelected(); // the lists are drawn once more before the next Recompute
    }

    private static bool SidebarEntry(uint icon, string label, string count, string id, float fraction, bool active, bool dimmed)
    {
        var pad = SidebarPad;
        var barHeight = SidebarBarHeight;
        var size = new Vector2(ImGui.GetContentRegionAvail().X, SidebarLineHeight);
        var pos = ImGui.GetCursorScreenPos();
        var iconSize = size.Y - (pad * 2);
        var left = pos.X + (pad * 2) + iconSize;
        var right = pos.X + size.X - pad;

        if (dimmed)
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * 0.4f);

        var clicked = ImGui.InvisibleButton($"##nav{id}", size);
        var hovered = ImGui.IsItemHovered();

        var draw = ImGui.GetWindowDrawList();
        if (active)
        {
            // The selected line: a tinted background and a bar of the accent color on its left edge.
            draw.AddRectFilled(pos, pos + size, Theme.U32(Theme.Secondary, 0.14f), Theme.Px(6));
            draw.AddRectFilled(new Vector2(pos.X, pos.Y + pad), new Vector2(pos.X + Theme.Px(3), pos.Y + size.Y - pad), Theme.U32(Theme.Accent), Theme.Px(2));
        }
        else if (hovered)
        {
            draw.AddRectFilled(pos, pos + size, Theme.U32(Theme.SurfaceHover, 0.7f), Theme.Px(6));
        }

        if (GameIcon(icon) is { } texture)
            draw.AddImage(texture, new Vector2(pos.X + pad, pos.Y + pad), new Vector2(pos.X + pad + iconSize, pos.Y + pad + iconSize), Vector2.Zero, Vector2.One, Theme.U32(Vector4.One));

        var textY = MathF.Round(pos.Y + pad - Scale);
        var countSize = ImGui.CalcTextSize(count);
        draw.AddText(new Vector2(MathF.Round(left), textY), Theme.U32(active ? Theme.AccentBright : Theme.Text), label);
        draw.AddText(new Vector2(MathF.Round(right - countSize.X), textY), Theme.U32(Theme.TextMuted), count);

        var barMin = new Vector2(left, pos.Y + size.Y - pad - barHeight);
        Theme.DrawBar(draw, barMin, new Vector2(right, barMin.Y + barHeight), fraction, Theme.ProgressColor(fraction));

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
        var barHeight = 5 * Scale;
        var line = ImGui.GetTextLineHeight();
        var tileHeight = (pad * 2) + (line * 2) + barHeight + (gap * 2);
        var tileIcon = tileHeight - (pad * 2);

        // A tile must hold its icon, then the longest collection name and its percentage on one line.
        var widestName = kinds.Count == 0 ? 0f : kinds.Max(kind => ImGui.CalcTextSize(Loc.Collection(kind)).X);
        var minTileWidth = Math.Max(250 * Scale, tileIcon + widestName + ImGui.CalcTextSize("100%").X + (pad * 3) + (spacing * 2));
        var columns = Math.Max(1, (int)((available + spacing) / (minTileWidth + spacing)));
        var tileSize = new Vector2(MathF.Floor((available - (spacing * (columns - 1))) / columns), tileHeight);

        var index = 0;
        foreach (var kind in kinds)
        {
            var slice = slices[kind];
            if (index++ % columns != 0)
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
    }

    /// <summary>A collection on the overview: icon, name, percentage, progress bar and counts, on a card.</summary>
    private void DrawTile(CollectionKind kind, Slice slice, Vector2 pos, Vector2 size, bool hovered)
    {
        var pad = 10 * Scale;
        var gap = 6 * Scale;
        var barHeight = 5 * Scale;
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
        Theme.DrawBar(draw, new Vector2(left, y), new Vector2(right, y + barHeight), fraction, Theme.ProgressColor(fraction));

        y += MathF.Round(barHeight + gap);
        var status = complete ? Loc.Complete : show == Show.Owned ? Loc.CountOwned(slice.Owned) : Loc.CountMissing(slice.Total - slice.Owned);
        draw.AddText(new Vector2(left, y), Theme.U32(Theme.TextMuted), $"{slice.Owned} / {slice.Total}");
        draw.AddText(new Vector2(MathF.Round(right - ImGui.CalcTextSize(status).X), y), Theme.U32(complete ? Theme.Accent : Theme.TextFaint), status);
    }

    // ---------------------------------------------------------------- one collection

    private void DrawCollection(CollectionKind kind)
    {
        var slice = slices[kind];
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
        Icon(KindIcon(kind), titleHeight, Vector4.One);
        ImGui.SameLine();
        Place(titleHeight);
        using (Theme.PushBigFont())
            ImGui.TextUnformatted(Loc.Collection(kind));

        var collected = Loc.CollectedCount(slice.Owned, slice.Total);
        var badgeHeight = Theme.BadgeSize(collected).Y;
        ImGui.SameLine();
        Place(badgeHeight);
        Theme.Badge(collected, Theme.ProgressColor(fraction));
        if (kind == CollectionKind.Duties)
        {
            ImGui.SameLine();
            Place(badgeHeight);
            Theme.Badge(Loc.DutiesUnlockedCount(slice.Unlocked, slice.Total), Theme.Secondary);
        }

        if (shown != slice.Total)
        {
            ImGui.SameLine();
            Place(badgeHeight);
            Theme.Badge(Loc.CountShown(shown), Theme.Secondary);
        }

        // Right-aligned on the title's line, or on a line of their own when the title leaves no room.
        var buttons = (frame * 3) + (style.ItemSpacing.X * 2);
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
        ImGui.SameLine();
        ImGui.SetCursorPosY(buttonsY);
        if (Theme.IconButton("##viewBySource", FontAwesomeIcon.LayerGroup, Loc.ViewBySource, view == CollectionView.BySource))
            SetView(CollectionView.BySource);

        ImGui.SetCursorPosY(nextY);
        Theme.ProgressBar(fraction, ImGui.GetContentRegionAvail().X, 4 * Scale, Theme.ProgressColor(fraction));

        if (shown == 0)
        {
            Theme.CenteredHint(Loc.NothingMatches, FontAwesomeIcon.Search);
            return;
        }

        switch (view)
        {
            case CollectionView.Icons:
                DrawIcons(slice.Visible);
                break;
            case CollectionView.Table:
                DrawTable(kind, slice.Visible);
                break;
            case CollectionView.BySource:
                DrawBySource();
                break;
        }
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
        GroupSelected(); // the lists are drawn once more before the next Recompute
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

    private void DrawTable(CollectionKind kind, List<Collectable> items)
    {
        var cards = kind == CollectionKind.TripleTriadCards;
        var duties = kind == CollectionKind.Duties;
        var flags = ImGuiTableFlags.Sortable | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.Resizable;
        var huntingLog = kind == CollectionKind.HuntingLog;

        // A column that would be empty on every row of the collection is left out. The hunting log
        // knows its patches, but they are only the two of A Realm Reborn: not worth a column.
        var hasPatch = !huntingLog && kindsWithPatch.Contains(kind);
        var hasTradeable = kindsWithTradeable.Contains(kind);

        // The hunting log always has its Location column, as its last one. The others have it before Where.
        var hasLocation = !huntingLog && kindsWithPlaces.Contains(kind);
        var columns = 5 + (cards ? 2 : 0) + (duties ? 1 : 0) + (huntingLog ? 2 : 0) + (hasPatch ? 1 : 0) + (hasTradeable ? 1 : 0) + (hasLocation ? 1 : 0);

        // One table per collection: they do not have the same columns.
        if (!ImGui.BeginTable($"##items{kind}", columns, flags))
            return;

        var iconSize = 28 * IconScale;
        ImGui.TableSetupScrollFreeze(0, 1);
        // The icon column sorts on the internal number of the entry, the order of the game's own lists: the default sort.
        ImGui.TableSetupColumn("#", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize | ImGuiTableColumnFlags.DefaultSort, iconSize, (uint)SortKey.Id);
        // Only the last column stretches: ImGui then gives a resized column its new width and pushes the ones
        // to its right, the last one taking up the difference. A stretch column further left would make every
        // column after it trade its width with its neighbour instead.
        ImGui.TableSetupColumn($"{Loc.ColumnName}###name", ImGuiTableColumnFlags.WidthFixed, Theme.Px(240), (uint)SortKey.Name);

        // Whether the entry is owned: a check, or for a duty its state, which also tells unlocked from locked.
        ImGui.TableSetupColumn($"{(duties ? Loc.ColumnDutyState : Loc.Owned)}###owned", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Owned);
        if (duties)
        {
            ImGui.TableSetupColumn($"{Loc.ColumnDutyLoot}###dutyLoot", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.DutyLoot);
        }

        if (cards)
        {
            ImGui.TableSetupColumn($"{Loc.ColumnCardType}###cardType", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.CardType);
            ImGui.TableSetupColumn($"{Loc.ColumnRarity}###rarity", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.CardStars);
        }

        if (huntingLog)
            ImGui.TableSetupColumn($"{Loc.ColumnLogEntry}###logEntry", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.LogEntry);

        if (hasPatch)
            ImGui.TableSetupColumn($"{Loc.ColumnPatch}###patch", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Patch);

        ImGui.TableSetupColumn($"{Loc.ColumnSource}###source", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Source);
        if (hasTradeable)
            ImGui.TableSetupColumn($"{Loc.ColumnTradeable}###tradeable", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Tradeable);

        // The hunting log has its progress and its places in columns of their own, which leaves
        // nothing for Where: the places are its last column, the one that stretches.
        if (huntingLog)
        {
            ImGui.TableSetupColumn($"{Loc.Progress}###progress", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Progress);
            ImGui.TableSetupColumn($"{Loc.ColumnLocation}###location", ImGuiTableColumnFlags.WidthStretch, 3f, (uint)SortKey.Location);
        }
        else
        {
            if (hasLocation)
                ImGui.TableSetupColumn($"{Loc.ColumnLocation}###location", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Location);
            ImGui.TableSetupColumn($"{Loc.ColumnWhere}###where", ImGuiTableColumnFlags.WidthStretch, 3f, (uint)SortKey.Where);
        }

        ImGui.TableHeadersRow();

        var specs = ImGui.TableGetSortSpecs();
        if (specs.SpecsDirty && specs.SpecsCount > 0)
        {
            sortKey = (SortKey)specs.Specs.ColumnUserID;
            sortAscending = specs.Specs.SortDirection != ImGuiSortDirection.Descending;
            specs.SpecsDirty = false;
            dirty = true; // re-sorted on the next frame
        }

        // A row is as tall as its icon, or as the source where that takes two lines (the places).
        // Everything in it is centred on that height.
        var detailHeight = SourceDetailHeight(kind);
        var content = Math.Max(iconSize, detailHeight);
        var iconOffset = (content - iconSize) / 2;
        var textOffset = Math.Max(0f, (content - ImGui.GetTextLineHeight()) / 2);
        var badgeOffset = Math.Max(0f, (content - Theme.BadgeSize(string.Empty).Y) / 2);

        // Every row of a collection is as tall as the others: enough to know which one is under the mouse.
        var cellPadding = ImGui.GetStyle().CellPadding.Y;
        var rowHeight = content + (cellPadding * 2);
        var mouseY = ImGui.IsWindowHovered() ? ImGui.GetMousePos().Y : float.MinValue;

        // The header stays in place over the rows that scroll under it: the mouse is on it, not on them.
        if (mouseY < ImGui.GetWindowPos().Y + ImGui.GetTextLineHeight() + (cellPadding * 2))
            mouseY = float.MinValue;

        // Only the rows on screen are drawn. The clipper measures the first row and takes the others to be as tall.
        var clipper = ImGui.ImGuiListClipper();
        clipper.Begin(items.Count);
        while (clipper.Step())
        {
            for (var index = clipper.DisplayStart; index < clipper.DisplayEnd; index++)
            {
                var item = items[index];
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                var rowTop = ImGui.GetCursorScreenPos().Y - cellPadding;
                if (mouseY >= rowTop && mouseY < rowTop + rowHeight)
                {
                    ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, Theme.U32(Theme.Secondary, 0.12f));
                    ContextMenuOnRightClick(item);
                }

                CentredOnIcon(iconOffset);
                Icon(item, iconSize, dimIfMissing: true);
                if (ImGui.IsItemHovered())
                    Tooltip(item);

                ImGui.TableNextColumn();
                CentredOnIcon(textOffset);
                ImGui.TextUnformatted(item.Name);

                ImGui.TableNextColumn();
                if (duties)
                {
                    // The state of the duty, then what it holds: "owned / total".
                    CentredOnIcon(badgeOffset);
                    DutyStateBadge(item);
                    ImGui.TableNextColumn();
                    CentredOnIcon(textOffset);
                    if (item.DutyLoot.Count > 0)
                    {
                        var lootOwned = item.DutyLoot.Count(c => c.Owned);
                        ImGui.TextColored(lootOwned == item.DutyLoot.Count ? Theme.Good : Theme.TextMuted, $"{lootOwned} / {item.DutyLoot.Count}");
                    }
                }
                else if (item.Owned)
                {
                    CentredOnIcon(textOffset);
                    Theme.Icon(FontAwesomeIcon.Check, Theme.Good);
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

                if (hasPatch)
                {
                    ImGui.TableNextColumn();
                    CentredOnIcon(textOffset);
                    ImGui.TextUnformatted(PatchCell(item));
                }

                ImGui.TableNextColumn();
                CentredOnIcon(badgeOffset);
                Theme.Badge(Loc.Source(item.SourceType), Theme.SourceColor(item.SourceType));
                if (item.TimeLimited)
                {
                    ImGui.SameLine(0, 4 * Scale);
                    Theme.Badge(Loc.TimeLimited, Theme.Warn);
                }

                if (hasTradeable)
                {
                    ImGui.TableNextColumn();
                    CentredOnIcon(textOffset);
                    if (item.Tradeable)
                        Theme.Icon(FontAwesomeIcon.Check, Theme.TextMuted);
                }

                if (huntingLog)
                {
                    ImGui.TableNextColumn();
                    if (item.Progress != null)
                    {
                        CentredOnIcon(textOffset);
                        DrawProgress(item);
                    }

                    ImGui.TableNextColumn();
                    if (item.Places.Count > 0)
                    {
                        CentredOnIcon(MathF.Round((content - PlacesHeight(item, interactive: true)) / 2));
                        DrawPlaces(item, interactive: true);
                    }

                    continue;
                }

                if (hasLocation)
                {
                    ImGui.TableNextColumn();
                    if (item.Places.Count > 0)
                    {
                        CentredOnIcon(MathF.Round((content - PlacesHeight(item, interactive: true)) / 2));
                        DrawPlaces(item, interactive: true);
                    }
                }

                // The places have their own column: only the text of the source is left here.
                ImGui.TableNextColumn();
                CentredOnIcon(textOffset);
                DrawSourceText(item, interactive: true);
            }
        }

        clipper.End();
        clipper.Destroy();
        ImGui.EndTable();
    }

    private void DrawBySource()
    {
        if (!ImGui.BeginChild("##bysource", Vector2.Zero))
        {
            ImGui.EndChild();
            return;
        }

        // A row is as tall as its icon, or as the source where that takes two lines (the places).
        var iconSize = 28 * IconScale;
        var content = Math.Max(iconSize, selected is { } kind ? SourceDetailHeight(kind) : 0f);
        var textOffset = (content - ImGui.GetTextLineHeight()) / 2;
        var spacing = ImGui.GetStyle().ItemSpacing.Y;
        var headerHeight = ImGui.GetFrameHeight() + spacing;
        var rowHeight = content + spacing;
        var groupGap = (4 * Scale) + spacing;

        // The mouse, in the coordinates the rows are placed in: a right click anywhere on a row opens its menu.
        var mouseY = ImGui.IsWindowHovered() ? ImGui.GetMousePos().Y - ImGui.GetWindowPos().Y + ImGui.GetScrollY() : float.MinValue;

        // Only the rows on screen are drawn. Every row is as tall as the others, so the place of
        // each header and each row follows from the groups before it, folded or not.
        var origin = ImGui.GetCursorPos();
        var top = ImGui.GetScrollY() - origin.Y;
        var bottom = top + ImGui.GetWindowHeight();
        var y = 0f;
        foreach (var group in sourceGroups)
        {
            ImGui.SetCursorPos(new Vector2(origin.X, origin.Y + y));
            var open = SourceHeader(group.Type, group.Owned, group.Items.Count);
            y += headerHeight;
            if (!open)
                continue;

            var first = Math.Max(0, (int)((top - y) / rowHeight));
            var last = Math.Min(group.Items.Count, (int)((bottom - y) / rowHeight) + 1);
            for (var index = first; index < last; index++)
            {
                var item = group.Items[index];
                // Each part is placed from the top of the row, centred on its height.
                var rowTop = origin.Y + y + (index * rowHeight);
                if (mouseY >= rowTop && mouseY < rowTop + rowHeight)
                    ContextMenuOnRightClick(item);

                ImGui.SetCursorPos(new Vector2(origin.X, rowTop + ((content - iconSize) / 2)));
                Icon(item, iconSize, dimIfMissing: true);
                if (ImGui.IsItemHovered())
                    Tooltip(item);
                ImGui.SameLine();
                ImGui.SetCursorPosY(rowTop + textOffset);
                ImGui.TextUnformatted(item.Name);
                if (item.LogEntry.Length > 0)
                {
                    ImGui.SameLine();
                    ImGui.SetCursorPosY(rowTop + textOffset);
                    ImGui.TextColored(Theme.TextFaint, item.LogEntry);
                }

                // On the right: the detail of the source.
                var detailWidth = SourceDetailWidth(item, interactive: true);
                if (detailWidth > 0)
                {
                    ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - detailWidth);
                    ImGui.SetCursorPosY(rowTop + ((content - SourceDetailHeight(item)) / 2));
                    DrawSourceDetail(item, interactive: true);
                }
            }

            y += (group.Items.Count * rowHeight) + groupGap;
        }

        ImGui.SetCursorPos(new Vector2(origin.X, origin.Y + y));
        ImGui.Dummy(Vector2.One);
        ImGui.EndChild();
    }

    /// <summary>
    /// The header of a source in the "By source" view: its name, its counts and its progress.
    /// A click folds or unfolds it. Returns true when its items are to be shown.
    /// </summary>
    private bool SourceHeader(SourceType type, int owned, int total)
    {
        var size = new Vector2(ImGui.GetContentRegionAvail().X, ImGui.GetFrameHeight());
        var pos = ImGui.GetCursorScreenPos();
        if (ImGui.InvisibleButton($"##source{type}", size) && !collapsedSources.Remove(type))
            collapsedSources.Add(type);

        var open = !collapsedSources.Contains(type);
        var draw = ImGui.GetWindowDrawList();
        if (ImGui.IsItemHovered())
            draw.AddRectFilled(pos, pos + size, Theme.U32(Theme.SurfaceHover, 0.6f), Theme.Px(6));

        var fraction = Fraction(owned, total);
        var textY = MathF.Round(pos.Y + ((size.Y - ImGui.GetTextLineHeight()) / 2));
        var x = MathF.Round(pos.X + (6 * Scale));
        Theme.DrawIcon(draw, new Vector2(x, textY), open ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight, Theme.TextMuted);

        x += MathF.Round(20 * Scale);
        var label = Loc.Source(type).ToUpperInvariant();
        draw.AddText(new Vector2(x, textY), Theme.U32(Theme.Lighten(Theme.SourceColor(type), 0.15f)), label);

        x += MathF.Round(ImGui.CalcTextSize(label).X + (10 * Scale));
        var count = $"{owned}/{total}";
        draw.AddText(new Vector2(x, textY), Theme.U32(Theme.TextMuted), count);
        x += ImGui.CalcTextSize(count).X + (12 * Scale);

        // On the right: the percentage, and a bar before it when the line has room for one.
        var right = pos.X + size.X - (6 * Scale);
        var percent = $"{Percent(owned, total)}%";
        draw.AddText(new Vector2(MathF.Round(right - ImGui.CalcTextSize(percent).X), textY), Theme.U32(Theme.TextMuted), percent);

        var barMax = right - ImGui.CalcTextSize("100%").X - (8 * Scale);
        var barMin = barMax - (120 * Scale);
        if (barMin > x)
        {
            var middle = MathF.Round(pos.Y + (size.Y / 2));
            Theme.DrawBar(draw, new Vector2(barMin, middle - (2 * Scale)), new Vector2(barMax, middle + (2 * Scale)), fraction, Theme.ProgressColor(fraction));
        }

        draw.AddLine(new Vector2(pos.X, pos.Y + size.Y), new Vector2(pos.X + size.X, pos.Y + size.Y), Theme.U32(Theme.LineSoft));
        return open;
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

    /// <summary>Locked, unlocked or completed: the three states of a duty.</summary>
    private static void DutyStateBadge(Collectable duty)
    {
        if (duty.Owned)
            Theme.Badge(Loc.DutyCompleted, Theme.Good);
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

    private const uint AetheryteIcon = 60453;

    private static float DetailGap => 4 * Scale;

    /// <summary>The aetheryte a click teleports to, drawn before a place: half as high again as a line of text.</summary>
    private static float PlaceIconSize => MathF.Round(ImGui.GetTextLineHeight() * 1.5f);

    /// <summary>The room between two places drawn side by side.</summary>
    private static float PlaceGap => ImGui.GetStyle().ItemSpacing.X * 2;

    /// <summary>What the Location column sorts on: the first place, its zone then the place inside it.</summary>
    private static string PlaceSortText(Collectable item)
        => item.Places.Count > 0 ? $"{item.Places[0].Name}\n{item.Places[0].Detail}" : string.Empty;

    private static bool HasTeleport(Place place, bool interactive) => interactive && place.AetheryteId != 0;

    private static float PlaceTextHeight(Place place)
        => ImGui.GetTextLineHeight() * (place.Detail.Length > 0 ? 2 : 1);

    private static float PlaceHeight(Place place, bool interactive)
        => Math.Max(PlaceTextHeight(place), HasTeleport(place, interactive) ? PlaceIconSize : 0f);

    private static float PlaceWidth(Place place, bool interactive)
    {
        var width = ImGui.CalcTextSize(place.Name).X;
        if (place.Detail.Length > 0)
            width = Math.Max(width, ImGui.CalcTextSize(place.Detail).X);
        return width + (HasTeleport(place, interactive) ? PlaceIconSize + DetailGap : 0f);
    }

    /// <summary>The height <see cref="DrawPlaces"/> takes: that of its tallest place, text or aetheryte.</summary>
    private static float PlacesHeight(Collectable item, bool interactive)
        => item.Places.Count > 0 ? item.Places.Max(place => PlaceHeight(place, interactive)) : 0f;

    private static float PlacesWidth(Collectable item, bool interactive)
        => item.Places.Sum(place => PlaceWidth(place, interactive)) + (Math.Max(0, item.Places.Count - 1) * PlaceGap);

    /// <summary>The room <see cref="DrawSourceDetail"/> takes, 0 when it has nothing to show.</summary>
    private static float SourceDetailWidth(Collectable item, bool interactive)
    {
        var width = item.Progress != null ? ProgressWidth(item) : 0f;
        var text = SourceTextWidth(item, interactive);
        if (text > 0)
            width += text + (width > 0 ? ImGui.GetStyle().ItemSpacing.X : 0f);
        if (item.Places.Count > 0)
            width += PlacesWidth(item, interactive) + (width > 0 ? PlaceGap : 0f);
        return width;
    }

    /// <summary>The room <see cref="DrawSourceText"/> takes, 0 when the source has no text.</summary>
    private static float SourceTextWidth(Collectable item, bool interactive)
        => item.Price != null ? PricedDetailWidth(item, interactive)
            : item.SourceDetail.Length > 0 ? ImGui.CalcTextSize(item.SourceDetail).X : 0f;

    /// <summary>The text of a source, on one line: its detail, and its price when it has one.</summary>
    private static void DrawSourceText(Collectable item, bool interactive)
    {
        if (item.Price != null)
            DrawPricedDetail(item, interactive);
        else if (item.SourceDetail.Length > 0)
            ImGui.TextColored(Theme.TextMuted, item.SourceDetail);
    }

    /// <summary>The height <see cref="DrawSourceDetail"/> takes: one line of text, more for places (see <see cref="PlacesHeight"/>).</summary>
    private static float SourceDetailHeight(Collectable item, bool interactive = true)
        => item.Places.Count > 0 ? PlacesHeight(item, interactive) : ImGui.GetTextLineHeight();

    /// <summary>
    /// The tallest source of a collection: the lists draw only the rows on screen, which have to
    /// be as tall as each other. Two lines where entries have places, one elsewhere.
    /// </summary>
    private float SourceDetailHeight(CollectionKind kind)
        => ImGui.GetTextLineHeight() * (kindsWithPlaces.Contains(kind) ? 2 : 1);

    /// <summary>
    /// Where an item comes from, side by side: its progress when it is earned little by little,
    /// the text of the source, then its places (see <see cref="DrawPlaces"/>).
    /// </summary>
    private static void DrawSourceDetail(Collectable item, bool interactive)
    {
        // The progress and the text are one line each, in the middle of places that are taller.
        var top = ImGui.GetCursorPosY();
        var lineTop = top + MathF.Round((SourceDetailHeight(item, interactive) - ImGui.GetTextLineHeight()) / 2);
        var drawn = false;
        if (item.Progress != null)
        {
            ImGui.SetCursorPosY(lineTop);
            DrawProgress(item);
            drawn = true;
        }

        if (SourceTextWidth(item, interactive) > 0)
        {
            if (drawn)
                ImGui.SameLine(0, ImGui.GetStyle().ItemSpacing.X);
            ImGui.SetCursorPosY(lineTop);
            DrawSourceText(item, interactive);
            drawn = true;
        }

        if (item.Places.Count > 0)
        {
            if (drawn)
                ImGui.SameLine(0, PlaceGap);
            ImGui.SetCursorPosY(top);
            DrawPlaces(item, interactive);
        }
    }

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
            ImGui.SetTooltip(item.Price.Currency);

        if (after.Length > 0)
        {
            ImGui.SameLine(0, DetailGap);
            ImGui.TextColored(Theme.TextMuted, after);
        }
    }

    /// <summary>
    /// The places of an item, side by side so that the row stays as high as the others. Each is
    /// the aetheryte closest to it, which a click teleports to, then the zone with the place
    /// inside it on a second line, all centred on the tallest. The aetherytes are left out where
    /// they cannot be clicked.
    /// </summary>
    private static void DrawPlaces(Collectable item, bool interactive)
    {
        var top = ImGui.GetCursorPosY();
        var height = PlacesHeight(item, interactive);
        for (var index = 0; index < item.Places.Count; index++)
        {
            var place = item.Places[index];
            if (index > 0)
                ImGui.SameLine(0, PlaceGap);

            if (HasTeleport(place, interactive))
            {
                ImGui.SetCursorPosY(top + MathF.Round((height - PlaceIconSize) / 2));
                TeleportButton(place, $"teleport{item.Kind}{item.Id}.{index}");
                ImGui.SameLine(0, DetailGap);
            }

            ImGui.SetCursorPosY(top + MathF.Round((height - PlaceTextHeight(place)) / 2));
            DrawPlaceText(place);
        }
    }

    /// <summary>The zone of a place, then the place inside it on a second line.</summary>
    private static void DrawPlaceText(Place place)
    {
        // Two lines with nothing between them, so the pair is exactly two lines of text high.
        ImGui.BeginGroup();
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        ImGui.TextColored(Theme.TextMuted, place.Name);
        if (place.Detail.Length > 0)
            ImGui.TextColored(Theme.TextFaint, place.Detail);
        ImGui.PopStyleVar();
        ImGui.EndGroup();
    }

    /// <summary>The aetheryte symbol of the map: a click teleports to the aetheryte of the place.</summary>
    private static void TeleportButton(Place place, string id)
    {
        var size = new Vector2(PlaceIconSize);
        var pos = ImGui.GetCursorScreenPos();
        ImGui.PushID(id);
        var clicked = ImGui.InvisibleButton("##teleport", size);
        ImGui.PopID();

        var hovered = ImGui.IsItemHovered();
        if (GameIcon(AetheryteIcon) is { } texture)
            ImGui.GetWindowDrawList().AddImage(texture, pos, pos + size, Vector2.Zero, Vector2.One, Theme.U32(Vector4.One, hovered ? 1f : 0.75f));

        if (hovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip(Loc.TeleportTo(place.AetheryteName));
        }

        if (clicked)
            Teleport(place);
    }

    private static void Teleport(Place place)
    {
        if (!Teleporter.TryTeleport(place.AetheryteId))
            Plugin.Notifications.AddNotification(new Notification { Content = Loc.TeleporterNeeded, Type = NotificationType.Warning });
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
    /// The menu a right click on an item opens: what can be done with it. Drawn once, by the
    /// window: the lists draw only the rows on screen, and the menu outlives a scroll.
    /// </summary>
    private void DrawContextMenu()
    {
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

        // Only what an item unlocks can be linked: the game links items, not mounts or emotes.
        if (item.ItemId != 0 && ImGui.MenuItem(Loc.LinkInChat))
            Plugin.ChatGui.Print(SeString.CreateItemLink(item.ItemId, false));

        // The places grouped by aetheryte, several often sharing theirs: the teleport, then the
        // NPCs reached from it. Those without an aetheryte come last, in a group of their own.
        var groups = item.Places
            .Select((place, index) => (Place: place, Index: index))
            .Where(entry => entry.Place.AetheryteId != 0 || entry.Place.Spot is not null)
            .GroupBy(entry => entry.Place.AetheryteId)
            .OrderBy(group => group.Key == 0);
        foreach (var group in groups)
        {
            ImGui.Separator();

            if (group.Key != 0 && ImGui.MenuItem($"{Loc.TeleportTo(group.First().Place.AetheryteName)}###teleport{group.Key}"))
                Teleport(group.First().Place);

            // One entry per NPC: the flag of the map goes where it stands, and the map opens on it.
            foreach (var (place, index) in group)
            {
                if (place.Spot is not { } spot)
                    continue;

                // The zone tells apart NPCs of the same name: "Mist - Housing Merchant (11.4, 11.3)".
                var label = place.Detail.Length > 0 ? $"{place.Name} - {place.Detail}" : place.Name;
                if (ImGui.MenuItem($"{Loc.ShowOnMap(label)}###map{index}"))
                    Plugin.GameGui.OpenMapWithMapLink(new MapLinkPayload(spot.TerritoryId, spot.MapId, spot.X, spot.Y));
            }
        }

        ImGui.EndPopup();
    }

    private static float ProgressBarWidth => 56 * Scale;

    private static float ProgressGap => 6 * Scale;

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

    private static float ProgressWidth(Collectable item)
        => ProgressBarWidth + ProgressGap + ImGui.CalcTextSize(ProgressOf(item).Label).X;

    /// <summary>A small bar followed by its figures, on one line of text.</summary>
    private static void DrawProgress(Collectable item)
    {
        var (done, label) = ProgressOf(item);
        var fraction = Fraction(done, item.ProgressGoal);
        var pos = ImGui.GetCursorScreenPos();
        var line = ImGui.GetTextLineHeight();
        var height = 6 * Scale;
        var top = MathF.Round(pos.Y + ((line - height) / 2));
        var draw = ImGui.GetWindowDrawList();
        Theme.DrawBar(draw, new Vector2(pos.X, top), new Vector2(pos.X + ProgressBarWidth, top + height), fraction, Theme.ProgressColor(fraction));
        draw.AddText(new Vector2(MathF.Round(pos.X + ProgressBarWidth + ProgressGap), pos.Y), Theme.U32(Theme.TextMuted), label);
        ImGui.Dummy(new Vector2(ProgressBarWidth + ProgressGap + ImGui.CalcTextSize(label).X, line));
    }

    /// <summary>Moves the text about to be drawn down, so it sits in the middle of the icon of its row.</summary>
    private static void CentredOnIcon(float offset) => ImGui.SetCursorPosY(ImGui.GetCursorPosY() + offset);

    /// <summary>How wide the description runs in the tooltip before it wraps, before scaling.</summary>
    private const float TooltipTextWidth = 340;

    /// <summary>How tall the large picture may be in the tooltip, before scaling.</summary>
    private const float TooltipImageHeight = 256;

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
        else
            Theme.Badge(item.Owned ? Loc.Owned : Loc.NotOwned, item.Owned ? Theme.Good : Theme.Bad);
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

        ImGui.Separator();

        TooltipSource(item);

        // The other attributes, as badges side by side.
        var first = true;
        void Attribute(string label, Vector4 color)
        {
            if (!first)
                ImGui.SameLine(0, 4 * Scale);
            first = false;
            Theme.Badge(label, color);
        }

        if (item.Patch != null)
            Attribute(Loc.PatchNumber(PatchLabel(item.Patch)), Theme.Secondary);
        else if (item.Expansion != 0)
            Attribute(Loc.Expansion(item.Expansion), Theme.Secondary);
        if (item.CardStars > 0)
            Attribute($"{item.CardType}, {Loc.Stars(item.CardStars)}", Theme.TextMuted);
        if (item.LogEntry.Length > 0)
            Attribute(item.LogEntry, Theme.TextMuted);
        if (item.Tradeable)
            Attribute(Loc.Tradeable, Theme.Good);
        if (item.TimeLimited)
            Attribute(Loc.TimeLimited, Theme.Warn);
        if (item.Unobtainable)
            Attribute(Loc.NoLongerObtainable, Theme.Bad);

        if (item.DutyLoot.Count > 0)
            DutyLootList(item.DutyLoot);

        if (item.ImageId != 0)
            TooltipImage(item.ImageId);

        ImGui.EndTooltip();
    }

    /// <summary>
    /// In the tooltip: where the item comes from, its progress, the text of the source and its
    /// places. Each goes next to the one before while the line is no wider than the description,
    /// and under it otherwise: the table puts them all on one line, which a tooltip has no room for.
    /// </summary>
    private static void TooltipSource(Collectable item)
    {
        var right = ImGui.GetCursorPosX() + (TooltipTextWidth * Scale);
        Theme.Badge(Loc.Source(item.SourceType), Theme.SourceColor(item.SourceType));

        void Flow(float width, float gap)
        {
            ImGui.SameLine(0, gap);
            if (ImGui.GetCursorPosX() + width > right)
                ImGui.NewLine();
        }

        var spacing = ImGui.GetStyle().ItemSpacing.X;
        if (item.Progress != null)
        {
            Flow(ProgressWidth(item), spacing);
            DrawProgress(item);
        }

        var textWidth = SourceTextWidth(item, interactive: false);
        if (textWidth > 0)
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

        foreach (var place in item.Places)
        {
            // The aetheryte before every place, even one no aetheryte leads to: a tooltip cannot
            // be clicked, so there the icon only says that what follows is a place.
            Flow(PlaceWidth(place, interactive: false) + PlaceIconSize + DetailGap, PlaceGap);
            var top = ImGui.GetCursorPosY();
            var height = Math.Max(PlaceTextHeight(place), PlaceIconSize);
            ImGui.SetCursorPosY(top + MathF.Round((height - PlaceIconSize) / 2));
            Icon(AetheryteIcon, PlaceIconSize, Vector4.One);
            ImGui.SameLine(0, DetailGap);

            ImGui.SetCursorPosY(top + MathF.Round((height - PlaceTextHeight(place)) / 2));
            DrawPlaceText(place);
        }
    }

    /// <summary>
    /// In the tooltip: the large picture of the item, no wider than the description and no taller
    /// than <see cref="TooltipImageHeight"/>. Nothing is drawn until the picture is loaded.
    /// </summary>
    private static void TooltipImage(uint imageId)
    {
        if (!Plugin.TextureProvider.TryGetFromGameIcon(new GameIconLookup(imageId), out var texture)
            || texture.GetWrapOrDefault() is not { Width: > 0, Height: > 0 } wrap)
            return;

        // Pictures come square, wide or tall: each is fitted in the same box, never enlarged past it.
        var fit = Math.Min(TooltipTextWidth * Scale / wrap.Width, TooltipImageHeight * Scale / wrap.Height);
        ImGui.Image(wrap.Handle, new Vector2(MathF.Round(wrap.Width * fit), MathF.Round(wrap.Height * fit)));
    }

    /// <summary>In the tooltip of a duty: the collectables it holds, each with its icon and whether it is owned.</summary>
    private static void DutyLootList(IReadOnlyList<Collectable> loot)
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
            ImGui.SameLine();
            CentredOnIcon(textOffset);
            ImGui.TextColored(Theme.TextFaint, Loc.Collection(c.Kind));
        }
    }

    private static float Fraction(int owned, int total) => total == 0 ? 0f : (float)owned / total;

    private static int Percent(int owned, int total) => total == 0 ? 0 : (int)Math.Round(100.0 * owned / total);
}
