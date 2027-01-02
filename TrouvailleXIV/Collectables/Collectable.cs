using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Services;

namespace TrouvailleXIV.Collectables;

public enum CollectionKind
{
    Mounts,
    Minions,
    TripleTriadCards,
    Emotes,
    Hairstyles,
    OrchestrionRolls,
    FashionAccessories,
    Glasses,
    Bardings,
    FramerKits,
    TripleTriadNpcs,
    SightseeingLog,
    CraftingLog,
    GatheringLog,
    FishingLog,
    FishGuide,
    HuntingLog,
    BeastmasterBestiary,
    Duties,
    BlueMagic,
    AetherCurrents,
    Quests,
    MasterRecipeBooks,
    FolkloreBooks,
    Aetherytes,
    BozjaFieldNotes,
    EurekaLogosActions,
    PhantomJobs,
    VariantDungeonRecords,
    AlliedSocieties,
    CustomDeliveries,
    Coffers,
    Achievements,

    // The configuration keeps a kind by its number: a kind added here has the next number free,
    // whatever its place, so the ones before it keep theirs. The collections come in the order
    // of the numbers.
    Titles = 34,

    /// <summary>
    /// Not a kind of entry: the collection that holds the entries of every other one, which the
    /// window makes of theirs. No entry is of this kind, and the catalog loads nothing for it.
    /// It keeps its number, which the configuration knows it by.
    /// </summary>
    All = 33,
}

/// <summary>
/// The branches of the tree the collections are filed under, in the order the sidebar and the
/// overview show them. These are keys: the text shown for each one is in Loc.Group.
/// </summary>
public enum CollectionGroup
{
    Character,
    TripleTriad,
    Exploration,
    Combat,
    FieldOperations,
    Crafting,
}

public static class CollectionGroups
{
    /// <summary>The group a collection is filed under. Within a group, the collections keep the order of <see cref="CollectionKind"/>.</summary>
    public static CollectionGroup Of(CollectionKind kind) => kind switch
    {
        CollectionKind.TripleTriadCards or CollectionKind.TripleTriadNpcs => CollectionGroup.TripleTriad,
        CollectionKind.SightseeingLog or CollectionKind.AetherCurrents or CollectionKind.Quests or CollectionKind.Aetherytes
            or CollectionKind.AlliedSocieties => CollectionGroup.Exploration,
        CollectionKind.HuntingLog or CollectionKind.BeastmasterBestiary or CollectionKind.Duties or CollectionKind.BlueMagic
            or CollectionKind.VariantDungeonRecords => CollectionGroup.Combat,
        CollectionKind.BozjaFieldNotes or CollectionKind.EurekaLogosActions or CollectionKind.PhantomJobs => CollectionGroup.FieldOperations,
        CollectionKind.CraftingLog or CollectionKind.GatheringLog or CollectionKind.FishingLog or CollectionKind.FishGuide
            or CollectionKind.MasterRecipeBooks or CollectionKind.FolkloreBooks or CollectionKind.CustomDeliveries => CollectionGroup.Crafting,
        _ => CollectionGroup.Character,
    };
}

/// <summary>
/// A part of a collection the game itself sets apart, under a name of its own: a section of the
/// journal for the quests, a tab of the Achievements window for the achievements. The sidebar
/// lists the sections of a collection under it.
/// </summary>
/// <param name="id">What tells the sections of a collection apart: for the quests, the JournalSection row.</param>
/// <param name="iconId">The game icon of the section, 0 when it has none.</param>
public sealed class CollectionSection(CollectionKind kind, uint id, string name, uint iconId = 0)
{
    public CollectionKind Kind { get; } = kind;

    public uint Id { get; } = id;

    public string Name { get; } = name;

    public uint IconId { get; internal set; } = iconId;
}

