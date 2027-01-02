using System.Collections.Generic;
using System.Linq;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // Where the monsters stand among the sources of an entry: after the quest that gives the item
    // that unlocks it, before the shop that sells it.
    private const int MonsterPriority = 25;

    // The row of the Masked Carnivale in the ContentType sheet.
    private const uint MaskedCarnivaleContent = 27;

    /// <summary>
    /// Gives entries the monsters they are won from, as sources (<see cref="LoaderSources"/>): a
    /// row of the table each. The game itself names no monster, only a zone or a duty to look in:
    /// that hint is one more source when no monster of the table is in that zone or that duty.
    /// </summary>
    private sealed class MonsterSources(CollectableCatalog catalog, ManualData.MonsterSource[] table)
    {
        private readonly ILookup<uint, ManualData.MonsterSource> byEntry = table.ToLookup(monster => monster.Entry);
        private readonly ExcelSheet<TerritoryType> territories = catalog.data.GetExcelSheet<TerritoryType>();
        private readonly ExcelSheet<ContentFinderCondition> duties = catalog.data.GetExcelSheet<ContentFinderCondition>();
        private readonly ExcelSheet<Fate> fates = catalog.data.GetExcelSheet<Fate>();
        private readonly ExcelSheet<BNpcName> monsters = catalog.data.GetExcelSheet<BNpcName>();
        private readonly AetheryteFinder aetherytes = new(catalog.data);
        private readonly Dictionary<uint, Place> fatePlaces = catalog.LocateFates(table.Select(monster => monster.Fate).Where(fate => fate != 0));
        private readonly string carnivale = catalog.data.GetExcelSheet<ContentType>().GetRowOrDefault(MaskedCarnivaleContent)?.Name.ExtractText() ?? string.Empty;

        // The marks of the hunts are monsters of a zone as the others are, but have no place in it.
        private readonly HashSet<uint> marks = catalog.data.GetExcelSheet<NotoriousMonster>().Select(mark => mark.BNpcName.RowId).ToHashSet();

        /// <summary>Whether the table holds a monster for the entry.</summary>
        public bool Knows(uint entry) => byEntry.Contains(entry);

        /// <summary>
        /// Adds the sources of an entry: the hint of the game, a zone (PlaceName row) or a duty
        /// (ContentFinderCondition row), 0 for none, then the monsters of the table.
        /// </summary>
        public void Add(Collectable entry, uint id, PlaceName? hintZone, ContentFinderCondition? hintDuty)
        {
            var known = byEntry[id].ToList();
            if (hintDuty is { } hinted && known.All(monster => monster.Duty != hinted.RowId))
                Source(entry, DutySource(hinted.ContentType.RowId), Loc.Capitalized(hinted.Name.ExtractText()), hinted.RowId);
            else if (hintZone is { } zone && known.All(monster => monster.Zone == 0 || territories.GetRowOrDefault(monster.Zone)?.PlaceName.RowId != zone.RowId))
                Source(entry, SourceType.Monsters, string.Empty, place: catalog.ZoneAsPlace(aetherytes, zone).FirstOrDefault());

            foreach (var monster in known)
            {
                // "Swamp Pugil - Lv. 32", after the duty or the FATE it is fought in. A FATE whose
                // monster is not known is named alone.
                var name = monster.Monster != 0 && monsters.GetRowOrDefault(monster.Monster) is { } named ? catalog.Title(named.Singular.ExtractText(), named.Pronoun) : string.Empty;
                var detail = name.Length == 0 ? string.Empty : monster.Level > 0 ? $"{name} - {Loc.QuestLevel(monster.Level)}" : name;
                string After(string place) => detail.Length == 0 ? place : $"{place} - {detail}";

                if (monster.Duty != 0 && duties.GetRowOrDefault(monster.Duty) is { } duty)
                {
                    Source(entry, DutySource(duty.ContentType.RowId), After(Loc.Capitalized(duty.Name.ExtractText())), duty.RowId);
                }
                else if (monster.Fate != 0 && fates.GetRowOrDefault(monster.Fate) is { } fate)
                {
                    Source(entry, SourceType.Fate, After(fate.Name.ExtractText()), place: fatePlaces.GetValueOrDefault(fate.RowId));
                }
                else if (monster.Stage != 0)
                {
                    // The Duty Finder does not list the stages: the source is a duty without one.
                    Source(entry, SourceType.Duty, After(Loc.CarnivaleStage(carnivale, monster.Stage)));
                }
                else if (detail.Length > 0 && territories.GetRowOrDefault(monster.Zone) is { } territory)
                {
                    var place = monster.X > 0 && territory.Map.ValueNullable is { } map
                        ? PlaceOnMap(territory, map, monster.X, monster.Y, string.Empty, aetherytes)
                        : catalog.ZonePlace(territory.RowId);
                    Source(entry, marks.Contains(monster.Monster) ? SourceType.Hunts : SourceType.Monsters, detail, place: place);
                }
            }
        }

        private void Source(Collectable entry, SourceType type, string detail, uint duty = 0, Place? place = null)
            => catalog.LoaderSources.Add(new LoaderSource(entry, MonsterPriority, type, detail, duty, place));
    }
}
