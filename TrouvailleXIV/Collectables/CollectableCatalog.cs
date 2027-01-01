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
    private const uint FramerKitAction = 29459;

    private const uint OrchestrionRollIcon = 25945;
    private const uint CardIconOffset = 87000;

    /// <summary>From the icon of a mount or a minion to the large picture its guide shows of it.</summary>
    private const uint GuideImageOffset = 64000;

    /// <summary>From the icon of a fashion accessory to the large picture its guide shows of it.</summary>
    private const uint AccessoryImageOffset = 59000;
    private const uint RetiredIcon = 786;

    // The one hairstyle no item unlocks: it comes with the Ceremony of Eternal Bonding.
    private const uint EternalBondingHairstyle = 228;

    // BannerCondition.UnlockType1 values.
    private const byte QuestCondition = 1;
    private const byte DutyCondition = 4;
    private const byte FramerKitCondition = 9;
    private const byte RankedFramerKitCondition = 11;

    public static readonly CollectionKind[] Kinds = Enum.GetValues<CollectionKind>();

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

    public IReadOnlyList<Collectable> Of(CollectionKind kind) => byKind[kind];

    public IEnumerable<Collectable> All => Kinds.SelectMany(k => byKind[k]);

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

    public IReadOnlyList<int> ExpansionsPresent { get; private set; } = [];

    /// <summary>The kinds with at least one entry whose patch is known: the others have no use for a Patch column.</summary>
    public IReadOnlySet<CollectionKind> KindsWithPatch { get; private set; } = new HashSet<CollectionKind>();

    /// <summary>The kinds with at least one tradeable entry: the others have no use for a Tradeable column.</summary>
    public IReadOnlySet<CollectionKind> KindsWithTradeable { get; private set; } = new HashSet<CollectionKind>();

    /// <summary>The kinds with at least one entry that has places: the others have no use for a Location column.</summary>
    public IReadOnlySet<CollectionKind> KindsWithPlaces { get; private set; } = new HashSet<CollectionKind>();

    /// <summary>The kinds with at least one entry earned little by little: the others have no use for a Progress column.</summary>
    public IReadOnlySet<CollectionKind> KindsWithProgress { get; private set; } = new HashSet<CollectionKind>();

    public static CollectableCatalog Load(IDataManager data, IPluginLog log)
    {
        var catalog = new CollectableCatalog(data, log);
        catalog.LoadKinds();
        SourceFinder.Fill(catalog, data, log);

        // The duty of each entry, when the Duty Finder has it: a drop can come from a duty it does not list.
        var finderDuties = data.GetExcelSheet<ContentFinderCondition>();
        foreach (var c in catalog.All)
        {
            var duty = c.Kind == CollectionKind.Duties ? c.Id : c.SourceDuties.Count > 0 ? c.SourceDuties[0] : 0;
            if (duty != 0 && finderDuties.GetRowOrDefault(duty) is { } row && (row.IsInDutyFinder || row.HighEndDuty))
                c.FinderDuty = duty;
        }

        catalog.KindsPresent = Kinds.Where(k => catalog.byKind[k].Count > 0).ToList();
        catalog.SourceTypesPresent = catalog.All.Select(c => c.SourceType).Distinct()
            .OrderBy(s => s == SourceType.Unknown).ThenBy(Loc.Source, Loc.Comparer).ToList();
        catalog.SourceGroupsPresent = catalog.SourceTypesPresent.Where(s => SourceGroups.Of(s) != null)
            .GroupBy(s => SourceGroups.Of(s)!.Value).Where(g => g.Count() > 1).OrderBy(g => g.Key)
            .Select(g => (g.Key, (IReadOnlyList<SourceType>)g.ToList())).ToList();
        var grouped = catalog.SourceGroupsPresent.SelectMany(g => g.Sources).ToHashSet();
        catalog.UngroupedSourceTypesPresent = catalog.SourceTypesPresent.Where(s => !grouped.Contains(s)).ToList();
        catalog.CardTypesPresent = catalog.Of(CollectionKind.TripleTriadCards).Select(c => c.CardType).Distinct()
            .OrderBy(s => s, Loc.Comparer).ToList();
        catalog.ExpansionsPresent = catalog.All.Select(c => c.Expansion).Where(e => e != 0).Distinct().OrderBy(e => e).ToList();
        catalog.KindsWithPatch = Kinds.Where(k => catalog.byKind[k].Any(c => c.Patch != null)).ToHashSet();
        catalog.KindsWithTradeable = Kinds.Where(k => catalog.byKind[k].Any(c => c.Tradeable)).ToHashSet();
        catalog.KindsWithPlaces = Kinds.Where(k => catalog.byKind[k].Any(c => c.Places.Count > 0)).ToHashSet();
        catalog.KindsWithProgress = Kinds.Where(k => catalog.byKind[k].Any(c => c.Progress != null)).ToHashSet();
        return catalog;
    }

    /// <summary>
    /// Adds one entry to a kind, in display order. Returns null, and adds nothing, when it has no name.
    /// The item is the one that unlocks it when used, if any: the sources of that item become its own.
    /// </summary>
    private Collectable? Add(CollectionKind kind, uint id, string name, uint icon, Func<IUnlockState, bool> isUnlocked, Item? item = null, string cardType = "", int cardStars = 0)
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
    private string Title(string singular, int gender) => titleCase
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

        Section(log, "orchestrion rolls", () =>
        {
            foreach (var row in data.GetExcelSheet<Orchestrion>())
            {
                if (row.RowId == 0)
                    continue;

                var item = ItemFor(OrchestrionAction, row.RowId);
                var roll = Add(CollectionKind.OrchestrionRolls, row.RowId, row.Name.ExtractText(), item?.Icon ?? OrchestrionRollIcon, u => u.IsOrchestrionUnlocked(row), item);
                Describe(roll, () => row.Description);
            }
        });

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

        Section(log, "framer's kits", () =>
        {
            // The picture of a kit is the portrait background it unlocks, for the kits that have one.
            // The condition of the background names the kit by the additional data of its item.
            var backgrounds = new Dictionary<uint, uint>();
            foreach (var background in data.GetExcelSheet<BannerBg>())
            {
                if (background.UnlockCondition.ValueNullable is { UnlockType1: FramerKitCondition } condition)
                    backgrounds.TryAdd(condition.UnlockCriteria1[0].RowId, (uint)Math.Max(0, background.Image));
            }

            foreach (var item in framerKitItems)
            {
                var kit = Add(CollectionKind.FramerKits, item.RowId, item.Name.ExtractText(), item.Icon, u => u.IsItemUnlocked(item), item);
                if (kit != null && backgrounds.TryGetValue(item.AdditionalData.RowId, out var image))
                    kit.ImageId = image;
            }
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

                design.ImageId = (uint)Math.Max(0, background.Image);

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
                    if (type == SourceType.Raid && instances.GetRowOrDefault(criterion) is { } instance)
                        design.SourceDuties = [instance.ContentFinderCondition.RowId];
                }
            }
        });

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
        Section(log, "island sanctuary", LoadIslandSanctuary);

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
