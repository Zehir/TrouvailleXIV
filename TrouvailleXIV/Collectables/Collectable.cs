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
}

public static class CollectionKindExtensions
{
    public static string DisplayName(this CollectionKind kind) => kind switch
    {
        CollectionKind.Mounts => "Mounts",
        CollectionKind.Minions => "Minions",
        CollectionKind.TripleTriadCards => "Triple Triad Cards",
        CollectionKind.Emotes => "Emotes",
        CollectionKind.Hairstyles => "Hairstyles",
        CollectionKind.OrchestrionRolls => "Orchestrion Rolls",
        CollectionKind.FashionAccessories => "Fashion Accessories",
        CollectionKind.Glasses => "Glasses",
        CollectionKind.Bardings => "Bardings",
        CollectionKind.FramerKits => "Framer's Kits",
        _ => kind.ToString(),
    };
}

/// <summary>Names of the source types shown in the Source filter.</summary>
public static class SourceTypes
{
    public const string Achievement = "Achievement";
    public const string Bozja = "Bozja";
    public const string Crafting = "Crafting";
    public const string DeepDungeon = "Deep Dungeon";
    public const string Dungeon = "Dungeon";
    public const string Duty = "Duty";
    public const string Eureka = "Eureka";
    public const string Event = "Event";
    public const string Fate = "FATE";
    public const string GoldSaucer = "Gold Saucer";
    public const string Hunts = "Hunts";
    public const string OccultCrescent = "Occult Crescent";
    public const string Other = "Other";
    public const string Premium = "Premium";
    public const string Purchase = "Purchase";
    public const string PvP = "PvP";
    public const string Quest = "Quest";
    public const string Raid = "Raid";
    public const string Skybuilders = "Skybuilders";
    public const string TreasureHunt = "Treasure Hunt";
    public const string Trial = "Trial";
    public const string Unknown = "Unknown";
    public const string Venture = "Venture";
    public const string Voyages = "Voyages";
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

    public string SourceType { get; set; } = SourceTypes.Unknown;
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