/// <summary>
/// The kinds of source, as used by the Source filter and the Source badges.
/// These are keys: the text shown for each one is in Loc.Source.
/// </summary>
public enum SourceType
{
    Unknown,
    Achievement,
    Bozja,
    Crafting,
    DeepDungeon,
    Dungeon,
    Duty,
    Eureka,
    Event,
    Fate,
    GoldSaucer,
    Hunts,
    OccultCrescent,
    Other,
    Premium,
    Purchase,
    PvP,
    Quest,
    Raid,
    Skybuilders,
    TreasureHunt,
    Trial,
    Venture,
    Voyages,
    Monsters,
    CosmicExploration,
    IslandSanctuary,
    Coffer,
}

/// <summary>
/// The source types the Source filter shows under one entry, which picks them all at once.
/// These are keys: the text shown for each one is in Loc.Group.
/// </summary>
public enum SourceGroup
{
    Instances,
    FieldOperations,
    OpenWorld,
    Crafting,
}

public static class SourceGroups
{
    /// <summary>The group a source type is filed under in the Source filter, null when it stands alone.</summary>
    public static SourceGroup? Of(SourceType source) => source switch
    {
        SourceType.Dungeon or SourceType.Trial or SourceType.Raid or SourceType.Duty or SourceType.DeepDungeon or SourceType.PvP => SourceGroup.Instances,
        SourceType.Eureka or SourceType.Bozja or SourceType.OccultCrescent => SourceGroup.FieldOperations,
        SourceType.Fate or SourceType.Hunts or SourceType.Monsters or SourceType.TreasureHunt => SourceGroup.OpenWorld,
        SourceType.Crafting or SourceType.Skybuilders or SourceType.CosmicExploration or SourceType.IslandSanctuary or SourceType.Venture or SourceType.Voyages => SourceGroup.Crafting,
        _ => null,
    };
}

/// <summary>One thing the player can collect: a mount, a minion, a card...</summary>
public sealed class Collectable
{
    public required CollectionKind Kind { get; init; }
    public required uint Id { get; init; }
    public required string Name { get; init; }
    public required uint IconId { get; init; }

    /// <summary>The large picture the game has of this, shown in the tooltip, 0 if there is none.</summary>
    public uint ImageId { get; set; }

    /// <summary>Asks the game client whether the current character has this.</summary>
    public required Func<IUnlockState, bool> IsUnlocked { get; init; }

    /// <summary>
    /// Reads the description the game gives of this, already in the interface language. Null when
    /// the game has none. Only asked for when the tooltip is shown: see <see cref="Description"/>.
    /// </summary>
    public Func<string>? DescriptionSource { get; set; }

    private string? description;

    /// <summary>The description the game gives of this, empty if there is none. Read on first use, then kept.</summary>
    public string Description
    {
        get
        {
            if (description != null)
                return description;

            try
            {
                description = DescriptionSource?.Invoke() ?? string.Empty;
            }
            catch (Exception)
            {
                // A sheet that fails to read must not break the tooltip.
                description = string.Empty;
            }

            return description;
        }
    }

    /// <summary>The item that unlocks this when used, 0 if there is none.</summary>
    public uint ItemId { get; set; }

    /// <summary>
    /// The item the entry is gathered as, for an item of the gathering log or a fish of the guide,
    /// 0 for the others. Not <see cref="ItemId"/>: using the item unlocks nothing.
    /// </summary>
    public uint GatheredItemId { get; set; }

    /// <summary>Fish guide only: the fish bites at some hours of Eorzea only, by the sheets, which do not say which.</summary>
    public bool HoursRestricted { get; set; }

    /// <summary>Fish guide only: the fish bites under some weathers only, by the sheets, which do not say which.</summary>
    public bool WeatherRestricted { get; set; }

    /// <summary>True when the unlocking item can be sold on the market board.</summary>
    public bool Tradeable { get; set; }

    public SourceType SourceType { get; set; } = SourceType.Unknown;

    /// <summary>Where exactly it comes from, already in the interface language.</summary>
    public string SourceDetail { get; set; } = string.Empty;

    /// <summary>
    /// The source written on several lines, when it is a voyage of a submarine or an airship (the
    /// destinations the item comes back from) or a retainer venture (the ventures that bring it back):
    /// drawn one per line, after the icon of the source, in place of <see cref="SourceDetail"/>, which still holds them as one text.
    /// </summary>
    public SourceLines? SourceLines { get; set; }

