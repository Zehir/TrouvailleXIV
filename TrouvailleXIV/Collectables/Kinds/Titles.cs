using System.Collections.Generic;
using System.Linq;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>The titles, by their Title row: what the rewards of an achievement name.</summary>
    private readonly Dictionary<uint, Collectable> titleEntries = [];

    /// <summary>
    /// The titles of the Title sheet, each given by an achievement: the ones with a name that an
    /// entry of the achievements collection gives. They come after the achievements, whose entries
    /// they are made of: the icon, what the achievement asks for, whether it can still be earned
    /// and, once the other collections are placed, where it is earned (<see cref="PlaceTitles"/>).
    ///
    /// A title has a form for each gender, and the catalog is read before a character is logged
    /// in: its name is both, "Lord Protector / Lady Protector", when they differ, as the rewards
    /// of an achievement write it (<see cref="AchievementTitle"/>). Its type is where the game
    /// writes it, before or after the name of the character, which depends on the language.
    ///
    /// The id of an entry is its rank in the order the sheet gives the titles, then the title, as
    /// the achievements are numbered: the table sorts by id.
    ///
    /// The game client holds the titles obtained only once the list of the titles of the
    /// Character window has been opened (<see cref="Dalamud.Plugin.Services.IUnlockState.IsTitleListLoaded"/>),
    /// and the plugin does not ask the server itself. Until then a title is obtained when an
    /// achievement that gives it is earned, which the client knows once the Achievements window
    /// has been opened: earning the achievement is what gives the title. Before either, nothing is
    /// owned, and the window says so.
    ///
    /// A few titles are given by several achievements, one per region of a tournament: any one of
    /// them gives the title, and the first stands for them in the source.
    ///
    /// Left out: the rows without a name, and a title no achievement of the collection gives,
    /// which would have no source. There is none so far.
    /// </summary>
    private void LoadTitles()
    {
        var givers = achievementRows.Where(given => given.Row.Title.RowId != 0).ToLookup(given => given.Row.Title.RowId);
        var rank = 0u;
        var orphans = 0;
        foreach (var row in data.GetExcelSheet<Title>().OrderBy(row => row.Order).ThenBy(row => row.RowId))
        {
            var name = AchievementTitle(row);
            if (name.Length == 0)
                continue;

            var from = givers[row.RowId].ToList();
            if (from.Count == 0)
            {
                orphans++;
                continue;
            }

            var (achievement, first) = from[0];
            var rows = from.Select(given => given.Row).ToArray();
            var title = Add(
                CollectionKind.Titles, TitleEntryId(rank + 1, row), name, first.Icon,
                u => u.IsTitleListLoaded ? u.IsTitleUnlocked(row) : u.IsAchievementListLoaded && rows.Any(u.IsAchievementComplete),
                cardType: row.IsPrefix ? Loc.TitlePrefix : Loc.TitleSuffix);
            if (title == null)
                continue;

            rank++;
            titleEntries[row.RowId] = title;
            title.SourceType = SourceType.Achievement;
            title.SourceAchievement = achievement;
            title.AchievementId = first.RowId;

            // The achievement, then what it asks for: the source of an achievement is that sentence.
            title.SourceDetail = achievement.SourceDetail.Length > 0 ? $"{achievement.Name} - {achievement.SourceDetail}" : achievement.Name;

            // A title goes as its achievements go: gone once none of them can be earned.
            title.TimeLimited = from.All(given => given.Achievement.TimeLimited);
            title.Unobtainable = from.All(given => given.Achievement.Unobtainable);
            title.Legacy = from.All(given => given.Achievement.Legacy);
        }

        if (orphans > 0)
            log.Information("{Count} titles no achievement gives were left out", orphans);
    }

    /// <summary>
    /// Where a title is earned: where its achievement is, for those that have a place. It comes
    /// right after the achievements are placed (<see cref="PlaceAchievements"/>).
    /// </summary>
    private void PlaceTitles()
    {
        foreach (var title in Of(CollectionKind.Titles))
        {
            if (title.SourceAchievement is { Places.Count: > 0 } achievement)
                title.Places = achievement.Places;
        }
    }

    /// <summary>The id of an entry: its rank among the titles in the upper half, and in the lower half its row in the sheet.</summary>
    private static uint TitleEntryId(uint rank, Title title) => (rank << 16) | (title.RowId & 0xFFFF);
}
