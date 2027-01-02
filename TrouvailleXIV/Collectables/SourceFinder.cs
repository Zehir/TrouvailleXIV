using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// Works out where each collectable comes from: first from the game's own sheets, then from
/// the supplemental data set. An entry keeps every source found for it: the one with the lowest
/// priority number (achievement, then quest or event, then duty, online store, shop, recipe,
/// and the rest) is its own, and each of the others an alternate of it
/// (<see cref="Collectable.Alternates"/>), in the same order.
/// </summary>
internal static class SourceFinder
{
    // Below this id, a shop cost is not an item but the number of a currency, which means
    // something different for each kind of shop (SpecialShop.UseCurrencyType).
    private const uint FirstRealCostItem = 20;

    // Shops whose cost numbers are those of the TomestonesItem sheet.
    private const byte TomestoneShop = 4;

    // Shops whose cost numbers are those of ManualData.NumberedCurrencies: the game has no sheet for these.
    private const byte NumberedCurrencyShop = 16;

    private const uint GilItem = 1;

    // How many treasure dungeons Location names for an entry found in several: what a cell holds.
    private const int MaxDungeonPlaces = 3;

    // The priority of a shop, whatever it sells for: two shops that take the same currency are one source.
    private const int ShopPriority = 30;

    // The seal of the first grand company (Item row): the seals of the three follow the order of the GrandCompany sheet.
    private const uint FirstCompanySeal = 20;

    // How many sources of one type an entry keeps: the others say little more, and each is a row of the table.
    private const int MaxSourcesOfType = 3;

    /// <summary>A source found for an entry, before the entry or one of its alternates is given it.</summary>
    private sealed class Found
    {
        public required int Priority { get; init; }
        public required SourceType Type { get; init; }
        public required bool TimeLimited { get; init; }

        /// <summary>What tells it from the other sources of its type: two sources with the same key are one.</summary>
        public required string Key { get; init; }
        public required string Detail { get; set; }
        public Price? Price { get; set; }
        public IReadOnlyList<Place> Places { get; set; } = [];
        public IReadOnlyList<uint> Duties { get; set; } = [];
        public IReadOnlyList<SourceItem> Items { get; set; } = [];
        public uint Quest { get; init; }
        public uint Recipe { get; init; }
        public uint RecipeJob { get; init; }
        public SourceLines? Lines { get; init; }

        public void Apply(Collectable c)
        {
            c.SourceType = Type;
            c.SourceDetail = Detail;
            c.Price = Price;
            c.Places = Places;
            c.TimeLimited = TimeLimited;
            c.SourceDuties = Duties;
            c.SourceQuestId = Quest;
            c.SourceRecipe = Recipe;
            c.SourceRecipeJob = Recipe != 0 ? RecipeJob : 0;
            c.SourceLines = Lines;
            c.SourceItems = Items;
        }
    }

    // How the script parameters of a quest that hold a mount start: "MOUNT0", "MOUNT_KIRIN"...
    private const string MountParameter = "MOUNT";