    /// <summary>
    /// The items the source starts from: the treasure maps that lead to the treasure the entry is
    /// found in, or to the treasure dungeon it is found in, which is in <see cref="Places"/>.
    /// Or the Triple Triad card packs a card is found in.
    /// Drawn one per line, each as its icon then its name. Empty for any other source.
    /// </summary>
    public IReadOnlyList<SourceItem> SourceItems { get; set; } = [];

    /// <summary>What it costs, when the source is a shop that names its currency. Shown after <see cref="SourceDetail"/>.</summary>
    public Price? Price { get; set; }

    /// <summary>
    /// Where the entry itself stands on the map, when it is its own place (an aetheryte): shown
    /// after <see cref="SourceDetail"/>, as <see cref="SourceSpotText"/>, and opens the map there.
    /// </summary>
    public MapSpot? SourceSpot { get; set; }

    /// <summary>The coordinates of <see cref="SourceSpot"/> as the map shows them: "(11.9, 11.8)".</summary>
    public string SourceSpotText { get; set; } = string.Empty;

    /// <summary>What the link to <see cref="SourceSpot"/> reads: the detail, then the coordinates, "Aetheryte (11.9, 11.8)".</summary>
    public string SourceSpotLabel
        => sourceSpotLabel ??= SourceDetail.Length == 0 ? SourceSpotText : $"{SourceDetail} {SourceSpotText}";

    private string? sourceSpotLabel;

    /// <summary>The source as one text, the detail then the items it starts from and the price: what the Where column sorts on.</summary>
    public string SourceText
        => string.Join(" - ", new[] { SourceDetail, string.Join(", ", SourceItems.Select(i => i.Name)), Price?.Text ?? string.Empty }.Where(t => t.Length > 0));

    /// <summary>
    /// The places it is found at: those of the monster for the hunting log, those of the NPCs
    /// that keep the shop when the source is a shop, the treasure dungeons when the source is
    /// one. Empty when none is known.
    /// </summary>
    public IReadOnlyList<Place> Places { get; set; } = [];

    /// <summary>
    /// The zones the source is found in, by name: those of its places, of its vendors and of its
    /// own spot, and the places its duties happen in. What the Zone filter asks. Empty when
    /// nothing places the source.
    /// </summary>
    public IReadOnlyList<string> Zones { get; set; } = [];

    /// <summary>
    /// Where the vendors that take <see cref="Currency"/> stand, for what earns a currency of its
    /// own (an allied society). Empty when there is none.
    /// </summary>
    public IReadOnlyList<Place> Vendors { get; set; } = [];

    /// <summary>
    /// The name of the rank the character has reached, for what is earned rank by rank (an allied
    /// society): "Friendly". It is brought up to date with the rest of the state. Empty before the
    /// first rank, and for the others.
    /// </summary>
    public string RankName { get; set; } = string.Empty;

    /// <summary>
    /// The quests to complete on the way to the highest rank, rank by rank, for what is earned
    /// rank by rank with quests in between (an allied society, a client of the custom deliveries).
    /// Empty when there is none.
    /// </summary>
    public IReadOnlyList<QuestStep> QuestSteps { get; set; } = [];

    /// <summary>
    /// The currency earned with this, and how much of it the character holds: the amount is
    /// brought up to date with the rest of the state. Null for what earns no currency of its own.
    /// </summary>
    public Price? Currency { get; set; }

    /// <summary>The amount of <see cref="Currency"/> as a number: what the Currency column sorts on.</summary>
    public int CurrencyHeld { get; set; }

    /// <summary>
    /// For an entry of the quests collection, the Quest row of its quest, the first in the journal
    /// when the entry stands for several: what the journal opens on and the chat links. 0 for the others.
    /// </summary>
    public uint QuestId { get; set; }

    /// <summary>
    /// Every Quest row the entry stands for: one, or the variants a character can only complete
    /// one of. The entry is in progress when the character has accepted any of them.
    /// </summary>
    public IReadOnlyList<uint> QuestIds { get; set; } = [];

