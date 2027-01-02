using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // The pages of the log are the rows of GatheringNotebookList. The first ones are the level
    // ranges, forty rows per kind of gathering point: mining, quarrying, logging, harvesting.
    // From this row on they are the special pages (folklore, Ishgard restoration, collectables...),
    // described by the GatheringSubCategory row of the same id.
    private const uint FirstSpecialGatheringPage = 2000;
    private const uint LevelPagesPerGatheringType = 40;
    private const uint FirstBotanistGatheringType = 2;

    private const uint Miner = 16;
    private const uint Botanist = 17;

    // GatheringItem rows from this one on (the Diadem, collectables, tool quests) are listed by the
    // log too, but the client keeps no "gathered" flag for them: they could never be owned.
    private const uint FirstUntrackedGatheringItem = 10000;

    // Past this many zones (crystals, shards...), the list says nothing useful.
    private const int MostZonesShown = 3;

    /// <summary>
    /// The items of the gathering log, miner then botanist, in the order of its pages. An item both
    /// classes can gather is one row of GatheringItem, with a single flag: it is one entry here.
    ///
    /// The collection is cut in two sections, by the class whose log lists the item: the miner,
    /// the botanist. An item both list is in both.
    /// </summary>
    private void LoadGatheringLog()
    {
        var subCategories = data.GetExcelSheet<GatheringSubCategory>();
        var items = data.GetExcelSheet<Item>();

        // Which classes list each item, in the order the log shows them.
        var order = new List<GatheringItem>();
        var classes = new Dictionary<uint, SortedSet<uint>>();
        foreach (var page in data.GetExcelSheet<GatheringNotebookList>())
        {
            var classJob = page.RowId >= FirstSpecialGatheringPage
                ? subCategories.GetRowOrDefault(page.RowId)?.ClassJob.RowId ?? 0
                : page.RowId / LevelPagesPerGatheringType < FirstBotanistGatheringType ? Miner : Botanist;

            // The unused slots of a page hold an invalid row id.
            foreach (var entry in page.GatheringItem)
            {
                if (entry.RowId >= FirstUntrackedGatheringItem || entry.ValueNullable is not { } row || row.Item.RowId == 0 || !row.Item.Is<Item>())
                    continue;

                if (!classes.TryGetValue(row.RowId, out var listedBy))
                {
                    classes[row.RowId] = listedBy = [];
                    order.Add(row);
                }

                if (classJob is Miner or Botanist)
                    listedBy.Add(classJob);
            }
        }

        var classNames = data.GetExcelSheet<ClassJob>();

        // A section per class, named as the game names the class, with its icon.
        var classSections = new[] { Miner, Botanist }.ToDictionary(
            c => c,
            c => new CollectionSection(CollectionKind.GatheringLog, c, Loc.Capitalized(classNames.GetRowOrDefault(c)?.Name.ExtractText() ?? string.Empty), ClassIcons + c));
        sections[CollectionKind.GatheringLog] = [.. classSections.Values];
        var points = data.GetSubrowExcelSheet<GatheringItemPoint>();
        var patches = CsvLoader.LoadResource<ItemPatch>(CsvLoader.ItemPatchResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage);

        foreach (var row in order)
        {
            if (items.GetRowOrDefault(row.Item.RowId) is not { } item)
                continue;

            var id = (ushort)row.RowId;
            var entry = Add(CollectionKind.GatheringLog, row.RowId, item.Name.ExtractText(), item.Icon, _ => GatheringLogState.IsGathered(id));
            if (entry == null)
                continue;

            Describe(entry, () => item.Description);
            var listing = classes[row.RowId].Select(c => classSections[c]).ToList();
            entry.Section = listing.FirstOrDefault();
            entry.OtherSections = listing.Skip(1).ToList();
            var details = new List<string>();

            var listedBy = string.Join(", ", classes[row.RowId].Select(c => Loc.Capitalized(classNames.GetRowOrDefault(c)?.Name.ExtractText() ?? string.Empty)).Where(n => n.Length > 0));
            if (listedBy.Length > 0)
                details.Add(listedBy);

            if (row.GatheringItemLevel.ValueNullable is { GatheringItemLevel: > 0 } level)
                details.Add(Loc.GatheringLevel(level.GatheringItemLevel, level.Stars));

            var zones = new List<string>();
            if (points.TryGetRow(row.RowId, out var itemPoints))
            {
                foreach (var point in itemPoints)
                {
                    var zone = point.GatheringPoint.ValueNullable?.TerritoryType.ValueNullable?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
                    if (zone.Length > 0 && !zones.Contains(zone))
                        zones.Add(zone);
                }
            }

            if (zones.Count is > 0 and <= MostZonesShown)
                details.Add(string.Join(", ", zones));

            // The gathered item does not unlock the entry, so it is not the entry's item: the source
            // finder would take its shops and recipes for sources. Its patch is looked up here instead.
            entry.GatheredItemId = item.RowId;
            entry.SourceType = SourceType.Other;
            entry.SourceDetail = string.Join(" - ", details);
            foreach (var range in patches)
            {
                if (item.RowId >= range.StartItemId && item.RowId <= range.EndItemId)
                {
                    entry.Patch = range.PatchNo;
                    break;
                }
            }
        }
    }
}

/// <summary>What the game client knows of the gathering log of the current character.</summary>
internal static class GatheringLogState
{
    // Set when the client function could not be called, so that it is not tried for every entry again.
    private static bool unavailable;

    /// <summary>
    /// True when the character has gathered this row of GatheringItem at least once. The client
    /// checks the range itself and reads its own data: false when nobody is logged in.
    /// </summary>
    public static bool IsGathered(ushort gatheringItemId)
    {
        if (unavailable)
            return false;

        try
        {
            return QuestManager.IsGatheringItemGathered(gatheringItemId);
        }
        catch (Exception)
        {
            unavailable = true;
            return false;
        }
    }
}
