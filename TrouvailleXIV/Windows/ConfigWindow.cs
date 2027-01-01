using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Windows;

public sealed class ConfigWindow : Window
{
    private readonly Configuration configuration;

    public ConfigWindow(Plugin plugin) : base($"TrouvailleXIV - {Loc.Settings}###Config")
    {
        configuration = plugin.Configuration;
        Flags = ImGuiWindowFlags.AlwaysAutoResize;
    }

    public override void Draw()
    {
        ImGui.TextUnformatted(Loc.NoSettingsYet);
    }
}