    /// <summary>The section of its collection the entry is filed under, null in a collection without sections.</summary>
    public CollectionSection? Section { get; set; }

    /// <summary>
    /// The other sections the entry is filed under as well: the botanist, for an item of the
    /// gathering log both classes gather. Empty for most.
    /// </summary>
    public IReadOnlyList<CollectionSection> OtherSections { get; set; } = [];

    /// <summary>Every section the entry is filed under, <see cref="Section"/> first.</summary>
    public IEnumerable<CollectionSection> AllSections => Section == null ? [] : OtherSections.Count == 0 ? [Section] : [Section, .. OtherSections];

    public bool InSection(CollectionSection section) => Section == section || OtherSections.Contains(section);

    /// <summary>The quest <see cref="SourceDetail"/> names (Quest row), 0 when it names none.</summary>
    public uint SourceQuestId { get; set; }

    /// <summary>
    /// The entry of the quests collection for that quest: hovering the source shows it, with where
    /// its NPC stands. Null when the source names no quest, or one the collection does not hold.
    /// </summary>
    public Collectable? SourceQuest { get; set; }

    /// <summary>
    /// The quests any one of which does, when the source is several quests the character can each
    /// complete (the quest of each city that unlocks the first guildhest), as Quest rows with the
    /// detail each has. <see cref="SourceQuest"/> is then the one the character has done, else has
    /// accepted, else the first: it is chosen again when the state is. Empty for the others.
    /// </summary>
    public IReadOnlyList<(uint QuestId, string Detail)> SourceQuestOptions { get; set; } = [];

    /// <summary>The entries of the quests collection for <see cref="SourceQuestOptions"/>, null for one it does not hold.</summary>
    public IReadOnlyList<Collectable?> SourceQuestOptionEntries { get; set; } = [];

    /// <summary>
    /// Where the name of that quest starts in <see cref="SourceDetail"/>: the icon of the quest is
    /// drawn right before it. 0 when the detail is the name alone.
    /// </summary>
    public int SourceQuestAt { get; set; }

    public bool TimeLimited { get; set; }

    /// <summary>Sold on the online store for real money.</summary>
    public bool Premium { get; set; }

    /// <summary>Can no longer be obtained by any means.</summary>
    public bool Unobtainable { get; set; }

    /// <summary>
    /// Came with the first version of the game, 1.0, and went with it: an achievement of the Legacy
    /// tab. What the 1.0 exclusion leaves out.
    /// </summary>
    public bool Legacy { get; set; }

    /// <summary>The patch the unlocking item was added in, when known.</summary>
    public decimal? Patch { get; set; }

    /// <summary>2 for A Realm Reborn, 3 for Heavensward... 0 when neither the patch nor the expansion is known.</summary>
    public int Expansion => Patch is { } patch ? Math.Max(2, (int)patch) : ExpansionWithoutPatch;

    /// <summary>
    /// The expansion, numbered as above, of what the sheets date by expansion only: a duty, or
    /// what a quest gives without an item.
    /// </summary>
    public int ExpansionWithoutPatch { get; set; }

    /// <summary>
    /// What the Type column reads, for the collections whose type is a text of their own: the type
    /// of a Triple Triad card, the category of an achievement ("Dungeons"), where a title is
    /// written ("Prefix"). Empty for the others.
    /// </summary>
    public string CardType { get; init; } = string.Empty;

    // Triple Triad cards only.
    public int CardStars { get; init; }

    // Achievements and titles only.

    /// <summary>
    /// The Achievement row of an entry of the achievements collection, or of the achievement that
    /// gives a title: what the Achievements window of the game opens on. 0 for the others.
    /// </summary>
    public uint AchievementId { get; set; }

    /// <summary>For a title, the entry of the achievements collection that gives it. Null for the others.</summary>
    public Collectable? SourceAchievement { get; set; }

    /// <summary>The achievement points the achievement is worth, 0 for the others and for one worth none.</summary>
    public int Points { get; set; }

