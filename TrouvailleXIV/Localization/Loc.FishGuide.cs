namespace TrouvailleXIV.Localization;

/// <summary>The texts only the fish guide needs.</summary>
public static partial class Loc
{
    // The sections of the guide, which are also the types of its fish.
    public static string FishGuideFishing => T("Fishing", "Pêche", "Fischen", "釣り");
    public static string FishGuideOceanFishing => T("Ocean Fishing", "Pêche en mer", "Hochseefischen", "オーシャンフィッシング");
    public static string FishGuideSpearfishing => T("Spearfishing", "Pêche au harpon", "Speerfischen", "刺突漁");

    /// <summary>
    /// How a fish of the guide is caught: "Fishing (Lv. 50)". The level is the one of the fish.
    /// Where it is caught is in its places.
    /// </summary>
    public static string FishCaught(bool spearfishing, int level)
    {
        // The terms of the game's fish guide, and its abbreviation of "level".
        var how = spearfishing ? FishGuideSpearfishing : FishGuideFishing;
        if (level > 0)
            how += T($" (Lv. {level})", $" (Nv {level})", $" (St. {level})", $" (Lv{level})");

        return how;
    }
}
