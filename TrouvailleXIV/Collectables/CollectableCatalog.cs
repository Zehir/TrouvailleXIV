using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// Every collectable of the game, read from the game's own data sheets.
/// Sources come from those sheets (shops, achievements, quests, recipes) and from the
/// LuminaSupplemental data set (duty drops, online store, patches...).
/// </summary>
public sealed class CollectableCatalog
{
    // ItemAction.Action values of the items that unlock a collectable when used.
    private const uint MountAction = 1322;
    private const uint MinionAction = 853;
    private const uint EmoteOrHairstyleAction = 2633;
    private const uint CardAction = 3357;
    private const uint BardingAction = 1013;
    private const uint OrchestrionAction = 25183;
    private const uint FashionAccessoryAction = 20086;
    private const uint GlassesAction = 37312;
    private const uint FramerKitAction = 29459;

    private const uint OrchestrionRollIcon = 25945;
    private const uint CardIconOffset = 87000;
    private const uint RetiredIcon = 786;

    // The one hairstyle no item unlocks: it comes with the Ceremony of Eternal Bonding.
    private const uint EternalBondingHairstyle = 228;

    // BannerCondition.UnlockType1 values.
    private const byte QuestCondition = 1;
    private const byte DutyCondition = 4;
    private const byte FramerKitCondition = 9;
    private const byte RankedFramerKitCondition = 11;

    // Hunting log: the row ids of MonsterNote are the class (or a million times the grand company)
    // followed by the number of the entry, from 1. The logs of the grand companies come after
    // those of the first eight classes in the game client.
    private const uint HuntingLogClassFactor = 10000;
    private const uint HuntingLogCompanyFactor = 1000000;
    private const int FirstCompanyHuntingLog = 7;
    private const uint Rogue = 29;

    // MapMarker.DataType of the markers that stand for an aetheryte.
    private const byte AetheryteMarker = 3;

    // Columns of the XBMPet sheet, which Lumina does not describe yet.
    private const int BeastmasterPetColumn = 0;
    private const int BeastmasterIconColumn = 4;

    public static readonly CollectionKind[] Kinds = Enum.GetValues<CollectionKind>();

    private readonly Dictionary<CollectionKind, List<Collectable>> byKind = Kinds.ToDictionary(k => k, _ => new List<Collectable>());

    public IReadOnlyList<Collectable> Of(CollectionKind kind) => byKind[kind];

    public IEnumerable<Collectable> All => Kinds.SelectMany(k => byKind[k]);

    /// <summary>The source types in use, in the order of their names in the interface language.</summary>
    public IReadOnlyList<SourceType> SourceTypesPresent { get; private set; } = [];

    public IReadOnlyList<string> CardTypesPresent { get; private set; } = [];

    public IReadOnlyList<int> ExpansionsPresent { get; private set; } = [];

    public static CollectableCatalog Load(IDataManager data, IPluginLog log)
    {
        var catalog = new CollectableCatalog();
        var titleCase = data.Language == ClientLanguage.English;

        // Items that unlock something, keyed by what they unlock.
        var unlockItems = new Dictionary<(uint Action, uint Key), Item>();
        var framerKitItems = new List<Item>();
        foreach (var item in data.GetExcelSheet<Item>())
        {
            if (item.ItemAction.RowId == 0 || item.ItemAction.ValueNullable is not { } action)
                continue;

            var type = action.Action.RowId;
            switch (type)
            {
                case MountAction or MinionAction or EmoteOrHairstyleAction or CardAction or BardingAction or FashionAccessoryAction:
                    unlockItems.TryAdd((type, action.Data[0]), item);
                    break;
                case OrchestrionAction or GlassesAction:
                    unlockItems.TryAdd((type, item.AdditionalData.RowId), item);
                    break;
                case FramerKitAction:
                    framerKitItems.Add(item);
                    break;
            }
        }

        Item? ItemFor(uint action, uint key) => unlockItems.TryGetValue((action, key), out var item) ? item : null;

        Collectable? Add(CollectionKind kind, uint id, string name, uint icon, Func<IUnlockState, bool> isUnlocked, Item? item, string cardType = "", int cardStars = 0)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            var collectable = new Collectable
            {
                Kind = kind,
                Id = id,
                Name = name,
                IconId = icon,
                IsUnlocked = isUnlocked,
                ItemId = item?.RowId ?? 0,
                Tradeable = item is { IsUntradable: false } && item.Value.ItemSearchCategory.RowId != 0,
                CardType = cardType,
                CardStars = cardStars,
            };
            catalog.byKind[kind].Add(collectable);
            return collectable;
        }