    /// <summary>
    /// For what is earned little by little (the kills of the hunting log): how far the character
    /// is, asked of the game client. Null for everything that is simply owned or not.
    /// </summary>
    public Func<int>? Progress { get; set; }

    /// <summary>What <see cref="Progress"/> has to reach.</summary>
    public int ProgressGoal { get; set; }

    /// <summary>
    /// For what the game only lets the character do so many times before a reset (the deliveries
    /// to a client, each week): how many times are left, asked of the game client. Null for the others.
    /// </summary>
    public Func<int>? Allowance { get; set; }

    /// <summary>What <see cref="Allowance"/> starts from at each reset.</summary>
    public int AllowanceGoal { get; set; }

    /// <summary>Hunting log only: the entry of the log that asks for this monster, "Gladiator 01".</summary>
    public string LogEntry { get; set; } = string.Empty;

    // Orchestrion rolls only.

    /// <summary>
    /// How long the music of the roll lasts, in seconds, 0 while it is not known: it is read from
    /// the sound file of the roll, after the catalog is loaded. An alternate has the one of its entry.
    /// </summary>
    public int Duration
    {
        get => AlternateOf?.duration ?? duration;
        set => duration = value;
    }

    private int duration;

    /// <summary>Last known unlock state, refreshed by the window. An alternate has the state of its entry.</summary>
    public bool Owned
    {
        get => AlternateOf?.owned ?? owned;
        set => owned = value;
    }

    private bool owned;

    /// <summary>
    /// The entry this stands for under another of its sources, null for the entry itself. An
    /// alternate is a copy of its entry that differs by its source alone: the table gives it a row
    /// of its own. It is in no collection: the entry is counted once, whatever the sources it has.
    /// </summary>
    public Collectable? AlternateOf { get; private set; }

    /// <summary>The same entry under each of its other sources, the first ones found first. Empty for most, and for an alternate.</summary>
    public IReadOnlyList<Collectable> Alternates { get; private set; } = [];

    /// <summary>The entry, whether this is the entry itself or one of its alternates.</summary>
    public Collectable Entry => AlternateOf ?? this;

    /// <summary>The entry under each of its sources: itself, then its alternates.</summary>
    public IEnumerable<Collectable> Sources => Alternates.Count == 0 ? [this] : [this, .. Alternates];

    /// <summary>Which of the sources of its entry this is, from 1: what the table writes as "2/3".</summary>
    public int SourceNumber { get; private set; } = 1;

    /// <summary>How many sources the entry has.</summary>
    public int SourceCount => Entry.Alternates.Count + 1;

    /// <summary>
    /// Adds a source to the entry: a copy of it, which is returned to be given that source. To be
    /// called once everything else the entry holds is known, as the copy does not follow it.
    /// </summary>
    internal Collectable AddAlternate()
    {
        var alternate = (Collectable)MemberwiseClone();
        alternate.AlternateOf = this;
        alternate.Alternates = [];
        alternate.SourceNumber = Alternates.Count + 2;
        alternate.sourceSpotLabel = null;
        Alternates = [.. Alternates, alternate];
        return alternate;
    }

    /// <summary>
    /// The duties this drops in (ContentFinderCondition rows), when its source is a duty.
    /// The first one is the source shown.
    /// </summary>
    public IReadOnlyList<uint> SourceDuties { get; set; } = [];

    /// <summary>
    /// The duty the Duty Finder opens for this (ContentFinderCondition row): the duty itself, or
    /// the first it drops in. 0 when there is none, or when the Duty Finder does not list it.
    /// </summary>
    public uint FinderDuty { get; set; }

    /// <summary>
    /// The recipe that makes this (Recipe row), when its source is a craft: the recipe itself for
    /// an entry of the crafting log. The source opens the crafting log of the game on it. 0 when there is none.
    /// </summary>
    public uint SourceRecipe { get; set; }

    /// <summary>The class <see cref="SourceRecipe"/> is crafted by (ClassJob row), 0 when there is no recipe.</summary>
    public uint SourceRecipeJob { get; set; }

