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
    /// Records a source for every collectable unlocked by an item. The lowest priority is the source
    /// of the entry, the others those of its alternates.
    /// The duty is the ContentFinderCondition row of a source that is a duty, 0 for any other source.
    /// The lines are where the item comes back from, for a source that is a voyage or a retainer venture.
    /// The items the source starts from are the treasure maps, for a source that is a treasure hunt,
    /// and the card packs, for a Triple Triad card found in them.
    /// </summary>
    public delegate void SetItemSource(uint itemId, int priority, SourceType type, string detail, bool timeLimited = false, uint duty = 0, Price? price = null, IReadOnlyList<Place>? places = null, SourceLines? lines = null, IReadOnlyList<SourceItem>? from = null);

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

        SourceItem? Map(uint itemId)
            => items.GetRowOrDefault(itemId) is { } map && map.Name.ExtractText() is { Length: > 0 } name ? new SourceItem(itemId, map.Icon, Loc.Capitalized(name)) : null;

        CollectableCatalog.Section(log, "duty drops", () =>
        {
            var duties = data.GetExcelSheet<ContentFinderCondition>();

            void Duty(uint itemId, uint dutyId)
            {
                if (!byItem.Contains(itemId) || duties.GetRowOrDefault(dutyId) is not { } duty)
                    return;

                var name = duty.Name.ExtractText();
                if (name.Length == 0)
                    return;

                // A treasure dungeon is entered through the portal a treasure map opens: the maps stand
                // for the text of the source, and the dungeon, which no aetheryte leads to, is its place.
                if (ManualData.TreasureDungeonMaps.TryGetValue(dutyId, out var mapIds) && mapIds.Select(Map).OfType<SourceItem>().ToList() is { Count: > 0 } maps)
                {
                    setItem(itemId, 22, DutyType(duty), string.Empty, duty: duty.RowId, places: [new Place(Loc.Capitalized(name), string.Empty, 0, string.Empty)], from: maps);
                    return;
                }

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
            var rewards = Load<FateItem>(CsvLoader.FateItemResourceName).Where(row => byItem.Contains(row.ItemId)).ToList();

            // Where each FATE takes place, which the layout of its zone holds: read for these FATEs only.
            var places = catalog.LocateFates(rewards.Select(row => row.FateId));
            foreach (var row in rewards)
            {
                setItem(row.ItemId, 45, SourceType.Fate, fates.GetRowOrDefault(row.FateId)?.Name.ExtractText() ?? string.Empty,
                    places: places.TryGetValue(row.FateId, out var place) ? [place] : null);
            }
        });

        CollectableCatalog.Section(log, "field operation coffers", () =>
        {
            foreach (var row in Load<FieldOpCoffer>(CsvLoader.FieldOpCofferResourceName))
            {
                if (!byItem.Contains(row.ItemId))
                    continue;

                var type = row.Type is FieldOpType.Pagos or FieldOpType.Pyros or FieldOpType.Hydatos ? SourceType.Eureka : SourceType.OccultCrescent;

                // The zone is the place of the coffer: it is not named again in the detail.
                var zone = catalog.ZonePlace(row.Type switch
                {
                    FieldOpType.Pagos => ManualData.PagosZone,
                    FieldOpType.Pyros => ManualData.PyrosZone,
                    FieldOpType.Hydatos => ManualData.HydatosZone,
                    FieldOpType.OccultTreasure or FieldOpType.OccultPot or FieldOpType.OccultGoldenCoffer => ManualData.SouthHornZone,
                    FieldOpType.OccultNorthHornTreasure or FieldOpType.OccultNorthHornPot or FieldOpType.OccultNorthHornGoldenCoffer => ManualData.NorthHornZone,
                    _ => 0,
                });
                setItem(row.ItemId, 50, type, Loc.FieldOpCoffer(row.Type, row.CofferType, withPlace: zone == null), places: zone != null ? [zone] : null);
            }
        });

        CollectableCatalog.Section(log, "coffers, card packs and other item sources", () =>
        {
            // The treasure maps, which the data set lists as any other item a loot comes from.
            var treasureMaps = data.GetExcelSheet<TreasureHuntRank>().Select(r => r.ItemName.RowId).Where(id => id != 0).ToHashSet();
            var supplements = Load<ItemSupplement>(CsvLoader.ItemSupplementResourceName).Where(row => byItem.Contains(row.ItemId)).ToList();

            // An item is found in the treasure of several maps: they are gathered first, to name them all at once.
            foreach (var found in supplements.Where(row => treasureMaps.Contains(row.SourceItemId)).ToLookup(row => row.ItemId, row => row.SourceItemId))
            {
                var maps = found.Distinct().Select(Map).OfType<SourceItem>().ToList();
                if (maps.Count > 0)
                    setItem(found.Key, 55, SourceType.TreasureHunt, string.Empty, from: maps);
            }

            // A card is found in several card packs: they are gathered as well, and named as items, which says what they are.
            // Each pack holds the entries of all its cards, for its tooltip: one list, shared by the sources that name the pack.
            var cardPacks = supplements.Where(row => row.ItemSupplementSource == ItemSupplementSource.CardPacks).ToList();
            var packs = cardPacks.ToLookup(row => row.SourceItemId, row => row.ItemId)
                .Select(cards => Map(cards.Key) is { } pack ? pack with { Contents = cards.Distinct().SelectMany(card => byItem[card]).Distinct().ToList() } : null)
                .OfType<SourceItem>().ToDictionary(pack => pack.ItemId);
            foreach (var found in cardPacks.ToLookup(row => row.ItemId, row => row.SourceItemId))
            {
                var holding = found.Distinct().Where(packs.ContainsKey).Select(id => packs[id]).ToList();
                if (holding.Count > 0)
                    setItem(found.Key, 55, SourceType.Coffer, string.Empty, from: holding);
            }

            // The data set lists some loot twice: as loot, and under what the item it comes from is found in
            // ("Pilgrim's Traverse"). The second says more, and is the one kept.
            var placed = supplements.Where(row => row.ItemSupplementSource != ItemSupplementSource.Loot)
                .Select(row => (row.ItemId, row.SourceItemId)).ToHashSet();

            foreach (var row in supplements)
            {
                if (treasureMaps.Contains(row.SourceItemId) || row.ItemSupplementSource == ItemSupplementSource.CardPacks)
                    continue;
                if (row.ItemSupplementSource == ItemSupplementSource.Loot && placed.Contains((row.ItemId, row.SourceItemId)))
                    continue;

                // What the container of the Island Sanctuary holds comes from the island, whatever the data set files it under.
                var type = row.SourceItemId == ManualData.SanctuaryContainer ? SourceType.IslandSanctuary : row.ItemSupplementSource switch
                {
                    ItemSupplementSource.PalaceOfTheDead or ItemSupplementSource.HeavenOnHigh or ItemSupplementSource.EurekaOrthos or ItemSupplementSource.PilgrimsTraverse => SourceType.DeepDungeon,
                    ItemSupplementSource.Anemos or ItemSupplementSource.Pagos or ItemSupplementSource.Pyros or ItemSupplementSource.Hydatos or ItemSupplementSource.Logogram => SourceType.Eureka,
                    ItemSupplementSource.Bozja => SourceType.Bozja,
                    ItemSupplementSource.Oizys or ItemSupplementSource.Auxesia => SourceType.CosmicExploration,

                    // Found in an item that is opened: a coffer, a materiel container, a gift box.
                    ItemSupplementSource.Coffer or ItemSupplementSource.Loot => SourceType.Coffer,
                    _ => SourceType.Other,
                };
                var from = items.GetRowOrDefault(row.SourceItemId)?.Name.ExtractText() ?? string.Empty;
                var how = Loc.Supplement(row.ItemSupplementSource);

                // A source that is a zone is the place of the entry: the detail names what the item comes from alone.
                var zone = catalog.ZonePlace(row.ItemSupplementSource switch
                {
                    ItemSupplementSource.Anemos => ManualData.AnemosZone,
                    ItemSupplementSource.Pagos => ManualData.PagosZone,
                    ItemSupplementSource.Pyros => ManualData.PyrosZone,
                    ItemSupplementSource.Hydatos => ManualData.HydatosZone,
                    ItemSupplementSource.Bozja => row.SourceItemId == ManualData.ZadnorLockbox ? ManualData.ZadnorZone : ManualData.BozjaZone,
                    ItemSupplementSource.Oizys => ManualData.OizysZone,
                    ItemSupplementSource.Auxesia => ManualData.AuxesiaZone,

                    // The container of the Island Sanctuary is earned and opened on the island.
                    _ => row.SourceItemId == ManualData.SanctuaryContainer ? ManualData.IslandSanctuaryZone : 0,
                });
                // A deep dungeon is entered through an NPC: that is its place, and the detail still names it.
                var entrance = row.ItemSupplementSource switch
                {
                    ItemSupplementSource.PalaceOfTheDead => catalog.LocateDuties().DeepDungeon(ManualData.PalaceOfTheDead),
                    ItemSupplementSource.HeavenOnHigh => catalog.LocateDuties().DeepDungeon(ManualData.HeavenOnHigh),
                    ItemSupplementSource.EurekaOrthos => catalog.LocateDuties().DeepDungeon(ManualData.EurekaOrthos),
                    ItemSupplementSource.PilgrimsTraverse => catalog.LocateDuties().DeepDungeon(ManualData.PilgrimsTraverse),
                    _ => null,
                };
                if (zone != null && from.Length > 0)
                    setItem(row.ItemId, 55, type, Loc.Capitalized(from), places: [zone]);
                else
                    setItem(row.ItemId, 55, type, from.Length > 0 ? $"{how}: {from}" : how, places: entrance != null ? [entrance] : null);
            }
        });

        CollectableCatalog.Section(log, "retainer ventures", () =>
        {
            // An item is brought back by several ventures: they are gathered first, to name them all at once.
            // The data set names a venture by its row of RetainerTaskRandom, which the RetainerTask
            // that holds its level and its class points to.
            var ventures = data.GetExcelSheet<RetainerTask>()
                .Where(t => t.IsRandom)
                .GroupBy(t => t.Task.RowId)
                .ToDictionary(g => g.Key, g => g.First());
            var names = data.GetExcelSheet<RetainerTaskRandom>();
            var jobs = data.GetExcelSheet<ClassJob>();
            var icon = (uint)(items.GetRowOrDefault(VentureItem)?.Icon ?? 0);

            var drops = Load<RetainerVentureItem>(CsvLoader.RetainerVentureItemResourceName)
                .Where(row => byItem.Contains(row.ItemId))
                .ToLookup(row => row.ItemId);
            foreach (var item in drops)
            {
                var lines = new List<(int Level, SourceLine Line)>();
                foreach (var row in item.GroupBy(r => r.RetainerTaskRandomId).Select(g => g.First()))
                {
                    var name = names.GetRowOrDefault(row.RetainerTaskRandomId)?.Name.ExtractText() ?? string.Empty;
                    if (name.Length == 0)
                        continue;

                    // The quick exploration asks for no level and no class.
                    var level = 0;
                    var job = string.Empty;
                    if (ventures.TryGetValue(row.RetainerTaskRandomId, out var venture))
                    {
                        level = venture.RetainerLevel;
                        var category = venture.ClassJobCategory.RowId;
                        job = Loc.Capitalized(category is >= FirstGathererCategory and <= LastGathererCategory
                            ? jobs.GetRowOrDefault(category - 1)?.Name.ExtractText() ?? string.Empty
                            : venture.ClassJobCategory.ValueNullable?.Name.ExtractText() ?? string.Empty);
                    }

                    var chance = row.Probability is > 0 ? Loc.Percent(row.Probability.Value) : string.Empty;
                    var tail = job.Length > 0 && chance.Length > 0 ? $"{job} - {chance}" : job + chance;
                    lines.Add((level, new SourceLine(level > 0 ? Loc.QuestLevel(level) : string.Empty, Loc.Capitalized(name), tail)));
                }

                if (lines.Count == 0)
                {
                    setItem(item.Key, 60, SourceType.Venture, Loc.RetainerVenture);
                    continue;
                }

                // The lowest levels first; the sort keeps the order of the data set among equals.
                var sorted = lines.OrderBy(l => l.Level).Select(l => l.Line).ToList();
                var text = string.Join(", ", sorted.Select(l => l.Lead.Length > 0 ? $"{l.Name} ({l.Lead})" : l.Name));
                setItem(item.Key, 60, SourceType.Venture, $"{Loc.RetainerVenture} - {text}", lines: new SourceLines(Loc.RetainerVenture, icon, sorted));
            }
        });

        CollectableCatalog.Section(log, "voyages", () =>
        {
            // An item is brought back from several sectors: they are gathered first, to name them all at once.
            // The icon of a hull stands for the vessel.
            var submarineIcon = (uint)(items.GetRowOrDefault(SubmarineHullItem)?.Icon ?? 0);
            var airshipIcon = (uint)(items.GetRowOrDefault(AirshipHullItem)?.Icon ?? 0);

            var sectors = data.GetExcelSheet<SubmarineExploration>();
            var submarine = Load<SubmarineDrop>(CsvLoader.SubmarineDropResourceName)
                .Where(row => byItem.Contains(row.ItemId))
                .ToLookup(row => row.ItemId, row => row.SubmarineExplorationId);
            foreach (var drops in submarine)
            {
                var destinations = drops.Distinct()
                    .Select(id => sectors.GetRowOrDefault(id))
                    .OfType<SubmarineExploration>()
                    .Select(s => new VoyageDestination(Loc.Capitalized(s.Map.ValueNullable?.Name.ExtractText() ?? string.Empty), Loc.Capitalized(s.Destination.ExtractText()), s.RankReq));
                SetVoyage(setItem, drops.Key, Loc.SubmarineVoyage, submarineIcon, destinations);
            }

            var points = data.GetExcelSheet<AirshipExplorationPoint>();
            var airship = Load<AirshipDrop>(CsvLoader.AirshipDropResourceName)
                .Where(row => byItem.Contains(row.ItemId))
                .ToLookup(row => row.ItemId, row => row.AirshipExplorationPointId);
            foreach (var drops in airship)
            {
                var destinations = drops.Distinct()
                    .Select(id => points.GetRowOrDefault(id))
                    .OfType<AirshipExplorationPoint>()
                    .Select(p => new VoyageDestination(string.Empty, Loc.Capitalized(p.Name.ExtractText()), p.RankReq));
                SetVoyage(setItem, drops.Key, Loc.AirshipVoyage, airshipIcon, destinations);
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

    // Items whose icon stands for a kind of voyage: the first hull of each vessel.
    private const uint SubmarineHullItem = 21794; // Shark-class Pressure Hull
    private const uint AirshipHullItem = 10156;   // Bronco-type Hull

    // The item whose icon stands for a retainer venture: the token a venture costs.
    private const uint VentureItem = 21072; // Venture

    // The ClassJobCategory rows of one class alone are the row of that class plus one: those of
    // the miner, the botanist and the fisher, whose name is written in place of "MIN".
    private const uint FirstGathererCategory = 17;
    private const uint LastGathererCategory = 19;

    /// <summary>A destination of a voyage, before it is written as a line.</summary>
    private sealed record VoyageDestination(string Map, string Name, int Rank);

    /// <summary>
    /// Records a voyage as the source of an item: the destinations it comes back from, the lowest
    /// ranks first, drawn one per line. The detail holds them as one text, for the sort:
    /// "Submarine voyage - Deep-sea Site: The Ivory Shoals (Rank 1), Deep-sea Site 2 (Rank 4) - Sea of Ash: ...".
    /// </summary>
    private static void SetVoyage(SetItemSource setItem, uint itemId, string name, uint icon, IEnumerable<VoyageDestination> destinations)
    {
        var known = destinations.Where(d => d.Name.Length > 0).OrderBy(d => d.Rank).ToList();
        if (known.Count == 0)
        {
            setItem(itemId, 60, SourceType.Voyages, name);
            return;
        }

        var maps = known.GroupBy(d => d.Map).Select(map =>
        {
            var names = string.Join(", ", map.Select(d => $"{d.Name} ({Loc.RankNamed(d.Rank, string.Empty)})"));
            return map.Key.Length > 0 ? Loc.Labelled(map.Key, names) : names;
        });
        var lines = known.Select(d => new SourceLine(Loc.RankNamed(d.Rank, string.Empty), d.Name, string.Empty, d.Map)).ToList();
        setItem(itemId, 60, SourceType.Voyages, $"{name} - {string.Join(" - ", maps)}", lines: new SourceLines(name, icon, lines));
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
