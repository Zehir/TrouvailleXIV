# Table columns

The columns of the table view of a collection, drawn by `DrawTable` in `TrouvailleXIV/Windows/MainWindow.cs`. There is one table per collection: a column is either shown for every collection, or listed here with the collections that have it or lack it.

Collections are named by their `CollectionKind`. Headers are the `Loc.Column*` strings, given here in English.

## Columns, in display order

| # | Header | `Loc` string | Shown for | Cell | Sort (`SortKey`) | Width |
|---|---|---|---|---|---|---|
| 1 | # | — | all | Icon, dimmed when not owned. Hovering it opens the tooltip. | `Id` (the internal number of the entry; for `BlueMagic`, the number of the spell in the spellbook; for `Quests`, the rank of the quest in the journal), the default sort | fixed (icon size), not resizable |
| 2 | Name | `ColumnName` | all | `Name`, then an hourglass when `TimeLimited` ("time limited" in its tooltip) | `Name` | fixed, 240 px |
| 3 | Progress | `Progress` | collections with an entry earned little by little (see below) | How far the character is, out of `ProgressGoal`: a bar with "2/3" written on it. Kills for `HuntingLog`, ranks for `AlliedSocieties` and `CustomDeliveries` | `Progress` (the share done) | fixed, auto |
| 4 | Owned, Completed for the collections with a Progress column, State for `Duties` | `Owned`, `Completed`, `ColumnDutyState` for `Duties` | all | A check when `Owned`. For `Duties`, a badge: completed, unlocked or locked | `Owned` (owned first, then for duties unlocked before locked) | fixed, auto |
| 5 | Collectables | `ColumnDutyLoot` | **only** `Duties` | "owned / total" of `DutyLoot`, empty when the duty holds none | `DutyLoot` (the total) | fixed, auto |
| 6 | Type | `ColumnCardType` | **only** `TripleTriadCards` | `CardType` | `CardType` | fixed, auto |
| 7 | Rarity | `ColumnRarity` | **only** `TripleTriadCards` | `CardStars` | `CardStars` | fixed, auto |
| 8 | Entry | `ColumnLogEntry` | **only** `HuntingLog` | `LogEntry`: "Gladiator 01" | `LogEntry` (by id) | fixed, auto |
| 9 | Patch | `ColumnPatch` | collections with a known patch, **except** `HuntingLog` (see below) | `Patch` as "6.4"; "3.x" when only the expansion is known (`ExpansionWithoutPatch`: a mount given by a quest, without an item); empty when unknown | `Patch`, or the expansion when there is no patch: "3.x" sorts with 3.0 | fixed, auto |
| 10 | Source | `ColumnSource` | all | The game icon of the `SourceType` alone (`Theme.SourceIcon`), as big as the icon of the entry. Its name is in its tooltip | `Source` (the name of the source) | fixed, auto |
| 11 | Tradeable | `ColumnTradeable` | collections with a tradeable entry (see below) | A check when `Tradeable` | `Tradeable` | fixed, auto |
| 12 | Currency | `ColumnCurrency` | collections with an entry that earns a currency of its own (see below): `AlliedSocieties` | How much of `Currency` the character holds: the amount, then the currency as its icon, its name or both, by the Currencies setting | `Currency` (`CurrencyHeld`, the amount) | fixed, auto |
| 13 | Location | `ColumnLocation` | collections with an entry that has places (see below) | Every place of `Places`, side by side: teleport button (the aetheryte symbol, when the place has an aetheryte), then the zone with, on a second line, the place in the zone (`HuntingLog`), the NPC and its coordinates (shops, the quest giver of an allied society, the client of custom deliveries, the NPC that gives a quest) or the coordinates of the current (`AetherCurrents`); the zone alone for `BlueMagic` and `Aetherytes` | `Location` (first place: zone, then second line) | stretch for `HuntingLog`, fixed, auto for the others |
| 14 | Vendor | `ColumnVendor` | collections with an entry that has vendors (see below), **except** `HuntingLog`: `AlliedSocieties` | Every place of `Vendors`, drawn as the places of Location are: teleport button, the zone, then the NPC and its coordinates | `Vendor` (first vendor: zone, then second line) | fixed, auto |
| 15 | Where | `ColumnWhere` | all **except** `HuntingLog`, whose place is its last column | When the entry has a duty the Duty Finder lists (`FinderDuty`: see below), a button that opens the Duty Finder on it. Then `SourceDetail`, then the `Price` when the source is a shop (see below). Never the places: they are in Location. When the detail names a quest the `Quests` collection holds (`SourceQuest`), the icon of the kind of quest is drawn right before its name (the game's marker of a completed quest instead, the quest marker with a green check, once the quest is completed), and hovering either opens the tooltip of that quest: the icon of its kind, whether it is completed, what the journal says of it and where its NPC stands | `Where` (`SourceText`: the detail and the price as text) | stretch |

Only the last column stretches, Location for `HuntingLog` and Where for the others: see the comment in `DrawTable` before moving it.

## Columns left out when they would be empty

Patch, Tradeable, Progress and Location are not tied to a list of collections. The catalog works out, once loaded, which collections have at least one entry with a known patch (`KindsWithPatch`), one tradeable entry (`KindsWithTradeable`), one entry with a `Progress` (`KindsWithProgress`) or one entry with places (`KindsWithPlaces`), and `DrawTable` shows the column for those only. The filters do not change this: the column stays when the rows on screen happen to be empty.

With the current data, that leaves out:

| Column | Not shown for | Why |
|---|---|---|
| Patch | `FishingLog`, `TripleTriadNpcs`, `Duties`, `BeastmasterBestiary`, `VariantDungeonRecords`, `AetherCurrents`, `IslandSanctuary`, `Aetherytes`, `AlliedSocieties`, `CustomDeliveries`, `Quests` | Nothing sets `Patch`. At best they know their expansion (`ExpansionWithoutPatch`). |
| Patch | `HuntingLog` | The one hard-coded exception: it sets `Patch`, but only to 2.0 or 2.4, not worth a column. |
| Location | `TripleTriadNpcs`, `SightseeingLog`, `CraftingLog`, `GatheringLog`, `FishingLog`, `FishGuide`, `BeastmasterBestiary`, `Duties`, `VariantDungeonRecords`, `IslandSanctuary` | Nothing sets `Places`: no entry has an unlocking item a shop could sell, and their own place, when they have one, is text in Where. |
| Tradeable | `CraftingLog`, `GatheringLog`, `FishingLog`, `FishGuide`, `SightseeingLog`, `TripleTriadNpcs`, `Duties`, `HuntingLog`, `BeastmasterBestiary`, `BlueMagic`, `VariantDungeonRecords`, `AetherCurrents`, `IslandSanctuary`, `Aetherytes`, `AlliedSocieties`, `CustomDeliveries`, `Quests` | No unlocking item (`ItemId` is 0), so `Tradeable` stays false. |
| Tradeable | `MasterRecipeBooks`, `FolkloreBooks` | Every book is an item that cannot be traded. |
| Progress | all **except** `HuntingLog`, `AlliedSocieties`, `CustomDeliveries` | Nothing sets `Progress`: their entries are simply owned or not. |
| Currency, Vendor | all **except** `AlliedSocieties` | Nothing sets `Currency` or `Vendors`: only an allied society has a currency of its own, and a vendor that takes it. |

A collection that starts setting `Patch`, `Tradeable`, `Progress` (with its `ProgressGoal`) or `Places` gets the column without a change to the table: update the lists above. An entry with a `Progress` is owned once it reaches its `ProgressGoal`: its `IsUnlocked` says so. Only `HuntingLog` trades Where for its Location: the other collections with a Progress column keep Where as their last column. The rows of a collection with a Location column are two lines of text high.

## What the shared columns hold per collection

Source is shown everywhere and Where everywhere but for `HuntingLog`, with a content that depends on the collection.

| Collection | Source | Where |
|---|---|---|
| `Mounts`, `Minions`, `TripleTriadCards`, `Emotes`, `Hairstyles`, `OrchestrionRolls`, `FashionAccessories`, `Glasses`, `Bardings` | Varies per item | Detail of the source, found by `SourceFinder` and `SupplementalSources`. For a shop: its name, then the price |
| `FramerKits` | For a framer's kit, varies per item as above. For a portrait or plate element that comes without a kit, read from its `BannerCondition`: Quest, the type of the duty (Raid for an ultimate), Other when the game only gives a hint, Unknown when it gives nothing | For a framer's kit, as above. For an element, what it is, as the portrait and plate editors name it ("Portrait: Frame", "Plate: Backing"...: the `Loc` strings of `Loc.FramerKits.cs`), then after " - " the quest, the duty or the hint |
| `Duties` | Dungeon, trial, raid... from the content type | Content type and required level |
| `TripleTriadNpcs` | Always Gold Saucer | Where the opponent stands |
| `CraftingLog` | Always Crafting | Class and recipe level: "Carpenter - Lv.  50" |
| `GatheringLog` | Always Other | Gathering details joined by " - " |
| `FishingLog` | Always Other | Zone and gathering level |
| `FishGuide` | Always Other | How and where the fish is caught |
| `SightseeingLog` | Always Other | Zone and emote |
| `HuntingLog` | Always Monsters | No Where column: the kill progress is in Progress, its places (up to three) in Location |
| `BeastmasterBestiary` | Unknown | Nothing |
| `BlueMagic` | Dungeon, trial or raid for a spell learned in a duty, Monsters for one learned in a zone, Other for the others | The duty, with its Duty Finder button. Nothing for a spell learned in a zone: the zone is in Location, with the aetheryte to reach it. Else what the spellbook says: "Learned via Whalaqee Totem", "Learned First" |
| `AetherCurrents` | Quest for the currents a quest gives, Other for those of the field | The name of the quest; "In the field" for the others. The place is in Location: see below |
| `Quests` | Always Quest. The quests of a seasonal event are `TimeLimited` | Where the journal files the quest, then who can take it: the category, the genre unless the category already names it, the class unless every job can take it or the genre already names it, and the level. "Amalj'aa Quests - Daily Quests - Lv. 41". The NPC that gives it is in Location: see below |
| `MasterRecipeBooks` | Varies per item: the source of the item that is the book, a shop for every book so far | Detail of the source, found by `SourceFinder`: the shop, then the price. The class the book is for, with Other as source, when the item has no source |
| `FolkloreBooks` | Varies per item: the source of the item that is the tome, a shop for every tome so far | Detail of the source, found by `SourceFinder`: the shop, then the price. The class the tome is for, with Other as source, when the item has no source |
| `Aetherytes` | Always Other | The sort, in the game's own words: "Aetheryte" or "Aethernet Shard" |
| `BozjaFieldNotes` | Not loaded: the notes obtained cannot be read (see below) | — |
| `EurekaLogosActions` | Not loaded: the logos log cannot be read (see below) | — |
| `PhantomJobs` | Not loaded: the job levels can only be read inside the Occult Crescent (see below) | — |
| `VariantDungeonRecords` | Always Dungeon | The variant dungeon and the number of the record in its survey record: "The Sil'dihn Subterrane - No. 03". No Duty Finder button: the Duty Finder does not list the variant dungeons |
| `AlliedSocieties` | Always Quest | The name of the rank reached, empty before the society is met. At the highest rank of reputation, when a quest still makes the society an ally, then the quest to do next: "Bloodsworn - Quest: Hero's Day Off". The rank out of the highest is in Progress, the quest giver in Location, the currency held in Currency and the vendor that takes it in Vendor |
| `CustomDeliveries` | Always Quest | The quest that opens the deliveries. The satisfaction rank out of the highest is in Progress, the client in Location |
| `IslandSanctuary` | Always Other | Kind of thing, then the permit that unlocks it: "Landmark - Water Otter Fountain Permit". Only the landmarks a permit unlocks are loaded |

The collections marked "Not implemented yet" have a kind and an empty loader only: with no entry, they are not shown anywhere, and the lists of the section above do not name them.

`BozjaFieldNotes`, `EurekaLogosActions` and `PhantomJobs` are in the same case, on purpose: their entries are in the game sheets, but what the character owns cannot be read wherever they stand, and a wrong state is worse than no collection. The field notes obtained and the logos log are in no structure the plugin can read; the levels of the phantom jobs are only in memory inside the Occult Crescent. The comment of each loader (`Kinds/BozjaFieldNotes.cs`, `Kinds/EurekaLogosActions.cs`, `Kinds/PhantomJobs.cs`) says what was looked at. Once loaded, `PhantomJobs` is to put the level of the job in Progress, out of its maximum (`ProgressGoal`).

## Duty Finder button

When the entry is a duty (`Duties`), or when its source is a duty (`SourceDuties`, the first one, which is the one Where names), Where starts with the game icon of its `SourceType` (dungeon, trial, raid...) and the `SourceDetail` after it form one button: a click on either opens the Duty Finder of the game on that duty. `FinderDuty` holds the duty, and is 0, with no button, when the Duty Finder does not list it (neither `IsInDutyFinder` nor `HighEndDuty`). The context menu of the entry has the same action, which the grid view relies on. The tooltip, which cannot be clicked, does not show the button.

## Places of a shop

When the source is a shop, `Places` holds where the NPCs that keep it stand, found by `ShopLocator`: up to three, each the zone, then the NPC and its map coordinates, with the closest aetheryte for the teleport button, or the one the zone is reached from when its map has none (Tuliyollal for the Occult Crescent). It is empty when no NPC of the shop has a known position (most seasonal vendors, a few NPCs the data does not place). An item sold in several shops shows the first one whose place is known.

## Places of an aether current

Every entry of `AetherCurrents` has one place in `Places`. For a current of the field: its zone, then its map coordinates, which the `Level` sheet gives for the event object of the current. For a current a quest gives: the zone the quest starts in, which is not always the zone of the current, then the NPC that gives the quest and its coordinates. Both come with the closest aetheryte for the teleport button and can be shown on the map. A current or a quest the sheets do not place has the zone of the current alone.

## Places of a quest

`Places` holds where the NPC that gives the quest stands (the `IssuerLocation` of the `Quest` sheet), as for a shop: the zone, then the NPC and its map coordinates, with the closest aetheryte for the teleport button. The quests a character can only complete one of (one per starting class or city, per grand company, per choice) are a single entry, with the NPC of each, up to three. It is empty for the few quests whose NPC is not on a map.

## Place of an aetheryte

An entry of `Aetherytes` has one place: its zone, with the aetheryte to teleport to, which is itself, or for an aethernet shard the aetheryte of its city. The teleport button is there only while the character is attuned to that aetheryte (`AttunedPlace` in `Kinds/Aetherytes.cs`): the Teleporter plugin silently ignores a request for an aetheryte the Teleport window does not list. The entries are numbered, and so sorted by default, in the order of the Teleport window, each city followed by its shards.

## Prices

A shop source keeps its price apart from `SourceDetail`, in `Price`: the amount, then the currency. The "Currencies" setting (`CurrencyDisplay`) chooses how the currency is shown:

| Setting | Cell |
|---|---|
| Icon | "Shop - 30,000" then the icon of the currency, which gives its name when hovered |
| Name | "Shop - 30,000 MGP", as text only |
| Both (default) | "Shop - 30,000", the icon, then the name |

A currency without an icon is written as its name. In the tooltip of an item, which cannot be hovered, Icon is shown as Both. A special shop cost below `FirstRealCostItem` is not an item but a currency number: `SourceFinder` turns it into its item for tomestone shops (the `TomestonesItem` sheet) and for the shops of `NumberedCurrencies` (poetics and scrips). A number it does not know has no `Price`: its amount alone stays in `SourceDetail`. The online store price, in USD, is plain text as well.

## Places in the context menu

The context menu of an entry lists every place of its row, each with its teleport and "show on map": the places of Location, then under a title the vendors of Vendor, then under the name of the quest the places of the quest Where names (`SourceQuest`).

## Other views

The grid view (`DrawIcons`) has no columns: it shows icons only.
