using System.Collections.Generic;
using System.Linq;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>The AchievementKind row of the achievements of the first version of the game, which can no longer be earned.</summary>
    private const uint LegacyAchievementKind = 13;

    /// <summary>
    /// The achievements, in the order of the Achievements window of the game: its tabs (the
    /// AchievementKind sheet: "Battle", "Character"...), the categories of each tab, then the
    /// order the sheet gives the achievements of a category. An entry is owned once the
    /// achievement is earned.
    ///
    /// The id of an entry is its rank in that order, then the achievement: the table sorts by id,
    /// and the sheet is not in the order of the window. See <see cref="AchievementEntryId"/>.
    ///
    /// The collection is cut as the window is, in its tabs, named as the game names them. The
    /// category is the type of the entry, and what it asks for, in the game's own words, is its source.
    ///
    /// The game client only holds the achievements earned once the character has opened the
    /// Achievements window: until then nothing is owned, and the window says so
    /// (<see cref="Dalamud.Plugin.Services.IUnlockState.IsAchievementListLoaded"/>). How far the
    /// character is in an achievement is not read: the server gives it for one achievement at a
    /// time, when the window of the game shows that achievement.
    ///
    /// Nothing dates an achievement: neither the sheets nor the data set give its patch or its expansion.
    ///
    /// Left out: the rows without a name or without a category, which the window does not list.
    /// The achievements the window hides until they are earned are kept.
    /// </summary>
    private void LoadAchievements()
    {
        var kept = data.GetExcelSheet<Achievement>()
            .Where(row => row.AchievementCategory.RowId != 0
                && row.AchievementCategory.ValueNullable is { } category && !category.Name.IsEmpty
                && category.AchievementKind.ValueNullable is { } kind && !kind.Name.IsEmpty)
            .OrderBy(row => row.AchievementCategory.Value.AchievementKind.Value.Order)
            .ThenBy(row => row.AchievementCategory.Value.AchievementKind.RowId)
            .ThenBy(row => row.AchievementCategory.Value.Order)
            .ThenBy(row => row.AchievementCategory.RowId)
            .ThenBy(row => row.Order)
            .ThenBy(row => row.RowId)
            .ToList();

        var tabs = new Dictionary<uint, CollectionSection>();
        var rewards = new List<(Collectable Achievement, Achievement Row)>();
        var rank = 0u;
        foreach (var row in kept)
        {
            var category = row.AchievementCategory.Value;
            var kind = category.AchievementKind.Value;
            var achievement = Add(
                CollectionKind.Achievements, AchievementEntryId(rank + 1, row), SourceFinder.Clean(row.Name.ExtractText()), row.Icon,
                u => u.IsAchievementListLoaded && u.IsAchievementComplete(row),
                cardType: SourceFinder.Clean(category.Name.ExtractText()));
            if (achievement == null)
                continue;

            rank++;
            if (!tabs.TryGetValue(kind.RowId, out var tab))
            {
                tabs[kind.RowId] = tab = new CollectionSection(CollectionKind.Achievements, kind.RowId, SourceFinder.Clean(kind.Name.ExtractText()));
                if (!sections.TryGetValue(CollectionKind.Achievements, out var list))
                    sections[CollectionKind.Achievements] = list = [];
                list.Add(tab);
            }

            achievement.Section = tab;
            achievement.AchievementId = row.RowId;
            achievement.Points = row.Points;
            achievement.SourceType = SourceType.Achievement;

            // What the achievement asks for is where it comes from: the tooltip writes it once, as the source.
            achievement.SourceDetail = SourceFinder.Clean(row.Description.ExtractText());

            // The window hides these categories until one of their achievements is earned: the
            // seasonal events and the rankings of a PvP season, which end.
            achievement.TimeLimited = category.HideCategory;

            // Those of the first version of the game ended with it: the 1.0 exclusion takes them out of the total.
            achievement.Legacy = achievement.Unobtainable = kind.RowId == LegacyAchievementKind;
            if (row.Title.RowId != 0 || row.Item.RowId != 0)
                rewards.Add((achievement, row));
        }

        // The sheets give a tab no icon: each has the one most of its achievements have.
        foreach (var tab in tabs.Values)
        {
            tab.IconId = Of(CollectionKind.Achievements).Where(a => a.Section == tab && a.IconId != 0).GroupBy(a => a.IconId)
                .OrderByDescending(found => found.Count()).Select(found => found.Key).FirstOrDefault();
        }

        // What an achievement gives needs the entries of every other collection: its item is one of them, or a plain item.
        afterKinds.Add(() =>
        {
            var items = data.GetExcelSheet<Item>();
            var byItem = All.Where(c => c.ItemId != 0).ToLookup(c => c.ItemId);
            foreach (var (achievement, row) in rewards)
            {
                var given = new List<CofferItem>();
                if (row.Title.RowId != 0 && row.Title.ValueNullable is { } title && AchievementTitle(title) is { Length: > 0 } name)
                    given.Add(new CofferItem(0, 0, Loc.AchievementTitle(name), 0, null));
                if (row.Item.RowId != 0 && items.GetRowOrDefault(row.Item.RowId) is { } item && item.Name.ExtractText() is { Length: > 0 } itemName)
                    given.Add(new CofferItem(item.RowId, item.Icon, Loc.Capitalized(itemName), 0, byItem[item.RowId].FirstOrDefault()));

                achievement.Contents = given;
            }
        });
    }

    /// <summary>
    /// The id of an entry: its rank in the Achievements window in the upper half, and in the lower
    /// half its row in the sheet.
    /// </summary>
    private static uint AchievementEntryId(uint rank, Achievement achievement) => (rank << 16) | (achievement.RowId & 0xFFFF);

    /// <summary>
    /// A title as the game writes it: both forms, "God of War / Goddess of War", when it has one
    /// for each gender. The catalog is read before a character is logged in.
    /// </summary>
    private static string AchievementTitle(Title title)
    {
        var masculine = SourceFinder.Clean(title.Masculine.ExtractText());
        var feminine = SourceFinder.Clean(title.Feminine.ExtractText());
        return feminine.Length == 0 || feminine == masculine ? masculine : masculine.Length == 0 ? feminine : $"{masculine} / {feminine}";
    }
}
