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
    /// The duties (ContentFinderCondition rows) the Duty Finder lists that a character cannot enter:
    /// the trials the game keeps for its special events, without a description, open while an event
    /// lasts. Nothing in the sheets tells them from a trial: left in, they stay locked for ever.
    /// </summary>
    public static readonly HashSet<uint> EventDuties =
    [
        69, // Special Event III, which the sheet now names The Gilded Araya, as the trial of that name
        70, // Special Event I
        71, // Special Event II
    ];

    // The quest that makes a relic weapon of A Realm Reborn, one per job: "A Relic Reborn (Bravura)".
    private static readonly uint[] RelicRebornQuests = [66655, 66656, 66657, 66658, 66659, 66660, 66661, 66662, 66663, 67115];

    /// <summary>
    /// The quests (Quest rows) that unlock a duty (ContentFinderCondition row), any one of which
    /// does, for the duties the sheets give no quest or the wrong one for: it comes before what
    /// <c>DutyUnlockQuests</c> reads from the sheets. The sheets name the quest of a few duties and
    /// the scripts of the quests give most of the others; this is for what is left.
    /// </summary>
    public static readonly Dictionary<uint, uint[]> DutyUnlockQuests = new()
    {
        [74] = RelicRebornQuests, // A Relic Reborn: the Chimera. The scripts only say so for the quest of the ninja
        [75] = RelicRebornQuests, // A Relic Reborn: the Hydra

        [725] = [69372], // Memoria Misera (Extreme): The Bozja Incident, whose normal version is not a trial
        [1010] = [70495], // The Cloud of Darkness (Chaotic): Dawntrail, the last quest of the story of 7.0

        // The first savage raid of a tier: the quest that ends the normal tier, after which an NPC or
        // an object unlocks the savage one. The raids after it have the quest of the first.
        [256] = [68469], // Deltascape V1.0 (Savage): The Anomaly
        [292] = [68571], // Sigmascape V1.0 (Savage): Test World of Ruin
        [591] = [68693], // Alphascape V1.0 (Savage): To Kweh under Distant Skies
        [654] = [68796], // Eden's Gate: Resurrection (Savage): The Next Piece of the Puzzle
        [716] = [69328], // Eden's Verse: Fulmination (Savage): Life Finds a Way
        [750] = [69515], // Eden's Promise: Umbra (Savage): Where I Belong
        [809] = [70015], // Asphodelos: The First Circle (Savage): Who Wards the Warders?
        [873] = [70176], // Abyssos: The Fifth Circle (Savage): Truth Imperfect
        [937] = [70296], // Anabaseios: The Ninth Circle (Savage): Guided by the Past
        [986] = [70501], // AAC Light-heavyweight M1 (Savage): The Neoteric Witch
        [1020] = [70830], // AAC Cruiserweight M1 (Savage): The Lone Wolf
        [1069] = [70976], // AAC Heavyweight M1 (Savage): Glory Incarnate
    };

    /// <summary>
    /// The record of a variant dungeon (VVDNotebookContents row) to obtain before a quest (Quest
    /// row) is offered: the quest that ends the story of each variant dungeon asks for the last
    /// record of its dungeon, the one of its last route. The sheets only give the
    /// quest that unlocks the dungeon as the one before: the quest looks open and is not.
    /// </summary>
    public static readonly Dictionary<uint, uint> QuestRecords = new()
    {
        [70185] = 12, // For Coin, Country, and Comrades: In Parchment We Trust, the Sil'dihn Subterrane
        [70270] = 24, // Of Price and Ruin: The Ogiseru's Fate, Mount Rokkon
        [70326] = 36, // A Fish a Day: Wellspring of Golden Memories, Aloalo Island
        [70978] = 49, // Starting a New Chapter: The Eye of the Beholder, the Merchant's Tale
    };

    /// <summary>
    /// For a section of the journal (JournalSection row) whose quests have the icon of any
    /// sidequest, the kind of content (ContentType row) whose icon stands for the section.
    /// </summary>
    public static readonly Dictionary<uint, uint> JournalSectionContent = new()
    {
        [2] = 5,  // Chronicles of a New Era: Raids
        [4] = 13, // Allied Society Quests (A Realm Reborn through Endwalker): Society Quests
        [5] = 13, // Allied Society Quests (Dawntrail): Society Quests
        [7] = 11, // Other Quests: Grand Company
    };

    /// <summary>
    /// The duty (ContentFinderCondition row) to clear before a duty opens, for the duties no quest
    /// unlocks and the sheets tie to no other: the ultimate raids, each of which
    /// opens once the last savage raid of the tier before it is cleared; the extreme and unreal
    /// trials that are not fought where their normal trial is. The other extreme trials are paired
    /// with their normal trial by the place they share, in <c>LoadDuties</c>.
    /// </summary>
    public static readonly Dictionary<uint, uint> DutyUnlockDuties = new()
    {
        [280] = 259, // The Unending Coil of Bahamut (Ultimate): Deltascape V4.0 (Savage)
        [539] = 295, // The Weapon's Refrain (Ultimate): Sigmascape V4.0 (Savage)
        [694] = 690, // The Epic of Alexander (Ultimate): Eden's Gate: Sepulture (Savage)
        [788] = 801, // Dragonsong's Reprise (Ultimate): Asphodelos: The Fourth Circle (Savage)
        [908] = 884, // The Omega Protocol (Ultimate): Abyssos: The Eighth Circle (Savage)
        [1006] = 992, // Futures Rewritten (Ultimate): AAC Light-heavyweight M4 (Savage)
        [1094] = 1075, // Dancing Mad (Ultimate): AAC Heavyweight M4 (Savage)

        [278] = 239, // The Minstrel's Ballad: Shinryu's Domain: the Royal Menagerie
        [693] = 687, // The Minstrel's Ballad: Hades's Elegy: the Dying Gasp
        [1017] = 984, // The Minstrel's Ballad: Sphene's Burden: the Interphos
        [1118] = 239, // Shinryu's Domain (Unreal): the Royal Menagerie, not the extreme trial it shares its place with
    };

    /// <summary>
    /// The first raid of the tier of a raid (ContentFinderCondition rows), for the raids past the
    /// first of a tier the sheets tie to no other: what unlocks the first raid of a tier, a quest or
    /// an NPC, unlocks them all. The sheets name the first savage raid of a tier from the third
    /// tier of Alexander on (InstanceContent.ReqInstance); this is for the tiers before. The
    /// guildhests are one such tier: the quest that unlocks the first unlocks them all, each at its level.
    /// </summary>
    public static readonly Dictionary<uint, uint> DutyTierFirsts = new()
    {
        [94] = 93, [95] = 93, [96] = 93, [97] = 93, // The Binding Coil of Bahamut, turns 2 to 5
        [99] = 98, [100] = 98, [101] = 98, // The Second Coil of Bahamut, turns 2 to 4
        [104] = 103, [105] = 103, [106] = 103, // The Second Coil of Bahamut (Savage), turns 2 to 4
        [108] = 107, [109] = 107, [110] = 107, // The Final Coil of Bahamut, turns 2 to 4
        [117] = 116, [118] = 116, [119] = 116, // Alexander: Gordias (Savage), the Cuff, the Arm and the Burden of the Father
        [148] = 147, [149] = 147, [150] = 147, // Alexander: Midas (Savage), the Cuff, the Arm and the Burden of the Son

        // The guildhests past the first, Basic Training: Enemy Parties.
        [43] = 42, [44] = 42, [45] = 42, [46] = 42, [47] = 42, [48] = 42, [49] = 42,
        [50] = 42, [51] = 42, [52] = 42, [53] = 42, [54] = 42, [55] = 42,
    };

    /// <summary>
    /// The object (EObj row) a talk script (CustomTalk row) is the one of, for the scripts that
    /// name the duties they unlock and that no NPC has: the Magitek Terminal of Rhalgr's Reach,
    /// which unlocks the savage raids of Omega. The sheets do not tie the object to its script.
    /// </summary>
    public static readonly Dictionary<uint, uint> TalkObjects = new()
    {
        [721320] = 2008488, // RegGyr3OmegaTerminal: the Magitek Terminal of Rhalgr's Reach
    };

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
    /// A monster an entry is won from: the one a creature of the Master's Bestiary is tamed from,
    /// the one a blue magic spell is learned from. It is found in a zone, at the coordinates its
    /// map shows or anywhere in it (a hunt mark), in a duty, in a FATE or in a stage of the
    /// Masked Carnivale.
    /// </summary>
    /// <param name="Entry">The entry: the creature (XBMPet row), the number of the spell in the spellbook.</param>
    /// <param name="Monster">The monster (BNpcName row), 0 when only its FATE is known.</param>
    /// <param name="Level">The level of the monster, 0 when it is not known or does not matter: a beastmaster below it cannot tame it.</param>
    /// <param name="Zone">The zone it roams (TerritoryType row), 0 for a monster found elsewhere.</param>
    /// <param name="X">Where it is on the map of the zone, 0 when it has no fixed place.</param>
    /// <param name="Y">The same, down the map.</param>
    /// <param name="Duty">The duty it is fought in (ContentFinderCondition row), else 0.</param>
    /// <param name="Fate">The FATE it is fought in (Fate row), else 0.</param>
    /// <param name="Stage">The stage of the Masked Carnivale it is fought in, else 0.</param>
    public readonly record struct MonsterSource(uint Entry, uint Monster, int Level = 0, uint Zone = 0, float X = 0, float Y = 0, uint Duty = 0, uint Fate = 0, uint Stage = 0);

    /// <summary>
    /// The monsters the creatures of the Master's Bestiary are tamed from. The bestiary only names
    /// a zone or a duty for each creature, and no sheet says which monsters count: these are the
    /// ones the players found, in the order they are shown: those of FFXIV Collect, with their
    /// levels and coordinates, then those only the Gamer Escape wiki names. A creature without a
    /// row keeps what the bestiary says alone.
    /// </summary>
    public static readonly MonsterSource[] TamedMonsters =
    [
        // Squirrel
        new(2, 37, 1, Zone: 148, X: 23, Y: 16), // Ground Squirrel, Central Shroud
        new(2, 262, 1, Zone: 141, X: 20, Y: 25), // Star Marmot, Central Thanalan
        new(2, 2919, 50, Zone: 148), // White Joker, a hunt mark of Central Shroud

        // Lamb
        new(3, 392, 3, Zone: 134, X: 22, Y: 25), // Lost Lamb, Middle La Noscea
        new(3, 0, 0, Fate: 463), // The FATE "Baa Baa Black Sheep"

        // Pugil
        new(4, 640, 4, Zone: 134, X: 21, Y: 22), // Pugil, Middle La Noscea
        new(4, 1295, 32, Duty: 8), // Swamp Pugil, Brayflox's Longstop

        // Opo-opo
        new(5, 5, 5, Zone: 154, X: 27, Y: 25), // Opo-opo, North Shroud
        new(5, 1287, 32, Duty: 8), // Gully Galago, Brayflox's Longstop

        // Dodo
        new(6, 393, 4, Zone: 135, X: 28, Y: 21), // Wild Dodo, Lower La Noscea
        new(6, 2971, 12, Fate: 262), // Ruffled Dodo, the FATE "Don't Drink the Water"
        new(6, 859, 14, Fate: 290), // Gluttonous Gertrude, the FATE "Tender Buttons"

        // Coblyn
        new(7, 276, 6, Zone: 140, X: 22, Y: 27), // Rusty Coblyn, Western Thanalan
        new(7, 629, 17, Duty: 3), // Copperbell Coblyn, Copperbell Mines
        new(7, 0, 0, Fate: 356), // The FATE "A Matter of Rust"

        // Diremite
        new(8, 10, 10, Zone: 148, X: 20, Y: 19), // Diremite, Central Shroud

        // Megalocrab
        new(9, 561, 10, Zone: 134, X: 15, Y: 15), // Megalocrab, Middle La Noscea
        new(9, 0, 0, Fate: 335), // The FATE "It's Not Lupus"

        // Wespe
        new(10, 632, 1, Zone: 141, X: 20, Y: 25), // Huge Hornet, Central Thanalan
        new(10, 2920, 50, Zone: 152), // Stinging Sophie, a hunt mark of East Shroud

        // Vulture
        new(11, 299, 6, Zone: 140, X: 21, Y: 25), // Nesting Buzzard, Western Thanalan
        new(11, 2933, 50, Zone: 180), // Vuokho, a hunt mark of Outer La Noscea
        new(11, 1595, 38, Duty: 12), // Canyon Condor, Cutter's Cry

        // Mandragora
        new(12, 405, 5, Zone: 134, X: 23, Y: 18), // Tiny Mandragora, Middle La Noscea

        // Geshunpest
        new(13, 7466, 14, Zone: 148, X: 20, Y: 27), // Geshunpest, Central Shroud

        // Puk
        new(14, 401, 4, Zone: 134, X: 21, Y: 20), // Puk Hatchling, Middle La Noscea
        new(14, 0, 0, Fate: 591), // The FATE "Peryton, Perhaps"

        // Crab
        new(15, 636, 13, Zone: 140, X: 16, Y: 17), // Thickshell, Western Thanalan
        new(15, 1520, 21, Fate: 323), // Karkinos, the FATE "Giant Enemy Crab"

        // Mantis
        new(16, 644, 16, Zone: 138, X: 22, Y: 23), // Killer Mantis, Western La Noscea
        new(16, 1529, 40, Fate: 577), // Mantis King, the FATE "The King's Justice"

        // Slime
        new(17, 554, 17, Duty: 3), // Ichorous Ire, Copperbell Mines
        new(17, 1599, 38, Duty: 12), // Slipsand, Cutter's Cry
        new(17, 2923, 50, Zone: 140), // Sewer Syrup, a hunt mark of Western Thanalan

        // Dullahan
        new(18, 1188, 20, Duty: 7), // Doctore, Halatali
        new(18, 29, 47, Zone: 154, X: 22, Y: 20), // Dullahan, North Shroud
        new(18, 1668, 48, Fate: 632), // Daedalus, the FATE "Rude Awakening"

        // Bat
        new(19, 364, 7, Zone: 135, X: 26, Y: 16), // Cave Bat, Lower La Noscea
        new(19, 38, 15, Duty: 4), // Black Bat, Sastasha
        new(19, 2929, 50, Zone: 135), // Barbastelle, a hunt mark of Lower La Noscea

        // Flying trap
        new(20, 22, 10, Zone: 148, X: 23, Y: 27), // Roselet, Central Shroud
        new(20, 400, 10, Zone: 138, X: 34, Y: 30), // Roseling, Western La Noscea

        // Ziz
        new(21, 1181, 16, Zone: 138, X: 23, Y: 24), // Rothlyt Pelican, Western La Noscea
        new(21, 1280, 32, Duty: 8), // Great Yellow Pelican, Brayflox's Longstop

        // Sabotender
        new(22, 287, 3, Zone: 140, X: 28, Y: 25), // Cactuar, Western Thanalan
        new(22, 1594, 38, Duty: 12), // Sabotender Desertor, Cutter's Cry
        new(22, 2941, 50, Zone: 141), // Sabotender Bailarina, a hunt mark of Central Thanalan

        // Golem
        new(23, 280, 29, Zone: 146, X: 22, Y: 12), // Sandstone Golem, Southern Thanalan
        new(23, 30, 28, Zone: 154, X: 17, Y: 27), // Clay Golem, North Shroud
        new(23, 552, 25, Fate: 180), // Stone Golem, the FATE "That Which Binds Us"
        new(23, 1601, 38, Duty: 12), // Arkose Golem, Cutter's Cry
        new(23, 2960, 50, Zone: 146), // Nunyunuwi, a hunt mark of Southern Thanalan

        // Apkallu
        new(24, 341, 30, Zone: 137, X: 30, Y: 34), // Apkallu, Eastern La Noscea
        new(24, 2930, 50, Zone: 137), // Bloody Mary, a hunt mark of Eastern La Noscea

        // Adamantoise
        new(25, 244, 12, Zone: 141, X: 24, Y: 30), // Giant Tortoise, Central Thanalan
        new(25, 244, 12, Zone: 140, X: 27, Y: 24), // Giant Tortoise, Western Thanalan

        // Buffalo
        new(26, 358, 8, Zone: 134, X: 18, Y: 16), // Wounded Aurochs, Middle La Noscea
        new(26, 2965, 50, Zone: 138), // Bonnacon, a hunt mark of Western La Noscea

        // Uragnite
        new(27, 635, 14, Zone: 140, X: 17, Y: 15), // Scaphite, Western Thanalan
        new(27, 1521, 31, Fate: 329), // Zoredonite, the FATE "Shell Shocked"
        new(27, 986, 17, Duty: 3), // Living Fossil, Copperbell Mines

        // Worm
        new(28, 290, 31, Zone: 146, X: 15, Y: 33), // Sandworm, Southern Thanalan
        new(28, 1589, 38, Duty: 12), // Giant Tunnel Worm, Cutter's Cry
        new(28, 2961, 50, Zone: 147), // Minhocao, a hunt mark of Northern Thanalan

        // Spriggan
        new(29, 317, 7, Zone: 141, X: 17, Y: 23), // Spriggan Graverobber, Central Thanalan
        new(29, 631, 17, Duty: 3), // Spriggan Copper Copper, Copperbell Mines

        // Goobbue
        new(30, 354, 12, Zone: 135, X: 23, Y: 24), // Mossless Goobbue, Lower La Noscea
        new(30, 2962, 50, Zone: 134), // Croque-Mitaine, a hunt mark of Middle La Noscea

        // Gigantoad
        new(31, 349, 4, Zone: 135, X: 25, Y: 23), // Rivertoad, Lower La Noscea
        new(31, 2963, 50, Zone: 135), // Croakadile, a hunt mark of Lower La Noscea

        // Colibri
        new(32, 639, 33, Zone: 137, X: 30, Y: 24), // Colibri, Eastern La Noscea
        new(32, 2932, 50, Zone: 139), // Myradrosh, a hunt mark of Upper La Noscea
        new(32, 1289, 32, Duty: 8), // Painted Colibri, Brayflox's Longstop
        new(32, 0, 0, Fate: 334), // The FATE "Consigned, Sealed, and Undelivered"

        // Coeurl
        new(33, 9911, 24, Zone: 139, X: 9, Y: 21), // Master Coeurl, Upper La Noscea
        new(33, 1204, 15, Duty: 4), // Chopper, Sastasha

        // Raptor
        new(34, 120, 9, Zone: 148, X: 31, Y: 20), // Anole, Central Shroud
        new(34, 120, 3, Fate: 120), // Anole, the FATE "Clever Girls"

        // Drake
        new(35, 264, 32, Zone: 146, X: 23, Y: 38), // Sundrake, Southern Thanalan
        new(35, 1292, 32, Duty: 8), // Ashdrake, Brayflox's Longstop
        new(35, 1284, 32, Duty: 8), // Inferno Drake, Brayflox's Longstop

        // Treant
        new(36, 128, 12, Zone: 148, X: 28, Y: 15), // Treant Sapling, Central Shroud
        new(36, 2954, 50, Zone: 152), // Wulgaru, a hunt mark of East Shroud

        // Antling
        new(37, 1586, 38, Duty: 12), // Myrmidon Marshal, Cutter's Cry
        new(37, 1585, 38, Duty: 12), // Myrmidon Princess, Cutter's Cry

        // Chimera
        new(38, 1590, 38, Duty: 12), // Chimera, Cutter's Cry
        new(38, 2162, 50, Duty: 74), // Dhorme Chimera, A Relic Reborn: the Chimera
        new(38, 1446, 49, Fate: 647), // Gorgimera, the FATE "Go, Go, Gorgimera"

        // Morbol
        new(39, 238, 31, Zone: 148, X: 13, Y: 22), // Stroper, Central Shroud

        // Ghost
        new(40, 404, 7, Zone: 134, X: 20, Y: 19), // Bogy, Middle La Noscea
        new(40, 984, 17, Duty: 3), // Errant Soul, Copperbell Mines

        // Salamander
        new(41, 196, 6, Zone: 148, X: 26, Y: 18), // Black Eft, Central Shroud
        new(41, 1294, 32, Duty: 8), // Surf Eft, Brayflox's Longstop
        new(41, 1286, 32, Duty: 8), // Hellbender, Brayflox's Longstop
        new(41, 2952, 50, Zone: 156), // Kurrea, a hunt mark of Mor Dhona

        // Cobra
        new(42, 1851, 45, Zone: 156, X: 25, Y: 12), // Lake Cobra, Mor Dhona
        new(42, 1190, 20, Duty: 7), // Coliseum Python, Halatali
        new(42, 2953, 50, Zone: 148), // Laideronnette, a hunt mark of Central Shroud

        // Hydra
        new(43, 2161, 50, Duty: 75), // Hydra, A Relic Reborn: the Hydra
        new(43, 2959, 50, Zone: 145), // Lampalagua, a hunt mark of Eastern Thanalan

        // Damselfly
        new(44, 2578, 50, Duty: 22), // Gadfly, The Lost City of Amdapor
        new(44, 2921, 50, Zone: 153), // Monarch Ogrefly, a hunt mark of South Shroud

        // Rotting goobbue
        new(45, 2556, 50, Duty: 22), // Decaying Gourmand, The Lost City of Amdapor

        // Zu
        new(46, 4411, 47, Fate: 844), // Anzu Crone, the FATE "Anzu Trois"
        new(46, 2261, 50, Duty: 17), // Zu, Pharos Sirius
        new(46, 2950, 50, Zone: 180), // Cornu, a hunt mark of Outer La Noscea

        // Ice golem
        new(47, 3484, 48, Fate: 805), // Ice Commander, the FATE "In Command"
        new(47, 3038, 50, Duty: 27), // Wandil, Snowcloak
        new(47, 2995, 50, Duty: 79), // Ice Soldier, The Akh Afah Amphitheatre (Hard)

        // Karlabos
        new(48, 3014, 50, Duty: 28), // Karlabos, Sastasha (Hard)

        // Rafflesia
        new(49, 2609, 50, Duty: 98), // Rafflesia, The Second Coil of Bahamut - Turn 1

        // Behemoth
        new(50, 727, 50, Duty: 92), // King Behemoth, The Labyrinth of the Ancients
        new(50, 655, 50, Fate: 506), // Behemoth, the FATE "He Taketh It with His Eyes"
    ];

    /// <summary>
    /// The monsters the blue magic spells are learned from, by the number of the spell in the
    /// spellbook. The spellbook only names a zone or a duty for each spell, never a monster:
    /// these are the ones FFXIV Collect lists, in its order. A spell without a row keeps what the
    /// spellbook says alone.
    /// </summary>
    public static readonly MonsterSource[] SpellMonsters =
    [
        // Flame Thrower
        new(2, 2547, Duty: 20), // Gobmachine G-VI, Brayflox's Longstop (Hard)
        new(2, 3373, Duty: 32), // Magitek Gunship, The Keeper of the Lake
        new(2, 7695, Duty: 589), // Omega, Alphascape V3.0

        // Aqua Breath
        new(3, 3047, Duty: 81), // Ultros, The Dragon's Neck
        new(3, 2550, Duty: 72), // Leviathan, The Whorleater (Hard)
        new(3, 3047, Stage: 20), // Ultros, stage 20 of the Masked Carnivale

        // Flying Frenzy
        new(4, 2261, Duty: 17), // Zu, Pharos Sirius

        // Drill Cannons
        new(5, 8138, Zone: 147, X: 16, Y: 15), // Magitek Vanguard H-2, Northern Thanalan

        // High Voltage
        new(6, 1459, Duty: 93), // ADS, The Binding Coil of Bahamut - Turn 1
        new(6, 8109, Stage: 15), // Bestial Node, stage 15 of the Masked Carnivale

        // Loom
        new(7, 2573, Duty: 22), // Baalzephon, The Lost City of Amdapor
        new(7, 2846, Duty: 24), // Dantalion, The Tam-Tara Deepcroft (Hard)
        new(7, 2927, Zone: 147), // Flame Sergeant Dalvag, a hunt mark of Northern Thanalan

        // Final Sting
        new(8, 8134, Zone: 134, X: 15, Y: 15), // Killer Wespe, Middle La Noscea

        // Song of Torment
        new(9, 2265, Duty: 17), // Siren, Pharos Sirius

        // Glower
        new(10, 1533, Duty: 5), // Coincounter, The Aurum Vale

        // Plaincracker
        new(11, 365, Zone: 180, X: 14, Y: 16), // Basalt Golem, Outer La Noscea
        new(11, 280, Zone: 146, X: 22, Y: 12), // Sandstone Golem, Southern Thanalan
        new(11, 8129, Stage: 25), // Azulmagia, stage 25 of the Masked Carnivale

        // Bristle
        new(12, 16, Zone: 152, X: 18, Y: 24), // Wild Boar, East Shroud

        // Level 5 Petrify
        new(14, 428, Duty: 6), // Manor Sentry, Haukke Manor

        // Sharpened Knife
        new(15, 1547, Duty: 10), // Tonberry King, The Wanderer's Palace

        // Ice Spikes
        new(16, 21, Zone: 148, X: 27, Y: 24), // Trickster Imp, Central Shroud

        // Blood Drain
        new(17, 364, Zone: 135, X: 27, Y: 16), // Cave Bat, Lower La Noscea

        // Acorn Bomb
        new(18, 128, Zone: 154, X: 24, Y: 28), // Treant Sapling, North Shroud

        // Bomb Toss
        new(19, 367, Zone: 134, X: 23, Y: 21), // Goblin Fisher, Middle La Noscea
        new(19, 3099, Zone: 134, X: 23, Y: 21), // Goblin Gambler, Middle La Noscea

        // Self-destruct
        new(21, 8135, Zone: 140, X: 27, Y: 16), // Glide Bomb, Western Thanalan

        // Faze
        new(23, 266, Zone: 141, X: 16, Y: 19), // Qiqirn Shellsweeper, Central Thanalan

        // Flying Sardine
        new(24, 341, Zone: 137, X: 27, Y: 35), // Apkallu, Eastern La Noscea

        // Snort
        new(25, 3046, Duty: 81), // Typhon, The Dragon's Neck
        new(25, 3046, Stage: 20), // Typhon, stage 20 of the Masked Carnivale
        new(25, 3046, Stage: 27), // Typhon, stage 27 of the Masked Carnivale

        // 4-tonze Weight
        new(26, 3047, Duty: 81), // Ultros, The Dragon's Neck

        // the Look
        new(27, 1696, Duty: 14), // Anantaboga, Amdapor Keep
        new(27, 5223, Duty: 196), // Bibliolater, The Great Gubal Library (Hard)

        // Bad Breath
        new(28, 238, Zone: 148, X: 12, Y: 23), // Stroper, Central Shroud
        new(28, 237, Zone: 156, X: 15, Y: 14), // Morbol, Mor Dhona

        // Diamondback
        new(29, 2775, Duty: 25), // Cuca Fera, The Stone Vigil (Hard)

        // Sticky Tongue
        new(31, 216, Zone: 141, X: 26, Y: 19), // Toxic Toad, Central Thanalan
        new(31, 217, Zone: 140, X: 14, Y: 6), // Laughing Toad, Western Thanalan

        // Toad Oil
        new(32, 8136, Zone: 140, X: 15, Y: 7), // Giggling Gigantoad, Western Thanalan

        // the Ram's Voice
        new(33, 1590, Duty: 12), // Chimera, Cutter's Cry
        new(33, 2162, Duty: 74), // Dhorme Chimera, A Relic Reborn: the Chimera
        new(33, 8129, Stage: 25), // Azulmagia, stage 25 of the Masked Carnivale

        // the Dragon's Voice
        new(34, 1590, Duty: 12), // Chimera, Cutter's Cry
        new(34, 2162, Duty: 74), // Dhorme Chimera, A Relic Reborn: the Chimera
        new(34, 8129, Stage: 25), // Azulmagia, stage 25 of the Masked Carnivale

        // Missile
        new(35, 2666, Duty: 85), // Enkidu, Battle in the Big Keep
        new(35, 7107, Duty: 288), // Guardian, Sigmascape V3.0

        // 1000 Needles
        new(36, 8137, Zone: 146, X: 16, Y: 15), // Sabotender Bailaor, Southern Thanalan

        // Ink Jet
        new(37, 2904, Duty: 28), // Kraken, Sastasha (Hard)

        // Fire Angon
        new(38, 3091, Duty: 30), // Frumious Koheel Ja, The Wanderer's Palace (Hard)

        // Tail Screw
        new(40, 3014, Duty: 28), // Karlabos, Sastasha (Hard)
        new(40, 5705, Zone: 620, X: 25, Y: 9), // Crag Claw, The Peaks
        new(40, 6059, Duty: 238), // Reflection of Karlabos, The Sirensong Sea

        // Mind Blast
        new(41, 73, Duty: 2), // Galvanth the Dominator, The Tam-Tara Deepcroft

        // Peculiar Light
        new(43, 8139, Zone: 156, X: 13, Y: 10), // Lentic Mudpuppy, Mor Dhona

        // Feather Rain
        new(44, 1644, Duty: 65), // Garuda, The Howling Eye (Extreme)

        // Eruption
        new(45, 1185, Duty: 56), // Ifrit, The Bowl of Embers

        // Mountain Buster
        new(46, 1801, Duty: 60), // Titan, The Navel (Hard)

        // Shock Strike
        new(47, 2832, Duty: 77), // Ramuh, The Striking Tree (Hard)

        // Glass Dance
        new(48, 2994, Duty: 80), // Shiva, The Akh Afah Amphitheatre (Extreme)

        // Veil of the Whorl
        new(49, 2550, Duty: 72), // Leviathan, The Whorleater (Hard)

        // Alpine Draft
        new(50, 3526, Zone: 401, X: 36, Y: 9), // Griffin, The Sea of Clouds
        new(50, 3409, Duty: 36), // Opinicus, The Dusk Vigil

        // Protean Wave
        new(51, 3765, Duty: 114), // Living Liquid, Alexander - The Arm of the Father
        new(51, 9241, Stage: 29), // Shikigami, stage 29 of the Masked Carnivale

        // Northerlies
        new(52, 3483, Zone: 397, X: 22, Y: 27), // Lone Yeti, Coerthas Western Highlands
        new(52, 3040, Duty: 27), // Yeti, Snowcloak

        // Electrogenesis
        new(53, 3496, Zone: 401, X: 26, Y: 33), // Conodont, The Sea of Clouds
        new(53, 6228, Duty: 235), // Hikagiri, Shisui of the Violet Tides

        // Kaltstrahl
        new(54, 3745, Duty: 112), // Faust, Alexander - The Fist of the Father
        new(54, 3746, Duty: 112), // Sturm Doll, Alexander - The Fist of the Father
        new(54, 3759, Duty: 113), // Jagd Doll, Alexander - The Cuff of the Father

        // Abyssal Transfixion
        new(55, 2341, Duty: 19), // Ash, Haukke Manor (Hard)
        new(55, 3931, Duty: 31), // Biblioklept, The Great Gubal Library

        // Chirp
        new(56, 3499, Zone: 401, X: 24, Y: 33), // Paissa, The Sea of Clouds

        // Eerie Soundwave
        new(57, 2666, Duty: 85), // Enkidu, Battle in the Big Keep
        new(57, 2560, Duty: 22), // Arioch, The Lost City of Amdapor
        new(57, 3541, Zone: 402, X: 30, Y: 12), // Empuse, Azys Lla

        // Pom Cure
        new(58, 720, Duty: 66), // Furryfoot Kupli Kipp, Thornmarch (Hard)

        // Gobskin
        new(59, 5206, Duty: 187), // Alexandrian Hider, Alexander - The Breath of the Creator
        new(59, 4366, Zone: 399), // Slipkinx Steeljoints, a hunt mark of The Dravanian Hinterlands

        // Magic Hammer
        new(60, 5238, Duty: 196), // Apanda, The Great Gubal Library (Hard)
        new(60, 8125, Stage: 24), // Epilogi, stage 24 of the Masked Carnivale

        // Avail
        new(61, 4656, Duty: 41), // Queen Hawk, Saint Mocianne's Arboretum

        // Frog Legs
        new(62, 3607, Zone: 399, X: 12, Y: 35), // Poroggo, The Dravanian Hinterlands

        // Sonic Boom
        new(63, 3524, Zone: 401, X: 21, Y: 6), // Anzu, The Sea of Clouds
        new(63, 2261, Duty: 17), // Zu, Pharos Sirius

        // Whistle
        new(64, 3505, Zone: 401, X: 16, Y: 30), // Dhalmel, The Sea of Clouds
        new(64, 5712, Zone: 620, X: 26, Y: 30), // Jhammel, The Peaks
        new(64, 3739, Duty: 33), // Divine Dhalmel, Neverreap

        // White Knight's Tour
        new(65, 3845, Duty: 34), // White Knight, The Vault

        // Black Knight's Tour
        new(66, 3846, Duty: 34), // Black Knight, The Vault

        // Level 5 Death
        new(67, 3915, Duty: 31), // Page 64, The Great Gubal Library

        // Launcher
        new(68, 5562, Duty: 219), // Armored Weapon, Baelsar's Wall
        new(68, 6220, Duty: 241), // Doman Armored Weapon, Doma Castle

        // Perpetual Ray
        new(69, 3772, Duty: 115), // The Manipulator, Alexander - The Burden of the Father

        // Cactguard
        new(70, 3074, Duty: 26), // Sabotender Guardia, The Sunken Temple of Qarn (Hard)

        // Exuviation
        new(73, 9249, Zone: 401, X: 9, Y: 16), // Abalathian Wamoura, The Sea of Clouds
        new(73, 2579, Duty: 22), // Wamoura, The Lost City of Amdapor

        // Reflux
        new(74, 9248, Zone: 400, X: 23, Y: 29), // Cloud Wyvern, The Churning Mists

        // Devour
        new(75, 1466, Duty: 93), // Caduceus, The Binding Coil of Bahamut - Turn 1
        new(75, 2556, Duty: 22), // Decaying Gourmand, The Lost City of Amdapor
        new(75, 7659, Duty: 584), // Nullchu, Saint Mocianne's Arboretum (Hard)

        // Condensed Libra
        new(76, 8128, Stage: 24), // Arena Scribe, stage 24 of the Masked Carnivale
        new(76, 5236, Duty: 196), // Mechanoscribe, The Great Gubal Library (Hard)

        // Aetheric Mimicry
        new(77, 4567, Duty: 40), // Ghrah Luminary, Pharos Sirius (Hard)

        // Surpanakha
        new(78, 3660, Duty: 86), // Ravana, Thok ast Thok (Hard)

        // Quasar
        new(79, 5199, Duty: 183), // Sophia, Containment Bay P1T6

        // J Kick
        new(80, 4708, Duty: 139), // Brute Justice, Alexander - The Burden of the Son

        // Triple Trident
        new(81, 5769, Zone: 614, X: 28, Y: 6), // Ebisu Catfish, Yanxia
        new(81, 6005, Zone: 614), // Gyorai Quickstrike, a hunt mark of Yanxia

        // Tingle
        new(82, 5769, Zone: 614, X: 28, Y: 6), // Ebisu Catfish, Yanxia
        new(82, 6005, Zone: 614), // Gyorai Quickstrike, a hunt mark of Yanxia

        // Tatami-gaeshi
        new(83, 6087, Duty: 262), // Dojun-maru, Kugane Castle

        // Cold Fog
        new(84, 7672, Duty: 585), // Mist Dragon, The Burn

        // Stotram
        new(85, 6385, Duty: 263), // Lakshmi, Emanation

        // Saintly Beam
        new(86, 7127, Duty: 286), // Phantom Train, Sigmascape V1.0

        // Feculent Flood
        new(87, 7662, Duty: 584), // Tokkapchi, Saint Mocianne's Arboretum (Hard)
        new(87, 8654, Zone: 816), // The Mudman, a hunt mark of Il Mheg

        // Chelonian Gate
        new(89, 6996, Duty: 284), // Genbu, Hells' Lid

        // The Rose of Destruction
        new(90, 6117, Duty: 236), // Ivon Coeurlfist, The Temple of the Fist

        // Basic Instinct
        new(91, 9911, Zone: 139, X: 8, Y: 21), // Master Coeurl, Upper La Noscea
        new(91, 6119, Duty: 236), // Coeurl Sruti, The Temple of the Fist

        // Ultravibration
        new(92, 5714, Zone: 620, X: 11, Y: 25), // Kongamato, The Peaks

        // Blaze
        new(93, 5629, Duty: 252), // Alte Roite, Deltascape V1.0

        // Mustard Bomb
        new(94, 7695, Duty: 589), // Omega, Alphascape V3.0

        // Aetherial Spark
        new(96, 5722, Zone: 621, X: 22, Y: 22), // Salt Dhruva, The Lochs
        new(96, 5995, Zone: 621), // Luminare, a hunt mark of The Lochs

        // Hydro Pull
        new(97, 6907, Duty: 279), // Kelpie, The Drowned City of Skalla

        // Malediction of Water
        new(98, 7206, Duty: 536), // Sai Taisui, The Swallow's Compass

        // Choco Meteor
        new(99, 9912, Zone: 398, X: 34, Y: 28), // Courser Chocobo, The Dravanian Forelands

        // Peripheral Synthesis
        new(101, 7695, Duty: 589), // Omega, Alphascape V3.0

        // Both Ends
        new(102, 7203, Duty: 536), // Qitian Dasheng, The Swallow's Compass

        // Phantom Flurry
        new(103, 7702, Duty: 596), // Suzaku, Hells' Kier

        // Nightbloom
        new(104, 7225, Duty: 537), // Tsukuyomi, Castrum Fluminis

        // Goblin Punch
        new(105, 8518, Zone: 814, X: 33, Y: 33), // Hobgoblin, Kholusia

        // Right Round
        new(106, 8252, Duty: 656), // Greater Armadillo, Malikah's Well

        // Schiltron
        new(107, 8546, Zone: 815, X: 17, Y: 30), // Long-tailed Armadillo, Amh Araeng

        // Rehydration
        new(108, 10902, Zone: 815, X: 32, Y: 9), // Slippery Armadillo, Amh Araeng

        // Wild Rage
        new(110, 9511, Duty: 737), // Spectral Berserker, The Heroes' Gauntlet

        // Peat Pelt
        new(111, 9735, Duty: 746), // Mudman, Matoya's Relict

        // Deep Clean
        new(112, 9041, Duty: 692), // Seeker of Solitude, The Grand Cosmos

        // Ruby Dynamics
        new(113, 9250, Duty: 717), // The Ruby Weapon, Cinder Drift

        // Divination Rune
        new(114, 8361, Duty: 657), // Titania, The Dancing Plague

        // Dimensional Shift
        new(115, 8345, Duty: 653), // Eden Prime, Eden's Gate: Resurrection

        // Conviction Marcato
        new(116, 8262, Duty: 659), // Forgiven Obscenity, Mt. Gulg

        // Winged Reprobation
        new(118, 8353, Duty: 666), // Innocence, The Crown of the Immaculate

        // Laser Eye
        new(119, 9813, Duty: 758), // Eden's Promise, Eden's Promise: Eternity

        // Candy Cane
        new(120, 8141, Duty: 649), // Aenc Thon, Lord of the Lingering Gaze, Dohn Mheg

        // Mortal Flame
        new(121, 9046, Duty: 692), // Lugus, The Grand Cosmos

        // Sea Shanty
        new(122, 9738, Duty: 746), // Nixie, Matoya's Relict

        // Apokalypsis
        new(123, 8210, Duty: 652), // Therion, Amaurot

        // Being Mortal
        new(124, 8361, Duty: 657), // Titania, The Dancing Plague
    ];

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
    /// The Triple Triad card packs (Item rows) the weekly tournaments of the Gold Saucer give, with
    /// the tournament (TripleTriadCompetition row) each is the reward of: the packs of a tournament
    /// go to the ranks under its first three. 0 for the pack every tournament gives for the points
    /// scored in it. No sheet holds the rewards of a tournament.
    /// </summary>
    public static readonly Dictionary<uint, uint> TournamentCardPacks = new()
    {
        [10077] = 0, // Platinum Triad Card
        [17690] = 1, // Bronze Tournament of Champions Card
        [17691] = 1, // Silver Tournament of Champions Card
        [17692] = 1, // Gold Tournament of Champions Card
        [17693] = 2, // Bronze Spinner's Pull Card
        [17694] = 2, // Silver Spinner's Pull Card
        [17695] = 2, // Gold Spinner's Pull Card
        [17696] = 3, // Bronze Durai Memorial Card
        [17697] = 3, // Silver Durai Memorial Card
        [17698] = 3, // Gold Durai Memorial Card
        [17699] = 4, // Bronze Rowena Cup Classic Card
        [17700] = 4, // Silver Rowena Cup Classic Card
        [17701] = 4, // Gold Rowena Cup Classic Card
    };

    /// <summary>The NPC (ENpcResident row) the rewards of a weekly tournament are claimed from: the tournament recordkeeper of the Gold Saucer.</summary>
    public const uint TournamentRecordkeeper = 1010479;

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