        // The sheets hold these names as common nouns ("company chocobo"). English gets title case;
        // the other languages only a capital, after German declension markers are resolved.
        string Title(string singular, int gender) => titleCase
            ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(singular)
            : Loc.Capitalized(Loc.Noun(singular, gender));

        Section(log, "mounts", () =>
        {
            foreach (var row in data.GetExcelSheet<Mount>().Where(r => r.Icon != 0 && r.Order >= 0).OrderBy(r => r.Order))
                Add(CollectionKind.Mounts, row.RowId, Title(row.Singular.ExtractText(), row.Pronoun), row.Icon, u => u.IsMountUnlocked(row), ItemFor(MountAction, row.RowId));
        });

        Section(log, "minions", () =>
        {
            foreach (var row in data.GetExcelSheet<Companion>().Where(r => r.Icon != 0).OrderBy(r => r.Order))
                Add(CollectionKind.Minions, row.RowId, Title(row.Singular.ExtractText(), row.Pronoun), row.Icon, u => u.IsCompanionUnlocked(row), ItemFor(MinionAction, row.RowId));
        });

        Section(log, "Triple Triad cards", () =>
        {
            var residents = data.GetExcelSheet<TripleTriadCardResident>();
            foreach (var row in data.GetExcelSheet<TripleTriadCard>())
            {
                if (row.RowId == 0)
                    continue;

                var resident = residents.GetRowOrDefault(row.RowId);
                var cardType = resident?.TripleTriadCardType.ValueNullable?.Name.ExtractText() ?? string.Empty;
                Add(
                    CollectionKind.TripleTriadCards, row.RowId, row.Name.ExtractText(), CardIconOffset + row.RowId,
                    u => u.IsTripleTriadCardUnlocked(row), ItemFor(CardAction, row.RowId),
                    string.IsNullOrEmpty(cardType) ? Loc.CardTypeNormal : cardType,
                    resident?.TripleTriadCardRarity.ValueNullable?.Stars ?? 0);
            }
        });

        Section(log, "emotes", () =>
        {
            foreach (var row in data.GetExcelSheet<Emote>().Where(r => r.UnlockLink != 0).OrderBy(r => r.Order))
                Add(CollectionKind.Emotes, row.RowId, row.Name.ExtractText(), row.Icon, u => u.IsEmoteUnlocked(row), ItemFor(EmoteOrHairstyleAction, row.UnlockLink));
        });

        Section(log, "hairstyles", () =>
        {
            // The sheet has one row per race and gender for the same hairstyle: keep one per unlock.
            var seen = new HashSet<uint>();
            foreach (var row in data.GetExcelSheet<CharaMakeCustomize>())
            {
                if (!row.IsPurchasable || row.UnlockLink == 0 || !seen.Add(row.UnlockLink))
                    continue;

                var item = ItemFor(EmoteOrHairstyleAction, row.UnlockLink) ?? row.HintItem.ValueNullable;
                var name = item?.Name.ExtractText() ?? (row.UnlockLink == EternalBondingHairstyle ? Loc.EternalBondingHairstyle : string.Empty);
                var hairstyle = Add(CollectionKind.Hairstyles, row.RowId, name, row.Icon, u => u.IsCharaMakeCustomizeUnlocked(row), item);

                // Without an item, the only thing known about the source is the hint the aesthetician gives.
                var hint = SourceFinder.Clean(row.Hint.ValueNullable?.Text.ExtractText() ?? string.Empty);
                if (hairstyle != null && item == null && hint.Length > 0)
                {
                    hairstyle.SourceType = SourceType.Other;
                    hairstyle.SourceDetail = hint;
                }
            }
        });

