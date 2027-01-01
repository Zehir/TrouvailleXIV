using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using TrouvailleXIV.Localization;
using TrouvailleXIV.UI;

namespace TrouvailleXIV.Windows;

public sealed class ConfigWindow : Window
{
    private readonly Configuration configuration;
    private IDisposable? themeScope;

    public ConfigWindow(Plugin plugin) : base($"TrouvailleXIV - {Loc.Settings}###Config")
    {
        configuration = plugin.Configuration;
        Flags = ImGuiWindowFlags.AlwaysAutoResize;
    }

    public override void PreDraw() => themeScope = Theme.Push();

    public override void PostDraw()
    {
        themeScope?.Dispose();
        themeScope = null;
    }

    public override void Draw()
    {
        using var content = Theme.PushContent();
        ImGui.TextColored(Theme.TextMuted, Loc.NoSettingsYet);
    }
}
