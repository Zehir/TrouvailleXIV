using System.Collections.Generic;
using Lumina.Excel.Sheets;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // ItemAction.Action of the items that teach a master recipe book when used.
    private const uint MasterRecipeBookAction = 2136;

    /// <summary>
    /// The master recipe books of the crafters, in the order of the SecretRecipeBook sheet: tome by
    /// tome, class by class. Each one is the item that teaches it, whose sources become its own.
    /// </summary>
    private void LoadMasterRecipeBooks()
    {
        // The sheet does not say which class a book is for: the recipes it teaches do.
        var crafts = new Dictionary<uint, uint>();
        foreach (var recipe in data.GetExcelSheet<Recipe>())
        {
            if (recipe.SecretRecipeBook.RowId != 0)
                crafts.TryAdd(recipe.SecretRecipeBook.RowId, recipe.CraftType.RowId);
        }

        var jobs = data.GetExcelSheet<ClassJob>();
        foreach (var row in data.GetExcelSheet<SecretRecipeBook>())
        {
            // A book whose item does not teach it was never released ("Master Culinarian: Glamours").
            if (row.Item.RowId == 0 || row.Item.ValueNullable is not { } item || item.ItemAction.ValueNullable is not { } action
                || action.Action.RowId != MasterRecipeBookAction || action.Data[0] != row.RowId)
                continue;

            var book = Add(CollectionKind.MasterRecipeBooks, row.RowId, item.Name.ExtractText(), item.Icon, u => u.IsSecretRecipeBookUnlocked(row), item);
            if (book == null)
                continue;

            // Only kept when the source finder knows no source of the item, which replaces it.
            var className = crafts.TryGetValue(row.RowId, out var craft) && jobs.GetRowOrDefault(FirstCraftingClass + craft) is { } job
                ? Title(job.Name.ExtractText(), 0)
                : string.Empty;
            if (className.Length > 0)
            {
                book.SourceType = SourceType.Other;
                book.SourceDetail = className;
            }
        }
    }
}
