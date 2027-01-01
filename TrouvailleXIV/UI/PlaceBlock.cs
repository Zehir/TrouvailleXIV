using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Textures;
using TrouvailleXIV.Collectables;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.UI;

/// <summary>
/// A place as the windows show it: the aetheryte symbol of the map, then the zone with, on a
/// second line, the place inside it. Where it can be clicked, the symbol and the zone teleport
/// to the aetheryte of the place, and the second line, which the flag of the map follows, puts
/// that flag where the NPC of the place stands. What a place has neither of is plain text.
/// </summary>
internal static class PlaceBlock
{
    private const uint AetheryteIcon = 60453;

    // The red flag the map puts where the player asks.
    private const uint FlagIcon = 60561;

    /// <summary>The aetheryte symbol: half as high again as a line of text.</summary>
    public static float IconSize => MathF.Round(ImGui.GetTextLineHeight() * 1.5f);

    /// <summary>The room between two places drawn side by side.</summary>
    public static float Gap => ImGui.GetStyle().ItemSpacing.X * 2;

    private static float IconGap => Theme.Px(4);

    /// <summary>The flag of the map, after the second line: as high as a line of text.</summary>
    private static float FlagSize => ImGui.GetTextLineHeight();

    /// <summary>The flag is there where its line can be clicked: it says the line leads to the map.</summary>
    private static bool HasFlag(Place place, bool interactive) => interactive && place.Detail.Length > 0 && place.Spot is not null;

    /// <summary>
    /// Where it can be clicked, the symbol is there only for a place an aetheryte leads to. Where
    /// it cannot, it is before every place: there it only says that what follows is a place.
    /// </summary>
    private static bool HasIcon(Place place, bool interactive) => !interactive || place.AetheryteId != 0;

    private static float TextHeight(Place place) => ImGui.GetTextLineHeight() * (place.Detail.Length > 0 ? 2 : 1);

    public static float Width(Place place, bool interactive)
    {
        var width = ImGui.CalcTextSize(place.Name).X;
        if (place.Detail.Length > 0)
            width = Math.Max(width, ImGui.CalcTextSize(place.Detail).X + (HasFlag(place, interactive) ? IconGap + FlagSize : 0f));
        return width + (HasIcon(place, interactive) ? IconSize + IconGap : 0f);
    }

    public static float Height(Place place, bool interactive)
        => Math.Max(TextHeight(place), HasIcon(place, interactive) ? IconSize : 0f);

