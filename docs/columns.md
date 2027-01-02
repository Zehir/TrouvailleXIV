# Table columns

The columns of the table view of a collection, drawn by `DrawTable` in `TrouvailleXIV/Windows/MainWindow.cs`. There is one table per collection: a column is either shown for every collection, or listed here with the collections that have it or lack it.

Collections are named by their `CollectionKind`. Headers are the `Loc.Column*` strings, given here in English.

## Columns, in display order

| # | Header | `Loc` string | Shown for | Cell | Sort (`SortKey`) | Width |
|---|---|---|---|---|---|---|
| 1 | # | — | all | Icon, dimmed when not owned. Hovering it opens the tooltip, which lists every source of the entry. For `Duties`, the icon is a button: a click opens the Duty Finder on the duty (see "Duty Finder button" below) | `Id` (the internal number of the entry; for `BlueMagic`, the number of the spell in the spellbook; for `Quests`, the rank of the quest in the journal), the default sort | fixed (icon size), not resizable |
| 2 | Name | `ColumnName` | all | `Name`, then, for an entry with several sources, which of them the row is, "2/3", as a badge whose tooltip lists them all (see "Several sources" below), then an hourglass when the source of the row is `TimeLimited` ("time limited" in its tooltip). For an entry an item unlocks (`ItemId`), hovering the name opens the tooltip of that item, the one the currencies have (see "Prices" below); the icon keeps the tooltip of the entry. For `Quests`, the name is a quest name: colored and clickable, see "Quest names" below | `Name` | fixed, 240 px |
| 3 | Patch | `ColumnPatch` | all | `Patch` as "6.4"; "3.x" when only the expansion is known (`ExpansionWithoutPatch`: a mount given by a quest, without an item); empty when nothing dates the entry (see "Patch of each collection" below) | `Patch`, or the expansion when there is no patch: "3.x" sorts with 3.0 | fixed, auto |
| 4 | Rank | `ColumnRank` | **only** `AlliedSocieties` | `RankName`: the name of the rank the character has reached, "Friendly"; empty before the society is met | `Rank` (the rank reached, as Progress counts it) | fixed, auto |
| 5 | Progress | `Progress` | collections with an entry earned little by little (see below) | How far the character is, out of `ProgressGoal`: a bar with "2/3" written on it. Kills for `HuntingLog`, ranks for `AlliedSocieties` and `CustomDeliveries`, fish caught for `FishingLog` (see "Progress of the fishing log" below) | `Progress` (the share done) | fixed, auto |
| 6 | Level | `ColumnLevel` | **only** `Duties` | `Level`: the level a character must have reached to enter the duty, "50" | `Level` | fixed, auto |
| 7 | Owned, Completed for the collections with a Progress column **except** `FishingLog` and for `Coffers`, State for `Duties` | `Owned`, `Completed`, `ColumnDutyState` for `Duties` | all | A check when `Owned`. For `Duties`, a badge: completed (cleared, and every entry of its `DutyLoot` is owned; a duty that holds none is completed once cleared), cleared (`Owned`: done once), unlocked or locked  For `Coffers`, a check once every entry of its `DutyLoot` is owned: a coffer is not owned itself | `Owned` (owned first; for duties completed, then cleared, then unlocked, then locked) | fixed, auto |
| 8 | Allowance | `ColumnQuota` | **only** `AlliedSocieties` and `CustomDeliveries` | What the entry still allows before the next reset, out of what it allows (`Allowance` out of `AllowanceGoal`), green while some is left: the daily quests the society still gives today, "2 / 3"; the deliveries the client still takes this week, "4 / 6". Empty until the society is met or the deliveries to the client are open. Hovering it says what it counts | `Allowance` (what is left; the entries not open yet first) | fixed, auto |
| 9 | Collectables | `ColumnDutyLoot` | **only** `Duties` and `Coffers` | How many of the entries of `DutyLoot` are owned, out of how many the duty or the coffer holds: a bar with "2/5" written on it, as the one of Progress. Empty when it holds none | `DutyLoot` (the total) | fixed, auto |
| 10 | Contents | `ColumnContents` | **only** `Coffers` | Every item of `Contents`, collectable or not, one per line in a box as tall as the row that scrolls on its own: see "Contents of a coffer" below | `Contents` (how many items the coffer holds) | fixed, 340 px |
| 11 | Type | `ColumnCardType` | **only** `TripleTriadCards` | `CardType` | `CardType` | fixed, auto |
| 12 | Rarity | `ColumnRarity` | **only** `TripleTriadCards` | `CardStars` | `CardStars` | fixed, auto |
| 13 | Entry | `ColumnLogEntry` | **only** `HuntingLog` | `LogEntry`: "Gladiator 01" | `LogEntry` (by id) | fixed, auto |
| 14 | Source | `ColumnSource` | collections whose entries do not all have the same source (see below), **except** `Duties` | The game icon of the `SourceType` alone (`Theme.SourceIcon`), as big as the icon of the entry. Its name is in its tooltip | `Source` (the name of the source) | fixed, auto |
| 15 | Tradeable | `ColumnTradeable` | collections with a tradeable entry (see below) | A check when `Tradeable` | `Tradeable` | fixed, auto |
| 16 | Location | `ColumnLocation` | collections with an entry that has places (see below) | The places of `Places`, each a place block: one alone as it is, several in a box that scrolls, one at a time (see "Place blocks" below): the aetheryte symbol when the place has an aetheryte, then the zone with, on a second line, the place in the zone and the coordinates of the monster there (`HuntingLog`: see "Places of the hunting log" below), the NPC and its coordinates (shops, the quest giver of an allied society, the client of custom deliveries, the NPC that gives a quest) or the coordinates of the current (`AetherCurrents`), of the fishing hole (`FishingLog`: see "Places of the fishing log" below), the fishing hole and its coordinates (`FishGuide`: see "Places of the fish guide" below) or of the FATE (an entry a FATE gives: see "Places of a FATE" below); the zone alone for `BlueMagic` and `Aetherytes`; the treasure dungeon alone, without an aetheryte, for an entry found in one (see "Treasure maps" below); the zone a duty is entered from, then the coordinates of its entrance or the NPC that leads into it, for a duty and for an entry found in one (see "Entrance of a duty" below) | `Location` (first place: zone, then second line) | stretch for `HuntingLog`, fixed, auto for the others |
| 17 | Currency | `ColumnCurrency` | collections with an entry that earns a currency of its own (see below), **except** `HuntingLog`: `AlliedSocieties` | How much of `Currency` the character holds: the amount, then the currency as its icon, its name or both, by the Currencies setting | `Currency` (`CurrencyHeld`, the amount) | fixed, auto |
| 18 | Vendor | `ColumnVendor` | collections with an entry that has vendors (see below), **except** `HuntingLog`: `AlliedSocieties` | The places of `Vendors`, drawn as the places of Location are, as place blocks, several in a box that scrolls: the aetheryte symbol, the zone, then the NPC and its coordinates | `Vendor` (first vendor: zone, then second line) | fixed, auto |
| 19 | Where | `ColumnWhere` | all **except** `HuntingLog`, whose place is its last column | For an entry with quests to complete rank by rank (`QuestSteps`: `AlliedSocieties`, `CustomDeliveries`), those quests in place of all the rest: every quest, one per line, in a box as tall as the row that scrolls on its own: the number of the rank, the icon of the kind of the quest, whatever its state, then its name. See "Quests of an allied society" and "Quests of a custom deliveries client" below. Else: when the entry has a duty the Duty Finder lists (`FinderDuty`: see below), a button that opens the Duty Finder on it; when its duty is a variant dungeon (`VariantDungeon`), the same button, which opens the V&C Dungeon Finder. For an entry found through treasure maps or in Triple Triad card packs (`SourceItems`), those items in place of the rest, one per line: see "Treasure maps" below. Then `SourceDetail`, then the `Price` when the source is a shop (see below). Never the places: they are in Location. The one exception is `Aetherytes`, whose entry is its own place: its coordinates on the map follow the detail (`SourceSpot`). When the detail names a quest the `Quests` collection holds (`SourceQuest`), the icon of the kind of quest is drawn right before its name, whatever the state of the quest, and hovering either opens the tooltip of that quest: the icon of its kind, whether it is completed, what the journal says of it and where its NPC stands. The name of the quest is colored and clickable: see "Quest names" below | `Where` (how many of the quests of `QuestSteps` are left to complete, then `SourceText`: the detail, the treasure maps and the price as text) | stretch |

