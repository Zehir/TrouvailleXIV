using System;
using System.Collections.Concurrent;
using System.Globalization;
using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace TrouvailleXIV.Localization;

/// <summary>
/// The plugin's texts, in the four languages of the game. The interface follows the language of
/// the game client, so that it matches the item, quest and duty names read from the game sheets.
/// The texts themselves are in Loc.Strings.cs; this file only holds the mechanics.
/// </summary>
public static partial class Loc
{
    private static readonly ConcurrentDictionary<uint, string> PlaceNames = new();
    private static IDataManager? data;

    public static ClientLanguage Language { get; private set; } = ClientLanguage.English;

    /// <summary>Sorts texts the way the interface language expects (accents, case).</summary>
    public static StringComparer Comparer { get; private set; } = StringComparer.InvariantCultureIgnoreCase;

    private static CultureInfo Culture { get; set; } = CultureInfo.InvariantCulture;

    /// <summary>Must run before any text is asked for.</summary>
    public static void Setup(IDataManager dataManager)
    {
        data = dataManager;
        Language = dataManager.Language;
        PlaceNames.Clear();

        try
        {
            Culture = CultureInfo.GetCultureInfo(Language switch
            {
                ClientLanguage.French => "fr",
                ClientLanguage.German => "de",
                ClientLanguage.Japanese => "ja",
                _ => "en",
            });
        }
        catch (CultureNotFoundException)
        {
            Culture = CultureInfo.InvariantCulture;
        }

        Comparer = StringComparer.Create(Culture, ignoreCase: true);
    }

    /// <summary>Picks the text of the current language. English is used when a translation is missing.</summary>
    private static string T(string en, string fr, string de, string ja)
    {
        var text = Language switch
        {
            ClientLanguage.French => fr,
            ClientLanguage.German => de,
            ClientLanguage.Japanese => ja,
            _ => en,
        };
        return string.IsNullOrEmpty(text) ? en : text;
    }

    /// <summary>The first letter in upper case, by the rules of the interface language.</summary>
    public static string Capitalized(string text)
        => text.Length > 0 && char.IsLower(text[0]) ? char.ToUpper(text[0], Culture) + text[1..] : text;

    /// <summary>
    /// Resolves the declension markers of German nouns: the sheets hold "klein[a] Ratte" and the
    /// game turns it into "kleine Ratte". Gender is the sheet's Pronoun column (0 masculine,
    /// 1 feminine, 2 neuter). The result is the nominative singular without an article.
    /// Names in the other languages have no such markers and are returned as they are.
    /// </summary>
    public static string Noun(string singular, int gender)
    {
        if (Language != ClientLanguage.German || !singular.Contains('['))
            return singular;

        var (adjectiveEnding, article) = gender switch
        {
            1 => ("e", "die"),
            2 => ("es", "das"),
            _ => ("er", "der"),
        };

        // After an article the adjective takes the weak ending: "Gyges der Große", not "der Großer".
        if (singular.Contains("[t]"))
            adjectiveEnding = "e";

        return singular.Replace("[a]", adjectiveEnding).Replace("[t]", article).Replace("[p]", string.Empty);
    }

    /// <summary>"Heavensward (3.x)", with the expansion's name taken from the game.</summary>
    public static string Expansion(int majorPatch)
    {
        // ExVersion starts at 0 for A Realm Reborn, whose patches are 2.x.
        var name = majorPatch >= 2 ? Sheet<ExVersion>()?.GetRowOrDefault((uint)(majorPatch - 2))?.Name.ExtractText() : null;
        return string.IsNullOrEmpty(name) ? PatchNumber($"{majorPatch}.x") : $"{name} ({majorPatch}.x)";
    }

    /// <summary>"3.x Heavensward": the expansion in the filter, number first so that the list lines up.</summary>
    public static string ExpansionFilter(int majorPatch)
    {
        var name = majorPatch >= 2 ? Sheet<ExVersion>()?.GetRowOrDefault((uint)(majorPatch - 2))?.Name.ExtractText() : null;
        return string.IsNullOrEmpty(name) ? PatchNumber($"{majorPatch}.x") : $"{majorPatch}.x {name}";
    }

    /// <summary>A place name in the client's language, read from the game's PlaceName sheet.</summary>
    private static string Place(uint placeNameId, string english)
        => PlaceNames.GetOrAdd(placeNameId, id =>
        {
            var name = Sheet<PlaceName>()?.GetRowOrDefault(id)?.Name.ExtractText();
            return string.IsNullOrEmpty(name) ? english : name;
        });

    private static Lumina.Excel.ExcelSheet<TRow>? Sheet<TRow>()
        where TRow : struct, Lumina.Excel.IExcelRow<TRow>
    {
        try
        {
            return data?.GetExcelSheet<TRow>();
        }
        catch (Exception)
        {
            return null; // The English text is used instead.
        }
    }
}
