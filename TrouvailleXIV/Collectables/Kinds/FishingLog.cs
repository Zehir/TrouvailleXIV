using System;
using System.Collections.Generic;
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
    private const uint FisherIcon = ClassIcons + 18;

    // The icon of a class, without a frame, is at its ClassJob row from this one on.
    private const uint ClassIcons = 62000;
    private const uint SpearfishingGatheringType = 4;

    // The ContentType row of ocean fishing, whose icon stands for it in the fish guide.
    private const uint OceanFishingContentType = 31;

    // Both sheets number their rows from 0: this keeps the ids of the spearfishing grounds apart.
    private const uint SpearfishingIdOffset = 10000;

    /// <summary>
    /// The places of the fishing log: the fishing holes in the order of the log, then the spearfishing
    /// grounds. The fish themselves are the fish guide, another kind.
    ///
    /// Nothing dates a place: its patch is the one of the oldest of its fish (see EarliestPatch), by
    /// the data set of the item patches. A hole is as old as its first fish, the later patches only
    /// added fish to it.
    ///
    /// Both sheets place a hole or a ground on the map of its zone: that is its place, with the
    /// closest aetheryte.
    ///
    /// A place is owned once the log has recorded it, as in the game. Its progress is apart: how
    /// many of its fish the fish guide has as caught, wherever they were caught.
    /// </summary>
    private void LoadFishingLog()
    {
        var patches = CsvLoader.LoadResource<ItemPatch>(CsvLoader.ItemPatchResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage);
        var aetherytes = new AetheryteFinder(data);

        // The fish guide records a fish by its FishParameter row, not by its item. What a hole gives
        // that the guide does not list (maps, ocean fishing spoils) is not a fish to catch.
        var guideRows = new Dictionary<uint, uint>();
        foreach (var fish in data.GetExcelSheet<FishParameter>().Where(r => r.IsInLog && r.Item.RowId != 0))
            guideRows.TryAdd(fish.Item.RowId, fish.RowId);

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

            hole.SourceType = SourceType.Other;
            hole.SourceDetail = Loc.FishingHoleDetail(row.GatheringLevel);
            hole.Places = [HolePlace(row, territory, string.Empty, aetherytes)];

            // ExVersion starts at 0 for A Realm Reborn (2.x).
            hole.ExpansionWithoutPatch = (int)territory.ExVersion.RowId + 2;
            hole.Patch = EarliestPatch(patches, row.Item.Select(fish => fish.RowId), hole.ExpansionWithoutPatch);

            var fishOfHole = row.Item.Select(fish => guideRows.GetValueOrDefault(fish.RowId)).Where(fish => fish != 0).Distinct().ToArray();
            if (fishOfHole.Length > 0)
            {
                hole.Progress = () => fishOfHole.Count(FishGuideState.IsFishCaught);
                hole.ProgressGoal = fishOfHole.Length;
            }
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
            ground.SourceDetail = Loc.SpearfishingGroundDetail(row.GatheringLevel);
            ground.Places = [FishingPlace(territory, row.X, row.Y, string.Empty, string.Empty, aetherytes)];

            // The fish of a ground are those of its gathering point, rows of SpearfishingItem.
            ground.ExpansionWithoutPatch = (int)territory.ExVersion.RowId + 2;
            ground.Patch = EarliestPatch(
                patches,
                row.GatheringPointBase.ValueNullable?.Item.Select(fish => spearfish.GetRowOrDefault(fish.RowId)?.Item.RowId ?? 0) ?? [],
                ground.ExpansionWithoutPatch);

            // The guide records a speared fish by its SpearfishingItem row.
            var fishOfGround = (row.GatheringPointBase.ValueNullable?.Item.Select(fish => fish.RowId) ?? [])
                .Where(fish => spearfish.GetRowOrDefault(fish) is { IsVisible: true, Item.RowId: not 0 }).Distinct().ToArray();
            if (fishOfGround.Length > 0)
            {
                ground.Progress = () => fishOfGround.Count(FishGuideState.IsSpearfishCaught);
                ground.ProgressGoal = fishOfGround.Length;
            }
        }
    }

    /// <summary>
    /// Where a fishing hole is, under the zone the log files it: the sea for a hole of ocean
    /// fishing, not the ship.
    /// </summary>
    private static Place HolePlace(FishingSpot hole, TerritoryType territory, string name, AetheryteFinder aetherytes)
        => FishingPlace(
            territory, hole.X, hole.Z, name,
            hole.PlaceNameSub.RowId != 0 ? hole.PlaceNameSub.ValueNullable?.Name.ExtractText() ?? string.Empty : string.Empty, aetherytes);

    /// <summary>
    /// Where a fishing hole or a spearfishing ground is: its zone, the map coordinates of its
    /// centre, after its name if one is given, and the closest aetheryte. The sheets place it in pixels of the map picture, 2048
    /// wide whatever its scale, as a map marker is. The zone alone for a place the sheets leave at
    /// the corner of the map (the holes of ocean fishing, which are on no map).
    /// </summary>
    /// <param name="zone">The name the log files the place under, when it is not the one of the territory.</param>
    private static Place FishingPlace(TerritoryType territory, int pixelsX, int pixelsY, string name, string zone, AetheryteFinder aetherytes)
    {
        Place place;
        if ((pixelsX != 0 || pixelsY != 0) && territory.Map.ValueNullable is { SizeFactor: not 0 } map)
        {
            var scale = map.SizeFactor / 100.0;
            double Coordinate(int pixels) => (41.0 / scale * (pixels / 2048.0)) + 1.0;
            place = PlaceOnMap(territory, map, Coordinate(pixelsX), Coordinate(pixelsY), name, aetherytes);
        }
        else
        {
            place = ZoneOf(territory, aetherytes) with { Detail = name };
        }

        return zone.Length > 0 ? place with { Name = zone } : place;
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