    /// <summary>
    /// The places of a cell of a table, in the height of its row. One place is drawn as it is,
    /// centred. Several are one under the other in a box as tall as the row that scrolls on its
    /// own: the first is the one on show, the others are a turn of the wheel away, so the column
    /// stays as wide as its widest place. The id tells the buttons of two cells apart.
    /// </summary>
    public static void DrawCell(IReadOnlyList<Place> places, string id, float height)
    {
        if (places.Count == 0)
            return;

        if (places.Count == 1)
        {
            Draw(places[0], $"{id}.0", interactive: true, height);
            return;
        }

        // A place takes the whole height of the box: the box shows one at a time. The box is as
        // wide as the cell, so its scroll bar is on the right edge of the cell whatever the place
        // on show; never narrower than its widest place, which is what a column that fits its
        // content measures.
        var width = Math.Max(
            places.Max(place => Width(place, interactive: true)) + ImGui.GetStyle().ScrollbarSize,
            ImGui.GetContentRegionAvail().X);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, 0));
        if (ImGui.BeginChild($"##places{id}", new Vector2(width, height)))
        {
            for (var index = 0; index < places.Count; index++)
            {
                ImGui.SetCursorPos(new Vector2(0, index * height));
                Draw(places[index], $"{id}.{index}", interactive: true, height);
            }

            ImGui.SetCursorPos(new Vector2(0, places.Count * height));
            ImGui.Dummy(Vector2.Zero);

            // The wheel stops on a place, never between two.
            var scroll = ImGui.GetScrollY();
            var snapped = MathF.Round(scroll / height) * height;
            if (MathF.Abs(scroll - snapped) > 0.5f)
                ImGui.SetScrollY(snapped);
        }

        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    /// <summary>One place, centred in the height given when it is taller than the place.</summary>
    public static void Draw(Place place, string id, bool interactive, float height = 0f)
    {
        var top = ImGui.GetCursorPosY();
        height = Math.Max(height, Height(place, interactive));
        var canTeleport = interactive && place.AetheryteId != 0;
        var teleport = false;
        var iconHovered = false;
        var iconPos = Vector2.Zero;
        var hasIcon = HasIcon(place, interactive);

        if (hasIcon)
        {
            ImGui.SetCursorPosY(top + MathF.Round((height - IconSize) / 2));
            iconPos = ImGui.GetCursorScreenPos();
            if (canTeleport)
            {
                ImGui.PushID(id);
                teleport = ImGui.InvisibleButton("##teleport", new Vector2(IconSize));
                ImGui.PopID();
                iconHovered = ImGui.IsItemHovered();
            }
            else
            {
                ImGui.Dummy(new Vector2(IconSize));
            }

            ImGui.SameLine(0, IconGap);
        }

        // Two lines with nothing between them, so the pair is exactly two lines of text high.
        ImGui.SetCursorPosY(top + MathF.Round((height - TextHeight(place)) / 2));
        ImGui.BeginGroup();
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Vector2.Zero);

        // The symbol and the zone are one link: the mouse over either lights both.
        var (zoneHovered, zoneClicked) = Link(place.Name, Theme.TextMuted, canTeleport, iconHovered);
        teleport |= zoneClicked;

        var showOnMap = false;
        var detailHovered = false;
        if (HasFlag(place, interactive))
        {
            (detailHovered, showOnMap) = FlaggedLine(place.Detail, id, Theme.TextFaint);
        }
        else if (place.Detail.Length > 0)
        {
            Link(place.Detail, Theme.TextFaint, clickable: false, lit: false);
        }

        ImGui.PopStyleVar();
        ImGui.EndGroup();

        // Drawn last: whether the zone is under the mouse is only known once it is drawn.
        if (hasIcon && Icon(AetheryteIcon) is { } texture)
        {
            var alpha = !interactive || iconHovered || zoneHovered ? 1f : 0.75f;
            ImGui.GetWindowDrawList().AddImage(texture, iconPos, iconPos + new Vector2(IconSize), Vector2.Zero, Vector2.One, Theme.U32(Vector4.One, alpha));
        }

        if (canTeleport && (iconHovered || zoneHovered))
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip(Loc.TeleportTo(place.AetheryteName));
        }
        else if (detailHovered && interactive && place.Spot is not null)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip(Loc.ShowOnMap(place.Detail));
        }

        if (teleport)
            Teleport(place);
        else if (showOnMap && place.Spot is { } spot)
            ShowOnMap(spot);
    }

    /// <summary>
    /// A line of text and the flag of the map after it, as one link. Says whether the mouse is
    /// over either and whether either was clicked.
    /// </summary>
    private static (bool Hovered, bool Clicked) FlaggedLine(string text, string id, Vector4 color)
    {
        // The room of the flag is laid out first, so the line knows whether the mouse is over it,
        // and the flag is drawn once both are known.
        var lineStart = ImGui.GetCursorPos();
        ImGui.SetCursorPosX(lineStart.X + ImGui.CalcTextSize(text).X + IconGap);
        var flagPos = ImGui.GetCursorScreenPos();
        ImGui.PushID(id);
        var clicked = ImGui.InvisibleButton("##flag", new Vector2(FlagSize));
        ImGui.PopID();
        var flagHovered = ImGui.IsItemHovered();

        ImGui.SetCursorPos(lineStart);
        var (lineHovered, lineClicked) = Link(text, color, clickable: true, lit: flagHovered);
        var hovered = lineHovered || flagHovered;
        if (Icon(FlagIcon) is { } flag)
            ImGui.GetWindowDrawList().AddImage(flag, flagPos, flagPos + new Vector2(FlagSize), Vector2.Zero, Vector2.One, Theme.U32(Vector4.One, hovered ? 1f : 0.75f));

        return (hovered, clicked || lineClicked);
    }

    /// <summary>The room <see cref="DrawSpot"/> takes.</summary>
    public static float SpotWidth(string text, bool interactive)
        => ImGui.CalcTextSize(text).X + (interactive ? IconGap + FlagSize : 0f);

    /// <summary>
    /// A spot of the map on its own, outside a place: its coordinates, and where they can be
    /// clicked the flag of the map after them, both one link that puts the flag there and opens the map.
    /// </summary>
    public static void DrawSpot(MapSpot spot, string text, string id, bool interactive)
    {
        if (!interactive)
        {
            ImGui.TextColored(Theme.TextMuted, text);
            return;
        }

        var (hovered, clicked) = FlaggedLine(text, id, Theme.TextMuted);
        if (hovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip(Loc.ShowOnMap(text));
        }

        if (clicked)
            ShowOnMap(spot);
    }

    /// <summary>Teleports to the aetheryte of the place, through the Teleporter plugin: says so when it is not there.</summary>
    public static void Teleport(Place place)
    {
        if (!Teleporter.TryTeleport(place.AetheryteId))
            Plugin.Notifications.AddNotification(new Notification { Content = Loc.TeleporterNeeded, Type = NotificationType.Warning });
    }

    /// <summary>Puts the flag of the map on the spot and opens the map on it.</summary>
    public static void ShowOnMap(MapSpot spot)
        => Plugin.GameGui.OpenMapWithMapLink(new MapLinkPayload(spot.TerritoryId, spot.MapId, spot.X, spot.Y));

    /// <summary>
    /// A line of text that is a link where it can be clicked: underlined under the mouse, or when
    /// lit by what it goes with. Says whether the mouse is over it and whether it was clicked.
    /// </summary>
    private static (bool Hovered, bool Clicked) Link(string text, Vector4 color, bool clickable, bool lit)
    {
        ImGui.TextColored(color, text);
        if (!clickable)
            return (false, false);

        var hovered = ImGui.IsItemHovered();
        if (hovered || lit)
        {
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            ImGui.GetWindowDrawList().AddLine(new Vector2(min.X, max.Y), max, Theme.U32(color));
        }

        return (hovered, hovered && ImGui.IsItemClicked());
    }

    private static ImTextureID? Icon(uint icon)
        => Plugin.TextureProvider.TryGetFromGameIcon(new GameIconLookup(icon), out var texture)
            ? texture.GetWrapOrEmpty().Handle
            : null;
}
