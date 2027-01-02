using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using TrouvailleXIV.Collectables;
using TrouvailleXIV.Localization;
using TrouvailleXIV.UI;
using TrouvailleXIV.Windows;

namespace TrouvailleXIV;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/trouvaille";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static IUnlockState UnlockState { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IGameConfig GameConfig { get; private set; } = null!;
    [PluginService] internal static INotificationManager Notifications { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static ISeStringEvaluator SeStringEvaluator { get; private set; } = null!;

    public Configuration Configuration { get; }

    private readonly WindowSystem windowSystem = new("TrouvailleXIV");
    private readonly MainWindow mainWindow;
    private readonly MinimalWindow minimalWindow;
    private readonly ConfigWindow configWindow;

    public Plugin()
    {
        // The interface follows the language of the game client.
        Loc.Setup(DataManager);

        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        Theme.Initialize(PluginInterface.UiBuilder);

        mainWindow = new MainWindow(this);
        minimalWindow = new MinimalWindow(this, mainWindow);
        configWindow = new ConfigWindow(this);
        windowSystem.AddWindow(mainWindow);
        windowSystem.AddWindow(minimalWindow);
        windowSystem.AddWindow(configWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = Loc.CommandHelp,
        });

        PluginInterface.UiBuilder.Draw += windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;

        // Nothing else stops the roll the window plays, nor the reading of the sound files.
        RollPlayer.Dispose();
        OrchestrionDurations.Stop();

        CommandManager.RemoveHandler(CommandName);
        windowSystem.RemoveAllWindows();
        Theme.Dispose();
    }

    /// <summary>
    /// What the command and the button of the plugin installer do: closes the window that is open,
    /// the main one or the minimal one, else opens the one that was used last.
    /// </summary>
    public void ToggleMainUi()
    {
        if (mainWindow.IsOpen || minimalWindow.IsOpen)
        {
            mainWindow.IsOpen = false;
            minimalWindow.IsOpen = false;
        }
        else if (Configuration.Minimal)
        {
            minimalWindow.IsOpen = true;
        }
        else
        {
            mainWindow.IsOpen = true;
        }
    }

    public void ToggleConfigUi() => configWindow.Toggle();

    /// <summary>Trades the main window for the minimal one, which shows the collection it was on.</summary>
    public void ShowMinimalUi()
    {
        mainWindow.IsOpen = false;
        minimalWindow.IsOpen = true;
        RememberMinimal(true);
    }

    /// <summary>Trades the minimal window for the main one.</summary>
    public void ShowMainUi()
    {
        minimalWindow.IsOpen = false;
        mainWindow.IsOpen = true;
        RememberMinimal(false);
    }

    private void RememberMinimal(bool minimal)
    {
        if (Configuration.Minimal == minimal)
            return;

        Configuration.Minimal = minimal;
        Configuration.Save();
    }

    private void OnCommand(string command, string args) => ToggleMainUi();
}