Only the last column stretches, Location for `HuntingLog` and Where for the others: see the comment in `DrawTable` before moving it.

## Several sources

An entry with several sources has one row per source, not one row: `SourceFinder` keeps every source it finds, gives the entry the one with the lowest priority, and makes an alternate of the entry for each of the others (`Collectable.Alternates`: a copy of the entry that differs by its source alone, in no collection). A row is an entry or one of its alternates. Source, Location and Where are those of the row; every other column is of the entry, and says the same on each of its rows.

| What | Rule |
|---|---|
| Counts | An entry is counted once, whatever its rows: "owned / total", the sidebar, the overview, "shown" and the duty loot count entries. |
| Filters | Zone, Source, Currency, and the Time Limited and Unknown exclusions are asked of each source: an entry is kept when one of its sources passes, with the rows of those that pass alone. Zone keeps a source found in one of the zones ticked (`Collectable.Zones`): the zone of a place of Location, of a vendor of Vendor or of the spot of Where, by its `MapSpot` or, without one, by its name, and the place a duty of the source happens in (the entry itself for `Duties`, else `SourceDuties`). Its Here entry stands for the zone the character is in, whichever it is. The badge still counts every source: "2/3" alone on screen says two more exist. |
| Sort | The rows of an entry stay together, its own source first, under a sort on what they share (#, Name, Patch, Owned...). A sort on Source, Location or Where parts them. |
| Badge | After the name, on every row of an entry with several sources: "1/2", "2/2" (`SourceNumber`, `SourceCount`). Hovering it lists every source, as the tooltip of the entry does. |
| Repeated cells | A row right under another row of the same entry draws what it repeats fainter (`RepeatedAlpha`): the icon, the name, the patch, the owned check, the card columns, Tradeable. The badge and the hourglass are of the row, and stay as they are. |
| Stripes | The background alternates by entry, not by row: the rows of an entry that follow each other are one block. |
| Hover | The row under the mouse lights the other rows of its entry as well, fainter, wherever the sort put them. |

Two sources of one type are one row, not two, when:

| Sources | Row |
|---|---|
| Duties of the same type (two dungeons) | The first names the source, each gives its entrance to Location (up to three). A dungeon and a trial are two rows. |
| Shops that take the same currency | The first whose place is known. Another currency is another row. |
| Recipes of several classes | The first of the sheet. |
| The same text (an achievement the sheet gives and the NPC that hands its reward over, the variants of a quest that share its name) | One row, with the place when either has one. |

The sources the loader of a collection finds itself (`LoaderSources` of the catalog: the monsters of `BeastmasterBestiary` and of `BlueMagic`) are never merged that way: two monsters of one dungeon are two rows, each with the entrance of the dungeon.

An entry keeps at most three sources of one type (`MaxSourcesOfType`), the first found. A Triple Triad card an opponent can give (`ItemPossibleReward` of the `TripleTriad` sheet, gathered in `CardDuels` of the catalog) has a Gold Saucer source, "Triple Triad match": one source whatever the number of opponents, each of them a place of `Places`, its zone, its name and its map coordinates with the flag, and the closest aetheryte. The hint the game gives for a Triple Triad card is only its source when the card has no other. A loot the data set lists twice for the same item, once as plain loot and once under where that item is found ("Pilgrim's Traverse"), keeps the second alone.

When the window is too narrow for the columns, the table scrolls sideways rather than squeeze them: it is as wide as the columns before the last plus 280 px for the last one (`MinLastColumnWidth`), and the icon and the name stay in place while the others scroll under them. A window wide enough has no horizontal scroll bar, and the last column takes the room left.

## Columns left out when they would be empty

Tradeable, Progress and Location are not tied to a list of collections. The catalog works out, once loaded, which collections have at least one tradeable entry (`KindsWithTradeable`), one entry with a `Progress` (`KindsWithProgress`) or one entry with places (`KindsWithPlaces`), and `DrawTable` shows the column for those only. Source follows the same rule, turned around: a source that is the same on every entry of the collection says nothing, so the column is shown only for the collections with at least two different `SourceType` (`KindsWithSources`). No collection is named in the code for it, but `Duties`, which never has a Source column: the kind of a duty is already the icon of its row. The filters do not change this: the column stays when the rows on screen happen to be empty.

With the current data, that leaves out:

| Column | Not shown for | Why |
|---|---|---|
| Location | `TripleTriadNpcs`, `SightseeingLog`, `CraftingLog`, `GatheringLog`, `VariantDungeonRecords` | Nothing sets `Places`: no entry has an unlocking item a shop could sell, and their own place, when they have one, is text in Where. No map shows the entrance of a variant dungeon. |
| Tradeable | `CraftingLog`, `GatheringLog`, `FishingLog`, `FishGuide`, `SightseeingLog`, `TripleTriadNpcs`, `Duties`, `HuntingLog`, `BlueMagic`, `VariantDungeonRecords`, `AetherCurrents`, `Aetherytes`, `AlliedSocieties`, `CustomDeliveries`, `Quests` | No unlocking item (`ItemId` is 0), so `Tradeable` stays false. |
| Tradeable | `MasterRecipeBooks`, `FolkloreBooks` | Every book is an item that cannot be traded. |
| Tradeable | `BeastmasterBestiary` | The gourd some creatures come out of is an item that cannot be traded; the others have no item. |
| Source | `TripleTriadNpcs`, `CraftingLog`, `GatheringLog`, `FishingLog`, `FishGuide`, `SightseeingLog`, `HuntingLog`, `Quests`, `Aetherytes`, `VariantDungeonRecords`, `AlliedSocieties`, `CustomDeliveries` | Every entry has the same `SourceType`: see the table of the next section. The tooltip still shows it. |
| Source | `Duties` | Named in `DrawTable`: the kind of a duty, which is its source, is already the icon of its row. |
| Source | `MasterRecipeBooks`, `FolkloreBooks` | Only while every book has the same `SourceType`: the column comes back with the first book sold or given another way. |
| Progress | all **except** `HuntingLog`, `AlliedSocieties`, `CustomDeliveries`, `FishingLog` | Nothing sets `Progress`: their entries are simply owned or not. |
| Currency, Vendor | all **except** `AlliedSocieties` | Nothing sets `Currency` or `Vendors`: only an allied society has a currency of its own, and a vendor that takes it. |

A collection that starts setting `Tradeable`, `Progress` (with its `ProgressGoal`) or `Places`, or whose entries stop having all the same `SourceType`, gets the column without a change to the table: update the lists above. An entry with a `Progress` is owned once it reaches its `ProgressGoal`: its `IsUnlocked` says so. The one exception is `FishingLog`, whose Owned and Progress are two things: see "Progress of the fishing log" below. `HuntingLog` trades Where for its Location: the other collections with a Progress column keep Where as their last column. The rows of a collection with a Location column are two lines of text high, plus the room between two lines (`LineGap`).

## Patch of each collection

Patch is shown for every collection, right after Name, whether or not its entries are dated: no collection is named in the code for it.

| Cell | Collections | Why |
|---|---|---|
| The expansion alone, "6.x", on every row | `Duties`, `VariantDungeonRecords`, `AetherCurrents`, `Aetherytes`, `Quests` | Nothing sets `Patch`: the sheets give the expansion of a duty, a zone or a quest, not its patch. |
| 2.0 or 2.4 | `HuntingLog` | Only the two patches of A Realm Reborn. |
| The patch of the oldest fish of the place | `FishingLog` | Nothing dates a fishing hole or a spearfishing ground: `EarliestPatch` takes the earliest patch of its fish, by the data set of the item patches, leaving out the fish older than the expansion of its zone (a fish of A Realm Reborn in a lake of Heavensward). The expansion alone when no fish is dated. |
| The patch of the oldest card the opponent gives | `TripleTriadNpcs` | The same rule on the cards of the opponent, in the expansion of its zone or of the quests it asks for, whichever is the latest. The expansion is right, the patch an estimate: an opponent that came with cards older than itself is dated too early. |
| The patch of the job | `BeastmasterBestiary` | Most creatures come with no item: each has the patch of the soul crystal of the beastmaster, by the data set of the item patches. Every creature so far came with the job; one a later patch adds would need a table in the loader. |
| The patch, else the expansion, else empty | the others | `Patch` comes from the data set of the item patches, or from the loader of the collection. |

## What the shared columns hold per collection

Where is shown everywhere but for `HuntingLog`, with a content that depends on the collection. Source is what the entries hold as `SourceType`: the column is left out for the collections marked "Always" below. The tooltip shows the source in every case.

| Collection | Source | Where |
|---|---|---|
| `Mounts`, `Minions`, `TripleTriadCards`, `Emotes`, `Hairstyles`, `OrchestrionRolls`, `FashionAccessories`, `Glasses`, `Bardings` | Varies per item | Detail of the source, found by `SourceFinder` and `SupplementalSources`. For a shop: the price alone. For a craft: the recipe, then the class and the level of the recipe, "Magitek Predator Identification Key - Blacksmith - Lv.  60", as a button that opens the crafting log (see "Crafting Log button" below). For a voyage or a retainer venture (`SourceLines`), several lines in place of the text: see "Voyages" and "Retainer ventures" below. For a treasure hunt, the treasure maps it starts from (`SourceItems`), one per line in place of the text: see "Treasure maps" below |
| `FramerKits` | For a framer's kit, varies per item as above. For a portrait or plate element that comes without a kit, read from its `BannerCondition`: Quest, the type of the duty (Raid for an ultimate), Other when the game only gives a hint, Unknown when it gives nothing | For a framer's kit, as above. For an element, what it is, as the portrait and plate editors name it ("Portrait: Frame", "Plate: Backing"...: the `Loc` strings of `Loc.FramerKits.cs`), then after " - " the quest, the duty or the hint |
| `Duties` | Dungeon, trial, raid... from the content type. No Source column: it is the icon of the row | The quest that unlocks the duty, as any quest Where names (`SourceQuest`): see "Quest that unlocks a duty" below. A duty that opens once another is cleared names that duty instead. Empty when neither is known. No Duty Finder button here: the icon of the row is that button. The level is in Level; where the duty is entered from is in Location: see "Entrance of a duty" below |
| `TripleTriadNpcs` | Always Gold Saucer | Where the opponent stands |
| `CraftingLog` | Always Crafting | Class and recipe level: "Carpenter - Lv.  50", as a button that opens the crafting log on the recipe (see "Crafting Log button" below) |
| `GatheringLog` | Always Other | Gathering details joined by " - " |
| `FishingLog` | Always Other | The gathering level, "Lv. 5", then "Spearfishing" for a spearfishing ground: "Lv. 65 - Spearfishing". The zone and the coordinates of the place are in Location: see "Places of the fishing log" below |
| `FishGuide` | Always Other | How the fish is caught and its level: "Fishing (Lv. 50)", "Spearfishing (Lv. 65)". The fishing holes it is caught in are in Location: see "Places of the fish guide" below |
| `SightseeingLog` | Always Other | Zone and emote |
| `HuntingLog` | Always Monsters | No Where column: the kill progress is in Progress, its places (up to three) in Location, each with the coordinates of the monster |
| `BeastmasterBestiary` | Varies per monster: a creature has a row for each monster it is tamed from (`TamedMonsters` in `ManualData.cs`) and for each source of its gourd (`ItemId`), when it has one. Monsters for a monster of a zone, Hunts for a hunt mark, Dungeon, trial or raid for a monster of a duty, FATE for one of a FATE; Quest or Purchase for the gourd. What the bestiary gives as natural habitat (`LocationKey` and `Location` of the `XBMPet` sheet: a zone or a duty, no monster) is one more row only when no monster of the table is in it | The monster and its level, "Pugil - Lv. 4"; after the duty, with its Duty Finder button, or after the FATE for a monster found in one, "Brayflox's Longstop - Swamp Pugil - Lv. 32"; the FATE alone when its monster is not known. The zone and the coordinates of the monster are in Location, with the aetheryte to reach it: the zone alone for a hunt mark, the entrance for a duty, the place of the FATE. Nothing for the row of the natural habitat of a zone. For a gourd: the quest that gives it, or its price, the NPC that sells it being in Location. "Captured in a quest" alone for a creature the bestiary says a quest gives and no gourd names the quest of |
| `BlueMagic` | Varies per monster: a spell has a row for each monster it is learned from (`SpellMonsters` in `ManualData.cs`), as a creature of `BeastmasterBestiary` has: Monsters, Hunts, Dungeon, trial or raid, and Duty for a stage of the Masked Carnivale. What the spellbook says (`LocationKey` and `Location` of `AozActionTransient`: a zone or a duty, no monster) is one more row only when no monster of the table is in it. Other for the spells learned otherwise | The monster, "Cave Bat", without a level; after the duty, with its Duty Finder button, for a monster found in one, "Pharos Sirius - Zu"; after the stage for one of the Masked Carnivale, "The Masked Carnivale No. 20 - Ultros", which has no button: the Duty Finder does not list the stages. The zone and the coordinates of the monster are in Location: the zone alone for a hunt mark, the entrance for a duty. Nothing for the row of what the spellbook says of a zone. Else what the spellbook says: "Learned via Whalaqee Totem", "Learned First" |
| `AetherCurrents` | Quest for the currents a quest gives, Other for those of the field | The name of the quest; "In the field" for the others. The place is in Location: see below |
| `Quests` | Always Quest. The quests of a seasonal event are `TimeLimited` | Where the journal files the quest, then who can take it: the category, the genre unless the category already names it, the class unless every job can take it or the genre already names it, and the level. "Amalj'aa Quests - Daily Quests - Lv. 41". The NPC that gives it is in Location: see below |
| `MasterRecipeBooks` | Varies per item: the source of the item that is the book, a shop for every book so far | Detail of the source, found by `SourceFinder`: the price of the shop. The class the book is for, with Other as source, when the item has no source |
| `FolkloreBooks` | Varies per item: the source of the item that is the tome, a shop for every tome so far | Detail of the source, found by `SourceFinder`: the price of the shop. The class the tome is for, with Other as source, when the item has no source |
| `Aetherytes` | Always Other | The sort, in the game's own words, then where it stands on the map: "Aetheryte (11.9, 11.8)". The whole text, with the flag of the map after it, is a link that puts the flag there and opens the map: see "Place of an aetheryte" below |
| `BozjaFieldNotes` | Not loaded: the notes obtained cannot be read (see below) | — |
| `EurekaLogosActions` | Not loaded: the logos log cannot be read (see below) | — |
| `PhantomJobs` | Not loaded: the job levels can only be read inside the Occult Crescent (see below) | — |
| `VariantDungeonRecords` | Always Dungeon | The variant dungeon and the number of the record in its survey record: "The Sil'dihn Subterrane - No. 03". It is a button, as the Duty Finder button is, that opens the V&C Dungeon Finder: the Duty Finder does not list the variant dungeons (see "Duty Finder button" below) |
| `AlliedSocieties` | Always Quest | Every quest on the way to the highest rank (`QuestSteps`), in place of the text of the source. The name of the rank reached is in Rank, the rank out of the highest in Progress, the daily quests left today in Allowance, the quest giver in Location, the currency held in Currency and the vendor that takes it in Vendor. `SourceDetail` still holds the name of the rank and, at the highest rank of reputation when a quest still makes the society an ally, the quest to do next ("Bloodsworn - Quest: Hero's Day Off"): the tooltip shows it |
| `Coffers` | Varies per item: the source of the item that is the coffer | Detail of the source, found by `SourceFinder` and `SupplementalSources` for the item of the coffer, as for what an item unlocks. What the coffer holds is in Contents: see "Contents of a coffer" below |
| `CustomDeliveries` | Always Quest | Every quest of the client (`QuestSteps`), in place of the text of the source: the one that opens the deliveries, then the ones a rank opens. The satisfaction rank out of the highest is in Progress, the deliveries left this week in Allowance, the client in Location. `SourceDetail` still holds the quest that opens the deliveries: the tooltip shows it |

The collections marked "Not implemented yet" have a kind and an empty loader only: with no entry, they are not shown anywhere, and the lists of the section above do not name them.

`BozjaFieldNotes`, `EurekaLogosActions` and `PhantomJobs` are in the same case, on purpose: their entries are in the game sheets, but what the character owns cannot be read wherever they stand, and a wrong state is worse than no collection. The field notes obtained and the logos log are in no structure the plugin can read; the levels of the phantom jobs are only in memory inside the Occult Crescent. The comment of each loader (`Kinds/BozjaFieldNotes.cs`, `Kinds/EurekaLogosActions.cs`, `Kinds/PhantomJobs.cs`) says what was looked at. Once loaded, `PhantomJobs` is to put the level of the job in Progress, out of its maximum (`ProgressGoal`).

## Quest that unlocks a duty

`SourceDetail` of a duty is the name of the quest that unlocks it, and `SourceQuestId` that quest (`DutyUnlockQuests` in `Kinds/Duties.cs`). No sheet ties every duty to its quest, so there are two sources:

| Source | Duties | Sure |
|---|---|---|
| `InstanceContentUnlock` of the `Quest` sheet: the duty the quest unlocks | A few, mostly of A Realm Reborn | Yes |
| The script of the quests (`QuestParams`): a quest names the duties it deals with (`INSTANCEDUNGEON...`). A quest that unlocks something (an `...UNLOCK...` instruction) unlocks the duty it names first. One that unlocks nothing and names up to three (the last quest of a story names its dungeon and its trial) leads into each; one that names more, a relic step, is left out. Every quest that unlocks something is kept; else the one of the lowest level, which must be a level the duty can be entered at | Most dungeons, the trials and raids a quest leads into | A guess: right for the duties of the story, it can name a quest that only sends into the duty |
| `DutyUnlockQuests` in `ManualData.cs`, which comes before both | The duties the sheets give no quest or the wrong one for: the two trials of A Relic Reborn, which the relic quest of each job unlocks, the first savage raid of each tier from Omega on, which the quest that ends the normal tier unlocks, "Memoria Misera (Extreme)" and the chaotic raid | Written by hand |

When several quests unlock one duty, any one of which does (the first guildhest, which the quest of each city unlocks: "Guildhests (Limsa Lominsa)", "(Gridania)", "(Ul'dah)"), the duty keeps them all (`SourceQuestOptions`) and Where lists them, one per line, in a box as tall as the row that scrolls on its own (`DrawSourceQuestsBox`): the ones the character has completed first, then the ones in the journal, so what shows without scrolling says whether the duty is unlocked. Each is a quest name, with its icon, its tooltip and its link to the journal. The quests a character can only complete one of (one per grand company), which are one entry of `Quests`, are one line. The tooltip of the duty and the Where sort keep one of them (`SourceQuest`): the one completed, else the one in the journal, else the first, chosen again each time the state is read (`RefreshOwned`). So are listed the quests of the Aurum Vale and of Dzemael Darkhold, which a quest of the grand company unlocks as well, and the relic quests of the trials of A Relic Reborn.

A duty no quest unlocks, which opens once another duty is cleared, names that duty instead (`UnlockDuty`). `SourceDetail` is the name of that duty, which Where sorts on. It is drawn as a quest is (`DrawDutyDetail`): the icon of its kind, then its name, green once cleared, light blue while it can be entered, red while it is locked. Hovering it opens the tooltip of that duty, and a click on the name opens the Duty Finder on it. The NPC to speak to as well is in Location: see "NPC that unlocks a duty" below.

| Duties | Duty named | Found by |
|---|---|---|
| The extreme trials | The trial it is the harder version of | The place both are fought in (the map file, `TerritoryType.Bg`): the first trial the sheet lists there (`LoadDuties`). "Memoria Misera (Extreme)", whose normal version is not a trial, has none |
| The extreme trials fought in a place of their own (Shinryu, Hades, Sphene), the unreal trial | Its normal trial | `DutyUnlockDuties` in `ManualData.cs` |
| The ultimate raids | The last savage raid of the tier before it | `DutyUnlockDuties` |

A raid past the first of its tier is unlocked by what unlocks the first: it has the quest of the first raid (the turns of the Coils of Bahamut, the savage raids), and its NPC in Location when it has one (the savage raids from Omega on). The first raid of a tier is the one the sheets name (`InstanceContent.ReqInstance`, for the savage raids from the third tier of Alexander on), else the one of `DutyTierFirsts` in `ManualData.cs`.

The guildhests past the first are such a tier as well: they have the quests of the first, any one of which unlocks the guildhests, and each comes with its level. Every duty of the collection has a quest or a duty in Where; a new one neither the sheets nor `ManualData.cs` know has an empty Where. The quest is one of the `Quests` collection when that collection holds it: colored by its state, with its tooltip and its link to the journal. The tooltip of a duty has its level after the badge of its source, then the quest or the duty.

## NPC that unlocks a duty

Past its quest or the duty to clear before it, a duty can be unlocked by speaking to an NPC: the Wandering Minstrel of an expansion for its extreme trials, its ultimate raids and the chaotic raid, the NPC of a raid series for the first savage raid of each of its tiers, the warmachina fanatic for the trials of the Weapons. That NPC is the place of the duty (`Places`), as the NPC of an allied society is: its zone, then its name and its map coordinates, "Wandering Minstrel (11.6, 12.7)", with the closest aetheryte for the teleport button and the flag of the map. It is found in the sheets (`DutyUnlockNpcs` in `Kinds/Duties.cs`): the talk script of the NPC (`CustomTalk`) names the duties it unlocks. It comes before the entrance of the duty, which these duties do not have. The savage raids past the first of a tier have the NPC of the first. The savage raids of Omega are unlocked by an object, the Magitek Terminal of Rhalgr's Reach, which is their place the same way; the sheets do not tie that object to its script, so it is written by hand (`TalkObjects` in `ManualData.cs`).

## States of a duty

A duty has four states, each a step past the one before:

| State | `Loc` string | When | Color |
|---|---|---|---|
| Locked | `DutyLocked` | The character cannot enter it | `Theme.Bad` |
| Unlocked | `DutyUnlocked` | It can be entered (`DutyUnlocked`) and is not cleared | `Theme.Secondary` |
| Cleared | `DutyCleared` | Done once (`Owned`), with loot left to collect | `Theme.Good` |
| Completed | `DutyCompleted` | Cleared, and every entry of its `DutyLoot` is owned (`DutyCompleted` in `MainWindow.cs`). A duty that holds none is completed once cleared | `Theme.Accent` |

The header of the collection counts them, in both views, each count holding the one before: "12/400 completed", "80/400 cleared", "120/400 unlocked", in place of the one "owned / total" badge of the other collections. The bar under the header is one bar with a part in the color of each (`Theme.StackedBar`): completed, then what cleared adds, then what unlocked adds. The badges are its legend. The line of the duties in the sidebar, and the line of each of their sections, has the same bar (`Slice.DutyParts`), without the badges.

The pill of the top bar that narrows the lists to a state (All, Owned, Missing) takes the words of the duties while they are the collection shown (`DutyShow` in `MainWindow.cs`): All, Completed, Cleared (`Owned`, completed or not), Unlocked (can be entered, not cleared), Locked (cannot be entered). The two are set together, as the filter is of every list in the window: Completed and Cleared narrow the other collections to Owned, Unlocked and Locked to Missing; Owned narrows the duties to Cleared, Missing to Locked.

## Duty Finder button

When the entry is a duty (`Duties`), or when its source is a duty (`SourceDuties`, the first one, which is the one Where names), Where starts with the game icon of its `SourceType` (dungeon, trial, raid...) and the `SourceDetail` after it form one button: a click on either opens the Duty Finder of the game on that duty. An entry of `Duties` has no such button in Where: the icon of its row, in the # column, is the button, and Where keeps the quest that unlocks it. `FinderDuty` holds the duty, and is 0, with no button, when the Duty Finder does not list it (neither `IsInDutyFinder` nor `HighEndDuty`). The context menu of the entry has the same action, which the grid view relies on. The tooltip, which cannot be clicked, does not show the button.

The variant dungeons are entered from a window of their own, the V&C Dungeon Finder. An entry whose source is one (`VariantDungeon`: `VariantDungeonRecords`) has the same button, and the same action in its context menu, but a click opens that window (`DutyFinder.OpenVariant`, the "V&C Dungeon Finder" command of the main menu), on the dungeon it showed last: nothing known selects a dungeon in it. The game refuses on its own while the character has not unlocked the window.

## Crafting Log button

When the source is a craft (`SourceType.Crafting` found from the `Recipe` sheet, for any collection whose entry is unlocked by a crafted item), or when the entry is a recipe (`CraftingLog`), Where starts with the framed icon of the class that crafts it (`SourceRecipeJob`, a `ClassJob` row) and the `SourceDetail` after it form one button, drawn as the Duty Finder button is: a click on either opens the crafting log of the game on the recipe (`RecipeLog.Open`, with `SourceRecipe`, the `Recipe` row). For a crafted item the detail is the recipe, named as its result is, then the class and the level of the recipe; when several classes have a recipe for the item, the first of the sheet is the one shown. The context menu of the entry has the same action, which the grid view relies on. The tooltip, which cannot be clicked, shows the text alone.

## Voyages

When the source is a voyage of a submarine or an airship (`SourceType.Voyages`), `SourceLines` holds the kind of voyage and the destinations the item comes back from, by the data set of the voyage drops, the lowest ranks first: for each, the sector, the map it is on (a submarine only: an airship has one map) and the rank the vessel needs (`RankReq` of the sheet). Where draws them on several lines (`DrawSourceLines`) in place of the text of the source, one destination per line: the icon of the vessel (`SourceLines.IconId`: the icon of the item that is its first hull, a submarine or an airship), which stands for the kind of voyage and names it, "Submarine voyage", when hovered; the rank, "Rank 4", the ranks lined up on the right; the map, fainter (`SourceLine.Group`); then the sector, the sectors lined up under each other. What is too long for the column is cut, with "..." at its end.

The cell is a box as tall as the row and as wide as the column (`DrawSourceLinesBox`), as the quests of an allied society are: it scrolls on its own when the lines are more than the row holds, its scroll bar on the right of the column, and fewer lines than the row is tall are centred in it. The tooltip, where nothing can be hovered, writes the kind of voyage after the badge of the source, then every destination on a line of its own, whole.

`SourceDetail` still holds the same as one text, which Where sorts on: "Submarine voyage - Deep-sea Site: The Ivory Shoals (Rank 1), Deep-sea Site 2 (Rank 4)". A voyage none of whose destinations the sheets name has no `SourceLines`: the kind of voyage alone, as plain text.

## Retainer ventures

When the source is a retainer venture (`SourceType.Venture`), `SourceLines` holds the ventures that bring the item back, by the data set of the venture drops, the lowest levels first, and Where draws them as it draws the destinations of a voyage, in the same box: one venture per line. The icon of a venture (that of the item a venture costs), which names the source, "Retainer venture", when hovered; the level the retainer needs, "Lv. 50" (`RetainerLevel` of the `RetainerTask` sheet), the levels lined up on the right; the venture, "Field Exploration XIII"; then, fainter, the class the retainer must be ("Miner", "Botanist", "Fisher", "Disciples of War or Magic") and the share of the ventures that brought the item back, "Miner - 1.9%". The quick exploration asks for no level and no class: its name, then the share alone. The share is what the players who fed the data set saw, not a figure of the game: it is left out when the data set has none.

The tooltip writes "Retainer venture" after the badge of the source, then every venture on a line of its own, whole. `SourceDetail` still holds the same as one text, which Where sorts on: "Retainer venture - Field Exploration XIII (Lv. 50), Highland Exploration XIII (Lv. 50)". A venture the sheets do not name has no line; an item none of whose ventures is named has "Retainer venture" alone, as plain text.

## Treasure maps

When the source is a treasure hunt (`SourceType.TreasureHunt`), `SourceItems` holds the treasure maps it starts from, as items: the map as it is gathered or bought, "Timeworn Dragonskin Map", not the one deciphered from it. Where draws them in place of the text of the source, one per line (`DrawSourceItems`): the icon of the item (the map in its bottle) then its name. Hovering either opens the tooltip of the item, the one the currencies have (see "Prices" below), and a right click on either opens the menu the currencies have, in place of the one of the row: the name to copy and a link to the item in the chat log. A name too long for the column is cut, with "..." at its end. The cell is a box as tall as the row and as wide as the column (`DrawSourceItemsBox`), as the one of a voyage is: it scrolls on its own when the maps are more than the row holds, and fewer lines than the row is tall are centred in it. The lines have a little room between them (`LineGap`, 3 px), so the icons do not touch: so do the lines of every cell that lists things one under the other, the destinations of a voyage, the retainer ventures and the quests of an allied society or of a custom deliveries client. A row of a collection with a Location column is two lines and that room high, so two lines fit without a scroll bar.

The Triple Triad card packs a card is found in are drawn the same way: the source is a Coffer (`SourceType.Coffer`), `SourceItems` holds every pack, "Bronze Triad Card", and Where draws them one per line in place of the text, with the tooltip of the item. That tooltip ends with the cards of the pack (`Contents` of the `SourceItem`), as the tooltip of a duty lists its loot: how many are owned out of how many, then each card with its icon and whether it is owned.

There are two cases:

| Source | Location (`Places`) | Maps |
|---|---|---|
| A treasure dungeon (a duty of the treasure hunt content type, by the data set of the duty drops) | The dungeon, "The Aquapolis", as a place without an aetheryte: plain text. An entry found in several dungeons has each, up to three | The maps that open a portal to it, by `TreasureDungeonMaps` in `SupplementalSources.cs`: the one that is gathered, then the one that always opens the portal, when there is one. For several dungeons, the maps of each, once each |
| The treasure of a map itself (the data set lists the item as loot of an item that is a map of the `TreasureHuntRank` sheet) | Nothing | Every map whose treasure holds the item |

`SourceDetail` is empty in both cases: Where sorts on the names of the maps. The sheets do not tie a map to its dungeon: a dungeon `TreasureDungeonMaps` does not know keeps its name in Where, as any duty, with nothing in Location. The second case used to be an Other source, "Loot: Timeworn Wyvernskin Map": it is now a treasure hunt, as the first is. The tooltip of the entry has the dungeons after the badge of the source, then the maps, each on a line of its own.

## Contents of a coffer

`Coffers` holds the items that give one of several others at random when opened: the Triple Triad card packs, then the materiel containers and the venture coffer. They are the items the data set lists the contents of with their odds (`ItemSupplement`, its `CardPacks` and `Coffer` kinds), loaded by `LoadCoffers` in `TrouvailleXIV/Collectables/Kinds/Coffers.cs`. The item of the coffer is its `ItemId`: its sources, its patch and whether it is tradeable are those of the item.

`Contents` holds every item of the coffer, collectable or not, the likeliest first (`CofferItem`): the item, how often the coffer gives it out of 100 as the data set counted it, and the entry of a collection the item unlocks, if any. The odds of a coffer do not always add up to 100: they are shown as the data set has them. `DutyLoot` holds those entries, each once: Collectables counts them as it does for a duty, the tooltip of the coffer lists them, and the coffer is completed (`Owned`) once all of them are owned. A coffer that holds none is completed from the start.

Contents draws them one per line (`DrawContentsBox`): the odds, "12.5 %", right-aligned in a column of their own and empty when unknown, the icon of the item, its name, then a check or a cross for an item that unlocks an entry, by whether that entry is owned. The name of a plain item is fainter, and a name too long for the column is cut. Hovering the icon or the name opens the tooltip of the entry, or of the item (`ItemTooltip`) when it unlocks none; a right click opens the menu the currencies have, in place of the one of the row. The cell is a box as tall as the row and as wide as the column, which scrolls on its own. A row of `Coffers` is five lines high (`ContentsLines`), whatever its other columns hold, so five items show at once.

## Entrance of a duty

`Places` holds where a duty is entered from in the world, for an entry that is a duty (`Duties`) and for an entry whose source is one (`SourceDuties`: a drop, a blue magic spell, a portrait element), unless the entry already has a place (a treasure dungeon). The Duty Finder enters a duty from anywhere: the place is where the duty stands in the world, the one its map marker shows. Where keeps the name of the duty and its Duty Finder button. `DutyLocator` (`Collectables/DutyLocator.cs`) finds it, and the catalog sets it once every source is known:

| Duty | Place | Found by |
|---|---|---|
| A dungeon, an alliance raid | The zone its entrance is in, then the map coordinates of the entrance, "(28.3, 21.5)", with the closest aetheryte for the teleport button. It can be shown on the map | The marker of a dungeon or of a raid (the icons of those two `MapSymbol`) on a map of another zone, whose name (`PlaceNameSubtext`) is the name of the place the duty takes place in, or of the duty itself. The normal and the hard version share an entrance |
| A deep dungeon | The zone, then the NPC that leads into it and its coordinates, as for a shop | The NPC (`ENpcBase.ENpcData`) that runs the entrance script of the deep dungeon, the `CustomTalk` named "CtsDdd2Entrance": the number is the `DeepDungeon` row. Its position comes from the `Level` sheet |

An entry found in a deep dungeon by the data set of the item sources (a kind of source, not a duty: "Palace of the Dead: Gold-trimmed Sack") has the same place as the deep dungeon, and Where still names the deep dungeon. An entry several duties of one type give has the entrance of each, once each, up to three.

A duty no marker names has no place: nearly every trial and raid, which have no entrance in the world, and a few dungeons whose marker has another name (Sohm Al, the Sirensong Sea). The name is compared in the language of the game, so a dungeon can have a place in one language and none in another.

## Places of the hunting log

The log of the game names, for a monster, up to three places: a zone, then a place in it, "Bentbranch". `Places` holds each, with where the monster stands there after the name of the place, "Bentbranch (23.4, 18.2)", as a `Spot`: the line puts the flag of the map there, and the aetheryte is the closest to that point. The coordinates come from the data set of the monster spawns: of the spawns of the monster in the zone, the one closest to the marker the map has of the place, the first one when the map has no marker of it. A monster the data set has no spawn of in the zone (most monsters of a dungeon, a few of the field) keeps the name of the place alone, as plain text. The log does not give the level of a monster, and neither does the data set.

## Places of the fishing log

Every entry of `FishingLog` has one place in `Places`: its zone, then the map coordinates of the fishing hole or of the spearfishing ground, "(25.4, 11.2)", with the closest aetheryte for the teleport button, and it can be shown on the map. The name of the hole is the name of the entry, so nothing comes before the coordinates. The `FishingSpot` and `SpearfishingNotebook` sheets give the centre of the place in pixels of the map picture, as a map marker is placed (`FishingPlace` in `Kinds/FishingLog.cs`): a hole is an area, a shore or a river bank, and the coordinates are those of its middle. The zone is the one the log of the game files the hole under: the sea for a hole of ocean fishing, not the ship. A place the sheets leave at the corner of the map (the holes of ocean fishing, which are on no map) has its zone alone.

## Places of the fish guide

`Places` holds every fishing hole a fish of `FishGuide` is caught in, each placed as an entry of `FishingLog` is, with the name of the hole before the coordinates: the zone, then "Zephyr Drift (25.4, 11.2)", with the closest aetheryte. They are the holes whose row lists the fish (`Item` of `FishingSpot`), in the order of the log, after the one the guide gives for the fish (`FishingSpot` of `FishParameter`), which comes first; for a speared fish, the grounds whose gathering point lists it (`GatheringPointBase` of `SpearfishingNotebook`), after the one the guide gives. There is no limit of three here: a common fish has every one of its holes, in the box that scrolls. A hole without a territory or without a name is left out. A hole of ocean fishing has its sea, then its name alone.

## Progress of the fishing log

An entry of `FishingLog` is owned once the log of the game has recorded the place, at the first catch there: the column keeps the Owned header, not Completed. Its Progress is apart: how many of the fish of the place the character has caught, out of how many it has, "3/7". The fish are those the sheets list for the place (`Item` of `FishingSpot`, the `GatheringPointBase` of `SpearfishingNotebook`) that the fish guide lists too (`IsInLog` of `FishParameter`, `IsVisible` of `SpearfishingItem`): what a place gives that is not a fish of the guide (a map, a spoil of ocean fishing) is not counted. Caught is what the fish guide records (`FishGuideState`, as `FishGuide` reads it), which is per fish, not per place: a fish caught in another place counts here as well. A place can so be complete without being owned, and owned long before it is complete. A place none of whose fish the guide lists has no progress: an empty cell.

## Places of a shop

What the quartermaster of a grand company sells for seals (`GCScripShopItem`) is a Purchase source per company, as an item sold for several currencies is: its price in the seals of that company, and in `Places` the NPC that keeps the shop of the company (`GCShop`), found by `ShopLocator` as for any shop.

A Triple Triad card pack a weekly tournament of the Gold Saucer gives (`TournamentCardPacks` in `ManualData.cs`) has a Gold Saucer source: Where names the tournament, "Weekly tournament: The Spinner's Pull", or "Weekly tournament" alone for the pack every tournament gives, and `Places` holds the tournament recordkeeper of the Gold Saucer (`TournamentRecordkeeper`).

An entry a shop gives for an achievement at no cost (`AchievementUnlock` of a `SpecialShop` entry without a cost: the "Achievement Rewards" of a vendor) is an Achievement source: Where names the achievement, "A Beast in the Hand V", and `Places` holds the NPC that hands the reward over, as for any shop. An entry sold for a price once an achievement is earned stays a shop, with its price.

When the source is a shop, `Places` holds where the NPCs that keep it stand, found by `ShopLocator`: up to three, each the zone, then the NPC and its map coordinates, with the closest aetheryte for the teleport button, or the one the zone is reached from when its map has none (Tuliyollal for the Occult Crescent). A shop neither the sheets nor the data set tie to an NPC is kept by the NPC written by hand for its currency (`CurrencyKeepers` in `ManualData.cs`): what is paid in cowries or in vegetal vouchers is at the horrendous hoarder of the Unnamed Island, which the sheets reach from Moraby Drydocks. It is empty when no NPC of the shop has a known position (most seasonal vendors, a few NPCs the data does not place). An item sold in several shops for the same currency shows the first one whose place is known; a shop that takes another currency is another row (see "Several sources").

## Places of a field operation

When the source is a coffer of a field operation, `Places` holds its zone, with the aetheryte the zone is reached from and nothing under it: "Eureka Anemos", "Zadnor", "South Horn". That covers the coffers of Eureka and of the Occult Crescent (the data set of the field operation coffers), and the lockboxes and relics the data set files under a zone as a kind of source (Anemos, Pagos, Pyros, Hydatos, Bozja, Oizys, Auxesia). The zone is not named again in Where, which keeps what the item comes from alone: "Anemos Lockbox", "Gold coffer", "Treasure (Bronze coffer)". The data set files the lockboxes of Zadnor under Bozja: the item that is the lockbox (`ZadnorLockbox` in `SupplementalSources.cs`) tells them apart. The zones are named by their `TerritoryType` row in `ManualData.cs`.

What the container of the Island Sanctuary holds (the data set lists it as a coffer, under no zone: `SanctuaryContainer`) follows the same rule: `Places` holds the Unnamed Island, with the aetheryte of Moraby Drydocks it is reached from, and Where the container alone, "Sanctuary Materiel Container". Its source is Island Sanctuary, as the source of what is paid in cowries or in vegetal vouchers is (`CurrencySources`).

## Places of a FATE

When the source is a FATE (`SourceType.Fate`, by the data set of the FATE rewards), `Places` holds where it takes place: its zone, then its map coordinates, "(25.4, 11.2)", with the closest aetheryte for the teleport button, and it can be shown on the map. The name of the FATE stays in Where. The sheets do not place a FATE: its row names an object of the layout of a zone (`Fate.Location`), without the zone. `LocateFates` (`Collectables/FateLocator.cs`) looks for that object in the event layout file of every zone (`planevent.lgb`, next to the layout the `TerritoryType` sheet names), for the FATEs that give an entry only, and stops once each is found. The coordinates are those of the centre of the area of the FATE. A FATE of Eureka has the aetheryte of Kugane, and one of the Bozjan southern front or of Zadnor that of the Doman Enclave, where those zones are entered from: the sheets do not say so, it is written by hand (`WaysIntoKinds` of `AetheryteFinder`). One of the Occult Crescent has Tuliyollal, by the sheets. A FATE no layout holds has no place. An entry several FATEs give has a row for each, up to three (see "Several sources").

## Places of an aether current

Every entry of `AetherCurrents` has one place in `Places`. For a current of the field: its zone, then its map coordinates, which the `Level` sheet gives for the event object of the current. For a current a quest gives: the zone the quest starts in, which is not always the zone of the current, then the NPC that gives the quest and its coordinates. Both come with the closest aetheryte for the teleport button and can be shown on the map. A current or a quest the sheets do not place has the zone of the current alone.

## Places of a quest

`Places` holds where the NPC that gives the quest stands (the `IssuerLocation` of the `Quest` sheet), as for a shop: the zone, then the NPC and its map coordinates, with the closest aetheryte for the teleport button. The quests a character can only complete one of (one per starting class or city, per grand company, per choice) are a single entry, with the NPC of each, up to three. It is empty for the few quests whose NPC is not on a map.

## Quests of an allied society

`QuestSteps` holds, for each rank a quest leads to, the quests to complete to reach it, as the entries the `Quests` collection has of them. They are the quests of the `Quest` sheet filed under the society (`BeastTribe`) that are done once: a quest asks for a rank (`BeastReputationRank`) and leads to the next, so the quest that meets the society leads to rank 1. From Heavensward on, the reputation alone takes a society from rank 1 to 3, which have no quest. The quests the societies of an expansion share, the ones left once the reputation is at its highest, lead to the last step. The ranks the first four societies of A Realm Reborn gain past Trusted have no quest here: their quests are not filed under a society.

The cell of Where is a box as tall as the row and as wide as the column, which stretches: the scroll bars line up on the right of the column, and a name too long for the box is cut (see "Quest names"). It scrolls on its own (`DrawQuestSteps`), with one quest per line: the number of the rank the quest leads to, before the first quest of that rank only, the icon of the quest, then its name, colored and clickable as any quest name is (see "Quest names"). The box opens scrolled to the first quest left to do. Hovering a number names the rank; hovering the icon or the name opens the tooltip of the quest.

## Quests of a custom deliveries client

`QuestSteps` holds the quests of the `Quest` sheet filed under the client (`SatisfactionNpc`), drawn as the quests of an allied society are. The quest that opens the deliveries leads to rank 1; a quest that asks for a rank (`SatisfactionLevel`) leads to the next. The quests that ask for the highest rank, which come once it is reached, are listed with it. Not every client has quests past the first: Zhloe Aliapoh has that one alone. The ranks of a client have no name: hovering a number gives "Rank 5" alone.

## Allowances of the allied societies and of the custom deliveries

The game limits both, all entries together: 12 daily quests of the allied societies a day, 12 custom deliveries a week. What is left is a badge in the header of the collection, in both views, while a character is logged in: "9/12 quests left today" (`AlliedSocietyState.DailyQuestsLeft`), "8/12 deliveries left this week" (`CustomDeliveryState.WeeklyDeliveriesLeft`). It is not a column: it is the same for every row.

Each entry also has an allowance of its own, in the Allowance column, which is not cut down to what is left of the 12, which the badge gives. A client of the custom deliveries takes 6 deliveries a week (`DeliveriesPerWeek` of `SatisfactionNpc`). An allied society gives 3 daily quests a day (`AlliedSocietyState.DailyQuestsPerSociety`). The game client keeps no count per society: the quests left are 3 less the daily quests of that society the character has accepted since the reset (`DailyQuests` of the `QuestManager`, each filed under its society by the `Quest` sheet).

## Patch of an allied society and of a custom deliveries client

Neither the game sheets nor the data set date a society, a client or a quest: a quest only knows its expansion. The patch is the one of an item that came with the entry, by the data set of the item patches: the currency of the society (`CurrencyItem`), the first thing the client asks for (`SatisfactionSupply`). A table in the loader corrects the entries the data set dates wrong (`SocietyPatches` in `Kinds/AlliedSocieties.cs`, `ClientPatches` in `Kinds/CustomDeliveries.cs`): the currencies of the societies older than 4.1 only became items then, and the data set files what came in 6.15 under 6.28. A new society or client gets its patch without a change; one the data set does not know shows its expansion, "7.x".

## Place of an aetheryte

An entry of `Aetherytes` has one place: its zone, with the aetheryte to teleport to, which is itself, or for an aethernet shard the aetheryte of its city. The teleport button is there only while the character is attuned to that aetheryte (`AttunedPlace` in `Kinds/Aetherytes.cs`): the Teleporter plugin silently ignores a request for an aetheryte the Teleport window does not list. The entries are numbered, and so sorted by default, in the order of the Teleport window, each city followed by its shards.

Where the aetheryte or the shard itself stands is not in Location but in Where, after its sort (`SourceSpot`, written as `SourceSpotLabel`): its sort and its coordinates, then the red flag of the map, all one link (`PlaceBlock.DrawSpot`) that puts the flag of the map there and opens the map, as the second line of a place block does. The tooltip shows the same text, plain. The sheets give an aetheryte no position in the world: the coordinates are those of its marker on the map (`AetheryteSpot` in `Kinds/Aetherytes.cs`), on the map of its row, else of its zone, else on any map of its zone (Ul'dah and the Crystarium have shards on a second map). They can be a tenth off those of the crystal itself. Where still sorts on the sort alone.

## Prices

A shop source keeps its price apart from `SourceDetail`, in `Price`: the amount, then the currency. The shop is not named next to its price: its name is the line of a menu, "Items", "Purchase Items", and the NPC that keeps it is in Location. It is only named, in `SourceDetail`, when the price is not known (a currency number `SourceFinder` does not know, an item a gil shop gives for nothing). The "Currencies" setting (`CurrencyDisplay`) chooses how the currency is shown:

| Setting | Cell |
|---|---|
| Icon | "30,000" then the icon of the currency, which shows the tooltip of the item when hovered |
| Name | "30,000 MGP", as text only |
| Both (default) | "30,000", the icon, then the name |

Hovering a currency, its icon or its name after the icon, in a price or in the Currency column, opens the tooltip of the item (`ItemTooltip` in `MainWindow.cs`): laid out as the one of the game: its icon and its name; its category, with on the right how many the character holds out of a stack ("836/999 (Total: 836)"); under a line, what the game says of it, whether it is unique or untradable, and what a vendor gives for it ("Sells for 1 gil", or "Unsellable"). The words are the game's own, from the Addon sheet, filled in by the string evaluator of Dalamud. It is made after the tooltip of the game, which cannot be used itself: the game draws its own windows under those of the plugins. Every currency is an item (`Price.ItemId`), gil included; one that is not would show its name alone. With the Name setting the price is one text, with nothing to hover.

A currency without an icon is written as its name. In the tooltip of an item, which cannot be hovered, Icon is shown as Both. A special shop cost below `FirstRealCostItem` is not an item but a currency number: `SourceFinder` turns it into its item for tomestone shops (the `TomestonesItem` sheet) and for the shops of `NumberedCurrencies` (poetics and scrips). A number it does not know has no `Price`: its amount alone stays in `SourceDetail`. The online store price, in USD, is plain text as well.

## Quest names

The name of a quest, wherever the table shows one (Name for `Quests`, the quest Where names for the others: `SourceQuest`, the quests of an allied society or of a custom deliveries client), is drawn by `QuestName`: green (`Theme.QuestCompleted`) once the character has completed the quest, light blue (`Theme.QuestInProgress`) while it is in the journal of the character, accepted and not completed yet (`QuestJournal.Accepted`, on the `QuestIds` of the entry), red (`Theme.QuestNotStarted`) when it is not started. The state badge of the tooltip of the quest is in the words of a quest and in the same colors (`QuestStateBadge`): "Completed", "In progress" or "Not started", in place of "Owned" and "Not owned". Under the mouse it is underlined, and a click opens the journal of the game on the quest (`QuestJournal.Open`, on the variant the character has accepted, else on the `QuestId` of the entry). The journal only holds the quests the character has accepted or completed. In a cell, a name too long for the room left is cut, with "..." at its end (`Truncated`); the tooltip of the quest has it whole. The tooltip, which cannot be clicked, keeps the colors alone.

The context menu of a row with a quest, its own or the one its source names, has "Open in the journal" and "Link the quest in chat", which writes a link to the quest in the chat log, where only the player sees it. The grid view relies on them.

A right click on a quest a row shows, its icon or its name (the quest Where names, a quest of an allied society or of a custom deliveries client), opens the context menu of that quest in place of the one of the row (`QuestContextMenuOnRightClick`): the menu the quest has as an entry of `Quests`, with its name to copy, the journal and the link in the chat.

## Place blocks

A place is drawn by one component, `PlaceBlock` (`TrouvailleXIV/UI/PlaceBlock.cs`), wherever a window shows one: the cells of Location and Vendor (`PlaceBlock.DrawCell`) and the tooltip (`PlaceBlock.Draw`).

A cell with one place draws it as it is, centred in the row. A cell with several (up to three: the places of a monster of `HuntingLog`, the NPCs of a shop, the NPCs of a quest only one of which can be completed; every fishing hole of a fish of `FishGuide`) puts them one under the other in a box as tall as the row that scrolls on its own: the first place is the one on show, the others are a turn of the wheel away, and the scroll stops on a place, never between two. The box is as wide as the cell, at least its widest place plus the scroll bar: the scroll bar is on the right edge of the cell, and the scroll bars of a column line up. That is the rule for any box that scrolls in a cell (the quests of an allied society in Where follow it too): its scroll bar is always on the right of the cell. The tooltip still shows them all. It is the aetheryte symbol of the map, then the zone with the second line of the place under it.

In a cell, the block is two links. The symbol and the name of the zone are one: a click on either teleports to the aetheryte of the place, through the Teleporter plugin, and the mouse over either brightens the symbol and underlines the zone. A place without an aetheryte has no symbol, and its zone is plain text. The second line is the other: when the place has a `Spot` (an NPC, an aether current), the red flag of the map follows its coordinates, a click on the line or on the flag puts the flag of the map there and opens the map, and the mouse over either underlines the line and brightens the flag. A second line without a `Spot` (the place in the zone of a monster of `HuntingLog` the data set does not place) is plain text. Hovering a link says what it does.

The tooltip, which cannot be clicked, draws the same block as plain text, with the symbol before every place.

The context menu of an entry has the same actions, after a separator (`PlaceMenuItems`): "Teleport to" each aetheryte its places and its vendors are reached from, once each, then "Show on map" for each spot (an NPC, an aether current, the aetheryte itself). An aetheryte the character is not attuned to has no teleport, in the menu as in the cell. The grid view, which has no cells, relies on the menu.

A right click on a currency, in a price or in the Currency column, opens the menu of the currency in place of the one of the row (`DrawCurrencyContextMenu`): its name to copy and a link to the item in the chat log, where only the player sees it.

## Other views

The grid view (`DrawIcons`) has no columns: it shows icons only, one per entry whatever its sources. The tooltip of an entry lists every one of them.
