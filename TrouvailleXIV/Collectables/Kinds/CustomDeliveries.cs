using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>
    /// The clients of the custom deliveries, one entry each. The progress is the satisfaction
    /// rank out of the highest, and Where names the quest that opens the deliveries.
    /// </summary>
    private void LoadCustomDeliveries()
    {
        var aetherytes = new AetheryteFinder(data);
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
        }
    }
}

/// <summary>
/// The satisfaction of the clients of the custom deliveries, which the unlock state of Dalamud
/// does not cover: it is read from the game client, which holds it wherever the character is.
/// </summary>
internal static unsafe class CustomDeliveryState
{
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