        Section(log, "orchestrion rolls", () =>
        {
            foreach (var row in data.GetExcelSheet<Orchestrion>())
            {
                if (row.RowId == 0)
                    continue;

                var item = ItemFor(OrchestrionAction, row.RowId);
                Add(CollectionKind.OrchestrionRolls, row.RowId, row.Name.ExtractText(), item?.Icon ?? OrchestrionRollIcon, u => u.IsOrchestrionUnlocked(row), item);
            }
        });

        Section(log, "fashion accessories", () =>
        {
            // The spectacles that became glasses in 7.0 are still in the sheet, with the "retired" icon.
            foreach (var row in data.GetExcelSheet<Ornament>().Where(r => r.RowId != 0 && r.Icon != 0 && r.Icon != RetiredIcon).OrderBy(r => r.Order))
                Add(CollectionKind.FashionAccessories, row.RowId, Title(row.Singular.ExtractText(), row.Pronoun), row.Icon, u => u.IsOrnamentUnlocked(row), ItemFor(FashionAccessoryAction, row.RowId));
        });

        Section(log, "glasses", () =>
        {
            // One entry per style; the colour variants of a style are unlocked together.
            foreach (var row in data.GetExcelSheet<GlassesStyle>().Where(r => r.RowId != 0).OrderBy(r => r.Order))
            {
                Item? item = null;
                foreach (var glasses in row.Glasses)
                    item ??= ItemFor(GlassesAction, glasses.RowId);

                Add(CollectionKind.Glasses, row.RowId, row.Name.ExtractText(), (uint)Math.Max(0, row.Icon), u => u.IsGlassesStyleUnlocked(row), item);
            }
        });

        Section(log, "bardings", () =>
        {
            foreach (var row in data.GetExcelSheet<BuddyEquip>().Where(r => r.RowId != 0).OrderBy(r => r.Order))
            {
                var icon = row.IconBody != 0 ? row.IconBody : row.IconHead != 0 ? row.IconHead : row.IconLegs;
                Add(CollectionKind.Bardings, row.RowId, row.Name.ExtractText(), icon, u => u.IsBuddyEquipUnlocked(row), ItemFor(BardingAction, row.RowId));
            }
        });

        Section(log, "framer's kits", () =>
        {
            foreach (var item in framerKitItems)
                Add(CollectionKind.FramerKits, item.RowId, item.Name.ExtractText(), item.Icon, u => u.IsItemUnlocked(item), item);
        });

        Section(log, "portrait designs without a kit", () =>
        {
            // Some designs come from a quest or a duty instead of a framer's kit. Each one is a single
            // portrait background; the groups of backgrounds sharing one condition are not sets of their own.
            var quests = data.GetExcelSheet<Quest>();
            var instances = data.GetExcelSheet<InstanceContent>();
            foreach (var group in data.GetExcelSheet<BannerBg>().Where(r => r.UnlockCondition.RowId != 0).GroupBy(r => r.UnlockCondition.RowId))
            {
                var background = group.First();
                if (group.Count() != 1 || background.UnlockCondition.ValueNullable is not { } condition)
                    continue;

                if (condition.UnlockType1 is FramerKitCondition or RankedFramerKitCondition)
                    continue;

                var design = Add(
                    CollectionKind.FramerKits, condition.RowId, background.Name.ExtractText(), (uint)Math.Max(0, background.Icon),
                    u => u.IsBannerBgUnlocked(background), null);
                if (design == null)
                    continue;

                var criterion = condition.UnlockCriteria1[0].RowId;
                var (type, detail) = condition.UnlockType1 switch
                {
                    QuestCondition => (SourceType.Quest, SourceFinder.Clean(quests.GetRowOrDefault(criterion)?.Name.ExtractText() ?? string.Empty)),
                    DutyCondition => (SourceType.Raid, Loc.Capitalized(instances.GetRowOrDefault(criterion)?.ContentFinderCondition.ValueNullable?.Name.ExtractText() ?? string.Empty)),
                    _ => (SourceType.Other, string.Empty),
                };

                if (detail.Length == 0)
                {
                    type = SourceType.Other;
                    detail = SourceFinder.Clean(condition.UnlockHint.ValueNullable?.Text.ExtractText() ?? string.Empty);
                }

                if (detail.Length > 0)
                {
                    design.SourceType = type;
                    design.SourceDetail = detail;
                }
            }
        });

