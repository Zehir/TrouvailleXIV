namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>
    /// The field notes of the Bozjan southern front and Zadnor. Not loaded: the notes themselves are
    /// in the MYCWarResultNotebook sheet (number, icon, picture, rarity, text), but which ones the
    /// character has obtained cannot be read.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>The unlock state of Dalamud has nothing for that sheet.</item>
    /// <item>
    /// The sheet holds no unlock link: its Quest column is the story quest that reveals a group of
    /// notes, shared by ten to twenty of them, and its Link column a group of notes, from 1 to 6.
    /// </item>
    /// <item>
    /// In FFXIVClientStructs, BozjaState (PublicContentBozja.GetState) only holds the mettle and
    /// the lost actions of the holster, and is null outside the zone. MycNoteModule holds two
    /// arrays of 55 flags nobody has named, in a settings file of the interface: most likely the
    /// notes already looked at, which is not the notes obtained.
    /// </item>
    /// </list>
    /// A wrong state is worse than no collection: fill this once the game client is known to keep
    /// the notes obtained somewhere that is valid wherever the character stands.
    /// </remarks>
    private void LoadBozjaFieldNotes()
    {
    }
}
