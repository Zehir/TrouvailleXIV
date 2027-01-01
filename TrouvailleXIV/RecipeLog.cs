using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace TrouvailleXIV;

/// <summary>
/// Opens the crafting log of the game on a recipe. What the game does with a recipe the character
/// cannot see yet (a class not taken up, a master book not read) is left to it.
/// </summary>
internal static unsafe class RecipeLog
{
    /// <param name="recipe">The Recipe row of the recipe.</param>
    public static void Open(uint recipe)
    {
        var agent = AgentRecipeNote.Instance();
        if (agent == null)
            return;

        agent->OpenRecipeByRecipeId(recipe);
    }
}
