namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>The vistas of the sightseeing log. Nothing is loaded yet, which keeps the kind out of the window.</summary>
    private void LoadSightseeingLog()
    {
        // One Add(CollectionKind.SightseeingLog, ...) per entry, in display order.
        // The sheets are read through data; Title and ItemFor are there for names and unlocking items.
    }
}