        Section(log, "hunting log", () =>
        {
            // One collectable per monster to slay: an entry of the log asks for up to four of them.
            var classes = data.GetExcelSheet<ClassJob>();
            var aetherytes = new AetheryteFinder(data);
            foreach (var row in data.GetExcelSheet<MonsterNote>())
            {
                var company = row.RowId >= HuntingLogCompanyFactor;
                var owner = row.RowId / (company ? HuntingLogCompanyFactor : HuntingLogClassFactor);
                var number = (int)(row.RowId % HuntingLogClassFactor) - 1;
                var index = company ? FirstCompanyHuntingLog + (int)owner : (int)(classes.GetRowOrDefault(owner)?.MonsterNote.RowId ?? uint.MaxValue);
                if (number < 0 || index < 0)
                    continue;

                var (rank, position) = (number / HuntingLog.EntriesPerRank, number % HuntingLog.EntriesPerRank);
                var entryName = row.Name.ExtractText();

                // The grand companies have fewer ranks than the classes: their last rows have no target.
                for (var i = 0; i < row.MonsterNoteTarget.Count; i++)
                {
                    if (row.MonsterNoteTarget[i].RowId == 0 || row.MonsterNoteTarget[i].ValueNullable is not { } target || target.BNpcName.ValueNullable is not { } monster)
                        continue;

                    var monsterName = Title(monster.Singular.ExtractText(), monster.Pronoun);
                    if (monsterName.Length == 0)
                        continue;

                    var (slot, kills) = (i, row.Count[i]);
                    var collectable = Add(
                        CollectionKind.HuntingLog, (row.RowId * 10) + (uint)i, monsterName, (uint)Math.Max(0, target.Icon),
                        _ => HuntingLog.Kills(index, rank, position, slot, kills) >= kills, null);
                    if (collectable == null)
                        continue;

                    collectable.LogEntry = entryName;
                    collectable.Progress = () => HuntingLog.Kills(index, rank, position, slot, kills);
                    collectable.ProgressGoal = kills;

                    // The zone, then the place inside it as the log of the game gives them. The monsters
                    // that have no zone (those of a dungeon) only have the place.
                    var places = target.PlaceNameZone.Take(1).Concat(target.PlaceNameLocation.Take(1))
                        .Select(place => place.ValueNullable?.Name.ExtractText() ?? string.Empty)
                        .Where(place => place.Length > 0).Distinct().ToList();
                    collectable.SourceType = SourceType.Monsters;
                    collectable.SourceDetail = places.ElementAtOrDefault(0) ?? string.Empty;
                    collectable.SourceSubDetail = places.ElementAtOrDefault(1) ?? string.Empty;
                    collectable.SourceIsPlace = places.Count > 0;

                    var zone = target.PlaceNameZone.FirstOrDefault(place => place.RowId != 0).RowId;
                    var location = target.PlaceNameLocation.FirstOrDefault(place => place.RowId != 0).RowId;
                    if (aetherytes.Nearest(zone, location) is { } aetheryte)
                    {
                        collectable.AetheryteId = aetheryte.RowId;
                        collectable.AetheryteName = aetheryte.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
                    }

                    // The log came with A Realm Reborn, the rogue's with the class.
                    collectable.Patch = !company && owner == Rogue ? 2.4m : 2.0m;
                }
            }
        });

