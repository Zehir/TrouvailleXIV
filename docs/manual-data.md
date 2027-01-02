# Manual data

What the plugin knows that neither the game sheets nor the LuminaSupplemental data set hold: tables written by hand, all in `TrouvailleXIV/Collectables/ManualData.cs`. Nothing updates them: a patch that adds content of one of these kinds leaves the table behind until someone adds the row. Each table says in its comment what it holds; this file is the list of them, to go through after a patch.

The constants that name a row or a value of a sheet once and for all (an `ItemAction` value, a content type, the item whose icon stands for a vessel) are not listed: they do not grow with the game.

## Tables

| Table | Holds | Add a row when | Until then |
|---|---|---|---|
| `TreasureDungeonMaps` | For a treasure dungeon (`ContentFinderCondition` row), the treasure maps (`Item` rows) that open a portal to it | A patch adds a treasure dungeon, or a new map to an existing one | Where names the dungeon without its maps |
| `DutyUnlockQuests` | For a duty (`ContentFinderCondition` row), the quests (`Quest` rows) that unlock it, any one of which does, when the sheets give none or the wrong one: the two trials of A Relic Reborn, which the relic quest of each job unlocks | A duty shows no quest, or the wrong one, in Where | The duty has what the sheets give: the quest the `Quest` sheet names, else the one guessed from the scripts of the quests, else none |
| `EventDuties` | The duties (`ContentFinderCondition` rows) left out of `Duties` because a character cannot enter them: the trials kept for special events, "Special Event I" and "Special Event II", and the third, which the sheet now names "The Gilded Araya" as the real trial of that name | A patch adds such a trial, which shows locked for ever, without a description | The trial is in the collection, locked, and the collection cannot be completed |
| `WaysIntoKinds` | For a kind of zone (`TerritoryIntendedUse` row) the sheets give no way into, the aetheryte (`Aetheryte` row) it is reached from: Kugane for Eureka, the Doman Enclave for the Bozjan southern front and Zadnor. The Occult Crescent is not in it: the sheets lead both of its islands to Tuliyollal | A place of a new zone of that sort has no teleport button | The place has its zone and its coordinates, without an aetheryte |
| `SpellPatches` | The patch of each batch of blue magic spells, by the last number of the batch in the spellbook | A patch adds spells to the spellbook | The new spells have no patch |
| `SpellMonsters` | For a blue magic spell (its number in the spellbook), the monsters it is learned from: the monster (`BNpcName` row) and its zone with its map coordinates, its duty or its stage of the Masked Carnivale. The spellbook names a zone or a duty, never a monster | A patch adds spells, or the players find another monster that teaches one | The spell has what the spellbook says alone: a zone or a duty, without a monster |
| `TamedMonsters` | For a creature of the Master's Bestiary (`XBMPet` row), the monsters it is tamed from: the monster (`BNpcName` row), its level, and its zone with its map coordinates, its duty or its FATE. The bestiary names a zone or a duty, never a monster; a gourd (the item that unlocks a creature) and what gives it are in the sheets | A patch adds a creature, or the players find another monster that counts | The creature has what the bestiary says alone: a zone or a duty, without a monster |
| `SocietyPatches` | The patch of the allied societies (`BeastTribe` row) the data set dates wrong | A new society shows a wrong patch | The patch of the currency of the society is shown |
| `ClientPatches` | The patch of the custom deliveries clients (`SatisfactionNpc` row) the data set dates wrong | A new client shows a wrong patch | The patch of the first thing the client asks for is shown |
| `TournamentCardPacks`, `TournamentRecordkeeper` | The Triple Triad card packs (`Item` rows) the weekly tournaments of the Gold Saucer give, each with its tournament (`TripleTriadCompetition` row), 0 for the pack every tournament gives for the points scored; and the NPC (`ENpcResident` row) the rewards are claimed from. No sheet holds the rewards of a tournament | A patch adds a tournament or a pack one gives | The pack has no tournament among its sources |
| `CurrencySources` | The currencies (`Item` rows) that say more about a shop than "Purchase": the `SourceType` a shop that takes one gets (PvP, hunts...) | A patch adds a currency of one of those kinds | The shop is a plain purchase |
| `NumberedCurrencies` | The currencies the shops of `NumberedCurrencyShop` name by a number, with the item each is (poetics, scrips) | A patch changes the scrips or adds a number | The price has its amount alone, without the currency |
| `CurrencyKeepers` | For a currency (`Item` row), the NPC (`ENpcResident` row) that keeps the shops paid in it, for the shops neither the sheets nor the data set tie to an NPC: the horrendous hoarder of the Island Sanctuary for both cowries and the vegetal voucher | An entry sold for a currency of its own has an empty Location, its shop being opened by a script | The entry has its shop and its price in Where, without a place |

