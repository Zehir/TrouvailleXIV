using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // The sheets do not date the clients. The patch of what a client asks for stands for it, but
    // for the clients the data set dates wrong (SatisfactionNpc row, then the patch).
    private static readonly Dictionary<uint, decimal> ClientPatches = new() { [8] = 6.15m };

    /// <summary>
    /// The clients of the custom deliveries, one entry each. The progress is the satisfaction
    /// rank out of the highest, and Where lists the quests of the client: the one that opens the
    /// deliveries, then the ones a rank opens.
    /// </summary>
    private void LoadCustomDeliveries()
    {
        var aetherytes = new AetheryteFinder(data);
        var supplies = data.GetSubrowExcelSheet<SatisfactionSupply>();
        var patches = CsvLoader.LoadResource<ItemPatch>(CsvLoader.ItemPatchResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage);

        // The quests of each client: the one that opens the deliveries, then the ones that ask for a rank.
        var clientQuests = data.GetExcelSheet<Quest>()
            .Where(q => q.SatisfactionNpc.RowId != 0 && !q.IsRepeatable && q.RepeatIntervalType == 0 && q.Name.ExtractText().Length > 0)
            .ToLookup(q => q.SatisfactionNpc.RowId);
        foreach (var row in data.GetExcelSheet<SatisfactionNpc>())
        {
            if (row.RowId == 0 || row.Npc.RowId == 0 || row.Npc.ValueNullable is not { } npc)
                continue;

            // RankParams starts with the client not met yet, then has one row per rank: the ranks
            // are those with a picture of the client. Some clients change with their rank and
            // have no picture of their own: they get that of their first rank.
            var (goal, picture) = (0, 0);
            for (var rank = 1; rank < row.RankParams.Count; rank++)
            {
                if (row.RankParams[rank].ImageId <= 0)
                    continue;

                goal = rank;
                if (picture == 0)
                    picture = row.RankParams[rank].ImageId;
            }

            if (goal == 0)
                continue;

            var index = (int)row.RowId - 1;
            var client = Add(
                CollectionKind.CustomDeliveries, row.RowId, NpcName(npc.Singular.ExtractText(), npc.Pronoun), (uint)(row.Icon > 0 ? row.Icon : picture),
                _ => CustomDeliveryState.Rank(index) >= goal);
            if (client == null)
                continue;

            client.Progress = () => CustomDeliveryState.Rank(index);
            client.ProgressGoal = goal;

            // What is left of the week for this client alone: the deliveries of the week, all
            // clients together, can run out first.
            var perWeek = (int)row.DeliveriesPerWeek;
            client.Allowance = () => CustomDeliveryState.DeliveriesLeft(index, perWeek);
            client.AllowanceGoal = perWeek;
            client.SourceType = SourceType.Quest;
            if (row.QuestRequired.RowId != 0 && row.QuestRequired.ValueNullable is { } quest)
            {
                client.SourceDetail = SourceFinder.Clean(quest.Name.ExtractText());
                client.SourceQuestId = quest.RowId;

                // ExVersion starts at 0 for A Realm Reborn (2.x).
                client.ExpansionWithoutPatch = (int)quest.Expansion.RowId + 2;
            }

            if (row.Level.RowId != 0 && row.Level.ValueNullable is { } level && NpcPlace(level, aetherytes) is { } place)
                client.Places = [place];

            // The patch of the client: that of the first thing it asks for, which came with it.
            client.Patch = ClientPatches.TryGetValue(row.RowId, out var known) ? known
                : row.SatisfactionNpcParams
                    .Where(rank => rank.SupplyIndex > 0 && supplies.HasRow((uint)rank.SupplyIndex))
                    .SelectMany(rank => supplies.GetRow((uint)rank.SupplyIndex))
                    .Select(supply => ItemPatch(patches, supply.Item.RowId))
                    .FirstOrDefault(patch => patch != null);

            // The quests by the rank they lead to: the one that opens the deliveries leads to the
            // first rank, a quest that asks for a rank to the next. The quests that ask for the
            // highest rank come after it is reached: they are listed with it.
            var stepQuests = clientQuests[row.RowId]
                .OrderBy(q => q.SatisfactionLevel).ThenBy(q => q.RowId)
                .GroupBy(q => Math.Min(q.SatisfactionLevel + 1, goal))
                .ToDictionary(g => g.Key, g => g.Select(q => q.RowId).ToList());
            if (row.QuestRequired.RowId != 0 && !stepQuests.Values.Any(quests => quests.Contains(row.QuestRequired.RowId)))
                stepQuests[1] = [row.QuestRequired.RowId, .. stepQuests.GetValueOrDefault(1) ?? []];

            // The entries of the quests are only known once the quests collection is loaded. The
            // ranks of a client have no name.
            afterKinds.Add(() => client.QuestSteps = stepQuests
                .OrderBy(step => step.Key)
                .Select(step => new QuestStep(step.Key, string.Empty, step.Value.Select(QuestEntry).OfType<Collectable>().Distinct().ToList()))
                .Where(step => step.Quests.Count > 0)
                .ToList());
        }
    }

    /// <summary>The patch an item came with, by the data set of the item patches. Null when it does not know the item.</summary>
    private static decimal? ItemPatch(IEnumerable<ItemPatch> patches, uint item)
        => item == 0 ? null : patches.FirstOrDefault(range => item >= range.StartItemId && item <= range.EndItemId)?.PatchNo;

    /// <summary>
    /// The patch of what nothing dates but the items it gives (the fish of a fishing hole, the cards
    /// of a Triple Triad opponent): the earliest patch of those items. An item older than the
    /// expansion is one that was there before it (a fish of A Realm Reborn in a lake of Heavensward)
    /// and is left out. Null when no item is left: the expansion alone is then known.
    /// </summary>
    private static decimal? EarliestPatch(IReadOnlyList<ItemPatch> patches, IEnumerable<uint> items, int expansion)
        => items.Select(item => ItemPatch(patches, item)).Where(patch => patch >= expansion).Min();
}

