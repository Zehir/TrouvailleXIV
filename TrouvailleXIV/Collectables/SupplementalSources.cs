using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// Sources the game's own sheets do not hold: duty drops, the online store, FATE rewards,
/// the patch each item was added in... They come from the LuminaSupplemental data set.
/// </summary>
internal static class SupplementalSources
{
    /// <summary>Records a source for every collectable unlocked by an item. The lowest priority wins.</summary>
    public delegate void SetItemSource(uint itemId, int priority, string type, string detail, bool timeLimited = false);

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
                    setItem(itemId, 22, DutyType(duty), char.ToUpper(name[0], CultureInfo.CurrentCulture) + name[1..]);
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
                setItem(row.ItemId, 25, SourceTypes.Premium, price.Length > 0 ? $"Online Store - {price}" : "Online Store");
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
                    setItem(row.ItemId, 45, SourceTypes.Fate, fates.GetRowOrDefault(row.FateId)?.Name.ExtractText() ?? string.Empty);
            }
        });

        CollectableCatalog.Section(log, "field operation coffers", () =>
        {
            foreach (var row in Load<FieldOpCoffer>(CsvLoader.FieldOpCofferResourceName))
            {
                if (!byItem.Contains(row.ItemId))
                    continue;

                var type = row.Type is FieldOpType.Pagos or FieldOpType.Pyros or FieldOpType.Hydatos ? SourceTypes.Eureka : SourceTypes.OccultCrescent;
                setItem(row.ItemId, 50, type, $"{Spaced(row.Type.ToString())} ({row.CofferType} coffer)");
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
                    ItemSupplementSource.PalaceOfTheDead or ItemSupplementSource.HeavenOnHigh or ItemSupplementSource.EurekaOrthos or ItemSupplementSource.PilgrimsTraverse => SourceTypes.DeepDungeon,
                    ItemSupplementSource.Anemos or ItemSupplementSource.Pagos or ItemSupplementSource.Pyros or ItemSupplementSource.Hydatos or ItemSupplementSource.Logogram => SourceTypes.Eureka,
                    ItemSupplementSource.Bozja => SourceTypes.Bozja,
                    _ => SourceTypes.Other,
                };
                var from = items.GetRowOrDefault(row.SourceItemId)?.Name.ExtractText() ?? string.Empty;
                var how = Spaced(row.ItemSupplementSource.ToString());
                setItem(row.ItemId, 55, type, from.Length > 0 ? $"{how}: {from}" : how);
            }
        });

        CollectableCatalog.Section(log, "retainer ventures", () =>
        {
            foreach (var row in Load<RetainerVentureItem>(CsvLoader.RetainerVentureItemResourceName))
            {
                if (byItem.Contains(row.ItemId))
                    setItem(row.ItemId, 60, SourceTypes.Venture, "Retainer venture");
            }
        });

        CollectableCatalog.Section(log, "voyages", () =>
        {
            foreach (var row in Load<SubmarineDrop>(CsvLoader.SubmarineDropResourceName))
            {
                if (byItem.Contains(row.ItemId))
                    setItem(row.ItemId, 60, SourceTypes.Voyages, "Submarine voyage");
            }

            foreach (var row in Load<AirshipDrop>(CsvLoader.AirshipDropResourceName))
            {
                if (byItem.Contains(row.ItemId))
                    setItem(row.ItemId, 60, SourceTypes.Voyages, "Airship voyage");
            }
        });

        CollectableCatalog.Section(log, "monster drops", () =>
        {
            var monsters = data.GetExcelSheet<BNpcName>();
            foreach (var row in Load<MobDrop>(CsvLoader.MobDropResourceName))
            {
                if (!byItem.Contains(row.ItemId))
                    continue;

                var name = monsters.GetRowOrDefault(row.BNpcNameId)?.Singular.ExtractText() ?? string.Empty;
                setItem(row.ItemId, 65, SourceTypes.Other, name.Length > 0 ? $"Dropped by {name}" : "Monster drop");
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

    private static string DutyType(ContentFinderCondition duty) => duty.ContentType.RowId switch
    {
        2 => SourceTypes.Dungeon,
        4 => SourceTypes.Trial,
        5 or 28 => SourceTypes.Raid,
        9 => SourceTypes.TreasureHunt,
        21 => SourceTypes.DeepDungeon,
        _ => SourceTypes.Duty,
    };

    /// <summary>"PalaceOfTheDead" becomes "Palace Of The Dead".</summary>
    private static string Spaced(string pascalCase) => Regex.Replace(pascalCase, "(?<=[a-z])(?=[A-Z])", " ");
}
