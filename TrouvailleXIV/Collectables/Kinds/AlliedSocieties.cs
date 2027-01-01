using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // BeastTribe.MaxRank of the first four societies of A Realm Reborn: their reputation stops at
    // Trusted, and the quests they share then take them rank by rank to the last one, Allied.
    private const byte TrustedRank = 4;

    // The sheets do not date the societies. The patch of the currency of a society stands for it,
    // but for the societies the data set dates wrong (BeastTribe row, then the patch): the
    // currencies older than 4.1 only became items then.
    private static readonly Dictionary<uint, decimal> SocietyPatches = new()
    {
        [1] = 2.1m, [2] = 2.1m, [3] = 2.2m, [4] = 2.2m, [5] = 2.35m,
        [6] = 3.1m, [7] = 3.2m, [8] = 3.3m, [9] = 4.1m,
        [15] = 6.15m, [16] = 6.25m,
    };

    /// <summary>
    /// The allied societies, one entry each. The progress is the rank reached out of the highest
    /// the society has, and Rank names that rank.
    /// </summary>
    private void LoadAlliedSocieties()
    {
        var ranks = data.GetExcelSheet<BeastReputationRank>();
        var lastRank = (int)ranks.Max(r => r.RowId);
        var aetherytes = new AetheryteFinder(data);
        var patches = CsvLoader.LoadResource<ItemPatch>(CsvLoader.ItemPatchResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage);

        // The shops that take each currency: the vendor of a society is the one paid in its own.
        var shopsByCurrency = new Dictionary<uint, List<uint>>();
        foreach (var shop in data.GetExcelSheet<SpecialShop>())
        {
            foreach (var entry in shop.Item)
            {
                foreach (var cost in entry.ItemCosts)
                {
                    if (cost.CurrencyCost == 0 || cost.ItemCost.RowId == 0)
                        continue;

                    if (!shopsByCurrency.TryGetValue(cost.ItemCost.RowId, out var shops))
                        shopsByCurrency[cost.ItemCost.RowId] = shops = [];
                    if (!shops.Contains(shop.RowId))
                        shops.Add(shop.RowId);
                }
            }
        }

        // The quests of each society that are done once: the one that meets it, then one or a few
        // at each rank, which the reputation does not go past until they are completed.
        var storyQuests = data.GetExcelSheet<Quest>()
            .Where(q => q.BeastTribe.RowId != 0 && !q.IsRepeatable && q.RepeatIntervalType == 0 && q.Name.ExtractText().Length > 0)
            .ToLookup(q => q.BeastTribe.RowId);

        // The daily quests of each society: the ones accepted today count against its day.
        var dailyQuests = data.GetExcelSheet<Quest>()
            .Where(q => q.BeastTribe.RowId != 0 && q.IsRepeatable)
            .ToDictionary(q => (ushort)q.RowId, q => q.BeastTribe.RowId);

        foreach (var row in data.GetExcelSheet<BeastTribe>())
        {
            if (row.RowId == 0 || row.MaxRank == 0)
                continue;

            // The highest rank the game keeps for the society. From Heavensward on, the last rank
            // earned by reputation has a name of its own (Bloodsworn), and Allied is one step more,
            // not a rank: it comes with the quest the societies of an expansion share, where there
            // is one.
            var byReputation = row.MaxRank != TrustedRank;
            var highestRank = byReputation ? Math.Min(row.MaxRank, lastRank) : lastRank;
            var alliedQuest = byReputation ? row.IntersocietalQuest.RowId : 0;
            var goal = highestRank + (alliedQuest != 0 ? 1 : 0);

            // The name of each step, from 0 (the society is not met yet, which has no name).
            var names = new string[goal + 1];
            names[0] = string.Empty;
            for (var step = 1; step <= goal; step++)
            {
                names[step] = ranks.GetRowOrDefault((uint)Math.Min(step, lastRank)) is not { } rank ? string.Empty
                    : step == lastRank && byReputation ? rank.AlliedNames.ExtractText()
                    : rank.Name.ExtractText();
            }

            // What is left once the reputation is at its highest: the quests before the shared one, then that one.
            var lastQuests = new List<(uint Id, string Name)>();
            if (alliedQuest != 0 && row.IntersocietalQuest.ValueNullable is { } shared)
            {
                foreach (var previous in shared.PreviousQuest)
                {
                    if (previous.RowId != 0 && previous.ValueNullable is { } before)
                        lastQuests.Add((before.RowId, SourceFinder.Clean(before.Name.ExtractText())));
                }

                lastQuests.Add((shared.RowId, SourceFinder.Clean(shared.Name.ExtractText())));
            }

            // The currency of the society: its column shows how much of it the character holds.
            var currency = row.CurrencyItem.RowId != 0 && row.CurrencyItem.ValueNullable is { } token && token.Name.ExtractText().Length > 0 ? token : (Item?)null;
            var currencyName = currency?.Name.ExtractText() ?? string.Empty;
            var held = -1;

            // German has the singular in Name and the plural, which the game lists them by, apart.
            var id = row.RowId;
            var plural = row.Plural.ExtractText();
            Collectable? society = null;
            society = Add(
                CollectionKind.AlliedSocieties, id, Loc.Capitalized(plural.Length > 0 ? plural : row.Name.ExtractText()), row.Icon,
                _ =>
                {
                    // The rank changes with the character: its name is brought up to date with the rest of the state.
                    var standing = AlliedSocietyState.Standing(id, highestRank, alliedQuest);
                    if (society != null)
                    {
                        society.RankName = names[standing];

                        // At the highest rank without being an ally yet, the detail also names the quest to do next.
                        var quest = standing == highestRank ? AlliedSocietyState.FirstIncomplete(lastQuests) : default;
                        society.SourceDetail = quest.Id != 0 ? $"{names[standing]} - {Loc.QuestToDo(quest.Name)}" : names[standing];
                        society.SourceQuest = quest.Id != 0 ? QuestEntry(quest.Id) : null;
                        society.SourceQuestAt = quest.Id != 0 ? society.SourceDetail.Length - quest.Name.Length : 0;

                        if (currency is { } money && AlliedSocietyState.Held(money.RowId) is var count && count != held)
                        {
                            held = count;
                            society.CurrencyHeld = count;
                            society.Currency = HeldCurrency(count, currencyName, money.Icon, money.RowId);
                        }
                    }

                    return standing >= goal;
                });
            if (society == null)
                continue;

            society.Progress = () => AlliedSocietyState.Standing(id, highestRank, alliedQuest);

            // What is left of the day for this society alone: the daily quests of the day, all
            // societies together, can run out first.
            society.Allowance = () => AlliedSocietyState.DailyQuestsLeft(id, dailyQuests);
            society.AllowanceGoal = AlliedSocietyState.DailyQuestsPerSociety;

            // The quests on the way, by the rank they lead to: a quest asks for the rank before.
            // The quests the societies of an expansion share lead to the last step. Within a rank,
            // a quest comes after the ones of that rank it asks for.
            var stepQuests = storyQuests[id]
                .Where(q => q.BeastReputationRank.RowId < (uint)highestRank)
                .GroupBy(q => (int)q.BeastReputationRank.RowId + 1)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderBy(q => q.PreviousQuest.Any(p => g.Any(other => other.RowId == p.RowId))).ThenBy(q => q.RowId).Select(q => q.RowId).ToList());
            if (lastQuests.Count > 0)
                stepQuests[goal] = lastQuests.Select(q => q.Id).ToList();

            // The entries of the quests are only known once the quests collection is loaded.
            afterKinds.Add(() => society.QuestSteps = stepQuests
                .OrderBy(step => step.Key)
                .Select(step => new QuestStep(step.Key, names[step.Key], step.Value.Select(QuestEntry).OfType<Collectable>().Distinct().ToList()))
                .Where(step => step.Quests.Count > 0)
                .ToList());
            society.ProgressGoal = goal;
            society.SourceType = SourceType.Quest;

            // ExVersion starts at 0 for A Realm Reborn (2.x).
            society.ExpansionWithoutPatch = (int)row.Expansion.RowId + 2;
            society.Patch = SocietyPatches.TryGetValue(id, out var known) ? known : ItemPatch(patches, row.CurrencyItem.RowId);
            if (row.Level.RowId != 0 && row.Level.ValueNullable is { } level && NpcPlace(level, aetherytes) is { } place)
                society.Places = [place];

            // Nothing held until the character is known: the column is there from the start.
            if (currency is { } paidIn)
            {
                society.Currency = HeldCurrency(0, currencyName, paidIn.Icon, paidIn.RowId);

                // The vendor of the society is the shop paid in its currency.
                if (shopsByCurrency.TryGetValue(paidIn.RowId, out var shops) && shops.Select(shop => LocateShops().Places(shop)).FirstOrDefault(found => found.Count > 0) is { } vendors)
                    society.Vendors = vendors;
            }
        }
    }

    /// <summary>An amount of a currency the character holds, written as a price is.</summary>
    private static Price HeldCurrency(int count, string currency, uint icon, uint item)
    {
        var amount = count.ToString("N0", CultureInfo.InvariantCulture);
        return new Price(amount, currency, icon, $"{amount} {currency}", item);
    }

    /// <summary>
    /// The place of an NPC the sheets give as a Level row: its zone, then its name and its map
    /// coordinates, with the closest aetheryte. Null when the row is not an NPC on a known map.
    /// </summary>
    private Place? NpcPlace(Level level, AetheryteFinder aetherytes)
    {
        if (level.Type != ENpcLevel || level.Territory.ValueNullable is not { } territory || (level.Map.ValueNullable ?? territory.Map.ValueNullable) is not { SizeFactor: not 0 } map)
            return null;

        // The vertical axis of a map is the Z axis of the world.
        var (x, y) = (MapCoordinate(level.X, map.OffsetX, map.SizeFactor), MapCoordinate(level.Z, map.OffsetY, map.SizeFactor));
        var zone = territory.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
        if (zone.Length == 0)
            zone = map.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;

        var name = data.GetExcelSheet<ENpcResident>().GetRowOrDefault(level.Object.RowId) is { } resident ? NpcName(resident.Singular.ExtractText(), resident.Pronoun) : string.Empty;
        var coordinates = string.Create(CultureInfo.InvariantCulture, $"({x:0.0}, {y:0.0})");
        var detail = name.Length == 0 ? coordinates : $"{name} {coordinates}";
        if (zone.Length == 0)
            (zone, detail) = (detail, string.Empty);

        var aetheryte = aetherytes.Nearest(territory, map, x, y);
        return new Place(zone, detail, aetheryte?.RowId ?? 0, aetheryte?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty)
        {
            Spot = new MapSpot(territory.RowId, map.RowId, (float)x, (float)y),
        };
    }
}

