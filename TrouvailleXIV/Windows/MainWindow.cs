using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Game.Config;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using TrouvailleXIV.Collectables;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Windows;

/// <summary>
/// The collection browser: a top bar with search and filters that apply everywhere,
/// a sidebar with progress per collection, an overview, and three views per collection.
/// </summary>
public sealed class MainWindow : Window
{
    private enum Show { All, Owned, Missing }

    private enum View { Icons, Table, BySource }

    private enum Trade { Any, Tradeable, Untradeable }

    private enum SortKey { Name, Owned, CardType, CardStars, Patch, Source, Tradeable, Where }

    /// <summary>What the lists show for one collection, under the current search and filters.</summary>
    private sealed class Slice
    {
        /// <summary>Items passing every filter except Owned/Missing: progress is measured on these.</summary>
        public int Total;
        public int Owned;

        /// <summary>Items passing every filter, in display order.</summary>
        public List<Collectable> Visible = [];
    }

    private static readonly TimeSpan OwnedRefreshInterval = TimeSpan.FromSeconds(2);
    private static readonly Vector4 OwnedColor = new(0.50f, 0.82f, 0.56f, 1f);
    private static readonly Vector4 MissingColor = new(0.88f, 0.54f, 0.54f, 1f);
    private static readonly Vector4 MissingTint = new(0.30f, 0.30f, 0.30f, 1f);
    private static readonly Vector4 BarColor = new(0.35f, 0.64f, 0.41f, 1f);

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
    };

    private readonly Task<CollectableCatalog> loading;
    private readonly Dictionary<CollectionKind, uint> kindIcons = [];
    private float gameUiScale = 1f;
    private readonly Dictionary<CollectionKind, Slice> slices = [];
    private DateTime nextOwnedRefresh = DateTime.MinValue;
    private bool dirty = true;

    // Navigation.
    private CollectionKind? selected;
    private View view = View.Icons;
    private SortKey sortKey = SortKey.Name;
    private bool sortAscending = true;

    // Search and filters. They apply to every list in the window.
    private string search = string.Empty;
    private Show show = Show.All;
    private SourceType? source;
    private Trade trade = Trade.Any;
    private int expansion;
    private string? cardType;
    private int cardStars;
    private bool excludePremium;
    private bool excludeTimeLimited;
    private bool excludeUnknown;

    public MainWindow() : base("TrouvailleXIV##Main")
    {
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

    private int ExcludeCount => (excludePremium ? 1 : 0) + (excludeTimeLimited ? 1 : 0) + (excludeUnknown ? 1 : 0);

    private bool HasActiveFilters
        => search.Length > 0 || show != Show.All || source != null || expansion != 0 || trade != Trade.Any || cardType != null || cardStars != 0 || ExcludeCount > 0;

    public override void Draw()
    {
        if (!loading.IsCompleted)
        {
            ImGui.TextUnformatted(Loc.Loading);
            return;
        }

        if (loading.IsFaulted)
        {
            ImGui.TextUnformatted(Loc.LoadingFailed);
            return;
        }

        var catalog = loading.Result;
        RefreshOwned(catalog);
        if (dirty)
            Recompute(catalog);

        DrawTopBar(catalog);
        ImGui.Separator();

        var sidebar = SidebarEntries();
        if (ImGui.BeginChild("##sidebar", new Vector2(SidebarWidth(sidebar), 0)))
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
        if (source != null && c.SourceType != source)
            return false;
        if (expansion != 0 && c.Expansion != expansion)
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
        foreach (var kind in CollectableCatalog.Kinds)
        {
            var scope = catalog.Of(kind).Where(InScope).ToList();
            var slice = new Slice
            {
                Total = scope.Count,
                Owned = scope.Count(c => c.Owned),
                Visible = show == Show.All ? scope : scope.Where(c => c.Owned == (show == Show.Owned)).ToList(),
            };
            slices[kind] = slice;
        }

        SortSelected();
    }

    private void SortSelected()
    {
        if (selected is not { } kind || view != View.Table)
            return;

        Comparison<Collectable> compare = sortKey switch
        {
            SortKey.Owned => (a, b) => b.Owned.CompareTo(a.Owned),
            SortKey.CardType => (a, b) => Loc.Comparer.Compare(a.CardType, b.CardType),
            SortKey.CardStars => (a, b) => a.CardStars.CompareTo(b.CardStars),
            SortKey.Patch => (a, b) => (a.Patch ?? 0).CompareTo(b.Patch ?? 0),
            SortKey.Source => (a, b) => Loc.Comparer.Compare(Loc.Source(a.SourceType), Loc.Source(b.SourceType)),
            SortKey.Tradeable => (a, b) => b.Tradeable.CompareTo(a.Tradeable),
            SortKey.Where => (a, b) => Loc.Comparer.Compare(a.SourceDetail, b.SourceDetail),
            _ => (a, b) => Loc.Comparer.Compare(a.Name, b.Name),
        };

        var list = slices[kind].Visible;
        var sorted = sortAscending ? list.OrderBy(c => c, Comparer<Collectable>.Create(compare)) : list.OrderByDescending(c => c, Comparer<Collectable>.Create(compare));
        slices[kind].Visible = sorted.ToList();
    }

    private void ResetFilters()
    {
        search = string.Empty;
        show = Show.All;
        source = null;
        expansion = 0;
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
        var padding = ImGui.GetStyle().FramePadding.X * 2;
        float ButtonWidth(string label) => ImGui.CalcTextSize(label).X + padding;

        // Widths follow the texts: translated labels are often longer than the English ones.
        var buttons = Enum.GetValues<Show>().Sum(option => ButtonWidth(ShowLabel(option))) + ButtonWidth(Loc.Reset) + (spacing * 4);
        ImGui.SetNextItemWidth(Math.Max(120 * Scale, ImGui.GetContentRegionAvail().X - buttons));
        if (ImGui.InputTextWithHint("##search", Loc.SearchHint, ref search, 100))
            dirty = true;

        foreach (var option in Enum.GetValues<Show>())
        {
            ImGui.SameLine();
            if (ToggleButton(ShowLabel(option), $"show{option}", show == option))
            {
                show = option;
                dirty = true;
            }
        }

        if (HasActiveFilters)
        {
            ImGui.SameLine();
            if (ImGui.Button($"{Loc.Reset}###reset"))
                ResetFilters();
        }

        // Second line: the filters. Each one is as wide as its longest option, and goes to the
        // next line when the window is too narrow for it.
        ImGui.SetNextItemWidth(ComboWidth(catalog.SourceTypesPresent.Select(Loc.Source).Append(Loc.AllSources)));
        if (ImGui.BeginCombo("##source", source is { } current ? Loc.Source(current) : Loc.AllSources))
        {
            if (ImGui.Selectable(Loc.AllSources, source == null))
            {
                source = null;
                dirty = true;
            }

            foreach (var type in catalog.SourceTypesPresent)
            {
                if (ImGui.Selectable($"{Loc.Source(type)}###{type}", source == type))
                {
                    source = type;
                    dirty = true;
                }
            }

            ImGui.EndCombo();
        }

        NextFilter(ComboWidth(catalog.ExpansionsPresent.Select(Loc.Expansion).Append(Loc.AllExpansions)));
        if (ImGui.BeginCombo("##expansion", expansion == 0 ? Loc.AllExpansions : Loc.Expansion(expansion)))
        {
            if (ImGui.Selectable(Loc.AllExpansions, expansion == 0))
            {
                expansion = 0;
                dirty = true;
            }

            foreach (var option in catalog.ExpansionsPresent)
            {
                if (ImGui.Selectable(Loc.Expansion(option), expansion == option))
                {
                    expansion = option;
                    dirty = true;
                }
            }

            ImGui.EndCombo();
        }

        NextFilter(ComboWidth(Enum.GetValues<Trade>().Select(TradeLabel)));
        if (ImGui.BeginCombo("##trade", TradeLabel(trade)))
        {
            foreach (var option in Enum.GetValues<Trade>())
            {
                if (ImGui.Selectable(TradeLabel(option), trade == option))
                {
                    trade = option;
                    dirty = true;
                }
            }

            ImGui.EndCombo();
        }

        if (selected == CollectionKind.TripleTriadCards)
        {
            NextFilter(ComboWidth(catalog.CardTypesPresent.Append(Loc.AllCardTypes)));
            if (ImGui.BeginCombo("##cardType", cardType ?? Loc.AllCardTypes))
            {
                if (ImGui.Selectable(Loc.AllCardTypes, cardType == null))
                    SetFilter(ref cardType, null);
                foreach (var type in catalog.CardTypesPresent)
                {
                    if (ImGui.Selectable(type, cardType == type))
                        SetFilter(ref cardType, type);
                }

                ImGui.EndCombo();
            }

            NextFilter(ComboWidth(Enumerable.Range(1, 5).Select(Loc.Stars).Append(Loc.AllRarities)));
            if (ImGui.BeginCombo("##cardStars", cardStars == 0 ? Loc.AllRarities : Loc.Stars(cardStars)))
            {
                if (ImGui.Selectable(Loc.AllRarities, cardStars == 0))
                {
                    cardStars = 0;
                    dirty = true;
                }

                for (var stars = 5; stars >= 1; stars--)
                {
                    if (ImGui.Selectable(Loc.Stars(stars), cardStars == stars))
                    {
                        cardStars = stars;
                        dirty = true;
                    }
                }

                ImGui.EndCombo();
            }
        }

        NextFilter(ComboWidth([Loc.ExcludeCount(3)]));
        if (ImGui.BeginCombo("##exclude", ExcludeCount > 0 ? Loc.ExcludeCount(ExcludeCount) : Loc.Exclude))
        {
            if (ImGui.Checkbox($"{Loc.ExcludePremium}###premium", ref excludePremium))
                dirty = true;
            if (ImGui.Checkbox($"{Loc.ExcludeTimeLimited}###timeLimited", ref excludeTimeLimited))
                dirty = true;
            if (ImGui.Checkbox($"{Loc.ExcludeUnknownSource}###unknown", ref excludeUnknown))
                dirty = true;
            ImGui.EndCombo();
        }

        if (!Plugin.ClientState.IsLoggedIn)
        {
            NextFilter(ImGui.CalcTextSize(Loc.LogInHint).X, isCombo: false);
            ImGui.TextDisabled(Loc.LogInHint);
        }
    }

    /// <summary>The width a combo needs to show the longest of its options without cutting it.</summary>
    private static float ComboWidth(IEnumerable<string> options)
        => options.Max(option => ImGui.CalcTextSize(option).X) + (ImGui.GetStyle().FramePadding.X * 2) + ImGui.GetFrameHeight();

    /// <summary>Places the next filter after the previous one, or on a new line when it does not fit.</summary>
    private static void NextFilter(float width, bool isCombo = true)
    {
        ImGui.SameLine();
        if (ImGui.GetContentRegionAvail().X < width)
            ImGui.NewLine();
        if (isCombo)
            ImGui.SetNextItemWidth(width);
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

    /// <summary>The id keeps the button's identity apart from its label, which changes with the language.</summary>
    private static bool ToggleButton(string label, string id, bool active)
    {
        if (active)
            ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetStyle().Colors[(int)ImGuiCol.ButtonActive]);
        var clicked = ImGui.Button($"{label}###{id}");
        if (active)
            ImGui.PopStyleColor();
        return clicked;
    }

    // ---------------------------------------------------------------- sidebar

    /// <summary>The sidebar's lines: the overview (no kind), then one per collection.</summary>
    private List<(CollectionKind? Kind, string Label, string Count)> SidebarEntries()
    {
        var owned = slices.Values.Sum(s => s.Owned);
        var total = slices.Values.Sum(s => s.Total);
        var entries = new List<(CollectionKind? Kind, string Label, string Count)> { (null, Loc.Overview, $"{Percent(owned, total)}%") };

        foreach (var kind in CollectableCatalog.Kinds)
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
        var pad = 4 * Scale;
        var icon = ImGui.GetTextLineHeight() + (4 * Scale) + pad; // as in SidebarEntry
        var text = entries.Max(e => ImGui.CalcTextSize(e.Label).X + ImGui.CalcTextSize(e.Count).X);
        return Math.Max(230 * Scale, icon + text + (pad * 3) + (ImGui.GetStyle().ItemSpacing.X * 2));
    }

    private void DrawSidebar(List<(CollectionKind? Kind, string Label, string Count)> entries)
    {
        foreach (var (kind, label, count) in entries)
        {
            var owned = kind is { } k ? slices[k].Owned : slices.Values.Sum(s => s.Owned);
            var total = kind is { } t ? slices[t].Total : slices.Values.Sum(s => s.Total);
            var dimmed = kind is { } d && slices[d].Visible.Count == 0;
            var icon = kind is { } i ? KindIcon(i) : OverviewIcon;
            if (SidebarEntry(icon, label, count, kind?.ToString() ?? "overview", Fraction(owned, total), selected == kind, dimmed))
                Select(kind);
        }
    }

    private void Select(CollectionKind? kind)
    {
        selected = kind;
        dirty = true;
    }

    private static bool SidebarEntry(uint icon, string label, string count, string id, float fraction, bool active, bool dimmed)
    {
        var pad = 4 * Scale;
        var barHeight = 4 * Scale;
        var width = ImGui.GetContentRegionAvail().X;
        var height = ImGui.GetTextLineHeight() + barHeight + (pad * 2);
        var pos = ImGui.GetCursorScreenPos();
        var iconSize = height - pad;
        var left = pos.X + pad + iconSize + pad;

        if (dimmed)
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * 0.4f);

        var clicked = ImGui.Selectable($"##{id}", active, ImGuiSelectableFlags.None, new Vector2(width, height));

        var draw = ImGui.GetWindowDrawList();
        var countSize = ImGui.CalcTextSize(count);
        if (GameIcon(icon) is { } texture)
            draw.AddImage(texture, new Vector2(pos.X + pad, pos.Y + (pad / 2)), new Vector2(pos.X + pad + iconSize, pos.Y + (pad / 2) + iconSize), Vector2.Zero, Vector2.One, ImGui.GetColorU32(Vector4.One));
        draw.AddText(new Vector2(left, pos.Y + (pad / 2)), ImGui.GetColorU32(ImGuiCol.Text), label);
        draw.AddText(new Vector2(pos.X + width - pad - countSize.X, pos.Y + (pad / 2)), ImGui.GetColorU32(ImGuiCol.TextDisabled), count);

        var barMin = new Vector2(left, pos.Y + height - barHeight - (pad / 2));
        var barMax = new Vector2(pos.X + width - pad, barMin.Y + barHeight);
        draw.AddRectFilled(barMin, barMax, ImGui.GetColorU32(ImGuiCol.FrameBg), barHeight / 2);
        if (fraction > 0)
            draw.AddRectFilled(barMin, new Vector2(barMin.X + ((barMax.X - barMin.X) * fraction), barMax.Y), ImGui.GetColorU32(BarColor), barHeight / 2);

        if (dimmed)
            ImGui.PopStyleVar();

        return clicked;
    }

    // ---------------------------------------------------------------- overview

    private void DrawOverview()
    {
        var total = slices.Values.Sum(s => s.Total);
        ImGui.TextDisabled(HasActiveFilters
            ? Loc.ItemsMatchingFilters(total)
            : Loc.ItemsInCollections(total, CollectableCatalog.Kinds.Length));

        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var available = ImGui.GetContentRegionAvail().X;
        var tileHeight = (ImGui.GetTextLineHeightWithSpacing() * 3) + (ImGui.GetStyle().WindowPadding.Y * 2) + (6 * Scale);
        var tileIcon = tileHeight - (ImGui.GetStyle().WindowPadding.Y * 2);

        // A tile must hold its icon, then the longest collection name and its percentage on one line.
        var widestName = CollectableCatalog.Kinds.Max(kind => ImGui.CalcTextSize(Loc.Collection(kind)).X);
        var minTileWidth = Math.Max(250 * Scale, tileIcon + widestName + ImGui.CalcTextSize("100%").X + (spacing * 3) + (ImGui.GetStyle().WindowPadding.X * 2));
        var columns = Math.Max(1, (int)((available + spacing) / (minTileWidth + spacing)));
        var tileWidth = (available - (spacing * (columns - 1))) / columns;

        var index = 0;
        foreach (var kind in CollectableCatalog.Kinds)
        {
            var slice = slices[kind];
            if (index++ % columns != 0)
                ImGui.SameLine();

            var dimmed = slice.Visible.Count == 0;
            if (dimmed)
                ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * 0.4f);

            if (ImGui.BeginChild($"##tile{kind}", new Vector2(tileWidth, tileHeight), true, ImGuiWindowFlags.NoScrollbar))
            {
                Icon(KindIcon(kind), tileIcon, Vector4.One);
                ImGui.SameLine();
                ImGui.BeginGroup();
                ImGui.TextUnformatted(Loc.Collection(kind));
                RightAligned($"{Percent(slice.Owned, slice.Total)}%");
                ImGui.PushStyleColor(ImGuiCol.PlotHistogram, BarColor);
                ImGui.ProgressBar(Fraction(slice.Owned, slice.Total), new Vector2(-1, 6 * Scale), string.Empty);
                ImGui.PopStyleColor();
                ImGui.TextDisabled($"{slice.Owned} / {slice.Total}");
                RightAligned(show == Show.Owned ? Loc.CountOwned(slice.Owned) : Loc.CountMissing(slice.Total - slice.Owned), true);
                ImGui.EndGroup();
            }

            ImGui.EndChild();
            if (dimmed)
                ImGui.PopStyleVar();

            if (ImGui.IsItemHovered())
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                    Select(kind);
            }
        }
    }

    /// <summary>Puts a text at the right edge of the line that was just drawn.</summary>
    private static void RightAligned(string text, bool disabled = false)
    {
        ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - ImGui.CalcTextSize(text).X);
        if (disabled)
            ImGui.TextDisabled(text);
        else
            ImGui.TextUnformatted(text);
    }

    // ---------------------------------------------------------------- one collection

    private void DrawCollection(CollectionKind kind)
    {
        var slice = slices[kind];
        var shown = slice.Visible.Count;

        Icon(KindIcon(kind), ImGui.GetFrameHeight(), Vector4.One);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(Loc.Collection(kind));
        ImGui.SameLine();
        ImGui.TextDisabled(Loc.ShownAndCollected(shown, slice.Owned, slice.Total));

        var padding = ImGui.GetStyle().FramePadding.X * 2;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var buttons = ImGui.CalcTextSize(Loc.ViewIcons).X + ImGui.CalcTextSize(Loc.ViewTable).X + ImGui.CalcTextSize(Loc.ViewBySource).X + (padding * 3) + (spacing * 2);

        // Right-aligned on the title's line, or on a line of their own when the title leaves no room.
        ImGui.SameLine();
        if (ImGui.GetContentRegionAvail().X < buttons)
            ImGui.NewLine();
        else
            ImGui.SetCursorPosX(ImGui.GetWindowContentRegionMax().X - buttons);

        if (ToggleButton(Loc.ViewIcons, "viewIcons", view == View.Icons))
            SetView(View.Icons);
        ImGui.SameLine();
        if (ToggleButton(Loc.ViewTable, "viewTable", view == View.Table))
            SetView(View.Table);
        ImGui.SameLine();
        if (ToggleButton(Loc.ViewBySource, "viewBySource", view == View.BySource))
            SetView(View.BySource);

        if (shown == 0)
        {
            ImGui.TextDisabled(Loc.NothingMatches);
            return;
        }

        switch (view)
        {
            case View.Icons:
                DrawIcons(slice.Visible);
                break;
            case View.Table:
                DrawTable(kind, slice.Visible);
                break;
            case View.BySource:
                DrawBySource(slice.Visible);
                break;
        }
    }

    private void SetView(View value)
    {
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
        var cell = size + (4 * Scale);
        var columns = Math.Max(1, (int)(ImGui.GetContentRegionAvail().X / cell));
        var rows = (items.Count + columns - 1) / columns;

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
                    Tooltip(items[index]);
            }
        }

        ImGui.SetCursorPos(new Vector2(origin.X, origin.Y + (rows * cell)));
        ImGui.Dummy(Vector2.One);
        ImGui.EndChild();
    }

    private void DrawTable(CollectionKind kind, List<Collectable> items)
    {
        var cards = kind == CollectionKind.TripleTriadCards;
        var flags = ImGuiTableFlags.Sortable | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.Resizable;
        if (!ImGui.BeginTable("##items", cards ? 9 : 7, flags))
            return;

        var iconSize = 28 * IconScale;
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("##icon", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoSort | ImGuiTableColumnFlags.NoResize, iconSize);
        ImGui.TableSetupColumn($"{Loc.ColumnName}###name", ImGuiTableColumnFlags.WidthStretch | ImGuiTableColumnFlags.DefaultSort, 2f, (uint)SortKey.Name);
        ImGui.TableSetupColumn($"{Loc.ColumnOwned}###owned", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Owned);
        if (cards)
        {
            ImGui.TableSetupColumn($"{Loc.ColumnCardType}###cardType", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.CardType);
            ImGui.TableSetupColumn($"{Loc.ColumnRarity}###rarity", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.CardStars);
        }

        ImGui.TableSetupColumn($"{Loc.ColumnPatch}###patch", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Patch);
        ImGui.TableSetupColumn($"{Loc.ColumnSource}###source", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Source);
        ImGui.TableSetupColumn($"{Loc.ColumnTradeable}###tradeable", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Tradeable);
        ImGui.TableSetupColumn($"{Loc.ColumnWhere}###where", ImGuiTableColumnFlags.WidthStretch, 3f, (uint)SortKey.Where);
        ImGui.TableHeadersRow();

        var specs = ImGui.TableGetSortSpecs();
        if (specs.SpecsDirty && specs.SpecsCount > 0)
        {
            sortKey = (SortKey)specs.Specs.ColumnUserID;
            sortAscending = specs.Specs.SortDirection != ImGuiSortDirection.Descending;
            specs.SpecsDirty = false;
            dirty = true; // re-sorted on the next frame
        }

        foreach (var item in items)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            Icon(item, iconSize, dimIfMissing: true);
            if (ImGui.IsItemHovered())
                Tooltip(item);

            // The icon makes the row taller than a line of text: centre the text on it.
            var textOffset = Math.Max(0f, (iconSize - ImGui.GetTextLineHeight()) / 2);

            ImGui.TableNextColumn();
            CentredOnIcon(textOffset);
            ImGui.TextUnformatted(item.Name);

            ImGui.TableNextColumn();
            CentredOnIcon(textOffset);
            if (item.Owned)
                ImGui.TextColored(OwnedColor, Loc.Yes);

            if (cards)
            {
                ImGui.TableNextColumn();
                CentredOnIcon(textOffset);
                ImGui.TextUnformatted(item.CardType);
                ImGui.TableNextColumn();
                CentredOnIcon(textOffset);
                ImGui.TextUnformatted(item.CardStars.ToString());
            }

            ImGui.TableNextColumn();
            CentredOnIcon(textOffset);
            ImGui.TextUnformatted(PatchLabel(item.Patch));

            ImGui.TableNextColumn();
            CentredOnIcon(textOffset);
            ImGui.TextUnformatted(item.TimeLimited ? Loc.SourceLimited(Loc.Source(item.SourceType)) : Loc.Source(item.SourceType));

            ImGui.TableNextColumn();
            CentredOnIcon(textOffset);
            if (item.Tradeable)
                ImGui.TextUnformatted(Loc.Yes);

            ImGui.TableNextColumn();
            CentredOnIcon(textOffset);
            ImGui.TextDisabled(item.SourceDetail);
        }

        ImGui.EndTable();
    }

    private void DrawBySource(List<Collectable> items)
    {
        if (!ImGui.BeginChild("##bysource", Vector2.Zero))
        {
            ImGui.EndChild();
            return;
        }

        var iconSize = 28 * IconScale;
        var groups = items.GroupBy(c => c.SourceType).OrderByDescending(g => g.Count());
        foreach (var group in groups)
        {
            if (!ImGui.CollapsingHeader($"{Loc.SourceGroup(Loc.Source(group.Key), group.Count(c => c.Owned), group.Count())}###{group.Key}", ImGuiTreeNodeFlags.DefaultOpen))
                continue;

            foreach (var item in group)
            {
                Icon(item, iconSize, dimIfMissing: true);
                if (ImGui.IsItemHovered())
                    Tooltip(item);
                var textOffset = Math.Max(0f, (iconSize - ImGui.GetTextLineHeight()) / 2);
                ImGui.SameLine();
                CentredOnIcon(textOffset);
                ImGui.TextUnformatted(item.Name);
                if (item.SourceDetail.Length > 0)
                {
                    ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - ImGui.CalcTextSize(item.SourceDetail).X);
                    CentredOnIcon(textOffset);
                    ImGui.TextDisabled(item.SourceDetail);
                }
            }
        }

        ImGui.EndChild();
    }

    // ---------------------------------------------------------------- shared pieces

    private static void Icon(Collectable item, float size, bool dimIfMissing)
        => Icon(item.IconId, size, dimIfMissing && !item.Owned ? MissingTint : Vector4.One);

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

    /// <summary>Moves the text about to be drawn down, so it sits in the middle of the icon of its row.</summary>
    private static void CentredOnIcon(float offset) => ImGui.SetCursorPosY(ImGui.GetCursorPosY() + offset);

    private static void Tooltip(Collectable item)
    {
        ImGui.BeginTooltip();
        ImGui.TextUnformatted(item.Name);
        if (item.Owned)
            ImGui.TextColored(OwnedColor, Loc.Owned);
        else
            ImGui.TextColored(MissingColor, Loc.NotOwned);

        ImGui.TextDisabled(item.SourceDetail.Length > 0 ? $"{Loc.Source(item.SourceType)} - {item.SourceDetail}" : Loc.Source(item.SourceType));
        if (item.CardStars > 0)
            ImGui.TextDisabled($"{item.CardType}, {Loc.Stars(item.CardStars)}");
        if (item.Patch != null)
            ImGui.TextDisabled(Loc.PatchNumber(PatchLabel(item.Patch)));
        if (item.Tradeable)
            ImGui.TextDisabled(Loc.Tradeable);
        if (item.Unobtainable)
            ImGui.TextDisabled(Loc.NoLongerObtainable);
        if (item.TimeLimited)
            ImGui.TextDisabled(Loc.TimeLimited);
        ImGui.EndTooltip();
    }

    private static float Fraction(int owned, int total) => total == 0 ? 0f : (float)owned / total;

    private static int Percent(int owned, int total) => total == 0 ? 0 : (int)Math.Round(100.0 * owned / total);
}
