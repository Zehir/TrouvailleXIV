using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using TrouvailleXIV.Collectables;

namespace TrouvailleXIV.UI;

/// <summary>
/// The look of the plugin: a dark teal background, an apricot accent, rounded frames, and the few widgets the
/// windows are built from. Push it around a window (PreDraw / PostDraw) so its frame and title bar get it too.
/// </summary>
public static class Theme
{
    // ---------------------------------------------------------------- palette

    public static readonly Vector4 Background = Hex(0x10171B);
    public static readonly Vector4 Surface = Hex(0x1C282E);
    public static readonly Vector4 Accent = Hex(0xF2A65A);
    public static readonly Vector4 Secondary = Hex(0x5FC2CF);
    public static readonly Vector4 Text = Hex(0xE6EDEE);
    public static readonly Vector4 Good = Hex(0x6FCF8E);
    public static readonly Vector4 Warn = Hex(0xE9C46A);
    public static readonly Vector4 Bad = Hex(0xE07A7A);

    /// <summary>
    /// The state of a quest, as the color of its name and of its badge: green once the character
    /// has completed it, light blue while it is in the journal, red when it is not started.
    /// </summary>
    public static readonly Vector4 QuestCompleted = Good;
    public static readonly Vector4 QuestInProgress = Secondary;
    public static readonly Vector4 QuestNotStarted = Bad;

    // Shades derived from the colors above.
    public static readonly Vector4 Panel = Mix(Background, Surface, 0.45f);
    public static readonly Vector4 SurfaceHover = Lighten(Surface, 0.07f);
    public static readonly Vector4 SurfaceActive = Lighten(Surface, 0.13f);
    public static readonly Vector4 Track = Lighten(Surface, 0.05f);
    public static readonly Vector4 Line = Lighten(Surface, 0.10f);
    public static readonly Vector4 LineSoft = Lighten(Surface, 0.04f);
    public static readonly Vector4 AccentBright = Lighten(Accent, 0.35f);
    public static readonly Vector4 TextMuted = Mix(Text, Surface, 0.38f);
    public static readonly Vector4 TextFaint = Mix(Text, Surface, 0.60f);

    /// <summary>Colors of the source badges: a source always gets the same one.</summary>
    private static readonly Vector4[] SourceHues =
    [
        Hex(0x5FC2CF), Hex(0xF2A65A), Hex(0xB39DDB), Hex(0x6FCF8E), Hex(0xE9C46A),
        Hex(0xE58FB1), Hex(0x7FA8E8), Hex(0xC9B08A), Hex(0x8FD3B6), Hex(0xE0907A),
    ];

    private const float Radius = 6f;
    private const float BigFontScale = 1.45f;
    private const float FramePaddingX = 9f;
    private const float FramePaddingY = 5f;
    private const float BadgeIconGap = 5f;
    private const float BadgeIconInset = 4f;

    private static readonly Vector4 Clear = new(0, 0, 0, 0);

    private static IUiBuilder? uiBuilder;
    private static IFontHandle? bigFont;

    // ---------------------------------------------------------------- setup

    /// <summary>Builds the font of the titles and big figures. Call once when the plugin loads.</summary>
    public static void Initialize(IUiBuilder ui)
    {
        uiBuilder = ui;
        CreateBigFont();
        ui.DefaultFontChanged += RebuildBigFont;
    }

    public static void Dispose()
    {
        if (uiBuilder != null)
            uiBuilder.DefaultFontChanged -= RebuildBigFont;
        bigFont?.Dispose();
        bigFont = null;
        uiBuilder = null;
    }

    private static void RebuildBigFont()
    {
        bigFont?.Dispose();
        CreateBigFont();
    }

