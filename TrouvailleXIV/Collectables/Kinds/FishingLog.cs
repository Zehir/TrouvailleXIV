using System;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // Fishing holes have no icon of their own: they get the one of the fisher, and the spearfishing
    // grounds the one of their gathering type.
    private const uint FisherIcon = 62018;
    private const uint SpearfishingGatheringType = 4;

    // Both sheets number their rows from 0: this keeps the ids of the spearfishing grounds apart.
    private const uint SpearfishingIdOffset = 10000;

    /// <summary>
    /// The places of the fishing log: the fishing holes in the order of the log, then the spearfishing
    /// grounds. The fish themselves are the fish guide, another kind.
    ///
    /// Nothing dates a place: its patch is the one of the oldest of its fish (see EarliestPatch), by
    /// the data set of the item patches. A hole is as old as its first fish, the later patches only
    /// added fish to it.
    /// </summary>
    private void LoadFishingLog()
    {
        var patches = CsvLoader.LoadResource<ItemPatch>(CsvLoader.ItemPatchResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage);

        // The log only reads the first rows of the sheet, as many as the character's mask has bits, and
        // skips those without a territory. The rows left out are the holes of the Diadem, of custom
        // deliveries and the like, which the game never records.
        var recordable = FishingLogRecords.FishingHoleCapacity;
        foreach (var row in data.GetExcelSheet<FishingSpot>().Where(r => r.RowId < recordable && r.TerritoryType.RowId != 0).OrderBy(r => r.Order))
        {
            if (row.TerritoryType.ValueNullable is not { } territory)
                continue;

            var id = row.RowId;
            var hole = Add(
                CollectionKind.FishingLog, id, row.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty, FisherIcon,
                _ => FishingLogRecords.IsFishingHoleRecorded(id));
            if (hole == null)
                continue;

            // Like the log, which files the ocean fishing holes under their sea and not under the ship.
            var zone = row.PlaceNameSub.RowId != 0 ? row.PlaceNameSub.ValueNullable : territory.PlaceName.ValueNullable;
            hole.SourceType = SourceType.Other;
            hole.SourceDetail = Loc.FishingHoleDetail(zone?.Name.ExtractText() ?? string.Empty, row.GatheringLevel);

            // ExVersion starts at 0 for A Realm Reborn (2.x).
            hole.ExpansionWithoutPatch = (int)territory.ExVersion.RowId + 2;
            hole.Patch = EarliestPatch(patches, row.Item.Select(fish => fish.RowId), hole.ExpansionWithoutPatch);
        }

        var spearfishingIcon = data.GetExcelSheet<GatheringType>().GetRowOrDefault(SpearfishingGatheringType)?.IconMain is > 0 and var icon ? (uint)icon : FisherIcon;
        var spearfish = data.GetExcelSheet<SpearfishingItem>();
        foreach (var row in data.GetExcelSheet<SpearfishingNotebook>())
        {
            if (row.TerritoryType.ValueNullable is not { } territory)
                continue;

            var id = row.RowId;
            var ground = Add(
                CollectionKind.FishingLog, SpearfishingIdOffset + id, row.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty, spearfishingIcon,
                _ => FishingLogRecords.IsSpearfishingGroundRecorded(id));
            if (ground == null)
                continue;

            ground.SourceType = SourceType.Other;
            ground.SourceDetail = Loc.SpearfishingGroundDetail(territory.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty, row.GatheringLevel);

            // The fish of a ground are those of its gathering point, rows of SpearfishingItem.
            ground.ExpansionWithoutPatch = (int)territory.ExVersion.RowId + 2;
            ground.Patch = EarliestPatch(
                patches,
                row.GatheringPointBase.ValueNullable?.Item.Select(fish => spearfish.GetRowOrDefault(fish.RowId)?.Item.RowId ?? 0) ?? [],
                ground.ExpansionWithoutPatch);
        }
    }
}

/// <summary>
/// What the fishing log of the current character has recorded. Dalamud's IUnlockState does not cover it,
/// and FFXIVClientStructs only exposes the two masks of PlayerState, without an accessor.
///
/// The game client builds its log by asking for the rows of FishingSpot, then of SpearfishingNotebook,
/// one by one from row 0, and tests for each the bit of its row id (not of its Order column) in these
/// masks, lowest bit first.
/// </summary>
internal static unsafe class FishingLogRecords
{
    /// <summary>
    /// How many fishing holes the mask can record. The game tests one byte more than FFXIVClientStructs
    /// declares: the mask runs up to the mask of the caught fish, which follows it in PlayerState.
    /// </summary>
    public static int FishingHoleCapacity
    {
        get
        {
            var state = PlayerState.Instance();
            if (state == null)
                return 0;

            fixed (byte* holes = state->UnlockedFishingSpots)
            fixed (byte* fish = state->CaughtFish)
            {
                // Should the layout ever change, the declared size is the safe answer.
                var bytes = fish - holes;
                return (bytes >= state->UnlockedFishingSpots.Length && bytes <= state->UnlockedFishingSpots.Length + 1 ? (int)bytes : state->UnlockedFishingSpots.Length) * 8;
            }
        }
    }

    public static bool IsFishingHoleRecorded(uint fishingSpotId)
    {
        var state = PlayerState.Instance();
        if (state == null || fishingSpotId >= FishingHoleCapacity)
            return false;

        fixed (byte* holes = state->UnlockedFishingSpots)
            return (holes[fishingSpotId >> 3] & (1 << (int)(fishingSpotId & 7))) != 0;
    }

    public static bool IsSpearfishingGroundRecorded(uint spearfishingNotebookId)
    {
        var state = PlayerState.Instance();
        if (state == null)
            return false;

        var grounds = state->UnlockedSpearfishingNotebooks;
        var index = (int)(spearfishingNotebookId >> 3);
        return index < grounds.Length && (grounds[index] & (1 << (int)(spearfishingNotebookId & 7))) != 0;
    }
}
