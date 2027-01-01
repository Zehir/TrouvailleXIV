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
    private string? source;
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
            ImGui.TextUnformatted("Loading collections...");
            return;
        }

        if (loading.IsFaulted)
        {
            ImGui.TextUnformatted("Could not load the collections. See /xllog for details.");
            return;
        }

        var catalog = loading.Result;
        RefreshOwned(catalog);
        if (dirty)
            Recompute(catalog);

        DrawTopBar(catalog);
        ImGui.Separator();

        if (ImGui.BeginChild("##sidebar", new Vector2(230 * Scale, 0)))
            DrawSidebar();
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
        if (excludeUnknown && c.SourceType == SourceTypes.Unknown)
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
            SortKey.CardType => (a, b) => string.Compare(a.CardType, b.CardType, StringComparison.CurrentCultureIgnoreCase),
            SortKey.CardStars => (a, b) => a.CardStars.CompareTo(b.CardStars),
            SortKey.Patch => (a, b) => (a.Patch ?? 0).CompareTo(b.Patch ?? 0),
            SortKey.Source => (a, b) => string.Compare(a.SourceType, b.SourceType, StringComparison.CurrentCultureIgnoreCase),
            SortKey.Tradeable => (a, b) => b.Tradeable.CompareTo(a.Tradeable),
            SortKey.Where => (a, b) => string.Compare(a.SourceDetail, b.SourceDetail, StringComparison.CurrentCultureIgnoreCase),
            _ => (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase),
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

        var buttons = ButtonWidth("All") + ButtonWidth("Owned") + ButtonWidth("Missing") + ButtonWidth("Reset") + (spacing * 4);
        ImGui.SetNextItemWidth(Math.Max(120 * Scale, ImGui.GetContentRegionAvail().X - buttons));
        if (ImGui.InputTextWithHint("##search", "Search all collections...", ref search, 100))
            dirty = true;

        foreach (var option in Enum.GetValues<Show>())
        {
            ImGui.SameLine();
            if (ToggleButton(option.ToString(), show == option))
            {
                show = option;
                dirty = true;
            }
        }

        if (HasActiveFilters)
        {
            ImGui.SameLine();
            if (ImGui.Button("Reset"))
                ResetFilters();
        }

        // Second line: the filters.
        ImGui.SetNextItemWidth(150 * Scale);
        if (ImGui.BeginCombo("##source", source ?? "All Sources"))
        {
            if (ImGui.Selectable("All Sources", source == null))
                SetFilter(ref source, null);
            foreach (var type in catalog.SourceTypesPresent)
            {
                if (ImGui.Selectable(type, source == type))
                    SetFilter(ref source, type);
            }

            ImGui.EndCombo();
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(170 * Scale);
        if (ImGui.BeginCombo("##expansion", expansion == 0 ? "All Expansions" : ExpansionLabel(expansion)))
        {
            if (ImGui.Selectable("All Expansions", expansion == 0))
            {
                expansion = 0;
                dirty = true;
            }

            foreach (var option in catalog.ExpansionsPresent)
            {
                if (ImGui.Selectable(ExpansionLabel(option), expansion == option))
                {
                    expansion = option;
                    dirty = true;
                }
            }

            ImGui.EndCombo();
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(150 * Scale);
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
            ImGui.SameLine();
            ImGui.SetNextItemWidth(110 * Scale);
            if (ImGui.BeginCombo("##cardType", cardType ?? "All Types"))
            {
                if (ImGui.Selectable("All Types", cardType == null))
                    SetFilter(ref cardType, null);
                foreach (var type in catalog.CardTypesPresent)
                {
                    if (ImGui.Selectable(type, cardType == type))
                        SetFilter(ref cardType, type);
                }

                ImGui.EndCombo();
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(110 * Scale);
            if (ImGui.BeginCombo("##cardStars", cardStars == 0 ? "All Rarities" : StarsLabel(cardStars)))
            {
                if (ImGui.Selectable("All Rarities", cardStars == 0))
                {
                    cardStars = 0;
                    dirty = true;
                }

                for (var stars = 5; stars >= 1; stars--)
                {
                    if (ImGui.Selectable(StarsLabel(stars), cardStars == stars))
                    {
                        cardStars = stars;
                        dirty = true;
                    }
                }

                ImGui.EndCombo();
            }
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(130 * Scale);
        if (ImGui.BeginCombo("##exclude", ExcludeCount > 0 ? $"Exclude ({ExcludeCount})" : "Exclude"))
        {
            if (ImGui.Checkbox("Premium", ref excludePremium))
                dirty = true;
            if (ImGui.Checkbox("Time Limited", ref excludeTimeLimited))
                dirty = true;
            if (ImGui.Checkbox("Unknown source", ref excludeUnknown))
                dirty = true;
            ImGui.EndCombo();
        }

        if (!Plugin.ClientState.IsLoggedIn)
        {
            ImGui.SameLine();
            ImGui.TextDisabled("Log in to see what you own.");
        }
    }

    private void SetFilter(ref string? field, string? value)
    {
        field = value;
        dirty = true;
    }

    private static string TradeLabel(Trade option) => option switch
    {
        Trade.Tradeable => "Only Tradeable",
        Trade.Untradeable => "Only Untradeable",
        _ => "Any Tradeability",
    };

    private static string ExpansionLabel(int value) => value switch
    {
        2 => "A Realm Reborn (2.x)",
        3 => "Heavensward (3.x)",
        4 => "Stormblood (4.x)",
        5 => "Shadowbringers (5.x)",
        6 => "Endwalker (6.x)",
        7 => "Dawntrail (7.x)",
        _ => $"Patch {value}.x",
    };

    private static string PatchLabel(decimal? patch) => patch?.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;

    private static string StarsLabel(int stars) => stars == 1 ? "1 star" : $"{stars} stars";

    private static bool ToggleButton(string label, bool active)
    {
        if (active)
            ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetStyle().Colors[(int)ImGuiCol.ButtonActive]);
        var clicked = ImGui.Button(label);
        if (active)
            ImGui.PopStyleColor();
        return clicked;
    }

    // ---------------------------------------------------------------- sidebar

    private void DrawSidebar()
    {
        var owned = slices.Values.Sum(s => s.Owned);
        var total = slices.Values.Sum(s => s.Total);
        if (SidebarEntry(OverviewIcon, "Overview", $"{Percent(owned, total)}%", Fraction(owned, total), selected == null, false))
            Select(null);

        foreach (var kind in CollectableCatalog.Kinds)
        {
            var slice = slices[kind];
            var count = show == Show.All ? $"{slice.Owned}/{slice.Total}" : $"{slice.Visible.Count} {show.ToString().ToLowerInvariant()}";
            if (SidebarEntry(KindIcon(kind), kind.DisplayName(), count, Fraction(slice.Owned, slice.Total), selected == kind, slice.Visible.Count == 0))
                Select(kind);
        }
    }

    private void Select(CollectionKind? kind)
    {
        selected = kind;
        dirty = true;
    }

    private static bool SidebarEntry(uint icon, string label, string count, float fraction, bool active, bool dimmed)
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

        var clicked = ImGui.Selectable($"##{label}", active, ImGuiSelectableFlags.None, new Vector2(width, height));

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
            ? $"{total} items match the search and filters. Progress is measured on those only."
            : $"{total} items in {CollectableCatalog.Kinds.Length} collections");

        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var available = ImGui.GetContentRegionAvail().X;
        var columns = Math.Max(1, (int)((available + spacing) / ((250 * Scale) + spacing)));
        var tileWidth = (available - (spacing * (columns - 1))) / columns;
        var tileHeight = (ImGui.GetTextLineHeightWithSpacing() * 3) + (ImGui.GetStyle().WindowPadding.Y * 2) + (6 * Scale);
        var tileIcon = tileHeight - (ImGui.GetStyle().WindowPadding.Y * 2);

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
                ImGui.TextUnformatted(kind.DisplayName());
                RightAligned($"{Percent(slice.Owned, slice.Total)}%");
                ImGui.PushStyleColor(ImGuiCol.PlotHistogram, BarColor);
                ImGui.ProgressBar(Fraction(slice.Owned, slice.Total), new Vector2(-1, 6 * Scale), string.Empty);
                ImGui.PopStyleColor();
                ImGui.TextDisabled($"{slice.Owned} / {slice.Total}");
                RightAligned(show == Show.Owned ? $"{slice.Owned} owned" : $"{slice.Total - slice.Owned} missing", true);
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
        ImGui.TextUnformatted(kind.DisplayName());
        ImGui.SameLine();
        ImGui.TextDisabled($"{shown} shown - {slice.Owned}/{slice.Total} collected");

        var padding = ImGui.GetStyle().FramePadding.X * 2;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var buttons = ImGui.CalcTextSize("Icons").X + ImGui.CalcTextSize("Table").X + ImGui.CalcTextSize("By source").X + (padding * 3) + (spacing * 2);
        ImGui.SameLine(Math.Max(ImGui.GetCursorPosX(), ImGui.GetWindowContentRegionMax().X - buttons));
        if (ToggleButton("Icons", view == View.Icons))
            SetView(View.Icons);
        ImGui.SameLine();
        if (ToggleButton("Table", view == View.Table))
            SetView(View.Table);
        ImGui.SameLine();
        if (ToggleButton("By source", view == View.BySource))
            SetView(View.BySource);

        if (shown == 0)
        {
            ImGui.TextDisabled("Nothing matches the search and filters.");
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
        ImGui.TableSetupColumn("Name", ImGuiTableColumnFlags.WidthStretch | ImGuiTableColumnFlags.DefaultSort, 2f, (uint)SortKey.Name);
        ImGui.TableSetupColumn("Owned", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Owned);
        if (cards)
        {
            ImGui.TableSetupColumn("Type", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.CardType);
            ImGui.TableSetupColumn("Rarity", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.CardStars);
        }

        ImGui.TableSetupColumn("Patch", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Patch);
        ImGui.TableSetupColumn("Source", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Source);
        ImGui.TableSetupColumn("Tradeable", ImGuiTableColumnFlags.WidthFixed, 0f, (uint)SortKey.Tradeable);
        ImGui.TableSetupColumn("Where", ImGuiTableColumnFlags.WidthStretch, 3f, (uint)SortKey.Where);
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
                ImGui.TextColored(OwnedColor, "Yes");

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
            ImGui.TextUnformatted(item.TimeLimited ? $"{item.SourceType} (limited)" : item.SourceType);

            ImGui.TableNextColumn();
            CentredOnIcon(textOffset);
            if (item.Tradeable)
                ImGui.TextUnformatted("Yes");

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
            if (!ImGui.CollapsingHeader($"{group.Key} - {group.Count(c => c.Owned)}/{group.Count()} collected###{group.Key}", ImGuiTreeNodeFlags.DefaultOpen))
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
            ImGui.TextColored(OwnedColor, "Owned");
        else
            ImGui.TextColored(MissingColor, "Not owned");

        ImGui.TextDisabled(item.SourceDetail.Length > 0 ? $"{item.SourceType} - {item.SourceDetail}" : item.SourceType);
        if (item.CardStars > 0)
            ImGui.TextDisabled($"{item.CardType}, {StarsLabel(item.CardStars)}");
        if (item.Patch != null)
            ImGui.TextDisabled($"Patch {PatchLabel(item.Patch)}");
        if (item.Tradeable)
            ImGui.TextDisabled("Tradeable");
        if (item.Unobtainable)
            ImGui.TextDisabled("No longer obtainable");
        if (item.TimeLimited)
            ImGui.TextDisabled("Time limited");
        ImGui.EndTooltip();
    }

    private static float Fraction(int owned, int total) => total == 0 ? 0f : (float)owned / total;

    private static int Percent(int owned, int total) => total == 0 ? 0 : (int)Math.Round(100.0 * owned / total);
}
