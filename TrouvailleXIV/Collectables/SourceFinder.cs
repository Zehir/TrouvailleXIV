using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// Works out where each collectable comes from: first from the game's own sheets, then from
/// the supplemental data set. When several sources exist, the lowest priority number wins
/// (achievement, then quest or event, then duty, online store, shop, recipe, and the rest).
/// </summary>
internal static class SourceFinder
{
    // Currency items that say more about a shop than "Purchase" does.
    private static readonly Dictionary<uint, SourceType> CurrencySources = new()
    {
        [25] = SourceType.PvP,          // Wolf Mark
        [36656] = SourceType.PvP,       // Trophy Crystal
        [29] = SourceType.GoldSaucer,   // MGP
        [27] = SourceType.Hunts,        // Allied Seal
        [10307] = SourceType.Hunts,     // Centurio Seal
        [26533] = SourceType.Hunts,     // Sack of Nuts
        [26807] = SourceType.Fate,      // Bicolor Gemstone
        [28063] = SourceType.Skybuilders, // Skybuilders' Scrip
    };

    // Below this id, a shop cost is an index into a currency table rather than a real item.
    private const uint FirstRealCostItem = 20;

    public static void Fill(CollectableCatalog catalog, IDataManager data, IPluginLog log)
    {
        var byItem = catalog.All.Where(c => c.ItemId != 0).ToLookup(c => c.ItemId);
        var rank = new Dictionary<Collectable, int>();
        var items = data.GetExcelSheet<Item>();

        // The duty is the ContentFinderCondition row of a source that is a duty, 0 for any other source.
        void Set(Collectable c, int priority, SourceType type, string detail, bool timeLimited = false, uint duty = 0)
        {
            if (rank.TryGetValue(c, out var current) && current <= priority)
            {
                // Dropped in another duty as well: the first one stays the source shown, and it belongs to both.
                if (current == priority && duty != 0 && c.SourceDuties.Count > 0 && !c.SourceDuties.Contains(duty))
                    c.SourceDuties = [.. c.SourceDuties, duty];
                return;
            }

            rank[c] = priority;
            c.SourceType = type;
            c.SourceDetail = detail;
            c.TimeLimited = timeLimited;
            c.SourceDuties = duty != 0 ? [duty] : [];
        }

        void SetItem(uint itemId, int priority, SourceType type, string detail, bool timeLimited = false, uint duty = 0)
        {
            foreach (var c in byItem[itemId])
                Set(c, priority, type, detail, timeLimited, duty);
        }

        CollectableCatalog.Section(log, "achievement sources", () =>
        {
            foreach (var row in data.GetExcelSheet<Achievement>())
            {
                if (row.Item.RowId != 0 && byItem.Contains(row.Item.RowId))
                    SetItem(row.Item.RowId, 10, SourceType.Achievement, row.Name.ExtractText());
            }
        });

        CollectableCatalog.Section(log, "quest sources", () =>
        {
            var emotes = catalog.Of(CollectionKind.Emotes).ToDictionary(c => c.Id);
            foreach (var row in data.GetExcelSheet<Quest>())
            {
                var name = Clean(row.Name.ExtractText());
                if (name.Length == 0)
                    continue;

                var seasonal = row.Festival.RowId != 0;
                var type = seasonal ? SourceType.Event : SourceType.Quest;

                foreach (var reward in row.Reward)
                {
                    if (reward.RowId != 0 && byItem.Contains(reward.RowId))
                        SetItem(reward.RowId, 20, type, name, seasonal);
                }

                foreach (var reward in row.OptionalItemReward)
                {
                    if (reward.RowId != 0 && byItem.Contains(reward.RowId))
                        SetItem(reward.RowId, 20, type, name, seasonal);
                }

                if (row.EmoteReward.RowId != 0 && emotes.TryGetValue(row.EmoteReward.RowId, out var emote))
                    Set(emote, 20, type, name, seasonal);
            }
        });

        CollectableCatalog.Section(log, "special shop sources", () =>
        {
            foreach (var shop in data.GetExcelSheet<SpecialShop>())
            {
                var shopName = shop.Name.ExtractText();
                var seasonal = shop.RequiredFestival.RowId != 0;

                foreach (var entry in shop.Item)
                {
                    foreach (var received in entry.ReceiveItems)
                    {
                        var itemId = received.Item.RowId;
                        if (itemId == 0 || !byItem.Contains(itemId))
                            continue;

                        var type = seasonal ? SourceType.Event : SourceType.Purchase;
                        var price = string.Empty;
                        foreach (var cost in entry.ItemCosts)
                        {
                            if (cost.CurrencyCost == 0)
                                continue;

                            var costId = cost.ItemCost.RowId;
                            if (!seasonal && CurrencySources.TryGetValue(costId, out var currencyType))
                                type = currencyType;

                            var costName = costId >= FirstRealCostItem ? items.GetRowOrDefault(costId)?.Name.ExtractText() : null;
                            price = string.IsNullOrEmpty(costName) ? Number(cost.CurrencyCost) : $"{Number(cost.CurrencyCost)} {costName}";
                            break;
                        }

                        SetItem(itemId, 30, type, Join(shopName, price), seasonal);
                    }
                }
            }
        });

        CollectableCatalog.Section(log, "gil shop sources", () =>
        {
            var shops = data.GetExcelSheet<GilShop>();
            foreach (var shopItems in data.GetSubrowExcelSheet<GilShopItem>())
            {
                var shop = shops.GetRowOrDefault(shopItems.RowId);
                foreach (var entry in shopItems)
                {
                    var itemId = entry.Item.RowId;
                    if (itemId == 0 || !byItem.Contains(itemId))
                        continue;

                    var seasonal = shop is { FestivalId: not 0 };
                    var price = items.GetRowOrDefault(itemId)?.PriceMid ?? 0;
                    SetItem(
                        itemId, 30, seasonal ? SourceType.Event : SourceType.Purchase,
                        Join(shop?.Name.ExtractText() ?? string.Empty, price > 0 ? Loc.Gil(Number(price)) : string.Empty), seasonal);
                }
            }
        });

        CollectableCatalog.Section(log, "recipe sources", () =>
        {
            foreach (var row in data.GetExcelSheet<Recipe>())
            {
                var itemId = row.ItemResult.RowId;
                if (itemId != 0 && byItem.Contains(itemId))
                    SetItem(itemId, 40, SourceType.Crafting, row.CraftType.ValueNullable?.Name.ExtractText() ?? string.Empty);
            }
        });

        SupplementalSources.Fill(catalog, data, log, byItem, SetItem);

        CollectableCatalog.Section(log, "card acquisition hints", () =>
        {
            // Cards rarely come from a shop; the game still gives a short text on how each one is obtained.
            var residents = data.GetExcelSheet<TripleTriadCardResident>();
            foreach (var card in catalog.Of(CollectionKind.TripleTriadCards))
            {
                var hint = Clean(residents.GetRowOrDefault(card.Id)?.AcquisitionType.ValueNullable?.Text.ValueNullable?.Text.ExtractText() ?? string.Empty).TrimEnd(':');
                if (hint.Length > 0)
                    Set(card, 90, SourceType.Other, hint);
            }
        });

        CollectableCatalog.Section(log, "duty loot", () =>
        {
            // Each duty gets the collectables whose source it is, by its row id, in the order of the collections.
            var loot = new Dictionary<uint, List<Collectable>>();
            foreach (var c in catalog.All)
            {
                foreach (var duty in c.SourceDuties)
                {
                    if (!loot.TryGetValue(duty, out var list))
                        loot[duty] = list = [];
                    list.Add(c);
                }
            }

            foreach (var duty in catalog.Of(CollectionKind.Duties))
            {
                if (loot.TryGetValue(duty.Id, out var list))
                    duty.DutyLoot = list;
            }
        });
    }

    /// <summary>Thousands separators the game font can always draw, whatever the system language.</summary>
    private static string Number(uint value) => value.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Drops the icon glyphs (private-use characters) and stray whitespace the game puts in some texts.</summary>
    internal static string Clean(string text)
        => string.Concat(text.Where(ch => ch is < '\uE000' or > '\uF8FF')).Trim();

    private static string Join(string shopName, string price)
        => shopName.Length == 0 ? price : price.Length == 0 ? shopName : $"{shopName} - {price}";
}
