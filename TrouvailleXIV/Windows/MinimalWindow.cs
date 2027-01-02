using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using TrouvailleXIV.Localization;
using TrouvailleXIV.UI;

namespace TrouvailleXIV.Windows;

/// <summary>
/// The minimal window: a small list to keep on the side of the screen while playing, in place
/// of the main window. It shows the collection the main window is on, under its filters: the
/// icon and the name of each entry, the rest in the tooltip. The main window draws its content.
/// </summary>
public sealed class MinimalWindow : Window
{
    /// <summary>The name ImGui knows the window by, whatever its title says.</summary>
    private const string Id = "###TrouvailleXIVMinimal";

    private readonly MainWindow main;
    private IDisposable? themeScope;

    public MinimalWindow(Plugin plugin, MainWindow main) : base($"TrouvailleXIV{Id}")
    {
        this.main = main;

        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.ExpandAlt,
            IconOffset = new Vector2(2, 1),
            Click = _ => plugin.ShowMainUi(),
            ShowTooltip = () => ImGui.SetTooltip(Loc.BackToMainWindow),
        });

        Size = new Vector2(230, 420);
        SizeCondition = ImGuiCond.FirstUseEver;
        PositionCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(140, 100),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void OnOpen()
    {
        // The first time, against the right edge of the game window, a third of the way down.
        // Dalamud scales the size of a window, not its position.
        var viewport = ImGuiHelpers.MainViewport;
        var scale = ImGuiHelpers.GlobalScale;
        Position = viewport.Pos + new Vector2(Math.Max(0f, viewport.Size.X - ((Size!.Value.X + 20) * scale)), MathF.Round(viewport.Size.Y / 3));
    }

    public override void PreDraw()
    {
        // The title is the collection shown and its count: the list has no header of its own.
        WindowName = $"{main.MinimalTitle}{Id}";
        themeScope = Theme.Push();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Theme.Px(6, 6));
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar();
        themeScope?.Dispose();
        themeScope = null;
    }

    public override void Draw() => main.DrawMinimal();
}
