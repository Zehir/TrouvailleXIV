using System.Collections.Generic;
using Lumina.Excel.Sheets;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // ItemAction.Action of the items that teach a tome of regional folklore when used.
    private const uint FolkloreBookAction = 4107;

    /// <summary>
    /// The tomes of regional folklore of the gatherers, in the order of the GatheringSubCategory
    /// sheet: region by region for the miner and the botanist, then the fisher. Each one is the
    /// item that teaches it, whose sources become its own.
    /// </summary>
    private void LoadFolkloreBooks()
    {
        // A tome has one row per page it adds to the gathering log, so up to two with the same item.
        // The other rows of the sheet are pages no tome unlocks, and have no item.
        var seen = new HashSet<uint>();
        foreach (var row in data.GetExcelSheet<GatheringSubCategory>())
        {
            if (row.Item.RowId == 0 || row.Item.ValueNullable is not { } item || item.ItemAction.ValueNullable is not { } action
                || action.Action.RowId != FolkloreBookAction || !seen.Add(item.RowId))
                continue;

            // The number the game knows the tome by is the first data of its item action, which is
            // the first of its rows here. The unlock state of an item reads the tome by that number.
            var book = Add(CollectionKind.FolkloreBooks, action.Data[0], item.Name.ExtractText(), item.Icon, u => u.IsItemUnlocked(item), item);
            if (book == null)
                continue;

            // Only kept when the source finder knows no source of the item, which replaces it.
            var className = Title(row.ClassJob.ValueNullable?.Name.ExtractText() ?? string.Empty, 0);
            if (className.Length > 0)
            {
                book.SourceType = SourceType.Other;
                book.SourceDetail = className;
            }
        }
    }
}