    public static void Fill(CollectableCatalog catalog, IDataManager data, IPluginLog log)
    {
        var byItem = catalog.All.Where(c => c.ItemId != 0).ToLookup(c => c.ItemId);
        var found = new Dictionary<Collectable, List<Found>>();
        var items = data.GetExcelSheet<Item>();

        // The duty is the ContentFinderCondition row of a source that is a duty, 0 for any other source.
        // The key is given for a source that is its own whatever the others of its type are.
        void Set(Collectable c, int priority, SourceType type, string detail, bool timeLimited = false, uint duty = 0, Price? price = null, IReadOnlyList<Place>? places = null, uint quest = 0, uint recipe = 0, uint recipeJob = 0, SourceLines? lines = null, IReadOnlyList<SourceItem>? from = null, string? own = null)
        {
            if (!found.TryGetValue(c, out var sources))
                found[c] = sources = [];

            // Two sources of one type are the same one when both are a duty, a recipe or a shop that
            // takes the same currency, and otherwise when they read the same.
            var key = own != null ? own
                : duty != 0 ? "duty"
                : recipe != 0 ? "recipe"
                : priority == ShopPriority ? $"shop{price?.ItemId ?? 0}"
                : $"{detail}\n{string.Join(',', (from ?? []).Select(map => map.ItemId))}";

            if (sources.FirstOrDefault(s => s.Type == type && s.TimeLimited == timeLimited && s.Key == key) is { } same)
            {
                // Sold in another shop for the same currency as well, or handed over by an NPC: the first one whose place is known is the one shown.
                if (duty == 0 && places is { Count: > 0 } && same.Places.Count == 0)
                {
                    same.Detail = detail;
                    same.Price = price;
                    same.Places = places;
                }

                // Dropped in another duty of the same type as well: the first one stays the source shown, and it belongs to both.
                if (duty != 0 && !same.Duties.Contains(duty))
                {
                    same.Duties = [.. same.Duties, duty];

                    // Another treasure dungeon: it is one more place, and its maps are named with the others.
                    if (from is { Count: > 0 } && same.Items.Count > 0)
                    {
                        if (places != null && same.Places.Count < MaxDungeonPlaces)
                            same.Places = [.. same.Places, .. places];
                        same.Items = [.. same.Items, .. from.Where(map => same.Items.All(known => known.ItemId != map.ItemId))];
                    }
                }

                return;
            }

            if (sources.Count(s => s.Type == type) >= MaxSourcesOfType)
                return;

            sources.Add(new Found
            {
                Priority = priority,
                Type = type,
                TimeLimited = timeLimited,
                Key = key,
                Detail = detail,
                Price = price,
                Places = places ?? [],
                Duties = duty != 0 ? [duty] : [],
                Items = from ?? [],
                Quest = quest,
                Recipe = recipe,
                RecipeJob = recipeJob,
                Lines = lines,
            });
        }

        void SetItem(uint itemId, int priority, SourceType type, string detail, bool timeLimited = false, uint duty = 0, Price? price = null, IReadOnlyList<Place>? places = null, uint quest = 0, uint recipe = 0, uint recipeJob = 0, SourceLines? lines = null, IReadOnlyList<SourceItem>? from = null)
        {
            foreach (var c in byItem[itemId])
                Set(c, priority, type, detail, timeLimited, duty, price, places, quest, recipe, recipeJob, lines, from);
        }

        // Where the NPCs of the shops stand. Not needed until a shop sells a collectable.
        CollectableCatalog.ShopLocator? shopLocator = null;
        IReadOnlyList<Place> ShopPlaces(uint shopId) => (shopLocator ??= catalog.LocateShops()).Places(shopId);

        // What the loaders found themselves comes first: among equals, the first found is the one of the entry.
        foreach (var source in catalog.LoaderSources)
            Set(source.Entry, source.Priority, source.Type, source.Detail, duty: source.Duty, places: source.Place != null ? [source.Place] : null, own: $"{source.Detail}\n{source.Duty}");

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
                    if (!mountsWithoutItem.TryGetValue(parameter.ScriptArg, out var mount) || found.ContainsKey(mount)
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
                    : shopType == NumberedCurrencyShop ? ManualData.NumberedCurrencies.GetValueOrDefault(costId)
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
                            if (!seasonal && ManualData.CurrencySources.TryGetValue(costId, out var currencyType))
                                type = currencyType;

                            amount = Number(cost.CurrencyCost);
                            if (costId != 0 && items.GetRowOrDefault(costId) is { } currency && currency.Name.ExtractText() is { Length: > 0 } costName)
                            {
                                price = new Price(amount, costName, currency.Icon, $"{amount} {costName}", costId);
                                amount = string.Empty;
                            }

                            break;
                        }

                        // Given for an achievement, at no cost: the achievement is the source, the NPC that
                        // hands the reward over its place.
                        if (price == null && amount.Length == 0 && entry.AchievementUnlock.ValueNullable?.Name.ExtractText() is { Length: > 0 } achievement)
                        {
                            SetItem(itemId, 10, SourceType.Achievement, achievement, places: ShopPlaces(shop.RowId));
                            continue;
                        }

                        // The name of a shop is the line of a menu, "Items", "Purchase Items": it says nothing
                        // next to a price, and is kept only when the currency is not known.
                        var named = price != null ? string.Empty : shopName;
                        SetItem(itemId, ShopPriority, type, Join(named, amount), seasonal, price: price, places: ShopPlaces(shop.RowId));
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
                    SetItem(itemId, ShopPriority, seasonal ? SourceType.Event : SourceType.Purchase, price != null ? string.Empty : shop?.Name.ExtractText() ?? string.Empty, seasonal, price: price, places: ShopPlaces(shopItems.RowId));
                }
            }
        });

        CollectableCatalog.Section(log, "grand company shop sources", () =>
        {
            // The quartermaster of each company sells the same for its own seals: a source per company,
            // as for any item sold for several currencies.
            var companyShops = data.GetExcelSheet<GCShop>().Where(shop => shop.GrandCompany.RowId != 0).ToDictionary(shop => shop.GrandCompany.RowId, shop => shop.RowId);
            var categories = data.GetExcelSheet<GCScripShopCategory>();
            foreach (var shelf in data.GetSubrowExcelSheet<GCScripShopItem>())
            {
                var company = categories.GetRowOrDefault(shelf.RowId)?.GrandCompany.RowId ?? 0;
                if (company == 0)
                    continue;

                foreach (var entry in shelf)
                {
                    var itemId = entry.Item.RowId;
                    if (itemId == 0 || entry.CostGCSeals == 0 || !byItem.Contains(itemId))
                        continue;

                    var amount = Number(entry.CostGCSeals);
                    var sealId = FirstCompanySeal + company - 1;
                    var price = items.GetRowOrDefault(sealId) is { } seal && seal.Name.ExtractText() is { Length: > 0 } sealName
                        ? new Price(amount, sealName, seal.Icon, $"{amount} {sealName}", sealId)
                        : null;
                    SetItem(itemId, ShopPriority, SourceType.Purchase, price != null ? string.Empty : amount, price: price,
                        places: companyShops.TryGetValue(company, out var shop) ? ShopPlaces(shop) : null);
                }
            }
        });

        CollectableCatalog.Section(log, "tournament rewards", () =>
        {
            // No sheet holds what a weekly tournament of the Gold Saucer gives: its card packs are written by hand.
            var competitions = data.GetExcelSheet<TripleTriadCompetition>();
            IReadOnlyList<Place>? recordkeeper = null;
            foreach (var (pack, competition) in ManualData.TournamentCardPacks)
            {
                if (!byItem.Contains(pack))
                    continue;

                var name = competition != 0 ? Loc.Capitalized(competitions.GetRowOrDefault(competition)?.Name.ExtractText() ?? string.Empty) : string.Empty;
                SetItem(pack, 35, SourceType.GoldSaucer, name.Length > 0 ? $"{Loc.WeeklyTournament}: {name}" : Loc.WeeklyTournament,
                    places: recordkeeper ??= catalog.NpcPlaces(ManualData.TournamentRecordkeeper));
            }
        });

        CollectableCatalog.Section(log, "recipe sources", () =>
        {
            // The recipe, as the crafting log names it, then the class that crafts it and its level.
            // Of the recipes of several classes for one item, the first is the one kept.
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

        CollectableCatalog.Section(log, "card duels", () =>
        {
            // A card is won from several opponents: they are one source, each of them a place of it.
            foreach (var duels in catalog.CardDuels.ToLookup(duel => duel.ItemId, duel => duel.Place))
                SetItem(duels.Key, 54, SourceType.GoldSaucer, Loc.TripleTriadDuel, places: duels.Distinct().ToList());
        });

        CollectableCatalog.Section(log, "card acquisition hints", () =>
        {
            // Cards rarely come from a shop; the game still gives a short text on how each one is obtained.
            var residents = data.GetExcelSheet<TripleTriadCardResident>();
            foreach (var card in catalog.Of(CollectionKind.TripleTriadCards))
            {
                var hint = Clean(residents.GetRowOrDefault(card.Id)?.AcquisitionType.ValueNullable?.Text.ValueNullable?.Text.ExtractText() ?? string.Empty).TrimEnd(':');
                // The hint of a card with a source says the same with fewer words: it is not a source more.
                if (hint.Length > 0 && !found.ContainsKey(card))
                    Set(card, 90, SourceType.Other, hint);
            }
        });

        CollectableCatalog.Section(log, "alternate sources", () =>
        {
            // The source with the lowest priority is the one of the entry, the first found among equals.
            // Each of the others goes to an alternate: by now the entry holds everything else they share.
            foreach (var (c, sources) in found)
            {
                var target = c;
                foreach (var source in sources.OrderBy(s => s.Priority))
                {
                    source.Apply(target ?? c.AddAlternate());
                    target = null;
                }
            }
        });

        CollectableCatalog.Section(log, "duty loot", () =>
        {
            // Each duty gets the collectables one of whose sources it is, by its row id, in the order of the collections.
            var loot = new Dictionary<uint, List<Collectable>>();
            foreach (var c in catalog.All)
            {
                foreach (var duty in c.Sources.SelectMany(source => source.SourceDuties).Distinct())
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
