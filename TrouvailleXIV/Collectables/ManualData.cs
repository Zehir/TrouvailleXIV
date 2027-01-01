using System.Collections.Generic;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// What the plugin knows that neither the game sheets nor the LuminaSupplemental data set hold:
/// every table written by hand, in one place. Nothing updates them: a patch that adds content
/// of one of these kinds leaves the table behind until someone adds the row. This is the file to
/// go through after a patch; docs/manual-data.md says when each table needs a row.
/// </summary>
internal static class ManualData
{
    /// <summary>
    /// The treasure maps (Item rows) that open a portal to a treasure dungeon (ContentFinderCondition
    /// row): the one that is gathered, then the one that always opens it. The sheets do not tie a
    /// map to its dungeon: a new dungeon shows its name alone until it is added here.
    /// </summary>
    public static readonly Dictionary<uint, uint[]> TreasureDungeonMaps = new()
    {
        [179] = [12243],         // The Aquapolis: Timeworn Dragonskin Map
        [268] = [17836, 24794],  // The Lost Canals of Uznair: Timeworn Gazelleskin Map, Seemingly Special Timeworn Map
        [586] = [17836, 24794],  // The Shifting Altars of Uznair: the same
        [276] = [19770],         // The Hidden Canals of Uznair: Timeworn Thief's Map
        [688] = [26745, 33328],  // The Dungeons of Lyhe Ghiah: Timeworn Zonureskin Map, Ostensibly Special Timeworn Map
        [745] = [26745, 33328],  // The Shifting Oubliettes of Lyhe Ghiah: the same
        [819] = [36612, 39593],  // The Excitatron 6000: Timeworn Kumbhiraskin Map, Potentially Special Timeworn Map
        [909] = [39591, 39918],  // The Shifting Gymnasion Agonon: Timeworn Ophiotauroskin Map, Conceivably Special Timeworn Map
        [993] = [43557, 44349],  // Cenote Ja Ja Gural: Timeworn Br'aaxskin Map, Presumably Special Timeworn Map
        [1060] = [46185],        // Vault Oneiron: Timeworn Gargantuaskin Map
    };

    /// <summary>
    /// The aetheryte (Aetheryte row) the zones of a kind (TerritoryIntendedUse row) are reached
    /// from, for the kinds the sheets give no way into: the zones of Eureka are entered from
    /// the pier of Kugane, which nothing in the sheets says. The Bozjan southern front and
    /// Zadnor are entered from Gangos, which the sheets reach from the Doman Enclave, but their
    /// area is shared with zones of the First and gives no single way in.
    /// </summary>
    public static readonly Dictionary<uint, uint> WaysIntoKinds = new()
    {
        [41] = 111, // Eureka: Kugane
        [48] = 127, // The Bozjan southern front and Zadnor: the Doman Enclave
    };

    /// <summary>
    /// The patch of the blue magic spells, which the sheets do not date. They came in four batches
    /// that follow the numbers of the spellbook: the last number of each batch, and its patch.
    /// </summary>
    public static readonly (int LastNumber, decimal Patch)[] SpellPatches = [(49, 4.5m), (80, 5.15m), (104, 5.45m), (124, 6.45m)];

    /// <summary>
    /// The patch of the allied societies the data set dates wrong (BeastTribe row, then the patch).
    /// The sheets do not date the societies: the patch of the currency of a society stands for it,
    /// but the currencies older than 4.1 only became items then.
    /// </summary>
    public static readonly Dictionary<uint, decimal> SocietyPatches = new()
    {
        [1] = 2.1m, [2] = 2.1m, [3] = 2.2m, [4] = 2.2m, [5] = 2.35m,
        [6] = 3.1m, [7] = 3.2m, [8] = 3.3m, [9] = 4.1m,
        [15] = 6.15m, [16] = 6.25m,
    };

    /// <summary>
    /// The patch of the custom deliveries clients the data set dates wrong (SatisfactionNpc row,
    /// then the patch). The sheets do not date the clients: the patch of what a client asks for
    /// stands for it otherwise.
    /// </summary>
    public static readonly Dictionary<uint, decimal> ClientPatches = new() { [8] = 6.15m };

