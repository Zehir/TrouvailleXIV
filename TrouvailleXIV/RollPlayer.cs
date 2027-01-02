using System;
using System.Diagnostics;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace TrouvailleXIV;

/// <summary>
/// Plays an orchestrion roll the way the game lets one be sampled: its own sound file, by the
/// orchestrion of the game, on the client alone. The roll does not have to be owned. What is
/// playing is asked of the game first, so that a sample the game or another plugin started is
/// seen as well, then remembered from the last click: see <see cref="Playing"/>.
/// </summary>
internal static unsafe class RollPlayer
{
    // The roll last played from here, and when: the game does not say how far into a sample it is.
    private static uint started;
    private static long startedAt;

    // The roll played from here that has not been stopped since, and whether the game has said it
    // was sampling it: once it has, the day it no longer does is the day the roll is over.
    private static uint current;
    private static bool confirmed;

    /// <summary>Whether a roll can be played: the game samples one where the character stands.</summary>
    public static bool Available => Plugin.ClientState.IsLoggedIn;

    /// <summary>The roll the game says it is sampling (Orchestrion row), 0 when it says none.</summary>
    private static uint Sampled
    {
        get
        {
            var manager = OrchestrionManager.Instance();
            var sample = OrchestrionSampleState.Instance();
            return manager != null && sample != null && manager->Mode == OrchestrionMode.Sampling ? sample->TrackId : 0u;
        }
    }

    /// <summary>
    /// The roll playing (Orchestrion row), 0 when there is none. A roll played from here is the
    /// one playing until it is stopped, whatever the game reports meanwhile: the game is only
    /// believed when it says our roll is over after having said it was sampling it. With nothing
    /// played from here, it is the roll the game says it is sampling, whoever started it.
    /// </summary>
    public static uint Playing
    {
        get
        {
            var sampled = Sampled;
            if (current == 0)
                return sampled;

            if (sampled == current)
                confirmed = true;
            else if (confirmed)
            {
                // The game was sampling our roll and no longer is: it is over, or something took its place.
                (current, confirmed) = (0, false);
                return sampled;
            }

            return current;
        }
    }

    /// <summary>The roll last played from here, playing or not: 0 when none was.</summary>
    public static uint Last => started;

    /// <summary>
    /// How far into the roll the music is: what the game says of the sound it plays, when it is
    /// the sound of that roll; else the time since the roll was played from here. Null when
    /// nothing plays, or when neither is known.
    /// </summary>
    public static TimeSpan? Elapsed
    {
        get
        {
            var playing = Playing;
            if (playing == 0)
                return null;

            var real = SoundElapsed(playing);
            if (real.HasValue != fromGame)
            {
                fromGame = real.HasValue;
                Plugin.Log.Debug($"Orchestrion roll {playing}: the time is {(fromGame ? "the one of the game" : "counted from the click")}");
            }

            return real ?? (playing == started ? Stopwatch.GetElapsedTime(startedAt) : null);
        }
    }

    /// <summary>Whether the time last given was the one of the game: logged when it changes.</summary>
    private static bool fromGame;

    // The sound file of a roll, as the OrchestrionPath sheet names it: kept for the roll asked last.
    private static uint fileOf;
    private static string file = string.Empty;

    /// <summary>
    /// How long the sound of the orchestrion of the game has been playing, when that sound is the
    /// file of the roll. Null when the orchestrion holds no sound, another one, or one that has
    /// not started: the game then says 0, which the time since the click stands in for.
    /// </summary>
    private static TimeSpan? SoundElapsed(uint roll)
    {
        var manager = OrchestrionManager.Instance();
        if (manager == null || manager->SoundData == null)
            return null;

        var sound = manager->SoundData;
        if (!sound->IsActive || !sound->IsPlaying())
            return null;

        if (fileOf != roll)
            (fileOf, file) = (roll, Plugin.DataManager.GetExcelSheet<OrchestrionPath>().GetRowOrDefault(roll)?.File.ExtractText() ?? string.Empty);

        if (file.Length == 0 || !string.Equals(sound->GetFileName().ToString(), file, StringComparison.OrdinalIgnoreCase))
            return null;

        var seconds = sound->GetElapsedTime();
        return seconds > 0 && float.IsFinite(seconds) ? TimeSpan.FromSeconds(seconds) : null;
    }

    public static void Play(uint roll)
    {
        if (!Available || roll == 0 || roll > ushort.MaxValue)
            return;

        OrchestrionManager.PlaySample((ushort)roll);
        (started, current, confirmed) = (roll, roll, false);
        startedAt = Stopwatch.GetTimestamp();

        // What the game says right after: tells a roll it does not report from one it does.
        var manager = OrchestrionManager.Instance();
        var sample = OrchestrionSampleState.Instance();
        Plugin.Log.Debug($"Orchestrion roll {roll} played: mode {(manager != null ? manager->Mode.ToString() : "none")}, sampled {(sample != null ? sample->TrackId : 0)}");
    }

    public static void Stop()
    {
        if (current != 0 || Sampled != 0)
            OrchestrionManager.StopSample();
        (current, confirmed) = (0, false);
    }

    /// <summary>Plays the roll, or stops it when it is the one playing.</summary>
    public static void Toggle(uint roll)
    {
        if (Playing == roll)
            Stop();
        else
            Play(roll);
    }

    /// <summary>Stops what was started from here, when the plugin is unloaded: nothing else would.</summary>
    public static void Dispose()
    {
        if (current != 0)
            OrchestrionManager.StopSample();
        (current, confirmed) = (0, false);
    }
}
