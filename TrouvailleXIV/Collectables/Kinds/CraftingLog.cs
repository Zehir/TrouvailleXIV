using System;
using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // The game keeps a "crafted" flag per recipe only for the first block of the Recipe sheet (rows
    // below 6408 in patch 7.5). The rows from 30000 on, which hold most master and special recipes,
    // have no flag at all: the log never shows a check mark for them, so they cannot be collected.
    // Nothing lies between the two blocks; the bound is the start of the second one so that it
    // still holds when the first one grows.
    private const uint FirstRecipeWithoutCheckMark = 30000;

    // ClassJob rows of the crafting classes follow the CraftType rows: carpenter is 8, woodworking 0.
    internal const uint FirstCraftingClass = 8;

    /// <summary>
    /// The recipes of the crafting log that can get a check mark, as the log lists them: class by
    /// class, the level ranges first and the special divisions after them.
    /// </summary>
    private void LoadCraftingLog()
    {
        var recipes = new List<(uint List, int Position, Recipe Recipe)>();
        foreach (var list in data.GetExcelSheet<RecipeNotebookList>())
        {
            var position = 0;
            foreach (var reference in list.Recipe)
            {
                position++;

                // Unused slots of a list hold 0 or an id that is not in the sheet.
                if (reference.RowId == 0 || reference.RowId >= FirstRecipeWithoutCheckMark || reference.ValueNullable is not { } recipe)
                    continue;

                if (recipe.ItemResult.RowId != 0)
                    recipes.Add((list.RowId, position, recipe));
            }
        }

        recipes.Sort((a, b) =>
        {
            var byClass = a.Recipe.CraftType.RowId.CompareTo(b.Recipe.CraftType.RowId);
            if (byClass != 0)
                return byClass;

            var byList = a.List.CompareTo(b.List);
            return byList != 0 ? byList : a.Position.CompareTo(b.Position);
        });

        var classes = new Dictionary<uint, string>();
        var jobs = data.GetExcelSheet<ClassJob>();
        var patches = CsvLoader.LoadResource<ItemPatch>(
            CsvLoader.ItemPatchResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage);

        foreach (var (_, _, recipe) in recipes)
        {
            if (recipe.ItemResult.ValueNullable is not { } result)
                continue;

            var id = recipe.RowId;
            var entry = Add(CollectionKind.CraftingLog, id, result.Name.ExtractText(), result.Icon, _ => CraftingLogState.IsCrafted(id));
            if (entry == null)
                continue;

            Describe(entry, () => result.Description);
            var craft = recipe.CraftType.RowId;
            if (!classes.TryGetValue(craft, out var className))
            {
                className = jobs.GetRowOrDefault(FirstCraftingClass + craft) is { } job ? Title(job.Name.ExtractText(), 0) : string.Empty;
                if (className.Length == 0)
                    className = recipe.CraftType.ValueNullable?.Name.ExtractText() ?? string.Empty;
                classes[craft] = className;
            }

            entry.SourceType = SourceType.Crafting;
            entry.SourceRecipe = id;
            entry.SourceRecipeJob = FirstCraftingClass + craft;
            entry.SourceDetail = Loc.CraftingLogDetail(className, recipe.RecipeLevelTable.ValueNullable?.ClassJobLevel ?? 0);

            // The sheet only knows the major patch of a recipe, and not before 4.1; the patch of the
            // crafted item is exact. A recipe added later than its item keeps its own patch.
            decimal? patch = recipe.PatchNumber != 0 ? recipe.PatchNumber / 100m : null;
            foreach (var range in patches)
            {
                if (result.RowId >= range.StartItemId && result.RowId <= range.EndItemId)
                {
                    if (patch == null || range.PatchNo > patch)
                        patch = range.PatchNo;
                    break;
                }
            }

            entry.Patch = patch;
        }
    }
}

/// <summary>What the game client knows about the crafting log of the current character.</summary>
internal static class CraftingLogState
{
    private static bool unavailable;

    /// <summary>
    /// True when the recipe has its check mark in the log. False when nobody is logged in: the
    /// flags are all cleared then, and the game itself rejects the ids it keeps no flag for.
    /// </summary>
    public static bool IsCrafted(uint recipeId)
    {
        if (unavailable)
            return false;

        try
        {
            return QuestManager.IsRecipeComplete(recipeId);
        }
        catch (Exception)
        {
            // The function could not be found in this version of the game: asking again for
            // thousands of recipes every refresh would only throw as many times.
            unavailable = true;
            return false;
        }
    }
}
