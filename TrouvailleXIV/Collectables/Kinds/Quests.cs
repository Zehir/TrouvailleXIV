using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using Lumina.Text.ReadOnly;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // A quest shown as several NPCs (one per city, per grand company...) shows the first ones only.
    private const int MaxQuestPlaces = 3;

    // A category that lists more jobs than this by their abbreviations is not written out.
    private const int MaxQuestClassJobs = 3;

    // The key of the first line of the journal of a quest, in the sheet of its texts.
    private const string QuestSummaryKey = "_SEQ_00";

    private static readonly ClientLanguage[] QuestNameLanguages = [ClientLanguage.English, ClientLanguage.French, ClientLanguage.German, ClientLanguage.Japanese];

    /// <summary>
    /// The quests of the journal, in its order: section, category, genre, then the sort key of the
    /// sheet. The quests without a genre, which the journal does not file (most unlock a feature),
    /// come last. An entry is owned once its quest is completed.
    ///
    /// The id of an entry is its rank in that order, then the quest: the table sorts by id, and
    /// the sheet is not in the order of the journal. See <see cref="QuestEntryId"/>.
    ///
    /// The collection is cut as the journal is, in its sections ("Main Scenario (ARR/Heavensward)",
    /// "Class &amp; Job Quests", "Sidequests"...), named as the game names them. The quests the
    /// journal does not file are a section of their own, the last.
    ///
    /// Left out: the quests nobody gives any more (their issuer has no place: the ones a patch
    /// replaced or removed). The quests a character can only complete one of are a single entry,
    /// owned when any of them is completed: see <see cref="QuestVariants"/>.
    /// </summary>
    private void LoadQuests()
    {
        var quests = data.GetExcelSheet<Quest>();
        var names = new Dictionary<uint, string>();
        var kept = new List<Quest>();
        foreach (var row in quests)
        {
            // Some names start with the glyph of their kind of quest, which is not text.
            var name = row.IssuerLocation.RowId == 0 ? string.Empty : SourceFinder.Clean(row.Name.ExtractText());
            if (name.Length == 0)
                continue;

            names[row.RowId] = name;
            kept.Add(row);
        }

        kept = kept
            .OrderBy(r => r.JournalGenre.RowId == 0)
            .ThenBy(r => r.JournalGenre.ValueNullable?.JournalCategory.ValueNullable?.JournalSection.RowId ?? 0)
            .ThenBy(r => r.JournalGenre.ValueNullable?.JournalCategory.RowId ?? 0)
            .ThenBy(r => r.JournalGenre.RowId)
            .ThenBy(r => r.SortKey)
            .ThenBy(r => r.RowId)
            .ToList();

        var variants = QuestVariants(kept);
        var details = new QuestDetails(this);
        var places = new QuestPlaces(this);
        var added = new HashSet<uint>();
        var journalSections = new Dictionary<uint, CollectionSection>();
        var rank = 0u;
        foreach (var row in kept)
        {
            // The variants of a quest are one entry, at the place of the first in the journal.
            var group = variants.GetValueOrDefault(row.RowId);
            if (group != null && !added.Add(group[0].RowId))
                continue;

            var name = group == null ? names[row.RowId] : SharedQuestName(group.Select(q => names[q.RowId]).Distinct().ToList());
            var genre = row.JournalGenre.RowId == 0 ? null : row.JournalGenre.ValueNullable;
            var icon = genre is { Icon: > 0 } filed ? (uint)filed.Icon : QuestMarkerIcon(row);
            var quest = group == null
                ? Add(CollectionKind.Quests, QuestEntryId(rank + 1, row), name, icon, u => u.IsQuestCompleted(row))
                : Add(CollectionKind.Quests, QuestEntryId(rank + 1, row), name, icon, u => AnyQuestCompleted(u, group));
            if (quest == null)
                continue;

            rank++;
            quest.Section = QuestSection(genre, journalSections);
            foreach (var member in group ?? [row])
                questEntries[member.RowId] = quest;

            Describe(quest, () => QuestSummary(row));
            quest.QuestId = (group?[0] ?? row).RowId;
            quest.QuestIds = (group ?? [row]).Select(q => q.RowId).ToArray();
            quest.ImageId = row.Icon;
            quest.SourceType = SourceType.Quest;
            quest.SourceDetail = details.Of(row);
            quest.Places = places.Of(group ?? [row]);

            // A quest of a seasonal event can only be taken while the event lasts.
            quest.TimeLimited = row.Festival.RowId != 0;

            // The sheet gives the expansion of a quest, not its patch. ExVersion starts at 0 for A Realm Reborn (2.x).
            quest.ExpansionWithoutPatch = (int)row.Expansion.RowId + 2;
        }

        // The journal gives its sections no icon. Each has the one written by hand for it, that of a
        // kind of content, else the one most of its quests have.
        var contentTypes = data.GetExcelSheet<ContentType>();
        foreach (var section in SectionsOf(CollectionKind.Quests))
        {
            section.IconId = ManualData.JournalSectionContent.TryGetValue(section.Id, out var content) && contentTypes.GetRowOrDefault(content)?.Icon is > 0 and var icon
                ? (uint)icon
                : Of(CollectionKind.Quests).Where(q => q.Section == section && q.IconId != 0).GroupBy(q => q.IconId)
                    .OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
        }
    }

    /// <summary>What stands for the section of the quests the journal does not file.</summary>
    private const uint UnfiledQuestSection = uint.MaxValue;

    /// <summary>
    /// The section of the journal a genre is filed under, made the first time a quest needs it:
    /// the sections come in the order of the quests, which is the one of the journal.
    /// </summary>
    private CollectionSection QuestSection(JournalGenre? genre, Dictionary<uint, CollectionSection> known)
    {
        var row = genre?.JournalCategory.ValueNullable?.JournalSection.ValueNullable;
        var name = row == null ? string.Empty : SourceFinder.Clean(row.Value.Name.ExtractText());
        var id = name.Length == 0 ? UnfiledQuestSection : row!.Value.RowId;
        if (known.TryGetValue(id, out var section))
            return section;

        known[id] = section = new CollectionSection(CollectionKind.Quests, id, name.Length == 0 ? Loc.QuestsUnfiled : name);
        if (!sections.TryGetValue(CollectionKind.Quests, out var list))
            sections[CollectionKind.Quests] = list = [];
        list.Add(section);
        return section;
    }

    /// <summary>
    /// The id of an entry: its rank in the journal in the upper half, and in the lower half the
    /// number of its quest, which is its row without the 65536 every row of the sheet starts from.
    /// </summary>
    private static uint QuestEntryId(uint rank, Quest quest) => (rank << 16) | (quest.RowId & 0xFFFF);

    private static bool AnyQuestCompleted(IUnlockState unlocks, Quest[] quests)
    {
        foreach (var quest in quests)
        {
            if (unlocks.IsQuestCompleted(quest))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The icon of a quest the journal does not file: the marker over the head of the NPC that
    /// gives it. The sheet holds the first picture of the marker, which is blank when it has several.
    /// </summary>
    private static uint QuestMarkerIcon(Quest quest)
        => quest.EventIconType.ValueNullable is { NpcIconAvailable: not 0 } marker ? marker.NpcIconAvailable + (marker.IconRange > 1 ? 1u : 0u) : 0;

    /// <summary>
    /// The first line of the journal of a quest: what it asks for when it is accepted. The texts
    /// of a quest are in a sheet of its own, only read when the tooltip asks for them.
    /// </summary>
    private ReadOnlySeString? QuestSummary(Quest quest)
    {
        // "ClsArc000_00021" is filed under "quest/000": the first three digits of its number.
        var id = quest.Id.ExtractText();
        if (id.Length < 5)
            return null;

        foreach (var row in data.Excel.GetSheet<RawRow>(name: $"quest/{id.Substring(id.Length - 5, 3)}/{id}"))
        {
            if (row.ReadStringColumn(0).ExtractText().EndsWith(QuestSummaryKey, StringComparison.Ordinal))
                return row.ReadStringColumn(1);
        }

        return null;
    }

    /// <summary>
    /// The quests a character can only complete one of, by quest: each group in the order given.
    /// The sheet tells them apart in three ways:
    /// - quests that lock one another (QuestLock): one per grand company, per city of an event, per choice;
    /// - quests with the same name in the same genre, in any language: one row per starting class
    ///   or city ("Close to Home", "Way of the Archer");
    /// - quests that each only follow a different quest of a group above, when every quest of the
    ///   group is followed by one at most ("Wood's Will Be Done" and its two counterparts).
    /// </summary>
    private Dictionary<uint, Quest[]> QuestVariants(List<Quest> kept)
    {
        var parent = kept.ToDictionary(q => q.RowId, q => q.RowId);

        uint Find(uint quest)
        {
            while (parent[quest] != quest)
                quest = parent[quest] = parent[parent[quest]];
            return quest;
        }

        bool Union(uint a, uint b)
        {
            if (!parent.ContainsKey(a) || !parent.ContainsKey(b) || (a = Find(a)) == (b = Find(b)))
                return false;

            parent[Math.Max(a, b)] = Math.Min(a, b);
            return true;
        }

        foreach (var quest in kept)
        {
            foreach (var locking in quest.QuestLock)
            {
                if (locking.RowId != 0)
                    Union(quest.RowId, locking.RowId);
            }
        }

        foreach (var language in QuestNameLanguages)
        {
            var sheet = data.GetExcelSheet<Quest>(language);
            var first = new Dictionary<(string Name, uint Genre), uint>();
            foreach (var quest in kept)
            {
                var name = sheet.GetRowOrDefault(quest.RowId)?.Name.ExtractText() ?? string.Empty;
                if (name.Length > 0 && !first.TryAdd((name, quest.JournalGenre.RowId), quest.RowId))
                    Union(first[(name, quest.JournalGenre.RowId)], quest.RowId);
            }
        }

        // The quests that follow a single quest, by that quest.
        var followers = new Dictionary<uint, List<uint>>();
        foreach (var quest in kept)
        {
            var previous = quest.PreviousQuest.Where(p => p.RowId != 0).Select(p => p.RowId).ToList();
            if (previous.Count != 1 || !parent.ContainsKey(previous[0]))
                continue;

            if (!followers.TryGetValue(previous[0], out var list))
                followers[previous[0]] = list = [];
            list.Add(quest.RowId);
        }

        // What follows a group can be a group in turn: go on until nothing is found.
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var group in kept.GroupBy(q => Find(q.RowId)).Where(g => g.Count() > 1).ToList())
            {
                var next = group.Select(q => followers.GetValueOrDefault(q.RowId)).Where(list => list != null).ToList();
                if (next.Count < 2 || next.Any(list => list!.Count != 1))
                    continue;

                foreach (var list in next)
                    changed |= Union(next[0]![0], list![0]);
            }
        }

        var variants = new Dictionary<uint, Quest[]>();
        foreach (var group in kept.GroupBy(q => Find(q.RowId)).Where(g => g.Count() > 1))
        {
            var quests = group.ToArray();
            foreach (var quest in quests)
                variants[quest.RowId] = quests;
        }

        return variants;
    }

    /// <summary>
    /// The name of the variants of a quest: what they share when they only differ by what is in
    /// brackets at their end ("The Company You Keep (Twin Adder)"), else all of them.
    /// </summary>
    private static string SharedQuestName(IReadOnlyList<string> names)
    {
        if (names.Count == 1)
            return names[0];

        var shared = names.Select(name =>
        {
            var bracket = name.LastIndexOfAny(['(', '（']);
            return bracket > 0 && name[^1] is ')' or '）' ? name[..bracket].TrimEnd() : string.Empty;
        }).Distinct().ToList();
        return shared.Count == 1 && shared[0].Length > 0 ? shared[0] : string.Join(" / ", names);
    }

    /// <summary>
    /// The text of the Where column: the category and the genre the journal files the quest under,
    /// then the class and the level it asks for. Thousands of quests share a few of each.
    /// </summary>
    private sealed class QuestDetails(CollectableCatalog catalog)
    {
        private readonly Dictionary<uint, string> journalByGenre = [];
        private readonly Dictionary<uint, string> classByCategory = [];
        private readonly List<ClassJob> classJobs = catalog.data.GetExcelSheet<ClassJob>().Where(j => j.RowId != 0 && !j.Name.IsEmpty).ToList();

        // The typed sheet has one member per class: it is read by column, the class then being a number.
        private readonly ExcelSheet<RawRow> categories = catalog.data.Excel.GetSheet<RawRow>(name: "ClassJobCategory");

        public string Of(Quest quest)
        {
            var genre = quest.JournalGenre.RowId;
            if (!journalByGenre.TryGetValue(genre, out var journal))
                journalByGenre[genre] = journal = Journal(quest);

            var category = quest.ClassJobCategory0.RowId;
            if (!classByCategory.TryGetValue(category, out var classJob))
                classByCategory[category] = classJob = ClassJobs(quest);

            // "Archer Quests" already names the class.
            if (journal.Contains(classJob, StringComparison.OrdinalIgnoreCase))
                classJob = string.Empty;

            var parts = new[] { journal, classJob, Loc.QuestLevel(quest.ClassJobLevel[0]) };
            return string.Join(" - ", parts.Where(part => part.Length > 0));
        }

        /// <summary>"Amalj'aa Quests - Daily Quests": the category, then the genre unless the category already holds it.</summary>
        private static string Journal(Quest quest)
        {
            if (quest.JournalGenre.RowId == 0 || quest.JournalGenre.ValueNullable is not { } genre)
                return string.Empty;

            var genreName = SourceFinder.Clean(genre.Name.ExtractText());
            var categoryName = SourceFinder.Clean(genre.JournalCategory.ValueNullable?.Name.ExtractText() ?? string.Empty);
            if (categoryName.Length == 0 || genreName.Length == 0)
                return categoryName + genreName;

            return categoryName.Contains(genreName, StringComparison.OrdinalIgnoreCase) ? categoryName : $"{categoryName} - {genreName}";
        }

        /// <summary>
        /// Who can take the quest: the name of the class when there is only one, else the category
        /// as the game names it ("Disciple of the Hand"). Nothing when every job of the Disciples
        /// of War and Magic can, which is the case of most quests.
        /// </summary>
        private string ClassJobs(Quest quest)
        {
            var id = quest.ClassJobCategory0.RowId;
            if (id == 0 || !categories.HasRow(id))
                return string.Empty;

            // The columns after the name are the classes, in the order of their sheet.
            var row = categories.GetRow(id);
            var allowed = classJobs.Where(j => j.RowId + 1 < (uint)categories.Columns.Count && row.ReadBoolColumn((int)j.RowId + 1)).ToList();
            if (allowed.Count == 1)
                return catalog.Title(allowed[0].Name.ExtractText(), 0);

            // The classes that became jobs are left out of some of these categories: the jobs are what counts.
            if (classJobs.Where(j => j.JobIndex != 0 && !j.IsLimitedJob).All(j => allowed.Any(a => a.RowId == j.RowId)))
                return string.Empty;

            // Some categories have no name but the list of their jobs, the ones of an expansion:
            // "PLD MNK WAR DRG BRD..." says no more than the level does. A few of the abbreviations
            // of such a list are not the ones of the class sheet: most of its words being jobs is enough.
            var name = SourceFinder.Clean(quest.ClassJobCategory0.ValueNullable?.Name.ExtractText() ?? string.Empty);
            var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > MaxQuestClassJobs && words.Count(word => classJobs.Any(j => j.Abbreviation.ExtractText() == word || j.Name.ExtractText() == word)) * 2 >= words.Length)
                return string.Empty;

            return Loc.Capitalized(name);
        }
    }

    /// <summary>
    /// Where the NPC that gives a quest stands, as <see cref="ShopLocator"/> does for the NPCs of a
    /// shop: the zone, then the NPC and its map coordinates, with the closest aetheryte.
    /// </summary>
    private sealed class QuestPlaces(CollectableCatalog catalog)
    {
        private readonly AetheryteFinder aetherytes = new(catalog.data);
        private readonly ExcelSheet<ENpcResident> residents = catalog.data.GetExcelSheet<ENpcResident>();
        private readonly ExcelSheet<EObjName> objects = catalog.data.GetExcelSheet<EObjName>();

        // Many quests are given by the same NPC at the same place. Null when the place is not on a map.
        private readonly Dictionary<(uint Issuer, uint Level), Place?> known = [];

        /// <summary>The places of the quests of one entry, each NPC once, empty when none is on a map.</summary>
        public IReadOnlyList<Place> Of(IReadOnlyList<Quest> quests)
        {
            var places = new List<Place>();
            var issuers = new HashSet<uint>();
            foreach (var quest in quests)
            {
                if (places.Count == MaxQuestPlaces)
                    break;
                if (!issuers.Add(quest.IssuerStart.RowId))
                    continue;

                var key = (quest.IssuerStart.RowId, quest.IssuerLocation.RowId);
                if (!known.TryGetValue(key, out var place))
                    known[key] = place = Locate(quest);
                if (place != null)
                    places.Add(place);
            }

            return places;
        }

        private Place? Locate(Quest quest)
        {
            if (quest.IssuerLocation.ValueNullable is not { } level || level.Territory.ValueNullable is not { } territory)
                return null;
            if ((level.Map.ValueNullable ?? territory.Map.ValueNullable) is not { SizeFactor: not 0 } map)
                return null;

            // The vertical axis of a map is the Z axis of the world.
            var (x, y) = (MapCoordinate(level.X, map.OffsetX, map.SizeFactor), MapCoordinate(level.Z, map.OffsetY, map.SizeFactor));
            var zone = territory.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
            if (zone.Length == 0)
                zone = map.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;

            // A few quests are given by an object, a notice or a letter, instead of an NPC.
            var issuer = quest.IssuerStart.RowId;
            var name = residents.GetRowOrDefault(issuer) is { } resident ? catalog.NpcName(resident.Singular.ExtractText(), resident.Pronoun)
                : objects.GetRowOrDefault(issuer) is { } thing ? catalog.NpcName(thing.Singular.ExtractText(), thing.Pronoun)
                : string.Empty;
            var coordinates = string.Create(CultureInfo.InvariantCulture, $"({x:0.0}, {y:0.0})");
            var detail = name.Length == 0 ? coordinates : $"{name} {coordinates}";
            if (zone.Length == 0)
                (zone, detail) = (detail, string.Empty);

            var aetheryte = aetherytes.Nearest(territory, map, x, y);
            return new Place(zone, detail, aetheryte?.RowId ?? 0, aetheryte?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty)
            {
                Spot = new MapSpot(territory.RowId, map.RowId, (float)x, (float)y),
            };
        }
    }
}
