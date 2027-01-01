namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>
    /// The phantom jobs of the Occult Crescent. Not loaded: the jobs are in the MKDSupportJob sheet
    /// (name, text, maximum level), but their levels can only be read inside the Occult Crescent.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>The unlock state of Dalamud has nothing for that sheet, which holds no unlock link either.</item>
    /// <item>
    /// In FFXIVClientStructs, the level of each job (0 when it is not unlocked) is in
    /// OccultCrescentState.SupportJobLevels. That state is a part of the director of the zone:
    /// PublicContentOccultCrescent.GetState returns null unless the character is in the Occult
    /// Crescent and the state has been received. Everywhere else every job would show as locked.
    /// </item>
    /// <item>
    /// MKDSupportJobNoteModule.SeenSupportJobs, which is kept outside the zone, is by its name the
    /// jobs already looked at, in a settings file of the interface: not the jobs unlocked.
    /// </item>
    /// </list>
    /// A wrong state is worse than no collection, and the catalog keeps nothing on disk to remember
    /// the last visit: fill this once the levels can be read wherever the character stands.
    /// </remarks>
    private void LoadPhantomJobs()
    {
    }
}
