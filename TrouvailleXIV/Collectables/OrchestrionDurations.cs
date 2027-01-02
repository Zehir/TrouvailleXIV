using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Lumina.Excel.Sheets;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// Reads how long each orchestrion roll lasts, from its sound file (<see cref="ScdFile"/>): no
/// sheet says it. The files are some 1.2 GB together, so they are read once, off the draw thread
/// and only when the rolls are first shown, then kept in a file of the plugin until the game is
/// patched.
/// </summary>
internal static class OrchestrionDurations
{
    private const string CacheFile = "orchestrion-durations.json";

    private static readonly CancellationTokenSource Stopping = new();
    private static Task? reading;
    private static int revision;

    /// <summary>Goes up when durations have been read: what is sorted on them is to be sorted again.</summary>
    public static int Revision => Volatile.Read(ref revision);

    /// <summary>What is kept between two sessions: the durations in seconds, by roll, and the game they were read from.</summary>
    private sealed record Cache(string Game, Dictionary<uint, int> Seconds);

    /// <summary>Gives the rolls their duration, in the background. Does nothing once it has been asked.</summary>
    public static void Read(IReadOnlyList<Collectable> rolls)
    {
        if (reading != null || rolls.Count == 0)
            return;

        reading = Task.Run(() =>
        {
            try
            {
                Fill(rolls, Stopping.Token);
            }
            catch (Exception e)
            {
                Plugin.Log.Warning(e, "Could not read the durations of the orchestrion rolls");
            }

            Interlocked.Increment(ref revision);
        });
    }

    /// <summary>Stops the reading, when the plugin is unloaded.</summary>
    public static void Stop() => Stopping.Cancel();

    private static void Fill(IReadOnlyList<Collectable> rolls, CancellationToken stopping)
    {
        var data = Plugin.DataManager;

        // The files change with the game alone: what was read from this version of it still holds.
        var game = string.Join(" ", data.GameData.Repositories.OrderBy(r => r.Key).Select(r => $"{r.Key}:{r.Value.Version}"));
        var path = Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), CacheFile);
        var known = Load(path) is { } cache && cache.Game == game ? cache.Seconds : [];

        var files = data.GetExcelSheet<OrchestrionPath>();
        var read = 0;
        foreach (var roll in rolls)
        {
            if (stopping.IsCancellationRequested)
                return;

            if (!known.TryGetValue(roll.Id, out var seconds))
            {
                var file = files.GetRowOrDefault(roll.Id)?.File.ExtractText() ?? string.Empty;
                seconds = file.Length > 0 && data.GetFile(file) is { } sound ? (int)Math.Round(ScdFile.Seconds(sound.Data)) : 0;
                known[roll.Id] = seconds;
                read++;
            }

            roll.Duration = seconds;
        }

        if (read == 0)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(new Cache(game, known)));
    }

    private static Cache? Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<Cache>(File.ReadAllText(path)) : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            // A file that cannot be read is written again.
            return null;
        }
    }
}