    /// <summary>
    /// The source is a variant dungeon: the Duty Finder does not list it, it is entered from the
    /// V&amp;C Dungeon Finder, which the source opens in place of the Duty Finder.
    /// </summary>
    public bool VariantDungeon { get; set; }

    // Duties only. A duty is owned once cleared; before that it is locked or unlocked.

    /// <summary>The level a character must have reached to enter the duty. 0 for the others.</summary>
    public int Level { get; set; }

    /// <summary>Asks the game client whether the current character can enter the duty.</summary>
    public Func<IUnlockState, bool>? IsDutyUnlocked { get; set; }

    /// <summary>Last known answer, refreshed by the window. A completed duty counts as unlocked.</summary>
    public bool DutyUnlocked { get; set; }

    /// <summary>
    /// The duty to clear before this one opens, which <see cref="SourceDetail"/> then names: for a
    /// duty no quest unlocks. Null for the others.
    /// </summary>
    public Collectable? UnlockDuty { get; set; }

    /// <summary>
    /// The collectables of the other kinds whose source is this duty. For a coffer, those it
    /// holds: the entries of <see cref="Contents"/>, each once.
    /// </summary>
    public IReadOnlyList<Collectable> DutyLoot { get; set; } = [];

    /// <summary>
    /// For a coffer, every item it gives one of when opened, the likeliest first. For a quest, what
    /// completing it gives: the gil and the currencies, the items, then what it unlocks. For an
    /// achievement, what earning it gives: its title, then its item. Empty for the others.
    /// </summary>
    public IReadOnlyList<CofferItem> Contents { get; set; } = [];

    // Quests only.

    /// <summary>
    /// What the quest asks for before it can be taken: the quests to complete, the duties to
    /// clear, the grand company to be of, the rank to have with an allied society. Empty when it asks for nothing.
    /// </summary>
    public IReadOnlyList<QuestLink> Prerequisites { get; set; } = [];

    /// <summary>Any one of the quests of <see cref="Prerequisites"/> does, not all of them.</summary>
    public bool AnyPrerequisite { get; set; }

    /// <summary>The quests that ask for this one, in the order of the journal. Empty when none does.</summary>
    public IReadOnlyList<QuestLink> Opens { get; set; } = [];
}

/// <summary>
/// A line of what a coffer holds, or of what a quest or an achievement gives: an item,
/// collectable or not, or something that is not an item (a duty or an action a quest unlocks,
/// the title of an achievement).
/// </summary>
/// <param name="ItemId">The row of the Item sheet, 0 for what is not an item.</param>
/// <param name="IconId">The icon of the item.</param>
/// <param name="Name">The name of the item.</param>
/// <param name="Probability">How often the coffer gives it, out of 100, as the data set counted it. 0 when it is not known.</param>
/// <param name="Entry">The entry of a collection the item unlocks, or the entry the quest unlocks, null for a plain item.</param>
/// <param name="Count">How many the quest gives, 0 when that says nothing (a coffer, an unlock).</param>
/// <param name="Optional">The quest gives it only if it is the one chosen among the optional rewards.</param>
public sealed record CofferItem(uint ItemId, uint IconId, string Name, float Probability, Collectable? Entry, uint Count = 0, bool Optional = false);

/// <summary>
/// A line of what a quest asks for, or of the quests it opens: a quest, a duty, or a condition
/// that is neither.
/// </summary>
/// <param name="Name">What the line reads: the name of the quest or of the duty, "Amalj'aa - Friendly".</param>
/// <param name="IconId">The icon before the name, 0 when there is none.</param>
/// <param name="Entry">The entry of a collection the line stands for, null for a plain condition.</param>
public sealed record QuestLink(string Name, uint IconId, Collectable? Entry);

/// <summary>
/// A place something is found at, already in the interface language: the zone, then the place
/// inside it. Where the game gives only one of the two, it is the name and the detail is empty.
/// </summary>
/// <param name="Name">The zone.</param>
/// <param name="Detail">The place inside the zone, or the NPC to see there and its coordinates: "Vendor (9.8, 11.2)". Empty if there is none.</param>
/// <param name="AetheryteId">The aetheryte closest to the place, 0 if there is none.</param>
/// <param name="AetheryteName">The name of that aetheryte.</param>
public sealed record Place(string Name, string Detail, uint AetheryteId, string AetheryteName)
{
    /// <summary>Where the NPC or the aether current of the place stands on the map, null when the place is neither.</summary>
    public MapSpot? Spot { get; init; }
}

