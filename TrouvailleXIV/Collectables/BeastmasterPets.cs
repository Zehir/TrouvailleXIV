using FFXIVClientStructs.FFXIV.Client.Game;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// Which creatures of the Master's Bestiary are tamed, read from the game client: the unlock
/// state of Dalamud wants a row of the XBMPet sheet, which Lumina cannot read yet.
/// </summary>
internal static unsafe class BeastmasterPets
{
    public static bool IsUnlocked(uint pet)
    {
        var manager = XBMManager.Instance();
        return manager != null && manager->IsPetUnlocked(pet);
    }
}