/// <summary>
/// The satisfaction of the clients of the custom deliveries, which the unlock state of Dalamud
/// does not cover: it is read from the game client, which holds it wherever the character is.
/// </summary>
internal static unsafe class CustomDeliveryState
{
    /// <summary>How many deliveries a character can make in a week, all clients together.</summary>
    public const int WeeklyDeliveries = 12;

    /// <summary>How many of them the character can still make this week.</summary>
    public static int WeeklyDeliveriesLeft()
    {
        var manager = SatisfactionSupplyManager.Instance();
        return manager == null ? 0 : Math.Clamp((int)manager->GetRemainingAllowances(), 0, WeeklyDeliveries);
    }

    /// <param name="client">The SatisfactionNpc row, from 0 for the first client.</param>
    /// <param name="perWeek">How many deliveries that client takes in a week.</param>
    /// <returns>How many deliveries that client still takes this week.</returns>
    public static int DeliveriesLeft(int client, int perWeek)
    {
        var manager = SatisfactionSupplyManager.Instance();
        if (manager == null)
            return 0;

        var used = manager->UsedAllowances;
        return client >= 0 && client < used.Length ? Math.Clamp(perWeek - used[client], 0, perWeek) : 0;
    }

    /// <param name="client">The SatisfactionNpc row, from 0 for the first client.</param>
    /// <returns>The satisfaction rank, 0 while the deliveries to that client are not open.</returns>
    public static int Rank(int client)
    {
        var manager = SatisfactionSupplyManager.Instance();
        if (manager == null)
            return 0;

        var ranks = manager->SatisfactionRanks;
        return client >= 0 && client < ranks.Length ? ranks[client] : 0;
    }
}
