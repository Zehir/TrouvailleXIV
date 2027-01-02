namespace TrouvailleXIV.Localization;

/// <summary>The texts only the fish guide needs.</summary>
public static partial class Loc
{
    /// <summary>
    /// How a fish of the guide is caught: "Fishing (Lv. 50)". The level is the one of the fish.
    /// Where it is caught is in its places.
    /// </summary>
    public static string FishCaught(bool spearfishing, int level)
    {
        // The terms of the game's fish guide, and its abbreviation of "level".
        var how = spearfishing
            ? T("Spearfishing", "Pêche au harpon", "Speerfischen", "刺突漁")
            : T("Fishing", "Pêche", "Fischen", "釣り");
        if (level > 0)
            how += T($" (Lv. {level})", $" (Nv {level})", $" (St. {level})", $" (Lv{level})");

        return how;
    }
}
