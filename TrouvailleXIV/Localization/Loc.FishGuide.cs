namespace TrouvailleXIV.Localization;

/// <summary>The texts only the fish guide needs.</summary>
public static partial class Loc
{
    /// <summary>
    /// How and where a fish of the guide is caught: "Fishing (Lv. 50) - Zephyr Drift, Middle La Noscea".
    /// The level is the one of the fish; the place is a fishing hole or a spearfishing point and may be missing.
    /// </summary>
    public static string FishCaught(bool spearfishing, int level, string place, string zone)
    {
        // The terms of the game's fish guide, and its abbreviation of "level".
        var how = spearfishing
            ? T("Spearfishing", "Pêche au harpon", "Speerfischen", "刺突漁")
            : T("Fishing", "Pêche", "Fischen", "釣り");
        if (level > 0)
            how += T($" (Lv. {level})", $" (Nv {level})", $" (St. {level})", $" (Lv{level})");

        // Some fishing holes carry the name of their zone.
        var where = place.Length == 0 ? zone : zone.Length == 0 || zone == place ? place : $"{place}, {zone}";
        return where.Length == 0 ? how : $"{how} - {where}";
    }
}