    /// <summary>The currencies (Item rows) that say more about a shop than "Purchase" does.</summary>
    public static readonly Dictionary<uint, SourceType> CurrencySources = new()
    {
        [25] = SourceType.PvP,          // Wolf Mark
        [36656] = SourceType.PvP,       // Trophy Crystal
        [29] = SourceType.GoldSaucer,   // MGP
        [27] = SourceType.Hunts,        // Allied Seal
        [10307] = SourceType.Hunts,     // Centurio Seal
        [26533] = SourceType.Hunts,     // Sack of Nuts
        [26807] = SourceType.Fate,      // Bicolor Gemstone
        [28063] = SourceType.Skybuilders, // Skybuilders' Scrip
        [45690] = SourceType.CosmicExploration, // Cosmocredit
        [45691] = SourceType.CosmicExploration, // Lunar Credit
        [48146] = SourceType.CosmicExploration, // Phaenna Credit
        [48147] = SourceType.CosmicExploration, // Oizys Credit
        [48148] = SourceType.CosmicExploration, // Auxesia Credit
        [37549] = SourceType.IslandSanctuary, // Seafarer's Cowrie
        [37550] = SourceType.IslandSanctuary, // Islander's Cowrie
        [41709] = SourceType.IslandSanctuary, // Vegetal Voucher
    };

    /// <summary>
    /// The NPC (ENpcResident row) that keeps the shops paid in a currency (Item row), for the
    /// shops neither the sheets nor the data set tie to an NPC: the shops of the Island Sanctuary
    /// are opened by a script the sheets do not describe. The seeds the produce producer sells
    /// for the same cowries are placed at the hoarder as well: no entry comes from them.
    /// </summary>
    public static readonly Dictionary<uint, uint> CurrencyKeepers = new()
    {
        [37549] = 1043463, // Seafarer's Cowrie: the horrendous hoarder
        [37550] = 1043463, // Islander's Cowrie: the same
        [41709] = 1043463, // Vegetal Voucher: the same
    };

    /// <summary>
    /// The currencies the shops that count their costs in numbers (SpecialShop.UseCurrencyType 16)
    /// name by a number, with the item (Item row) each is. The game has no sheet for these.
    /// </summary>
    public static readonly Dictionary<uint, uint> NumberedCurrencies = new()
    {
        [1] = 28,    // Allagan Tomestone of Poetics
        [2] = 33913, // Purple Crafters' Scrip
        [4] = 33914, // Purple Gatherers' Scrip
        [6] = 41784, // Orange Crafters' Scrip
        [7] = 41785, // Orange Gatherers' Scrip
    };

    // The zones (TerritoryType rows) the data set names as a kind of source.
    public const uint AnemosZone = 732;
    public const uint PagosZone = 763;
    public const uint PyrosZone = 795;
    public const uint HydatosZone = 827;
    public const uint BozjaZone = 920;
    public const uint ZadnorZone = 975;
    public const uint SouthHornZone = 1252;
    public const uint NorthHornZone = 1346;
    public const uint OizysZone = 1310;
    public const uint AuxesiaZone = 1319;

    // The deep dungeons (DeepDungeon rows) the data set names as a kind of source.
    public const uint PalaceOfTheDead = 1;
    public const uint HeavenOnHigh = 2;
    public const uint EurekaOrthos = 3;
    public const uint PilgrimsTraverse = 4;

    // The data set files the lockboxes of Zadnor under Bozja: this item tells them apart.
    public const uint ZadnorLockbox = 33797; // Zadnor Lockbox

    // The data set files what the container of the Island Sanctuary holds under no zone: this item
    // tells it from the other coffers, the Island Sanctuary is its source and the island
    // (TerritoryType row) its place.
    public const uint SanctuaryContainer = 41667; // Sanctuary Materiel Container
    public const uint IslandSanctuaryZone = 1055; // Unnamed Island
}