    private static void CreateBigFont()
    {
        if (uiBuilder is not { } ui)
            return;

        // Built at its own size: the default font drawn bigger would be blurred.
        bigFont = ui.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk => tk.AddDalamudDefaultFont(ui.FontDefaultSizePx * BigFontScale)));
    }

    /// <summary>Pushes the font of the titles and big figures, or nothing (null) while it is not built yet.</summary>
    public static IDisposable? PushBigFont() => bigFont is { Available: true } ? bigFont.Push() : null;

    // ---------------------------------------------------------------- helpers

    public static float Px(float value) => value * ImGuiHelpers.GlobalScale;

    public static Vector2 Px(float x, float y) => new Vector2(x, y) * ImGuiHelpers.GlobalScale;

    public static Vector4 Mix(Vector4 a, Vector4 b, float t) => a + ((b - a) * t);

    public static Vector4 Lighten(Vector4 c, float t) => new(c.X + ((1 - c.X) * t), c.Y + ((1 - c.Y) * t), c.Z + ((1 - c.Z) * t), c.W);

    /// <summary>A color for the draw list. The alpha of the current style applies, so dimmed parts stay dimmed.</summary>
    public static uint U32(Vector4 c, float alpha = 1f) => ImGui.GetColorU32(c with { W = c.W * alpha });

    public static Vector4 SourceColor(SourceType source)
        => source == SourceType.Unknown ? TextMuted : SourceHues[(int)source % SourceHues.Length];

    /// <summary>
    /// The game icon of a source, shown next to its name in the badges and in the Source filter. Most are
    /// the icons the game gives its kinds of content (the ContentType sheet).
    /// </summary>
    public static uint SourceIcon(SourceType source) => source switch
    {
        SourceType.Achievement => 61830,
        SourceType.Bozja => 61838,
        SourceType.CosmicExploration => 61852,
        SourceType.IslandSanctuary => 61847,
        SourceType.Coffer => 61843,
        SourceType.Crafting => 61816,
        SourceType.DeepDungeon => 61824,
        SourceType.Dungeon => 61801,
        SourceType.Duty => 61803, // Guildhests
        SourceType.Eureka => 61833,
        SourceType.Event => 61826,
        SourceType.Fate => 61809,
        SourceType.GoldSaucer => 61820,
        SourceType.Hunts => 61819,
        SourceType.OccultCrescent => 61851,
        SourceType.Other => 61845,
        SourceType.Premium => 61849,
        SourceType.Purchase => 61758,
        SourceType.PvP => 61806,
        SourceType.Quest => 61805, // Quest battles
        SourceType.Raid => 61802,
        SourceType.Skybuilders => 65073, // The Skybuilders' Scrip item
        SourceType.TreasureHunt => 61808,
        SourceType.Trial => 61804,
        SourceType.Venture => 61818,
        SourceType.Voyages => 61821,
        SourceType.Monsters => 61856,
        _ => 61853,
    };

    private static ImTextureID? GameIcon(uint iconId)
        => iconId != 0 && Plugin.TextureProvider.TryGetFromGameIcon(new GameIconLookup(iconId), out var texture)
            ? texture.GetWrapOrEmpty().Handle
            : null;

    private static Vector4 Hex(uint rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

    private static Vector2 Snap(Vector2 v) => new(MathF.Round(v.X), MathF.Round(v.Y));

    // ---------------------------------------------------------------- style

    /// <summary>Pushes the colors and metrics of the theme. Dispose to restore the style of Dalamud.</summary>
    public static IDisposable Push()
    {
        var colors = 0;
        var vars = 0;

        void Color(ImGuiCol target, Vector4 value)
        {
            ImGui.PushStyleColor(target, value);
            colors++;
        }

        void Var(ImGuiStyleVar target, float value)
        {
            ImGui.PushStyleVar(target, Px(value));
            vars++;
        }

        void Var2(ImGuiStyleVar target, float x, float y)
        {
            ImGui.PushStyleVar(target, Px(x, y));
            vars++;
        }

        Color(ImGuiCol.WindowBg, Background with { W = 0.97f });
        Color(ImGuiCol.ChildBg, Clear);
        Color(ImGuiCol.PopupBg, Panel with { W = 0.98f });
        Color(ImGuiCol.Border, Line);
        Color(ImGuiCol.BorderShadow, Clear);
        Color(ImGuiCol.Text, Text);
        Color(ImGuiCol.TextDisabled, TextFaint);
        Color(ImGuiCol.TitleBg, Background);
        Color(ImGuiCol.TitleBgActive, Panel);
        Color(ImGuiCol.TitleBgCollapsed, Background with { W = 0.8f });
        Color(ImGuiCol.FrameBg, Surface);
        Color(ImGuiCol.FrameBgHovered, SurfaceHover);
        Color(ImGuiCol.FrameBgActive, SurfaceActive);
        Color(ImGuiCol.Button, Surface);
        Color(ImGuiCol.ButtonHovered, SurfaceHover);
        Color(ImGuiCol.ButtonActive, SurfaceActive);
        Color(ImGuiCol.Header, Secondary with { W = 0.16f });
        Color(ImGuiCol.HeaderHovered, Secondary with { W = 0.26f });
        Color(ImGuiCol.HeaderActive, Secondary with { W = 0.34f });
        Color(ImGuiCol.Separator, Line);
        Color(ImGuiCol.SeparatorHovered, Accent with { W = 0.6f });
        Color(ImGuiCol.SeparatorActive, Accent);
        Color(ImGuiCol.CheckMark, Accent);
        Color(ImGuiCol.SliderGrab, Accent);
        Color(ImGuiCol.SliderGrabActive, AccentBright);
        Color(ImGuiCol.ResizeGrip, Accent with { W = 0.25f });
        Color(ImGuiCol.ResizeGripHovered, Accent with { W = 0.55f });
        Color(ImGuiCol.ResizeGripActive, Accent with { W = 0.85f });
        Color(ImGuiCol.ScrollbarBg, Clear);
        Color(ImGuiCol.ScrollbarGrab, Line);
        Color(ImGuiCol.ScrollbarGrabHovered, Lighten(Line, 0.12f));
        Color(ImGuiCol.ScrollbarGrabActive, Lighten(Line, 0.22f));
        Color(ImGuiCol.TableHeaderBg, Panel);
        Color(ImGuiCol.TableBorderStrong, Line);
        Color(ImGuiCol.TableBorderLight, LineSoft);
        Color(ImGuiCol.TableRowBg, Clear);
        Color(ImGuiCol.TableRowBgAlt, new Vector4(1, 1, 1, 0.025f));
        Color(ImGuiCol.TextSelectedBg, Accent with { W = 0.30f });
        Color(ImGuiCol.NavHighlight, Accent);

        Var(ImGuiStyleVar.WindowRounding, 9);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
        vars += 2;
        Var2(ImGuiStyleVar.WindowPadding, 14, 12);
        Var(ImGuiStyleVar.ChildRounding, Radius);
        Var(ImGuiStyleVar.FrameRounding, Radius);

        // Only the height here. Dalamud places its title bar buttons (settings, menu) next to the native ones
        // assuming its own horizontal frame padding: a wider one makes them overlap. See PushContent.
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(ImGui.GetStyle().FramePadding.X, Px(FramePaddingY)));
        vars++;
        Var(ImGuiStyleVar.PopupRounding, Radius);
        Var2(ImGuiStyleVar.ItemSpacing, 8, 6);
        Var(ImGuiStyleVar.ScrollbarSize, 11);
        Var(ImGuiStyleVar.ScrollbarRounding, 6);
        Var(ImGuiStyleVar.GrabRounding, 5);
        Var2(ImGuiStyleVar.CellPadding, 8, 5);

        return new Scope(colors, vars);
    }

    /// <summary>
    /// Pushes the metrics that only the content of a window may have. Hold it for the length of Draw, not
    /// longer: the title bar is laid out outside of Draw, with the metrics of Push.
    /// </summary>
    public static IDisposable PushContent()
    {
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, Px(FramePaddingX, FramePaddingY));
        return new Scope(0, 1);
    }

    private sealed class Scope(int colors, int vars) : IDisposable
    {
        private bool disposed;

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            ImGui.PopStyleVar(vars);
            ImGui.PopStyleColor(colors);
        }
    }

    // ---------------------------------------------------------------- widgets

    /// <summary>A FontAwesome glyph inline.</summary>
    public static void Icon(FontAwesomeIcon icon, Vector4 color)
    {
        ImGui.PushFont(UiBuilder.IconFont);
        ImGui.TextColored(color, icon.ToIconString());
        ImGui.PopFont();
    }

    /// <summary>The width <see cref="Icon"/> takes for a glyph.</summary>
    public static float IconWidth(FontAwesomeIcon icon)
    {
        ImGui.PushFont(UiBuilder.IconFont);
        var width = ImGui.CalcTextSize(icon.ToIconString()).X;
        ImGui.PopFont();
        return width;
    }

    /// <summary>A FontAwesome glyph on a draw list.</summary>
    public static void DrawIcon(ImDrawListPtr draw, Vector2 pos, FontAwesomeIcon icon, Vector4 color)
    {
        ImGui.PushFont(UiBuilder.IconFont);
        draw.AddText(pos, U32(color), icon.ToIconString());
        ImGui.PopFont();
    }

    /// <summary>A square button showing only a glyph, with a tooltip. Lit in the accent color when active.</summary>
    public static bool IconButton(string id, FontAwesomeIcon icon, string tooltip, bool active = false)
    {
        var size = new Vector2(ImGui.GetFrameHeight());
        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();

        if (active)
        {
            draw.AddRectFilled(pos, pos + size, U32(Accent, hovered ? 0.24f : 0.16f), Px(Radius));
            draw.AddRect(pos, pos + size, U32(Accent, 0.7f), Px(Radius));
        }
        else if (hovered)
        {
            draw.AddRectFilled(pos, pos + size, U32(SurfaceHover), Px(Radius));
        }

        ImGui.PushFont(UiBuilder.IconFont);
        var glyph = icon.ToIconString();
        var glyphSize = ImGui.CalcTextSize(glyph);
        draw.AddText(Snap(pos + ((size - glyphSize) / 2)), U32(active ? AccentBright : hovered ? Text : TextMuted), glyph);
        ImGui.PopFont();

        if (hovered)
            ImGui.SetTooltip(tooltip);
        return clicked;
    }

    public static float SegmentedWidth(string[] labels)
    {
        var width = 0f;
        foreach (var label in labels)
            width += ImGui.CalcTextSize(label).X + Px(24);
        return width;
    }

    /// <summary>A pill split into choices, the selected one lit in the accent color. True when the choice changed.</summary>
    public static bool Segmented(string id, ref int selected, string[] labels)
    {
        var height = ImGui.GetFrameHeight();
        var rounding = height / 2;
        var origin = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(origin, origin + new Vector2(SegmentedWidth(labels), height), U32(Surface), rounding);

        var changed = false;
        for (var i = 0; i < labels.Length; i++)
        {
            var textSize = ImGui.CalcTextSize(labels[i]);
            var size = new Vector2(textSize.X + Px(24), height);
            var pos = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton($"{id}{i}", size) && selected != i)
            {
                selected = i;
                changed = true;
            }

            var hovered = ImGui.IsItemHovered();
            var on = selected == i;
            if (on)
            {
                draw.AddRectFilled(pos, pos + size, U32(Accent, hovered ? 0.26f : 0.18f), rounding);
                draw.AddRect(pos, pos + size, U32(Accent, 0.7f), rounding);
            }

            draw.AddText(Snap(pos + ((size - textSize) / 2)), U32(on ? AccentBright : hovered ? Text : TextMuted), labels[i]);
            if (i < labels.Length - 1)
                ImGui.SameLine(0, 0);
        }

        return changed;
    }

    /// <summary>The width of a filter pill showing this text.</summary>
    public static float FilterComboWidth(string preview)
        => ImGui.CalcTextSize(preview).X + (ImGui.GetStyle().FramePadding.X * 2) + ImGui.GetFrameHeight();

    /// <summary>
    /// A filter as a pill: quiet while it filters nothing, lit in the accent color once it does. Fitted to its text.
    /// Returns true when its list is open: fill it, then call ImGui.EndCombo().
    /// </summary>
    public static bool BeginFilterCombo(string id, string preview, bool active)
    {
        var height = ImGui.GetFrameHeight();
        ImGui.SetNextItemWidth(FilterComboWidth(preview));

        // Popped before the list is filled: its entries keep the colors of the theme.
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, height / 2);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, active ? 1f : 0f);
        ImGui.PushStyleColor(ImGuiCol.Button, Clear);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Clear);
        ImGui.PushStyleColor(ImGuiCol.Border, active ? Accent with { W = 0.7f } : Line);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, active ? Accent with { W = 0.16f } : Surface);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, active ? Accent with { W = 0.24f } : SurfaceHover);
        ImGui.PushStyleColor(ImGuiCol.Text, active ? AccentBright : TextMuted);
        // As tall as its entries, as far as the screen allows: no scrolling in a short list.
        var open = ImGui.BeginCombo(id, preview, ImGuiComboFlags.HeightLargest);
        ImGui.PopStyleColor(6);
        ImGui.PopStyleVar(2);
        return open;
    }

    /// <summary>
    /// An entry of a filter list, with a mark in front: round when picking it replaces the choice, square when
    /// it is one of several (<paramref name="box"/>). True when clicked. The list stays open when
    /// <paramref name="keepOpen"/> is set, to pick more. With an <paramref name="icon"/>, that game icon goes
    /// between the mark and the label; 0 leaves its room empty, so the labels of a list stay aligned.
    /// An entry that stands for several others is <paramref name="partial"/> when only some of them are
    /// picked: its mark then holds a dash.
    /// </summary>
    public static bool FilterOption(string label, bool selected, bool box, bool keepOpen, uint? icon = null, bool partial = false)
    {
        var textSize = ImGui.CalcTextSize(label);
        var mark = MathF.Round(ImGui.GetFontSize() * 0.8f);
        var gap = ImGui.GetStyle().ItemInnerSpacing.X + Px(2);
        var pos = ImGui.GetCursorScreenPos();

        // The label is drawn here, after the mark: the entry is given its width so the list still fits it.
        var slot = icon != null ? textSize.Y : 0f;
        var labelX = Px(2) + mark + gap + (icon != null ? slot + gap : 0f);
        var width = Math.Max(labelX + textSize.X, ImGui.GetContentRegionAvail().X);
        var flags = keepOpen ? ImGuiSelectableFlags.DontClosePopups : ImGuiSelectableFlags.None;
        var clicked = ImGui.Selectable($"##{label}", selected, flags, new Vector2(width, textSize.Y));
        var hovered = ImGui.IsItemHovered();

        var draw = ImGui.GetWindowDrawList();
        var min = Snap(pos + new Vector2(Px(2), (textSize.Y - mark) / 2));
        var center = min + new Vector2(mark / 2);
        partial &= !selected;
        var outline = U32(selected || partial ? Accent : hovered ? Text : TextMuted);
        if (partial)
            draw.AddLine(center - new Vector2(mark * 0.26f, 0), center + new Vector2(mark * 0.26f, 0), U32(Accent), Px(1.5f));

        if (box)
        {
            var rounding = Px(2);
            if (selected)
            {
                draw.AddRectFilled(min, min + new Vector2(mark), U32(Accent), rounding);
                var tick = U32(Background);
                var knee = min + new Vector2(mark * 0.42f, mark * 0.72f);
                draw.AddLine(min + new Vector2(mark * 0.2f, mark * 0.5f), knee, tick, Px(1.5f));
                draw.AddLine(knee, min + new Vector2(mark * 0.8f, mark * 0.26f), tick, Px(1.5f));
            }
            else
            {
                draw.AddRect(min, min + new Vector2(mark), outline, rounding);
            }
        }
        else
        {
            draw.AddCircle(center, mark / 2, outline);
            if (selected)
                draw.AddCircleFilled(center, mark * 0.26f, U32(Accent));
        }

        if (icon is { } iconId && GameIcon(iconId) is { } texture)
        {
            var iconMin = Snap(pos + new Vector2(Px(2) + mark + gap, 0));
            draw.AddImage(texture, iconMin, iconMin + new Vector2(slot));
        }

        draw.AddText(pos + new Vector2(labelX, 0), U32(selected ? AccentBright : Text), label);
        return clicked;
    }

    /// <summary>How far to indent the entries under one that stands for them: their mark goes under its label.</summary>
    public static float FilterOptionIndent => MathF.Round(ImGui.GetFontSize() * 0.8f) + ImGui.GetStyle().ItemInnerSpacing.X + Px(2);

    /// <summary>An outlined button, for the actions that should not stand out.</summary>
    public static bool GhostButton(string label)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1f);
        ImGui.PushStyleColor(ImGuiCol.Button, Clear);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Accent with { W = 0.14f });
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Accent with { W = 0.26f });
        ImGui.PushStyleColor(ImGuiCol.Border, Accent with { W = 0.55f });
        var clicked = ImGui.Button(label);
        ImGui.PopStyleColor(4);
        ImGui.PopStyleVar();
        return clicked;
    }

    /// <summary>The size of a badge. Its game icon, when it has one, is as tall as its text and sits closer to the edge.</summary>
    public static Vector2 BadgeSize(string label, uint icon = 0)
    {
        var text = ImGui.CalcTextSize(label);
        return text + (Px(8, 1) * 2) + new Vector2(icon != 0 ? text.Y + Px(BadgeIconGap - BadgeIconInset) : 0f, 0f);
    }

    /// <summary>A rounded pill for counts, states and attributes, with a game icon before its text when given one.</summary>
    public static void Badge(string label, Vector4 color, uint icon = 0)
    {
        var size = BadgeSize(label, icon);
        if (ImGui.IsRectVisible(size))
        {
            var pos = ImGui.GetCursorScreenPos();
            var draw = ImGui.GetWindowDrawList();
            draw.AddRectFilled(pos, pos + size, U32(color, 0.16f), size.Y / 2);
            draw.AddRect(pos, pos + size, U32(color, 0.55f), size.Y / 2);
            var at = pos + Px(8, 1);
            if (icon != 0)
            {
                var side = ImGui.GetTextLineHeight();
                at.X -= Px(BadgeIconInset);
                if (GameIcon(icon) is { } texture)
                {
                    var iconMin = Snap(at);
                    draw.AddImage(texture, iconMin, iconMin + new Vector2(side));
                }

                at.X += side + Px(BadgeIconGap);
            }

            draw.AddText(Snap(at), U32(Lighten(color, 0.15f)), label);
        }

        ImGui.Dummy(size);
    }

    /// <summary>A badge to click, which lights up under the mouse. True when clicked.</summary>
    public static bool BadgeButton(string id, string label, Vector4 color)
    {
        var size = BadgeSize(label);
        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(pos, pos + size, U32(color, hovered ? 0.3f : 0.16f), size.Y / 2);
        draw.AddRect(pos, pos + size, U32(color, hovered ? 0.8f : 0.55f), size.Y / 2);
        draw.AddText(Snap(pos + Px(8, 1)), U32(Lighten(color, hovered ? 0.3f : 0.15f)), label);
        return clicked;
    }

    /// <summary>A figure on a card: small caption, big value, a line of detail. The accent colors its top edge.</summary>
    public static void StatCard(string caption, string value, string detail, Vector4 accent, float width)
    {
        var draw = ImGui.GetWindowDrawList();
        var pos = ImGui.GetCursorScreenPos();
        var pad = Px(11, 8);
        var line = ImGui.GetTextLineHeight();

        float valueHeight;
        using (PushBigFont())
            valueHeight = ImGui.GetTextLineHeight();

        var size = new Vector2(width, (pad.Y * 2) + line + valueHeight + line + Px(4));
        var radius = Px(Radius);
        draw.AddRectFilled(pos, pos + size, U32(Surface, 0.8f), radius);
        draw.AddRect(pos, pos + size, U32(Line, 0.8f), radius);
        draw.AddRectFilled(new Vector2(pos.X + radius, pos.Y), new Vector2(pos.X + size.X - radius, pos.Y + Px(2)), U32(accent, 0.9f));

        // A narrow window leaves the cards less room than their texts need: cut them at the card.
        draw.PushClipRect(pos, pos + size, true);
        var at = Snap(pos + pad);
        draw.AddText(at, U32(TextMuted), caption.ToUpperInvariant());
        at.Y += MathF.Round(line + Px(2));
        using (PushBigFont())
            draw.AddText(at, U32(Text), value);
        at.Y += MathF.Round(valueHeight + Px(2));
        draw.AddText(at, U32(TextFaint), detail);
        draw.PopClipRect();

        ImGui.Dummy(size);
    }

    /// <summary>The height of a progress bar that carries its figures: one line of text.</summary>
    public static float LabelledBarHeight => ImGui.GetTextLineHeight();

    /// <summary>How wide a progress bar must be to hold its figures, and never less than the given width.</summary>
    public static float LabelledBarWidth(string label, float minWidth)
        => Math.Max(minWidth, ImGui.CalcTextSize(label).X + Px(12));

    /// <summary>
    /// The progress bar of the plugin, drawn between two corners, in the color of its share done. With a label,
    /// its figures are written in its middle: dark over the part done, light over the rest, so they read on both.
    /// </summary>
    public static void DrawBar(ImDrawListPtr draw, Vector2 min, Vector2 max, float fraction, string? label = null)
    {
        fraction = Math.Clamp(fraction, 0f, 1f);
        var rounding = Math.Min((max.Y - min.Y) / 2, Px(4));
        var split = min.X + ((max.X - min.X) * fraction);
        draw.AddRectFilled(min, max, U32(Track), rounding);
        if (fraction > 0)
            draw.AddRectFilled(min, new Vector2(split, max.Y), U32(ProgressColor(fraction)), rounding);

        if (string.IsNullOrEmpty(label))
            return;

        var size = ImGui.CalcTextSize(label);
        var at = new Vector2(MathF.Round((min.X + max.X - size.X) / 2), MathF.Round((min.Y + max.Y - size.Y) / 2));
        if (fraction > 0)
        {
            draw.PushClipRect(min, new Vector2(split, max.Y), true);
            draw.AddText(at, U32(Background), label);
            draw.PopClipRect();
        }

        if (fraction < 1)
        {
            draw.PushClipRect(new Vector2(split, min.Y), max, true);
            draw.AddText(at, U32(Text), label);
            draw.PopClipRect();
        }
    }

    /// <summary>A progress bar as an item of the layout.</summary>
    public static void ProgressBar(float fraction, float width, float height, string? label = null)
    {
        var pos = ImGui.GetCursorScreenPos();
        DrawBar(ImGui.GetWindowDrawList(), pos, pos + new Vector2(width, height), fraction, label);
        ImGui.Dummy(new Vector2(width, height));
    }

    /// <summary>
    /// A progress bar of several colors, as an item of the layout: each part is a share of the whole that holds
    /// the ones before it (completed, within cleared, within unlocked), and only what it adds shows in its color.
    /// </summary>
    public static void StackedBar(float width, float height, (float Fraction, Vector4 Color)[] parts)
    {
        var min = ImGui.GetCursorScreenPos();
        DrawStackedBar(ImGui.GetWindowDrawList(), min, min + new Vector2(width, height), parts);
        ImGui.Dummy(new Vector2(width, height));
    }

    /// <summary>The same bar, drawn between two corners.</summary>
    public static void DrawStackedBar(ImDrawListPtr draw, Vector2 min, Vector2 max, (float Fraction, Vector4 Color)[] parts, string? label = null)
    {
        var width = max.X - min.X;
        var rounding = Math.Min((max.Y - min.Y) / 2, Px(4));
        draw.AddRectFilled(min, max, U32(Track), rounding);

        // The widest first: each narrower one is drawn over it.
        var filled = 0f;
        for (var i = parts.Length - 1; i >= 0; i--)
        {
            var fraction = Math.Clamp(parts[i].Fraction, 0f, 1f);
            filled = Math.Max(filled, fraction);
            if (fraction > 0)
                draw.AddRectFilled(min, new Vector2(min.X + (width * fraction), max.Y), U32(parts[i].Color), rounding);
        }

        if (string.IsNullOrEmpty(label))
            return;

        // Dark over the colored parts, light over the track.
        var size = ImGui.CalcTextSize(label);
        var at = new Vector2(MathF.Round((min.X + max.X - size.X) / 2), MathF.Round((min.Y + max.Y - size.Y) / 2));
        var split = min.X + (width * filled);
        if (filled > 0)
        {
            draw.PushClipRect(min, new Vector2(split, max.Y), true);
            draw.AddText(at, U32(Background), label);
            draw.PopClipRect();
        }

        if (filled < 1)
        {
            draw.PushClipRect(new Vector2(split, min.Y), max, true);
            draw.AddText(at, U32(Text), label);
            draw.PopClipRect();
        }
    }

    /// <summary>The color of a progress bar: the accent once the collection is complete.</summary>
    public static Vector4 ProgressColor(float fraction) => fraction >= 1f ? Accent : Good;

    /// <summary>A thin line across the available width, with a little room around it.</summary>
    public static void Rule()
    {
        var pos = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var y = MathF.Round(pos.Y + Px(2));
        ImGui.GetWindowDrawList().AddLine(new Vector2(pos.X, y), new Vector2(pos.X + width, y), U32(Line));
        ImGui.Dummy(new Vector2(width, Px(5)));
    }

    /// <summary>A muted message in the middle of the room left: loading, nothing to show.</summary>
    public static void CenteredHint(string text, FontAwesomeIcon? icon = null)
    {
        var available = ImGui.GetContentRegionAvail();
        var origin = ImGui.GetCursorPos();
        var textSize = ImGui.CalcTextSize(text);
        var y = origin.Y + Math.Max(0, (available.Y - (textSize.Y * 3)) / 2);

        if (icon is { } glyph)
        {
            ImGui.PushFont(UiBuilder.IconFont);
            var glyphSize = ImGui.CalcTextSize(glyph.ToIconString());
            ImGui.PopFont();
            ImGui.SetCursorPos(new Vector2(origin.X + Math.Max(0, (available.X - glyphSize.X) / 2), y));
            Icon(glyph, TextFaint);
            y = ImGui.GetCursorPosY();
        }

        ImGui.SetCursorPos(new Vector2(origin.X + Math.Max(0, (available.X - textSize.X) / 2), y));
        ImGui.TextColored(TextMuted, text);
    }
}