/// <summary>A point of a map of the game, in the coordinates the map shows.</summary>
/// <param name="TerritoryId">The TerritoryType row of the zone.</param>
/// <param name="MapId">The Map row: a zone can have several.</param>
public sealed record MapSpot(uint TerritoryId, uint MapId, float X, float Y);

/// <summary>
/// A price in a currency of the game, already in the interface language. The window shows the
/// currency as its icon, its name or both (see <see cref="CurrencyDisplay"/>).
/// </summary>
/// <param name="Amount">The amount alone: "30,000".</param>
/// <param name="Currency">The full name of the currency, shown when its icon is hovered.</param>
/// <param name="IconId">The icon of the currency, 0 if there is none.</param>
/// <param name="Text">The price written out, amount and currency: "30,000 MGP".</param>
/// <param name="ItemId">The currency as a row of the Item sheet, for the tooltip the game has of it. 0 when it is not an item.</param>
public sealed record Price(string Amount, string Currency, uint IconId, string Text, uint ItemId = 0);

/// <summary>
/// A currency the Currency filter offers: its item, its name, its icon, the group it is listed
/// under (currencies, allied societies, seasonal events, exchange items) and the sources of the
/// entries paid in it.
/// </summary>
public sealed record CurrencyOption(uint ItemId, string Name, uint IconId, string Category, IReadOnlySet<SourceType> Sources);

/// <summary>An item a source starts from: a treasure map, a Triple Triad card pack.</summary>
/// <param name="ItemId">The row of the Item sheet, for the tooltip the game has of it.</param>
/// <param name="IconId">The icon of the item, 0 if there is none.</param>
/// <param name="Name">The name of the item: "Timeworn Dragonskin Map".</param>
public sealed record SourceItem(uint ItemId, uint IconId, string Name)
{
    /// <summary>The entries found in the item, the cards of a card pack, which its tooltip lists. Empty for a treasure map.</summary>
    public IReadOnlyList<Collectable> Contents { get; init; } = [];
}

/// <summary>The quests to complete to reach a rank, as the entries the quests collection has of them.</summary>
/// <param name="Rank">The rank the quests lead to, from 1.</param>
/// <param name="RankName">The name of that rank: "Friendly".</param>
/// <param name="Quests">The quests, in the order they are done.</param>
public sealed record QuestStep(int Rank, string RankName, IReadOnlyList<Collectable> Quests);

/// <summary>
/// A source written on several lines: the destinations of a voyage of the company workshop, the
/// retainer ventures that bring the item back.
/// </summary>
/// <param name="Name">The kind of source: "Submarine voyage", "Retainer venture".</param>
/// <param name="IconId">The icon that stands for it: that of a hull of the vessel, that of a venture. 0 when there is none.</param>
/// <param name="Lines">Where the item is found, the lowest ranks or levels first. Never empty.</param>
public sealed record SourceLines(string Name, uint IconId, IReadOnlyList<SourceLine> Lines);

/// <summary>A line of a source: a destination of a voyage, a retainer venture.</summary>
/// <param name="Lead">What it asks for: the rank the vessel needs, "Rank 4"; the level of the retainer, "Lv. 50". Empty when it asks for nothing.</param>
/// <param name="Name">The sector, "The Ivory Shoals"; the venture, "Field Exploration XIII".</param>
/// <param name="Tail">What is written fainter after the name: the class of the retainer and the share of the ventures that brought the item back, "Miner - 1.9%". Empty when there is none.</param>
/// <param name="Group">What is written fainter before the name, the names lined up after it: the map the sector of a submarine is on, "Deep-sea Site". Empty when there is none.</param>
public sealed record SourceLine(string Lead, string Name, string Tail, string Group = "");