/// <summary>
/// The standing of the character with the allied societies, which the unlock state of Dalamud
/// does not cover: it is read from the game client, which holds it wherever the character is.
/// </summary>
internal static unsafe class AlliedSocietyState
{
    /// <summary>How many daily quests of the allied societies a character can accept in a day, all societies together.</summary>
    public const int DailyQuests = 12;

    /// <summary>How many daily quests one society gives in a day.</summary>
    public const int DailyQuestsPerSociety = 3;

    /// <param name="society">The BeastTribe row.</param>
    /// <param name="dailyQuests">The society of each daily quest, by the low half of its Quest row, as the game client keeps it.</param>
    /// <returns>How many daily quests that society still gives today: those the character has not accepted since the reset.</returns>
    public static int DailyQuestsLeft(uint society, Dictionary<ushort, uint> dailyQuests)
    {
        var quests = QuestManager.Instance();
        if (quests == null)
            return 0;

        var accepted = 0;
        foreach (var quest in quests->DailyQuests)
        {
            if (quest.QuestId != 0 && dailyQuests.TryGetValue(quest.QuestId, out var tribe) && tribe == society)
                accepted++;
        }

        return Math.Max(0, DailyQuestsPerSociety - accepted);
    }

    /// <summary>How many of them the character can still accept today.</summary>
    public static int DailyQuestsLeft()
    {
        var quests = QuestManager.Instance();
        return quests == null ? 0 : (int)Math.Min(quests->GetBeastTribeAllowance(), DailyQuests);
    }