## Texts that follow the data set

These are not tables of the game, but they are written by hand as well and fall behind when the data set grows:

| Where | Holds | Until updated |
|---|---|---|
| `Loc.Supplement` and `Loc.FieldOpCoffer` in `TrouvailleXIV/Localization/Loc.Strings.cs` | The name of each kind of source the data set lists (`ItemSupplementSource`, `FieldOpType`), and the place some of them stand for | A new kind shows the name of its enum value, in English |
| The switch of `ItemSupplementSource` in `SupplementalSources.cs` | The `SourceType` of each kind of source of the data set: a deep dungeon, Eureka, Bozja, Cosmic Exploration, and Coffer for what is found in an item that is opened (the coffers and the loot; the Triple Triad card packs are Coffer too, set apart from the switch) | A new kind is an Other source |
| The kinds of source `LoadCoffers` keeps in `TrouvailleXIV/Collectables/Kinds/Coffers.cs` | The kinds of source of the data set (`ItemSupplementSource`) whose items are entries of `Coffers`: `CardPacks` and `Coffer` | A new kind of coffer is in no collection |
| The zones of the kinds of source (`AnemosZone`...), `ZadnorLockbox`, `SanctuaryContainer` and `IslandSanctuaryZone` in `ManualData.cs`, and the two switches of `SupplementalSources.cs` that use them | The zone (`TerritoryType` row) a kind of source of the data set stands for, which is the place of the entry; the item that tells the lockboxes of Zadnor from those of Bozja; the container of the Island Sanctuary, which the data set files under no zone, and the island that is its place | A new kind has no place, and keeps its zone in Where |
| The deep dungeons of the kinds of source (`PalaceOfTheDead`...) in `ManualData.cs`, and the switch of `SupplementalSources.cs` that uses them | The deep dungeon (`DeepDungeon` row) a kind of source of the data set stands for, whose entrance is the place of the entry | An entry found in a new deep dungeon has no place |

## Known gaps

- `BeastmasterBestiary`: every creature has the patch of the job. A creature a later patch adds would need a table in `ManualData.cs`.

## Sources

- `SpellMonsters`: the spells of FFXIV Collect, https://ffxivcollect.com/spells, read on 2027-01-02. The monsters and the duties were checked against the names of the game, and the monsters of a zone against the spawns of the data set. What FFXIV Collect adds to a monster ("no tether", "leave one head alive") is not kept.
- `TamedMonsters`: the beasts of FFXIV Collect, https://ffxivcollect.com/beasts, for the monsters, their levels and their coordinates, and the Master's Bestiary page of the Gamer Escape wiki, https://ffxiv.gamerescape.com/wiki/Master%27s_Bestiary, for the hunt marks and the FATEs it alone names (a hunt mark of A Realm Reborn is level 50; the monster of those FATEs is not known). Both read on 2027-01-02. The monsters, the duties and the FATEs were checked against the names of the game, and the monsters of a zone against the spawns of the data set. The Console Games Wiki, https://ffxiv.consolegameswiki.com/wiki/Master%27s_Bestiary, names the first monster of each creature alone, and agrees.
- `TournamentCardPacks`: the Triple Triad page of the Console Games Wiki, https://ffxiv.consolegameswiki.com/wiki/Triple_Triad, read on 2027-01-02: the Gold, Silver and Bronze packs of each tournament go to ranks 4 to 6, 7 to 10 and 11 to 20, the Platinum Triad Card to the points scored (1,100 and more), and the tournament recordkeeper stands in the Card Square of the Gold Saucer.
- `TreasureDungeonMaps`: the Treasure Hunt page of the Console Games Wiki, https://ffxiv.consolegameswiki.com/wiki/Treasure_Hunt, read on 2027-01-01. The item rows were checked against the names of the game.
