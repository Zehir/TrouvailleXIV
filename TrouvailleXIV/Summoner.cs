using FFXIVClientStructs.FFXIV.Client.Game;
using TrouvailleXIV.Collectables;

namespace TrouvailleXIV;

/// <summary>
/// Summons a mount or a minion the way its button in the game does: the game checks that the
/// character can, and says why when it cannot.
/// </summary>
internal static unsafe class Summoner
{
    /// <summary>True for what the character summons, once it has it: a mount or a minion.</summary>
    public static bool CanSummon(Collectable item)
        => item.Owned && item.Kind is CollectionKind.Mounts or CollectionKind.Minions;

    public static void Summon(Collectable item)
    {
        var manager = ActionManager.Instance();
        if (manager == null)
            return;

        manager->UseAction(item.Kind == CollectionKind.Mounts ? ActionType.Mount : ActionType.Companion, item.Id);
    }
}
