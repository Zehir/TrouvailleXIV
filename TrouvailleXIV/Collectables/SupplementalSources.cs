using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// Sources the game's own sheets do not hold: duty drops, the online store, FATE rewards,
/// the patch each item was added in... They come from the LuminaSupplemental data set.
/// </summary>
internal static class SupplementalSources
{
    /// <summary>
    /// Records a source for every collectable unlocked by an item. The lowest priority wins.
    /// The duty is the ContentFinderCondition row of a source that is a duty, 0 for any other source.
    /// </summary>
    public delegate void SetItemSource(uint itemId, int priority, SourceType type, string detail, bool timeLimited = false, uint duty = 0, Price? price = null, IReadOnlyList<Place>? places = null);

    public static void Fill(CollectableCatalog catalog, IDataManager data, IPluginLog log, ILookup<uint, Collectable> byItem, SetItemSource setItem)
    {
        var items = data.GetExcelSheet<Item>();

        List<T> Load<T>(string resourceName)
            where T : ICsv, new()
        {
            var rows = CsvLoader.LoadResource<T>(resourceName, true, out var failedLines, out var exceptions, data.GameData, data.GameData.Options.DefaultExcelLanguage);
            if (failedLines.Count > 0 || exceptions.Count > 0)
                log.Warning($"{resourceName}: {failedLines.Count} lines could not be read.");
            return rows;
        }

        CollectableCatalog.Section(log, "duty drops", () =>
        {
            var duties = data.GetExcelSheet<ContentFinderCondition>();

            void Duty(uint itemId, uint dutyId)
            {
                if (!byItem.Contains(itemId) || duties.GetRowOrDefault(dutyId) is not { } duty)
                    return;

                var name = duty.Name.ExtractText();
                if (name.Length > 0)
                    setItem(itemId, 22, DutyType(duty), Loc.Capitalized(name), duty: duty.RowId);
            }

            foreach (var row in Load<DungeonBossChest>(CsvLoader.DungeonBossChestResourceName))
                Duty(row.ItemId, row.ContentFinderConditionId);
            foreach (var row in Load<DungeonBossDrop>(CsvLoader.DungeonBossDropResourceName))
                Duty(row.ItemId, row.ContentFinderConditionId);
            foreach (var row in Load<DungeonDrop>(CsvLoader.DungeonDropItemResourceName))
                Duty(row.ItemId, row.ContentFinderConditionId);

            var chests = Load<DungeonChest>(CsvLoader.DungeonChestResourceName).ToDictionary(c => c.RowId, c => c.ContentFinderConditionId);
            foreach (var row in Load<DungeonChestItem>(CsvLoader.DungeonChestItemResourceName))
            {
                if (chests.TryGetValue(row.ChestId, out var dutyId))
                    Duty(row.ItemId, dutyId);
            }
        });

        CollectableCatalog.Section(log, "online store items", () =>
        {
            foreach (var row in Load<StoreItem>(CsvLoader.StoreItemResourceName))
            {
                if (!byItem.Contains(row.ItemId))
                    continue;

                var price = row.PriceCentsUSD > 0 ? (row.PriceCentsUSD / 100m).ToString("0.00", CultureInfo.InvariantCulture) + " USD" : string.Empty;
                setItem(row.ItemId, 25, SourceType.Premium, price.Length > 0 ? $"{Loc.OnlineStore} - {price}" : Loc.OnlineStore);
                foreach (var c in byItem[row.ItemId])
                    c.Premium = true;
            }
        });

        CollectableCatalog.Section(log, "FATE rewards", () =>
        {
            var fates = data.GetExcelSheet<Fate>();
            foreach (var row in Load<FateItem>(CsvLoader.FateItemResourceName))
            {
                if (byItem.Contains(row.ItemId))
                    setItem(row.ItemId, 45, SourceType.Fate, fates.GetRowOrDefault(row.FateId)?.Name.ExtractText() ?? string.Empty);
            }
        });

        CollectableCatalog.Section(log, "field operation coffers", () =>
        {
            foreach (var row in Load<FieldOpCoffer>(CsvLoader.FieldOpCofferResourceName))
            {
                if (!byItem.Contains(row.ItemId))
                    continue;

                var type = row.Type is FieldOpType.Pagos or FieldOpType.Pyros or FieldOpType.Hydatos ? SourceType.Eureka : SourceType.OccultCrescent;
                setItem(row.ItemId, 50, type, Loc.FieldOpCoffer(row.Type, row.CofferType));
            }
        });

        CollectableCatalog.Section(log, "coffers, card packs and other item sources", () =>
        {
            foreach (var row in Load<ItemSupplement>(CsvLoader.ItemSupplementResourceName))
            {
                if (!byItem.Contains(row.ItemId))
                    continue;

                var type = row.ItemSupplementSource switch
                {
                    ItemSupplementSource.PalaceOfTheDead or ItemSupplementSource.HeavenOnHigh or ItemSupplementSource.EurekaOrthos or ItemSupplementSource.PilgrimsTraverse => SourceType.DeepDungeon,
                    ItemSupplementSource.Anemos or ItemSupplementSource.Pagos or ItemSupplementSource.Pyros or ItemSupplementSource.Hydatos or ItemSupplementSource.Logogram => SourceType.Eureka,
                    ItemSupplementSource.Bozja => SourceType.Bozja,
                    _ => SourceType.Other,
                };
                var from = items.GetRowOrDefault(row.SourceItemId)?.Name.ExtractText() ?? string.Empty;
                var how = Loc.Supplement(row.ItemSupplementSource);
                setItem(row.ItemId, 55, type, from.Length > 0 ? $"{how}: {from}" : how);
            }
        });

        CollectableCatalog.Section(log, "retainer ventures", () =>
        {
            foreach (var row in Load<RetainerVentureItem>(CsvLoader.RetainerVentureItemResourceName))
            {
                if (byItem.Contains(row.ItemId))
                    setItem(row.ItemId, 60, SourceType.Venture, Loc.RetainerVenture);
            }
        });

        CollectableCatalog.Section(log, "voyages", () =>
        {
            foreach (var row in Load<SubmarineDrop>(CsvLoader.SubmarineDropResourceName))
            {
                if (byItem.Contains(row.ItemId))
                    setItem(row.ItemId, 60, SourceType.Voyages, Loc.SubmarineVoyage);
            }

            foreach (var row in Load<AirshipDrop>(CsvLoader.AirshipDropResourceName))
            {
                if (byItem.Contains(row.ItemId))
                    setItem(row.ItemId, 60, SourceType.Voyages, Loc.AirshipVoyage);
            }
        });

        CollectableCatalog.Section(log, "monster drops", () =>
        {
            var monsters = data.GetExcelSheet<BNpcName>();
            foreach (var row in Load<MobDrop>(CsvLoader.MobDropResourceName))
            {
                if (!byItem.Contains(row.ItemId))
                    continue;

                var monster = monsters.GetRowOrDefault(row.BNpcNameId);
                var name = monster is { } m ? Loc.Noun(m.Singular.ExtractText(), m.Pronoun) : string.Empty;
                setItem(row.ItemId, 65, SourceType.Monsters, name.Length > 0 ? Loc.DroppedBy(name) : Loc.MonsterDrop);
            }
        });

        CollectableCatalog.Section(log, "items no longer obtainable", () =>
        {
            foreach (var row in Load<UnobtainableItem>(CsvLoader.UnobtainableItemResourceName))
            {
                foreach (var c in byItem[row.ItemId])
                    c.Unobtainable = true;
            }
        });

        CollectableCatalog.Section(log, "item patches", () =>
        {
            // The data set gives, per patch, the ranges of item ids added in it.
            var ranges = Load<ItemPatch>(CsvLoader.ItemPatchResourceName);
            foreach (var c in catalog.All.Where(c => c.ItemId != 0))
            {
                foreach (var range in ranges)
                {
                    if (c.ItemId >= range.StartItemId && c.ItemId <= range.EndItemId)
                    {
                        c.Patch = range.PatchNo;
                        break;
                    }
                }
            }
        });
    }

    private static SourceType DutyType(ContentFinderCondition duty) => duty.ContentType.RowId switch
    {
        2 => SourceType.Dungeon,
        4 => SourceType.Trial,
        5 or 28 => SourceType.Raid,
        9 => SourceType.TreasureHunt,
        21 => SourceType.DeepDungeon,
        _ => SourceType.Duty,
    };
}
