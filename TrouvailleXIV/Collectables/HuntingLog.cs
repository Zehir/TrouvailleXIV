using System;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// Progress of the hunting log, which the unlock state of Dalamud does not cover: it is read
/// from the game client. A log (one per class or grand company) has ranks of ten entries; the
/// client only keeps the kill counts of the rank in progress, the ranks below it being complete.
/// </summary>
internal static unsafe class HuntingLog
{
    public const int EntriesPerRank = 10;

    /// <param name="log">Index of the log, as in the MonsterNote column of the ClassJob sheet.</param>
    /// <param name="rank">Rank of the entry, from 0.</param>
    /// <param name="entry">Position of the entry in its rank, from 0.</param>
    /// <param name="target">Position of the monster in its entry, from 0.</param>
    /// <param name="required">Kills asked of that monster.</param>
    /// <returns>The kills done, from 0 to <paramref name="required"/>.</returns>
    public static int Kills(int log, int rank, int entry, int target, byte required)
    {
        var manager = MonsterNoteManager.Instance();
        if (manager == null)
            return 0;

        var logs = manager->RankData;
        if (log < 0 || log >= logs.Length)
            return 0;

        ref var progress = ref logs[log];
        if (rank != progress.Rank)
            return rank < progress.Rank ? required : 0;

        var kills = progress.RankData[entry].Counts;
        return target < kills.Length ? Math.Min(kills[target], required) : 0;
    }
}
