namespace TrouvailleXIV.Localization;

/// <summary>The texts only the variant dungeon records need.</summary>
public static partial class Loc
{
    /// <summary>"The Sil'dihn Subterrane - No. 03": the dungeon of a record, and its number in the record of that dungeon.</summary>
    public static string VariantRecordDetail(string dungeon, int number) => T(
        $"{dungeon} - No. {number:00}",
        $"{dungeon} - N° {number:00}",
        $"{dungeon} - Nr. {number:00}",
        $"{dungeon} - No.{number:00}");
}
