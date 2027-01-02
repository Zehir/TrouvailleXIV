using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using Lumina.Text.ReadOnly;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>
    /// The fish of the fish guide, caught with a rod first, then with a spear: the two tabs of the game's window.
    /// The fish itself is not passed to Add as the item: nothing is unlocked by using it, and the
    /// source finder would present the shops and recipes that happen to give the fish as the way to get the entry.
    ///
    /// The places of a fish are the fishing holes, or the spearfishing grounds, the sheets list it
    /// for: the one the guide gives first, then the others.
    ///
    /// The collection is cut in three sections, by how the fish is caught: with a rod, with a rod
    /// on an ocean fishing voyage, with a spear. The first two share a tab of the game's window:
    /// the fish of ocean fishing are those of the holes the IKDSpot sheet lists.
    /// </summary>
    private void LoadFishGuide()
    {
        var items = data.GetExcelSheet<Item>();
        var patches = CsvLoader.LoadResource<ItemPatch>(
            CsvLoader.ItemPatchResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage);

        // The sections, in the order of the entries: the ocean fish are among the others in the sheet.
        // Each has an icon of the game: the one of the fisher, the one ocean fishing has as a kind of
        // content, and the one of spearfishing as a way of gathering, which the fishing log has too.
        var oceanIcon = data.GetExcelSheet<ContentType>().GetRowOrDefault(OceanFishingContentType)?.Icon is > 0 and var content ? (uint)content : FisherIcon;
        var spearIcon = data.GetExcelSheet<GatheringType>().GetRowOrDefault(SpearfishingGatheringType)?.IconMain is > 0 and var main ? (uint)main : FisherIcon;
        var angled = new CollectionSection(CollectionKind.FishGuide, FishGuideSections.Fishing, Loc.FishGuideFishing, FisherIcon);
        var ocean = new CollectionSection(CollectionKind.FishGuide, FishGuideSections.OceanFishing, Loc.FishGuideOceanFishing, oceanIcon);
        var speared = new CollectionSection(CollectionKind.FishGuide, FishGuideSections.Spearfishing, Loc.FishGuideSpearfishing, spearIcon);
        sections[CollectionKind.FishGuide] = [angled, ocean, speared];

        // The id is the row of the fish in its sheet. Spearfishing rows start at 20000, far above the
        // last fishing row, so the two sheets never give the same id.
        void AddFish(uint id, uint itemId, CollectionSection section, int level, IEnumerable<Place> places, Func<ReadOnlySeString?> guideText, bool hours = false, bool weather = false)
        {
            if (items.GetRowOrDefault(itemId) is not { } item)
                return;

            var spearfishing = section == speared;
            var fish = spearfishing
                ? Add(CollectionKind.FishGuide, id, item.Name.ExtractText(), item.Icon, _ => FishGuideState.IsSpearfishCaught(id))
                : Add(CollectionKind.FishGuide, id, item.Name.ExtractText(), item.Icon, _ => FishGuideState.IsFishCaught(id));
            if (fish == null)
                return;

            // What the guide says of the fish, or failing that what the item says.
            Describe(fish, guideText, () => item.Description);
            fish.GatheredItemId = itemId;
            fish.Section = section;
            (fish.HoursRestricted, fish.WeatherRestricted) = (hours, weather);
            fish.SourceType = SourceType.Other;
            fish.SourceDetail = Loc.FishCaught(spearfishing, level);
            fish.Places = places.Distinct().ToList();
            fish.Patch = patches.FirstOrDefault(range => itemId >= range.StartItemId && itemId <= range.EndItemId)?.PatchNo;
        }

        var aetherytes = new AetheryteFinder(data);

        // The holes of a fish, by its item, in the order of the log. A hole without a territory or
        // without a name is not one a character can go to.
        var holes = new Dictionary<uint, List<FishingSpot>>();
        foreach (var hole in data.GetExcelSheet<FishingSpot>().Where(r => r.TerritoryType.RowId != 0 && r.PlaceName.RowId != 0).OrderBy(r => r.Order))
        {
            foreach (var fish in hole.Item.Select(fish => fish.RowId).Where(fish => fish != 0).Distinct())
            {
                if (!holes.TryGetValue(fish, out var list))
                    holes[fish] = list = [];
                list.Add(hole);
            }
        }

        // The holes of ocean fishing: the two of each stretch of sea a voyage sails, the second
        // one for the spectral current.
        var oceanHoles = data.GetExcelSheet<IKDSpot>().SelectMany(spot => new[] { spot.SpotMain.RowId, spot.SpotSub.RowId }).Where(hole => hole != 0).ToHashSet();
        bool IsOceanFish(FishParameter fish)
            => oceanHoles.Contains(fish.FishingSpot.RowId) || (holes.GetValueOrDefault(fish.Item.RowId)?.Any(hole => oceanHoles.Contains(hole.RowId)) ?? false);

        // A place per hole: its zone, then its name and the coordinates of its centre.
        IEnumerable<Place> HolePlaces(FishingSpot? first, uint itemId)
        {
            var others = holes.GetValueOrDefault(itemId) ?? [];
            foreach (var hole in first is { TerritoryType.RowId: not 0, PlaceName.RowId: not 0 } given ? others.Prepend(given) : others)
            {
                if (hole.TerritoryType.ValueNullable is { } territory)
                    yield return HolePlace(hole, territory, hole.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty, aetherytes);
            }
        }

        // The sheets also hold what a rod or a spear brings up without being a fish of the guide (maps,
        // quest items, ocean fishing spoils): those rows are not flagged as listed. The guide follows
        // the order of the rows.
        // The marks the guide puts on a fish that bites at some hours or under some weathers only, by the row of the fish.
        var notes = data.GetExcelSheet<FishingNoteInfo>();
        foreach (var row in data.GetExcelSheet<FishParameter>().Where(r => r.IsInLog && r.Item.RowId != 0))
        {
            AddFish(
                row.RowId, row.Item.RowId, IsOceanFish(row) ? ocean : angled, row.GatheringItemLevel.ValueNullable?.GatheringItemLevel ?? 0,
                HolePlaces(row.FishingSpot.ValueNullable, row.Item.RowId), () => row.Text,
                notes.GetRowOrDefault(row.RowId) is { TimeRestriction: 1 }, notes.GetRowOrDefault(row.RowId) is { WeatherRestriction: 1 });
        }

        // The column Lumina calls TerritoryType holds in fact a row of SpearfishingNotebook: the
        // gathering point the guide gives for the fish.
        var notebooks = data.GetExcelSheet<SpearfishingNotebook>();

        // The grounds of a speared fish, by its SpearfishingItem row: those whose gathering point lists it.
        var grounds = new Dictionary<uint, List<SpearfishingNotebook>>();
        foreach (var ground in notebooks.Where(r => r.TerritoryType.RowId != 0))
        {
            foreach (var fish in (ground.GatheringPointBase.ValueNullable?.Item.Select(fish => fish.RowId) ?? []).Where(fish => fish != 0).Distinct())
            {
                if (!grounds.TryGetValue(fish, out var list))
                    grounds[fish] = list = [];
                list.Add(ground);
            }
        }

        IEnumerable<Place> GroundPlaces(SpearfishingNotebook? first, uint fishId)
        {
            var others = grounds.GetValueOrDefault(fishId) ?? [];
            foreach (var ground in first is { TerritoryType.RowId: not 0 } given ? others.Prepend(given) : others)
            {
                if (ground.TerritoryType.ValueNullable is { } territory)
                    yield return FishingPlace(territory, ground.X, ground.Y, ground.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty, string.Empty, aetherytes);
            }
        }
        foreach (var row in data.GetExcelSheet<SpearfishingItem>().Where(r => r.IsVisible && r.Item.RowId != 0))
        {
            AddFish(
                row.RowId, row.Item.RowId, speared, row.GatheringItemLevel.ValueNullable?.GatheringItemLevel ?? 0,
                GroundPlaces(notebooks.GetRowOrDefault(row.TerritoryType.RowId), row.RowId), () => row.Description);
        }
    }
}

