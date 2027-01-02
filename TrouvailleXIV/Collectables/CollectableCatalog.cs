using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Lumina.Text.ReadOnly;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// Every collectable of the game, read from the game's own data sheets.
/// Sources come from those sheets (shops, achievements, quests, recipes) and from the
/// LuminaSupplemental data set (duty drops, online store, patches...).
///
/// The kinds added after the first ones each have their loader in a file of their own, under Kinds.
/// </summary>
public sealed partial class CollectableCatalog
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
    private const char UnreleasedMarker = '●';
    private const uint FramerKitAction = 29459;
    private const uint CreatureAction = 50454;

    private const uint OrchestrionRollIcon = 25945;
    private const uint CardIconOffset = 87000;

    /// <summary>From the icon of a mount or a minion to the large picture its guide shows of it.</summary>
    private const uint GuideImageOffset = 64000;

    /// <summary>From the icon of a fashion accessory to the large picture its guide shows of it.</summary>
    private const uint AccessoryImageOffset = 59000;
    private const uint RetiredIcon = 786;

    // The one hairstyle no item unlocks: it comes with the Ceremony of Eternal Bonding.
    private const uint EternalBondingHairstyle = 228;

    /// <summary>The kinds an entry can be of: every one but <see cref="CollectionKind.All"/>, which holds those of the others.</summary>
    public static readonly CollectionKind[] Kinds = Enum.GetValues<CollectionKind>().Where(k => k != CollectionKind.All).ToArray();

    private readonly Dictionary<CollectionKind, List<Collectable>> byKind = Kinds.ToDictionary(k => k, _ => new List<Collectable>());

    // What the loaders work with. The items are only kept while loading.
    private readonly IDataManager data;
    private readonly IPluginLog log;
    private readonly bool titleCase;
    private readonly Dictionary<(uint Action, uint Key), Item> unlockItems = [];

    private CollectableCatalog(IDataManager data, IPluginLog log)
    {
        this.data = data;
        this.log = log;
        titleCase = data.Language == ClientLanguage.English;
    }

    public IReadOnlyList<Collectable> Of(CollectionKind kind) => byKind.TryGetValue(kind, out var entries) ? entries : [];

    // The entries of the quests collection by quest (Quest row): several quests can share one.
    private readonly Dictionary<uint, Collectable> questEntries = [];

    /// <summary>The entry of the quests collection for a quest, null when it holds none. Only known once the quests are loaded.</summary>
    public Collectable? QuestEntry(uint quest) => questEntries.GetValueOrDefault(quest);

    private readonly Dictionary<CollectionKind, List<CollectionSection>> sections = [];

    /// <summary>The sections of a collection, in display order: empty for a collection the game does not cut.</summary>
    public IReadOnlyList<CollectionSection> SectionsOf(CollectionKind kind)
        => sections.TryGetValue(kind, out var list) ? list : [];

    public IEnumerable<Collectable> All => Kinds.SelectMany(k => byKind[k]);

    /// <summary>Every entry under each of its sources: the entry, then its alternates. What the table has a row for.</summary>
    public IEnumerable<Collectable> AllSources => All.SelectMany(c => c.Sources);

    /// <summary>The entries of a kind under each of their sources.</summary>
    public IEnumerable<Collectable> SourcesOf(CollectionKind kind) => byKind[kind].SelectMany(c => c.Sources);

    /// <summary>The kinds with at least one entry: the others are not shown anywhere.</summary>
    public IReadOnlyList<CollectionKind> KindsPresent { get; private set; } = [];

    /// <summary>The source types in use, in the order of their names in the interface language.</summary>
    public IReadOnlyList<SourceType> SourceTypesPresent { get; private set; } = [];

    /// <summary>
    /// The groups of the Source filter with their source types in use, in the same order. A group
    /// with a single type in use is left out: that type stands alone.
    /// </summary>
    public IReadOnlyList<(SourceGroup Group, IReadOnlyList<SourceType> Sources)> SourceGroupsPresent { get; private set; } = [];

    /// <summary>The source types in use that are in none of <see cref="SourceGroupsPresent"/>.</summary>
    public IReadOnlyList<SourceType> UngroupedSourceTypesPresent { get; private set; } = [];

    public IReadOnlyList<string> CardTypesPresent { get; private set; } = [];

    // The ItemUICategory rows of the currencies proper: "Currency" (the gemstones, the scrips of
    // the Firmament...) and "Other" (the gil, MGP, the seals, the tomestones...), and the one of
    // what a seasonal event trades, "Seasonal Miscellany".
    private const uint CurrencyCategory = 100;
    private const uint OtherCategory = 63;
    private const uint SeasonalCategory = 85;

    public IReadOnlyList<int> ExpansionsPresent { get; private set; } = [];

    /// <summary>The currencies the shops take, by group then by name, each with the sources of the entries paid in it.</summary>
    public IReadOnlyList<CurrencyOption> CurrenciesPresent { get; private set; } = [];

    /// <summary>The kinds with at least one tradeable entry: the others have no use for a Tradeable column.</summary>
    public IReadOnlySet<CollectionKind> KindsWithTradeable { get; private set; } = new HashSet<CollectionKind>();

    /// <summary>The kinds with at least one entry that has places: the others have no use for a Location column.</summary>
    public IReadOnlySet<CollectionKind> KindsWithPlaces { get; private set; } = new HashSet<CollectionKind>();

    /// <summary>The kinds with at least one entry earned little by little: the others have no use for a Progress column.</summary>
    public IReadOnlySet<CollectionKind> KindsWithProgress { get; private set; } = new HashSet<CollectionKind>();

    /// <summary>The kinds with at least one entry that earns a currency of its own: the others have no use for a Currency column.</summary>
    public IReadOnlySet<CollectionKind> KindsWithCurrency { get; private set; } = new HashSet<CollectionKind>();

    /// <summary>The kinds whose entries do not all have the same source: the others have no use for a Source column.</summary>
    public IReadOnlySet<CollectionKind> KindsWithSources { get; private set; } = new HashSet<CollectionKind>();

    /// <summary>The kinds with at least one entry that has vendors: the others have no use for a Vendor column.</summary>
    public IReadOnlySet<CollectionKind> KindsWithVendors { get; private set; } = new HashSet<CollectionKind>();

    /// <summary>What is left to do once every kind is loaded: what needs the entries of another kind, whatever the order they load in.</summary>
    private readonly List<System.Action> afterKinds = [];

    /// <summary>
    /// A source the loader of a kind found itself for an entry. <see cref="SourceFinder"/> counts
    /// it with the ones it finds for the item of the entry: the entry has a row for each. Two of
    /// them are two sources whenever they read differently, two monsters of one duty included.
    /// </summary>
    /// <param name="Priority">Where it stands among the sources of the entry: the lowest is the one of the entry itself.</param>
    /// <param name="Duty">The duty of a source that is one (ContentFinderCondition row), else 0.</param>
    /// <param name="Place">Where it is, null when nothing places it: a duty gets its entrance later.</param>
    internal sealed record LoaderSource(Collectable Entry, int Priority, SourceType Type, string Detail, uint Duty = 0, Place? Place = null);

    /// <summary>The sources the loaders found themselves, in the order they were found.</summary>
    internal List<LoaderSource> LoaderSources { get; } = [];

    // How many entrances Location names for an entry found in several duties: what a cell holds.
    private const int MaxDutyPlaces = 3;

    public static CollectableCatalog Load(IDataManager data, IPluginLog log)
    {
        var catalog = new CollectableCatalog(data, log);
        catalog.LoadKinds();
        foreach (var action in catalog.afterKinds)
            action();
        SourceFinder.Fill(catalog, data, log);

        // The quest a source names, as the entry the quests collection has of it.
        foreach (var c in catalog.AllSources)
        {
            if (c.SourceQuestId != 0)
                c.SourceQuest = catalog.QuestEntry(c.SourceQuestId);
            if (c.SourceQuestOptions.Count > 0)
                c.SourceQuestOptionEntries = c.SourceQuestOptions.Select(option => catalog.QuestEntry(option.QuestId)).ToList();
        }

        // What each quest asks for, gives and opens: the entries whose source is a quest are known now.
        catalog.LinkQuests();

        // The duty of each entry, when the Duty Finder has it: a drop can come from a duty it does not list.
        var finderDuties = data.GetExcelSheet<ContentFinderCondition>();
        foreach (var c in catalog.AllSources)
        {
            var duty = c.Kind == CollectionKind.Duties ? c.Id : c.SourceDuties.Count > 0 ? c.SourceDuties[0] : 0;
            if (duty != 0 && finderDuties.GetRowOrDefault(duty) is { } row && (row.IsInDutyFinder || row.HighEndDuty))
                c.FinderDuty = duty;
        }

        // Where the duty of each entry is entered from, when the entry has no place of its own: the
        // duty itself, or the duties it drops in, the ones that share an entrance counted once.
        var entrances = catalog.LocateDuties();
        foreach (var c in catalog.AllSources)
        {
            if (c.Places.Count > 0 || (c.Kind != CollectionKind.Duties && c.SourceDuties.Count == 0))
                continue;

            var places = (c.Kind == CollectionKind.Duties ? [c.Id] : c.SourceDuties)
                .Select(entrances.Place).OfType<Place>().Distinct().Take(MaxDutyPlaces).ToList();
            if (places.Count > 0)
                c.Places = places;
        }

        catalog.PlaceAchievements(entrances);
        catalog.PlaceTitles();
        catalog.FindZones();

        catalog.KindsPresent = Kinds.Where(k => catalog.byKind[k].Count > 0).ToList();
        catalog.SourceTypesPresent = catalog.AllSources.Select(c => c.SourceType).Distinct()
            .OrderBy(s => s == SourceType.Unknown).ThenBy(Loc.Source, Loc.Comparer).ToList();
        catalog.SourceGroupsPresent = catalog.SourceTypesPresent.Where(s => SourceGroups.Of(s) != null)
            .GroupBy(s => SourceGroups.Of(s)!.Value).Where(g => g.Count() > 1).OrderBy(g => g.Key)
            .Select(g => (g.Key, (IReadOnlyList<SourceType>)g.ToList())).ToList();
        var grouped = catalog.SourceGroupsPresent.SelectMany(g => g.Sources).ToHashSet();
        catalog.UngroupedSourceTypesPresent = catalog.SourceTypesPresent.Where(s => !grouped.Contains(s)).ToList();
        catalog.CardTypesPresent = catalog.Of(CollectionKind.TripleTriadCards).Select(c => c.CardType).Distinct()
            .OrderBy(s => s, Loc.Comparer).ToList();
        catalog.ExpansionsPresent = catalog.All.Select(c => c.Expansion).Where(e => e != 0).Distinct().OrderBy(e => e).ToList();
        // The currencies are filed under four groups, in this order: the currencies proper, by the
        // category the game gives their item, those of the allied societies, which the game files
        // with the first, what a seasonal event trades, and every other item a shop takes.
        var currencyItems = catalog.data.GetExcelSheet<Item>();
        var societyCurrencies = catalog.data.GetExcelSheet<BeastTribe>().Select(t => t.CurrencyItem.RowId).Where(id => id != 0).ToHashSet();
        var currencyGroups = new[] { Loc.CurrencyGroupCurrencies, Loc.Collection(CollectionKind.AlliedSocieties), Loc.CurrencyGroupSeasonal, Loc.CurrencyGroupItems };
        int CurrencyGroup(uint itemId)
            => societyCurrencies.Contains(itemId) ? 1 : currencyItems.GetRowOrDefault(itemId)?.ItemUICategory.RowId switch
            {
                CurrencyCategory or OtherCategory => 0,
                SeasonalCategory => 2,
                _ => 3,
            };

        catalog.CurrenciesPresent = catalog.AllSources.Where(c => c.Price is { ItemId: not 0 })
            .GroupBy(c => c.Price!.ItemId)
            .Select(g => (Group: CurrencyGroup(g.Key), Price: g.First().Price!, Sources: g.Select(c => c.SourceType).ToHashSet()))
            .OrderBy(o => o.Group).ThenBy(o => o.Price.Currency, Loc.Comparer)
            .Select(o => new CurrencyOption(o.Price.ItemId, Loc.Capitalized(o.Price.Currency), o.Price.IconId, currencyGroups[o.Group], o.Sources))
            .ToList();
        catalog.KindsWithTradeable = Kinds.Where(k => catalog.byKind[k].Any(c => c.Tradeable)).ToHashSet();
        catalog.KindsWithPlaces = Kinds.Where(k => catalog.SourcesOf(k).Any(c => c.Places.Count > 0)).ToHashSet();
        catalog.KindsWithProgress = Kinds.Where(k => catalog.byKind[k].Any(c => c.Progress != null)).ToHashSet();
        catalog.KindsWithCurrency = Kinds.Where(k => catalog.byKind[k].Any(c => c.Currency != null)).ToHashSet();
        catalog.KindsWithSources = Kinds.Where(k => catalog.SourcesOf(k).Select(c => c.SourceType).Distinct().Skip(1).Any()).ToHashSet();
        catalog.KindsWithVendors = Kinds.Where(k => catalog.byKind[k].Any(c => c.Vendors.Count > 0)).ToHashSet();
        return catalog;
    }

    /// <summary>
    /// Adds one entry to a kind, in display order. Returns null, and adds nothing, when it has no name.
    /// The item is the one that unlocks it when used, if any: the sources of that item become its own.
    /// </summary>
    private Collectable? Add(CollectionKind kind, uint id, string name, uint icon, Func<IUnlockState, bool> isUnlocked, Item? item = null, string cardType = "", int cardStars = 0)
    {
        // The developers mark the rows that are not released with a bullet at the start of the name.
        if (string.IsNullOrWhiteSpace(name) || name.StartsWith(UnreleasedMarker))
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
        if (item is { } unlocking)
            Describe(collectable, () => unlocking.Description);

        byKind[kind].Add(collectable);
        return collectable;
    }

    /// <summary>
    /// Gives an entry its description: the first of the texts that is not empty, read when the
    /// tooltip asks for it. An entry added with an item has the description of that item until
    /// this is called; the texts given here come before it.
    /// </summary>
    private static void Describe(Collectable? collectable, params Func<ReadOnlySeString?>[] texts)
    {
        if (collectable == null)
            return;

        var fallback = collectable.DescriptionSource;
        collectable.DescriptionSource = () =>
        {
            foreach (var text in texts)
            {
                var description = SourceFinder.Clean(text()?.ExtractText() ?? string.Empty);
                if (description.Length > 0)
                    return description;
            }

            return fallback?.Invoke() ?? string.Empty;
        };
    }

    /// <summary>
    /// The sheets hold some names as common nouns ("company chocobo"). English gets title case;
    /// the other languages only a capital, after German declension markers are resolved.
    /// Gender is the sheet's Pronoun column.
    /// </summary>
    internal string Title(string singular, int gender) => titleCase
        ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(singular)
        : Loc.Capitalized(Loc.Noun(singular, gender));

    /// <summary>The item that unlocks something when used, from its ItemAction type and what it unlocks.</summary>
    private Item? ItemFor(uint action, uint key) => unlockItems.TryGetValue((action, key), out var item) ? item : null;

    private void LoadKinds()
    {
        // Items that unlock something, keyed by what they unlock.
        var framerKitItems = new List<Item>();
        foreach (var item in data.GetExcelSheet<Item>())
        {
            if (item.ItemAction.RowId == 0 || item.ItemAction.ValueNullable is not { } action)
                continue;

            var type = action.Action.RowId;
            switch (type)
            {
                case MountAction or MinionAction or EmoteOrHairstyleAction or CardAction or BardingAction or FashionAccessoryAction or CreatureAction:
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

        Section(log, "mounts", () =>
        {
            // The guide of the game shows the long description; the short one is what the action does.
            var transients = data.GetExcelSheet<MountTransient>();
            foreach (var row in data.GetExcelSheet<Mount>().Where(r => r.Icon != 0 && r.Order >= 0).OrderBy(r => r.Order))
            {
                var mount = Add(CollectionKind.Mounts, row.RowId, Title(row.Singular.ExtractText(), row.Pronoun), row.Icon, u => u.IsMountUnlocked(row), ItemFor(MountAction, row.RowId));
                Describe(mount, () => transients.GetRowOrDefault(row.RowId)?.DescriptionEnhanced, () => transients.GetRowOrDefault(row.RowId)?.Description);
                if (mount != null)
                    mount.ImageId = row.Icon + GuideImageOffset;
            }
        });

        Section(log, "minions", () =>
        {
            var transients = data.GetExcelSheet<CompanionTransient>();
            foreach (var row in data.GetExcelSheet<Companion>().Where(r => r.Icon != 0).OrderBy(r => r.Order))
            {
                var minion = Add(CollectionKind.Minions, row.RowId, Title(row.Singular.ExtractText(), row.Pronoun), row.Icon, u => u.IsCompanionUnlocked(row), ItemFor(MinionAction, row.RowId));
                Describe(minion, () => transients.GetRowOrDefault(row.RowId)?.DescriptionEnhanced, () => transients.GetRowOrDefault(row.RowId)?.Description);
                if (minion != null)
                    minion.ImageId = row.Icon + GuideImageOffset;
            }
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
                var card = Add(
                    CollectionKind.TripleTriadCards, row.RowId, Loc.Capitalized(row.Name.ExtractText()), CardIconOffset + row.RowId,
                    u => u.IsTripleTriadCardUnlocked(row), ItemFor(CardAction, row.RowId),
                    string.IsNullOrEmpty(cardType) ? Loc.CardTypeNormal : cardType,
                    resident?.TripleTriadCardRarity.ValueNullable?.Stars ?? 0);
                Describe(card, () => row.Description);

                // The icon of a card is already its full picture, only drawn small.
                if (card != null)
                    card.ImageId = card.IconId;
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

        Section(log, "orchestrion rolls", LoadOrchestrionRolls);

        Section(log, "fashion accessories", () =>
        {
            // The spectacles that became glasses in 7.0 are still in the sheet, with the "retired" icon.
            var transients = data.GetExcelSheet<OrnamentTransient>();
            foreach (var row in data.GetExcelSheet<Ornament>().Where(r => r.RowId != 0 && r.Icon != 0 && r.Icon != RetiredIcon).OrderBy(r => r.Order))
            {
                var accessory = Add(CollectionKind.FashionAccessories, row.RowId, Title(row.Singular.ExtractText(), row.Pronoun), row.Icon, u => u.IsOrnamentUnlocked(row), ItemFor(FashionAccessoryAction, row.RowId));
                Describe(accessory, () => transients.GetRowOrDefault(row.RowId)?.Text);
                if (accessory != null)
                    accessory.ImageId = row.Icon + AccessoryImageOffset;
            }
        });

        Section(log, "glasses", () =>
        {
            // One entry per style; the colour variants of a style are unlocked together.
            foreach (var row in data.GetExcelSheet<GlassesStyle>().Where(r => r.RowId != 0).OrderBy(r => r.Order))
            {
                Item? item = null;
                foreach (var glasses in row.Glasses)
                    item ??= ItemFor(GlassesAction, glasses.RowId);

                var style = Add(CollectionKind.Glasses, row.RowId, row.Name.ExtractText(), (uint)Math.Max(0, row.Icon), u => u.IsGlassesStyleUnlocked(row), item);
                Describe(style, () => row.Glasses.Count > 0 ? row.Glasses[0].ValueNullable?.Description : null);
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

        Section(log, "framer's kits", () => LoadFramerKits(framerKitItems));
        Section(log, "portrait and plate elements", LoadPortraitElements);

        // One file per kind under Kinds.
        Section(log, "Triple Triad NPCs", LoadTripleTriadNpcs);
        Section(log, "sightseeing log", LoadSightseeingLog);
        Section(log, "crafting log", LoadCraftingLog);
        Section(log, "gathering log", LoadGatheringLog);
        Section(log, "fishing log", LoadFishingLog);
        Section(log, "fish guide", LoadFishGuide);
        Section(log, "hunting log", LoadHuntingLog);
        Section(log, "Master's Bestiary", LoadBeastmasterBestiary);
        Section(log, "duties", LoadDuties);
        Section(log, "blue magic", LoadBlueMagic);
        Section(log, "aether currents", LoadAetherCurrents);
        Section(log, "quests", LoadQuests);
        Section(log, "master recipe books", LoadMasterRecipeBooks);
        Section(log, "folklore books", LoadFolkloreBooks);
        Section(log, "aetherytes", LoadAetherytes);
        Section(log, "Bozjan field notes", LoadBozjaFieldNotes);
        Section(log, "Eureka logos actions", LoadEurekaLogosActions);
        Section(log, "phantom jobs", LoadPhantomJobs);
        Section(log, "variant dungeon records", LoadVariantDungeonRecords);
        Section(log, "allied societies", LoadAlliedSocieties);
        Section(log, "custom deliveries", LoadCustomDeliveries);
        Section(log, "coffers", LoadCoffers);
        Section(log, "achievements", LoadAchievements);
        Section(log, "titles", LoadTitles);

        unlockItems.Clear();
        unlockItems.TrimExcess();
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
