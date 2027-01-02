using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Dalamud.Game;
using Dalamud.Plugin.Ipc;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV;

/// <summary>
/// Asks the Orchestrion plugin (https://github.com/perchbirdd/OrchestrionPlugin) which music the
/// game is playing, and its title: the game names its music by a number and a file alone, and
/// that plugin has a title for each. Nothing is known while it is not installed and loaded.
/// </summary>
internal static class OrchestrionPlugin
{
    /// <summary>The name Dalamud knows the plugin by.</summary>
    private const string InternalName = "orchestrion";

    /// <summary>How long an answer is kept: the plugin is not asked on every frame.</summary>
    private static readonly TimeSpan Kept = TimeSpan.FromMilliseconds(500);

    private static ICallGateSubscriber<int>? currentSong;
    private static ICallGateSubscriber<int, Song?>? songInfo;
    private static long askedAt;
    private static int song;
    private static string title = string.Empty;
    private static string englishTitle = string.Empty;
    private static IReadOnlyList<string> titles = [];

    /// <summary>What the plugin answers of a music, of which the titles alone are read: one per language, by its code.</summary>
    private sealed class Song
    {
        public Dictionary<string, SongTitles>? Strings { get; set; }
    }

    private sealed class SongTitles
    {
        public string? Name { get; set; }

        public string? AlternateName { get; set; }
    }

    /// <summary>Whether the plugin is there to answer: installed, and loaded.</summary>
    private static bool Available
        => Plugin.PluginInterface.InstalledPlugins.Any(plugin => plugin.IsLoaded && plugin.InternalName == InternalName);

    /// <summary>
    /// The title of the music the game is playing, in the interface language when the plugin has
    /// it, else in English. Empty when the plugin is not loaded, or has no title for that music.
    /// </summary>
    public static string CurrentTitle
    {
        get
        {
            if (askedAt != 0 && Stopwatch.GetElapsedTime(askedAt) < Kept)
                return title;

            askedAt = Stopwatch.GetTimestamp();
            try
            {
                Ask();
            }
            catch (Exception)
            {
                // The plugin is not ready, or answers something else than expected: nothing is known.
                (song, title, englishTitle, titles) = (0, string.Empty, string.Empty, []);
            }

            return title;
        }
    }

    /// <summary>
    /// Every title the plugin has of that music: its title and its other title, in the interface
    /// language and in English. What a roll of the same music is found by. Empty when nothing is known.
    /// </summary>
    public static IReadOnlyList<string> CurrentTitles
    {
        get
        {
            _ = CurrentTitle;
            return titles;
        }
    }

    private static void Ask()
    {
        if (!Available)
        {
            (song, title, englishTitle, titles) = (0, string.Empty, string.Empty, []);
            return;
        }

        currentSong ??= Plugin.PluginInterface.GetIpcSubscriber<int>("Orch.CurrentSong");
        var playing = currentSong.InvokeFunc();
        if (playing == song)
            return;

        songInfo ??= Plugin.PluginInterface.GetIpcSubscriber<int, Song?>("Orch.SongInfo");
        var named = playing == 0 ? null : songInfo.InvokeFunc(playing)?.Strings;
        var code = Loc.Language switch
        {
            ClientLanguage.French => "fr",
            ClientLanguage.German => "de",
            ClientLanguage.Japanese => "ja",
            _ => "en",
        };
        string Title(string language) => named != null && named.TryGetValue(language, out var found) ? found.Name ?? string.Empty : string.Empty;
        string Other(string language) => named != null && named.TryGetValue(language, out var found) ? found.AlternateName ?? string.Empty : string.Empty;
        englishTitle = Title("en");
        titles = new[] { Title(code), englishTitle, Other(code), Other("en") }.Where(t => t.Length > 0).Distinct().ToList();
        (song, title) = (playing, Title(code) is { Length: > 0 } translated ? translated : englishTitle);
    }
}
