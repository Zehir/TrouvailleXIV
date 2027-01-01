using System;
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
    Duties,
}

/// <summary>
/// The kinds of source, as used by the Source filter and the "By source" view.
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
}

/// <summary>One thing the player can collect: a mount, a minion, a card...</summary>
public sealed class Collectable
{
    public required CollectionKind Kind { get; init; }
    public required uint Id { get; init; }
    public required string Name { get; init; }
    public required uint IconId { get; init; }

    /// <summary>Asks the game client whether the current character has this.</summary>
    public required Func<IUnlockState, bool> IsUnlocked { get; init; }

    /// <summary>The item that unlocks this when used, 0 if there is none.</summary>
    public uint ItemId { get; set; }

    /// <summary>True when the unlocking item can be sold on the market board.</summary>
    public bool Tradeable { get; set; }

    public SourceType SourceType { get; set; } = SourceType.Unknown;

    /// <summary>Where exactly it comes from, already in the interface language.</summary>
    public string SourceDetail { get; set; } = string.Empty;
    public bool TimeLimited { get; set; }

    /// <summary>Sold on the online store for real money.</summary>
    public bool Premium { get; set; }

    /// <summary>Can no longer be obtained by any means.</summary>
    public bool Unobtainable { get; set; }

    /// <summary>The patch the unlocking item was added in, when known.</summary>
    public decimal? Patch { get; set; }

    /// <summary>2 for A Realm Reborn, 3 for Heavensward... 0 when the patch is not known.</summary>
    public int Expansion => Patch is { } patch ? Math.Max(2, (int)patch) : 0;

    // Triple Triad cards only.
    public string CardType { get; init; } = string.Empty;
    public int CardStars { get; init; }

    /// <summary>Last known unlock state, refreshed by the window.</summary>
    public bool Owned { get; set; }
}