    /// <summary>How much of a currency the character holds, wherever it is kept.</summary>
    public static int Held(uint item)
    {
        var inventory = InventoryManager.Instance();
        return inventory == null ? 0 : inventory->GetInventoryItemCount(item);
    }

    /// <summary>
    /// How many of an item the character holds, as the tooltip of the game counts them: those of
    /// normal quality, then the total with those of high quality.
    /// </summary>
    public static (int Held, int Total) HeldAndTotal(uint item)
    {
        var inventory = InventoryManager.Instance();
        if (inventory == null)
            return (0, 0);

        var normal = inventory->GetInventoryItemCount(item);
        return (normal, normal + inventory->GetInventoryItemCount(item, true));
    }

    /// <summary>The first of these quests the character has not completed, with the id 0 when all are.</summary>
    public static (uint Id, string Name) FirstIncomplete(List<(uint Id, string Name)> quests)
    {
        foreach (var quest in quests)
        {
            if (!QuestManager.IsQuestComplete(quest.Id))
                return quest;
        }

        return default;
    }

    /// <param name="society">The BeastTribe row.</param>
    /// <param name="highestRank">The highest rank the game keeps for that society.</param>
    /// <param name="alliedQuest">The quest that makes the society an ally once at that rank, 0 if there is none.</param>
    /// <returns>The rank reached, from 0, or one more than the highest once allied by the quest.</returns>
    public static int Standing(uint society, int highestRank, uint alliedQuest)
    {
        var player = PlayerState.Instance();
        if (player == null)
            return 0;

        var rank = Math.Min(player->GetBeastTribeRank((byte)society), highestRank);
        return rank == highestRank && alliedQuest != 0 && QuestManager.IsQuestComplete(alliedQuest) ? rank + 1 : rank;
    }
}
