# Manual data

What the plugin knows that neither the game sheets nor the LuminaSupplemental data set hold: tables written by hand in the code. Nothing updates them: a patch that adds content of one of these kinds leaves the table behind until someone adds the row. Each table says in its comment what it holds; this file is the list of them, to go through after a patch.

The constants that name a row or a value of a sheet once and for all (an `ItemAction` value, a content type, the item whose icon stands for a vessel) are not listed: they do not grow with the game.

## Tables

| Table | File | Holds | Add a row when | Until then |
|---|---|---|---|---|
| `TreasureDungeonMaps` | `TrouvailleXIV/Collectables/SupplementalSources.cs` | For a treasure dungeon (`ContentFinderCondition` row), the treasure maps (`Item` rows) that open a portal to it | A patch adds a treasure dungeon, or a new map to an existing one | Where names the dungeon without its maps |
| `WaysIntoKinds` | `TrouvailleXIV/Collectables/Kinds/HuntingLog.cs` (`AetheryteFinder`) | For a kind of zone (`TerritoryIntendedUse` row) the sheets give no way into, the aetheryte (`Aetheryte` row) it is reached from: Kugane for Eureka, the Doman Enclave for the Bozjan southern front and Zadnor. The Occult Crescent is not in it: the sheets lead both of its islands to Tuliyollal | A place of a new zone of that sort has no teleport button | The place has its zone and its coordinates, without an aetheryte |
| `SpellPatches` | `TrouvailleXIV/Collectables/Kinds/BlueMagic.cs` | The patch of each batch of blue magic spells, by the last number of the batch in the spellbook | A patch adds spells to the spellbook | The new spells have no patch |
| `SocietyPatches` | `TrouvailleXIV/Collectables/Kinds/AlliedSocieties.cs` | The patch of the allied societies (`BeastTribe` row) the data set dates wrong | A new society shows a wrong patch | The patch of the currency of the society is shown |
| `ClientPatches` | `TrouvailleXIV/Collectables/Kinds/CustomDeliveries.cs` | The patch of the custom deliveries clients (`SatisfactionNpc` row) the data set dates wrong | A new client shows a wrong patch | The patch of the first thing the client asks for is shown |
| `CurrencySources` | `TrouvailleXIV/Collectables/SourceFinder.cs` | The currencies (`Item` rows) that say more about a shop than "Purchase": the `SourceType` a shop that takes one gets (PvP, hunts...) | A patch adds a currency of one of those kinds | The shop is a plain purchase |
| `NumberedCurrencies` | `TrouvailleXIV/Collectables/SourceFinder.cs` | The currencies the shops of `NumberedCurrencyShop` name by a number, with the item each is (poetics, scrips) | A patch changes the scrips or adds a number | The price has its amount alone, without the currency |

## Texts that follow the data set

These are not tables of the game, but they are written by hand as well and fall behind when the data set grows:

| Where | Holds | Until updated |
|---|---|---|
| `Loc.Supplement` and `Loc.FieldOpCoffer` in `TrouvailleXIV/Localization/Loc.Strings.cs` | The name of each kind of source the data set lists (`ItemSupplementSource`, `FieldOpType`), and the place some of them stand for | A new kind shows the name of its enum value, in English |
| The switch of `ItemSupplementSource` in `SupplementalSources.cs` | The `SourceType` of each kind of source of the data set | A new kind is an Other source |
| The zones of the kinds of source (`AnemosZone`... and the two switches that use them) and `ZadnorLockbox` in `SupplementalSources.cs` | The zone (`TerritoryType` row) a kind of source of the data set stands for, which is the place of the entry; the item that tells the lockboxes of Zadnor from those of Bozja | A new kind has no place, and keeps its zone in Where |
| The deep dungeons of the kinds of source (`PalaceOfTheDead`... and the switch that uses them) in `SupplementalSources.cs` | The deep dungeon (`DeepDungeon` row) a kind of source of the data set stands for, whose entrance is the place of the entry | An entry found in a new deep dungeon has no place |

## Known gaps

- `BeastmasterBestiary`: every creature has the patch of the job. A creature a later patch adds would need a table in the loader (`Kinds/BeastmasterBestiary.cs`).

## Sources

- `TreasureDungeonMaps`: the Treasure Hunt page of the Console Games Wiki, https://ffxiv.consolegameswiki.com/wiki/Treasure_Hunt, read on 2027-01-01. The item rows were checked against the names of the game.
