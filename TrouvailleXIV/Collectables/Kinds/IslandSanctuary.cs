using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // The island came with patch 6.2 and grew until 6.5: all of it is Endwalker.
    private const int IslandSanctuaryExpansion = 6;

    /// <summary>
    /// The landmarks of the island sanctuary that a permit unlocks: the only unlocks of the island
    /// whose state the game keeps with the character, in an unlock link, and so the only ones known
    /// wherever the character stands.
    /// </summary>
    /// <remarks>
    /// Everything else is left out, because its state is only in the MJIManager of the game client,
    /// which holds the island as the server sent it when the character entered it: before that,
    /// everything would read as locked. That covers the landmarks the sanctuary rank gives (they have
    /// no unlock link, and the rank itself is in MJIManager), the key items and tools (MJIKeyItem),
    /// the recipes (MJIRecipe), the features (MJIFunction), the materials of the pouch (MJIItemPouch)
    /// and the buildings. No state of its own was found for the animals and the minions let loose.
    /// </remarks>
    private void LoadIslandSanctuary()
    {
        var texts = data.GetExcelSheet<MJIText>();
        foreach (var row in data.GetExcelSheet<MJILandmark>())
        {
            // No unlock link: the landmark comes with a sanctuary rank, which cannot be read off the island.
            if (row.UnlockLink == 0)
                continue;

            // The texts are read from their own sheet: the landmark sheet has no language of its own to pass on.
            var landmark = Add(
                CollectionKind.IslandSanctuary, row.RowId, texts.GetRowOrDefault(row.Name.RowId)?.Text.ExtractText() ?? string.Empty, row.Icon,
                u => u.IsMJILandmarkUnlocked(row));
            if (landmark == null)
                continue;

            // The column Lumina has no name for yet is the row of the description the construction window shows.
            var description = row.Unknown1;
            Describe(landmark, () => texts.GetRowOrDefault(description)?.Text);

            // The permit is not given to Add as the unlocking item: it is traded for three materials, and the
            // shop found from it would replace the kind of thing in Where with the first of the three alone.
            var permit = ItemFor(EmoteOrHairstyleAction, row.UnlockLink)?.Name.ExtractText() ?? string.Empty;
            landmark.SourceType = SourceType.Other;
            landmark.SourceDetail = Loc.IslandLandmarkDetail(permit);
            landmark.ExpansionWithoutPatch = IslandSanctuaryExpansion;
        }
    }
}