        Section(log, "beastmaster bestiary", () =>
        {
            // Lumina's definition of the sheet does not match the game data: it is read by column.
            var names = data.GetExcelSheet<Pet>();
            foreach (var row in data.Excel.GetSheet<RawRow>(name: "XBMPet"))
            {
                if (row.RowId == 0)
                    continue;

                var id = row.RowId;
                var name = names.GetRowOrDefault((uint)Math.Max(0, row.ReadInt32Column(BeastmasterPetColumn)))?.Name.ExtractText() ?? string.Empty;
                Add(CollectionKind.BeastmasterBestiary, row.RowId, Title(name, 0), row.ReadUInt32Column(BeastmasterIconColumn), _ => BeastmasterPets.IsUnlocked(id), null);
            }
        });

        SourceFinder.Fill(catalog, data, log);

        catalog.SourceTypesPresent = catalog.All.Select(c => c.SourceType).Distinct()
            .OrderBy(s => s == SourceType.Unknown).ThenBy(Loc.Source, Loc.Comparer).ToList();
        catalog.CardTypesPresent = catalog.Of(CollectionKind.TripleTriadCards).Select(c => c.CardType).Distinct()
            .OrderBy(s => s, Loc.Comparer).ToList();
        catalog.ExpansionsPresent = catalog.All.Select(c => c.Expansion).Where(e => e != 0).Distinct().OrderBy(e => e).ToList();
        return catalog;
    }

    /// <summary>
    /// Finds the aetheryte closest to a place of a zone, going by the markers of the zone's map:
    /// the aetherytes and the named places are both on it.
    /// </summary>
    private sealed class AetheryteFinder(IDataManager data)
    {
        private readonly Dictionary<uint, List<MapMarker>> markersByZone = [];

        public Aetheryte? Nearest(uint zone, uint location)
        {
            if (zone == 0)
                return null;

            if (!markersByZone.TryGetValue(zone, out var markers))
                markersByZone[zone] = markers = MarkersOf(zone);

            var candidates = markers.Where(m => m.DataType == AetheryteMarker).ToList();
            if (candidates.Count == 0)
                return null;

            // Without a marker for the place, any aetheryte of the zone is as good as another.
            var chosen = candidates[0];
            if (location != 0 && markers.Where(m => m.PlaceNameSubtext.RowId == location).Cast<MapMarker?>().FirstOrDefault() is { } place)
                chosen = candidates.MinBy(m => Math.Pow(m.X - place.X, 2) + Math.Pow(m.Y - place.Y, 2));

            return data.GetExcelSheet<Aetheryte>().GetRowOrDefault(chosen.DataKey.RowId);
        }

        /// <summary>The markers of the first map of the zone that shows an aetheryte one can teleport to.</summary>
        private List<MapMarker> MarkersOf(uint zone)
        {
            var allMarkers = data.GetSubrowExcelSheet<MapMarker>();
            var aetherytes = data.GetExcelSheet<Aetheryte>();
            foreach (var territory in data.GetExcelSheet<TerritoryType>().Where(t => t.PlaceName.RowId == zone))
            {
                if (territory.Map.ValueNullable is not { } map || !allMarkers.HasRow(map.MapMarkerRange))
                    continue;

                var markers = allMarkers.GetRow(map.MapMarkerRange)
                    .Where(m => m.DataType != AetheryteMarker || aetherytes.GetRowOrDefault(m.DataKey.RowId) is { IsAetheryte: true })
                    .ToList();
                if (markers.Any(m => m.DataType == AetheryteMarker))
                    return markers;
            }

            return [];
        }
    }

    /// <summary>Runs one loading step; a sheet that fails to read must not take the others down.</summary>
    internal static void Section(IPluginLog log, string what, System.Action load)
    {
        try
        {
            load();
        }
        catch (Exception ex)
        {
            log.Error(ex, $"Could not load {what}.");
        }
    }
}
