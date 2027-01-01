namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>The items of the gathering log. Nothing is loaded yet, which keeps the kind out of the window.</summary>
    private void LoadGatheringLog()
    {
        // One Add(CollectionKind.GatheringLog, ...) per entry, in display order.
        // The sheets are read through data; Title and ItemFor are there for names and unlocking items.
    }
}
