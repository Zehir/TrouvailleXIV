using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace TrouvailleXIV.Windows;

public sealed class ConfigWindow : Window
{
    private readonly Configuration configuration;

    public ConfigWindow(Plugin plugin) : base("TrouvailleXIV - Settings##Config")
    {
        configuration = plugin.Configuration;
        Flags = ImGuiWindowFlags.AlwaysAutoResize;
    }

    public override void Draw()
    {
        ImGui.TextUnformatted("No settings yet.");
    }
}