/// <summary>The sections of the fish guide, by their <see cref="CollectionSection.Id"/>: the order the Type column sorts in.</summary>
internal static class FishGuideSections
{
    public const uint Fishing = 1;
    public const uint OceanFishing = 2;
    public const uint Spearfishing = 3;
}

/// <summary>
/// What the character has caught, which Dalamud's unlock state does not cover. These are the bits
/// PlayerState.IsFishCaught and IsSpearfishCaught read; they are read here directly because those
/// two throw on an index past the end, and the window asks for every fish every two seconds.
/// </summary>
internal static unsafe class FishGuideState
{
    // SpearfishingItem rows start here; the game keeps one bit per row from this one on.
    private const uint FirstSpearfish = 20000;

    /// <summary>The argument is a FishParameter row listed in the guide: its bit is at the row id.</summary>
    public static bool IsFishCaught(uint fishParameterId)
    {
        var player = PlayerState.Instance();
        return player != null && player->IsLoaded && IsSet(player->CaughtFish, fishParameterId);
    }

    /// <summary>The argument is a SpearfishingItem row.</summary>
    public static bool IsSpearfishCaught(uint spearfishingItemId)
    {
        var player = PlayerState.Instance();
        return spearfishingItemId >= FirstSpearfish && player != null && player->IsLoaded
            && IsSet(player->CaughtSpearfish, spearfishingItemId - FirstSpearfish);
    }

    /// <summary>A fish added by a game patch the structures do not know yet is past the end: not caught.</summary>
    private static bool IsSet(System.Span<byte> bits, uint index)
        => index / 8 < (uint)bits.Length && (bits[(int)(index / 8)] & (1 << (int)(index % 8))) != 0;
}
