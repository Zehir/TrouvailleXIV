namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>
    /// The logos actions of Eureka. Not loaded: the actions are in the EurekaMagiaAction sheet, but
    /// which ones are recorded in the logos log of the character cannot be read.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>The unlock state of Dalamud has nothing for that sheet, which holds no unlock link either.</item>
    /// <item>
    /// In FFXIVClientStructs, EurekaState (PublicContentEureka.GetState) only holds the elemental
    /// experience, the magia board and the magicite, and is null outside Eureka. The logos log
    /// itself (the EurekaMagiaActionNotebook agent) is not described at all.
    /// </item>
    /// </list>
    /// The sheets Lumina knows do not give the mnemes that make an action either
    /// (EurekaLogosMixerProbability is a chance alone). A wrong state is worse than no collection:
    /// fill this once the log can be read wherever the character stands.
    /// </remarks>
    private void LoadEurekaLogosActions()
    {
    }
}
