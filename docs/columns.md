# Table columns

The columns of the table view of a collection, drawn by `DrawTable` in `TrouvailleXIV/Windows/MainWindow.cs`. There is one table per collection: a column is either shown for every collection, or listed here with the collections that have it or lack it.

Collections are named by their `CollectionKind`. Headers are the `Loc.Column*` strings, given here in English.

## Columns, in display order

| # | Header | `Loc` string | Shown for | Cell | Sort (`SortKey`) | Width |
|---|---|---|---|---|---|---|
| 1 | *(none)* | — | all | Icon, dimmed when not owned. Hovering it opens the tooltip. | `Owned` | fixed (icon size), not resizable |
| 2 | Name | `ColumnName` | all | `Name` | `Name`, the default sort | fixed, 240 px |
| 3 | State | `ColumnDutyState` | **only** `Duties` | Badge: completed, unlocked or locked | `Owned` | fixed, auto |
| 4 | Collectables | `ColumnDutyLoot` | **only** `Duties` | "owned / total" of `DutyLoot`, empty when the duty holds none | `DutyLoot` (the total) | fixed, auto |
| 5 | Type | `ColumnCardType` | **only** `TripleTriadCards` | `CardType` | `CardType` | fixed, auto |
| 6 | Rarity | `ColumnRarity` | **only** `TripleTriadCards` | `CardStars` | `CardStars` | fixed, auto |
| 7 | Entry | `ColumnLogEntry` | **only** `HuntingLog` | `LogEntry`: "Gladiator 01" | `LogEntry` (by id) | fixed, auto |
| 8 | Patch | `ColumnPatch` | collections with a known patch, **except** `HuntingLog` (see below) | `Patch` as "6.4", empty when unknown | `Patch` | fixed, auto |
| 9 | Source | `ColumnSource` | all | Badge of the `SourceType`, then a "time limited" badge when `TimeLimited` | `Source` (the badge's text) | fixed, auto |
| 10 | Tradeable | `ColumnTradeable` | collections with a tradeable entry (see below) | A check when `Tradeable` | `Tradeable` | fixed, auto |
| 11 | Progress | `Progress` | **only** `HuntingLog` | Kill progress: a small bar, then "2/3" | `Progress` (the share done) | fixed, auto |
| 12 | Location | `ColumnLocation` | **only** `HuntingLog` | Every place of `Places`, side by side: teleport button (the aetheryte symbol, when the place has an aetheryte), then the zone with the place in the zone on a second line | `Location` (first place: zone, then place) | stretch |
| 13 | Where | `ColumnWhere` | all **except** `HuntingLog`, whose progress and place have their own columns | `SourceDetail` | `Where` (`SourceDetail` as text) | stretch |

Only the last column stretches, Location for `HuntingLog` and Where for the others: see the comment in `DrawTable` before moving it.

## Columns left out when they would be empty

Patch and Tradeable are not tied to a list of collections. The catalog works out, once loaded, which collections have at least one entry with a known patch (`KindsWithPatch`) or one tradeable entry (`KindsWithTradeable`), and `DrawTable` shows the column for those only. The filters do not change this: the column stays when the rows on screen happen to be empty.

With the current data, that leaves out:

| Column | Not shown for | Why |
|---|---|---|
| Patch | `FishingLog`, `TripleTriadNpcs`, `Duties`, `BeastmasterBestiary` | Nothing sets `Patch`. `Duties` only knows its expansion (`ExpansionWithoutPatch`). |
| Patch | `HuntingLog` | The one hard-coded exception: it sets `Patch`, but only to 2.0 or 2.4, not worth a column. |
| Tradeable | `CraftingLog`, `GatheringLog`, `FishingLog`, `FishGuide`, `SightseeingLog`, `TripleTriadNpcs`, `Duties`, `HuntingLog`, `BeastmasterBestiary` | No unlocking item (`ItemId` is 0), so `Tradeable` stays false. |

A collection that starts setting `Patch` or `Tradeable` gets the column without a change to the table: update the lists above.

## What the shared columns hold per collection

Source is shown everywhere and Where everywhere but for `HuntingLog`, with a content that depends on the collection.

| Collection | Source | Where |
|---|---|---|
| `Mounts`, `Minions`, `TripleTriadCards`, `Emotes`, `Hairstyles`, `OrchestrionRolls`, `FashionAccessories`, `Glasses`, `Bardings`, `FramerKits` | Varies per item | Detail of the source, found by `SourceFinder` and `SupplementalSources` |
| `Duties` | Dungeon, trial, raid... from the content type | Content type and required level |
| `TripleTriadNpcs` | Always Gold Saucer | Where the opponent stands |
| `CraftingLog` | Always Crafting | Class and recipe level: "Carpenter - Lv.  50" |
| `GatheringLog` | Always Other | Gathering details joined by " - " |
| `FishingLog` | Always Other | Zone and gathering level |
| `FishGuide` | Always Other | How and where the fish is caught |
| `SightseeingLog` | Always Other | Zone and emote |
| `HuntingLog` | Always Monsters | No Where column: the kill progress is in Progress, its places (up to three) in Location |
| `BeastmasterBestiary` | Unknown | Nothing |

## Other views

The "By source" view (`DrawBySource`) has no columns: icon, name, `LogEntry` in a faint colour when there is one, and the Where detail on the right. There the hunting log still has everything together: kill progress, then every place with its teleport button. The grid view shows icons only.
