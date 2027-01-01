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

    // Below this id, a shop cost is not an item but the number of a currency, which means
    // something different for each kind of shop (SpecialShop.UseCurrencyType).
    private const uint FirstRealCostItem = 20;

    // Shops whose cost numbers are those of the TomestonesItem sheet.
    private const byte TomestoneShop = 4;

    // Shops whose cost numbers are the ones below. The game has no sheet for these.
    private const byte NumberedCurrencyShop = 16;

    private static readonly Dictionary<uint, uint> NumberedCurrencies = new()
    {
        [1] = 28,    // Allagan Tomestone of Poetics
        [2] = 33913, // Purple Crafters' Scrip
        [4] = 33914, // Purple Gatherers' Scrip
        [6] = 41784, // Orange Crafters' Scrip
        [7] = 41785, // Orange Gatherers' Scrip
    };

    private const uint GilItem = 1;

    // How many treasure dungeons Location names for an entry found in several: what a cell holds.
    private const int MaxDungeonPlaces = 3;

    // How the script parameters of a quest that hold a mount start: "MOUNT0", "MOUNT_KIRIN"...
    private const string MountParameter = "MOUNT";

    public static void Fill(CollectableCatalog catalog, IDataManager data, IPluginLog log)
    {
        var byItem = catalog.All.Where(c => c.ItemId != 0).ToLookup(c => c.ItemId);
        var rank = new Dictionary<Collectable, int>();
        var items = data.GetExcelSheet<Item>();

        // The duty is the ContentFinderCondition row of a source that is a duty, 0 for any other source.
        void Set(Collectable c, int priority, SourceType type, string detail, bool timeLimited = false, uint duty = 0, Price? price = null, IReadOnlyList<Place>? places = null, uint quest = 0, uint recipe = 0, uint recipeJob = 0, SourceLines? lines = null, IReadOnlyList<SourceItem>? from = null)
        {
            if (rank.TryGetValue(c, out var current) && current <= priority)
            {
                // Sold in another shop of the same kind as well: the first one whose place is known is the one shown.
                if (current == priority && places is { Count: > 0 } && c.Places.Count == 0 && c.SourceType == type && c.TimeLimited == timeLimited)
                {
                    c.SourceDetail = detail;
                    c.Price = price;
                    c.Places = places;
                }

                // Dropped in another duty as well: the first one stays the source shown, and it belongs to both.
                if (current == priority && duty != 0 && c.SourceDuties.Count > 0 && !c.SourceDuties.Contains(duty))
                {
                    c.SourceDuties = [.. c.SourceDuties, duty];

                    // Another treasure dungeon: it is one more place, and its maps are named with the others.
                    if (from is { Count: > 0 } && c.SourceItems.Count > 0)
                    {
                        if (places != null && c.Places.Count < MaxDungeonPlaces)
                            c.Places = [.. c.Places, .. places];
                        c.SourceItems = [.. c.SourceItems, .. from.Where(map => c.SourceItems.All(known => known.ItemId != map.ItemId))];
                    }
                }

                return;
            }

            rank[c] = priority;
            c.SourceType = type;
            c.SourceDetail = detail;
            c.Price = price;
            c.Places = places ?? [];
            c.TimeLimited = timeLimited;
            c.SourceDuties = duty != 0 ? [duty] : [];
            c.SourceQuestId = quest;
            c.SourceRecipe = recipe;
            c.SourceRecipeJob = recipe != 0 ? recipeJob : 0;
            c.SourceLines = lines;
            c.SourceItems = from ?? [];
        }

        void SetItem(uint itemId, int priority, SourceType type, string detail, bool timeLimited = false, uint duty = 0, Price? price = null, IReadOnlyList<Place>? places = null, uint quest = 0, uint recipe = 0, uint recipeJob = 0, SourceLines? lines = null, IReadOnlyList<SourceItem>? from = null)
        {
            foreach (var c in byItem[itemId])
                Set(c, priority, type, detail, timeLimited, duty, price, places, quest, recipe, recipeJob, lines, from);
        }

        // Where the NPCs of the shops stand. Not needed until a shop sells a collectable.
        CollectableCatalog.ShopLocator? shopLocator = null;
        IReadOnlyList<Place> ShopPlaces(uint shopId) => (shopLocator ??= catalog.LocateShops()).Places(shopId);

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

            // A mount no item unlocks is given by the script of a quest, which names it in its parameters.
            // Quests name the mounts they only show as well: this is trusted for the mounts without an item alone.
            var mountsWithoutItem = catalog.Of(CollectionKind.Mounts).Where(c => c.ItemId == 0).ToDictionary(c => c.Id);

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
                        SetItem(reward.RowId, 20, type, name, seasonal, quest: row.RowId);
                }

                foreach (var reward in row.OptionalItemReward)
                {
                    if (reward.RowId != 0 && byItem.Contains(reward.RowId))
                        SetItem(reward.RowId, 20, type, name, seasonal, quest: row.RowId);
                }

                if (row.EmoteReward.RowId != 0 && emotes.TryGetValue(row.EmoteReward.RowId, out var emote))
                    Set(emote, 20, type, name, seasonal, quest: row.RowId);

                if (mountsWithoutItem.Count == 0)
                    continue;

                foreach (var parameter in row.QuestParams)
                {
                    if (!mountsWithoutItem.TryGetValue(parameter.ScriptArg, out var mount) || rank.ContainsKey(mount)
                        || !parameter.ScriptInstruction.ExtractText().StartsWith(MountParameter, System.StringComparison.Ordinal))
                        continue;

                    // The first quest to name the mount is kept. A quest is dated by its expansion only.
                    Set(mount, 20, type, name, seasonal, quest: row.RowId);
                    mount.ExpansionWithoutPatch = (int)row.Expansion.RowId + 2;
                }
            }
        });

        CollectableCatalog.Section(log, "special shop sources", () =>
        {
            // The tomestones still in use have a number, the retired ones have 0.
            var tomestones = new Dictionary<uint, uint>();
            foreach (var row in data.GetExcelSheet<TomestonesItem>())
            {
                if (row.Tomestones.RowId != 0)
                    tomestones[row.Tomestones.RowId] = row.Item.RowId;
            }

            // The item a cost is paid in, 0 when it is a currency number this does not know.
            uint CostItem(uint costId, byte shopType)
                => costId >= FirstRealCostItem ? costId
                    : shopType == TomestoneShop ? tomestones.GetValueOrDefault(costId)
                    : shopType == NumberedCurrencyShop ? NumberedCurrencies.GetValueOrDefault(costId)
                    : 0;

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

                        // The price has its currency when the cost is a known item. Otherwise only the amount is known.
                        Price? price = null;
                        var amount = string.Empty;
                        foreach (var cost in entry.ItemCosts)
                        {
                            if (cost.CurrencyCost == 0)
                                continue;

                            var costId = CostItem(cost.ItemCost.RowId, shop.UseCurrencyType);
                            if (!seasonal && CurrencySources.TryGetValue(costId, out var currencyType))
                                type = currencyType;

                            amount = Number(cost.CurrencyCost);
                            if (costId != 0 && items.GetRowOrDefault(costId) is { } currency && currency.Name.ExtractText() is { Length: > 0 } costName)
                            {
                                price = new Price(amount, costName, currency.Icon, $"{amount} {costName}", costId);
                                amount = string.Empty;
                            }

                            break;
                        }

                        SetItem(itemId, 30, type, Join(shopName, amount), seasonal, price: price, places: ShopPlaces(shop.RowId));
                    }
                }
            }
        });

        CollectableCatalog.Section(log, "gil shop sources", () =>
        {
            var shops = data.GetExcelSheet<GilShop>();
            var gil = items.GetRowOrDefault(GilItem);
            var gilName = gil?.Name.ExtractText() is { Length: > 0 } name ? Loc.Capitalized(name) : "Gil";
            foreach (var shopItems in data.GetSubrowExcelSheet<GilShopItem>())
            {
                var shop = shops.GetRowOrDefault(shopItems.RowId);
                foreach (var entry in shopItems)
                {
                    var itemId = entry.Item.RowId;
                    if (itemId == 0 || !byItem.Contains(itemId))
                        continue;

                    var seasonal = shop is { FestivalId: not 0 };
                    var cost = items.GetRowOrDefault(itemId)?.PriceMid ?? 0;
                    var price = cost > 0 ? new Price(Number(cost), gilName, gil?.Icon ?? 0, Loc.Gil(Number(cost)), gil != null ? GilItem : 0) : null;
                    SetItem(itemId, 30, seasonal ? SourceType.Event : SourceType.Purchase, shop?.Name.ExtractText() ?? string.Empty, seasonal, price: price, places: ShopPlaces(shopItems.RowId));
                }
            }
        });

        CollectableCatalog.Section(log, "recipe sources", () =>
        {
            // The recipe, as the crafting log names it, then the class that crafts it and its level.
            // Of the recipes of several classes for one item, the first is the one shown.
            var jobs = data.GetExcelSheet<ClassJob>();
            foreach (var row in data.GetExcelSheet<Recipe>())
            {
                var itemId = row.ItemResult.RowId;
                if (itemId == 0 || !byItem.Contains(itemId))
                    continue;

                var job = CollectableCatalog.FirstCraftingClass + row.CraftType.RowId;
                var className = jobs.GetRowOrDefault(job) is { } classJob ? catalog.Title(classJob.Name.ExtractText(), 0) : string.Empty;
                if (className.Length == 0)
                    className = row.CraftType.ValueNullable?.Name.ExtractText() ?? string.Empty;

                var recipeName = row.ItemResult.ValueNullable?.Name.ExtractText() ?? string.Empty;
                var detail = Join(recipeName, Loc.CraftingLogDetail(className, row.RecipeLevelTable.ValueNullable?.ClassJobLevel ?? 0));
                SetItem(itemId, 40, SourceType.Crafting, detail, recipe: row.RowId, recipeJob: job);
            }
        });

        // The supplemental sources name no quest.
        SupplementalSources.Fill(catalog, data, log, byItem, (itemId, priority, type, detail, timeLimited, duty, price, places, lines, from) => SetItem(itemId, priority, type, detail, timeLimited, duty, price, places, lines: lines, from: from));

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
