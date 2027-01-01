namespace TrouvailleXIV.Localization;

/// <summary>The texts only the island sanctuary needs.</summary>
public static partial class Loc
{
    /// <summary>"Landmark - Water Otter Fountain Permit": what kind of thing of the island it is, and the item that unlocks it.</summary>
    public static string IslandLandmarkDetail(string permit)
    {
        var kind = T("Landmark", "Édifice", "Wahrzeichen", "ランドマーク");
        return permit.Length == 0 ? kind : $"{kind} - {permit}";
    }
}
