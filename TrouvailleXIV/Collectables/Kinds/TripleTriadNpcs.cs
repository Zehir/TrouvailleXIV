using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // The card with a star the game puts above the head of a Triple Triad opponent: NPCs have no icon of their own.
    private const uint TripleTriadNpcIcon = 71302;

    // TripleTriadResident.Order of the rows the game leaves out of its list (unused rows, second copies of an opponent).
    private const ushort UnlistedTripleTriadNpc = ushort.MaxValue;

    // Level.Type of the rows that place an NPC.
    private const byte ENpcLevel = 8;

    // Words English leaves in lower case inside a name ("Jonas of the Three Spades").
    private static readonly HashSet<string> EnglishSmallWords = new(StringComparer.Ordinal) { "a", "an", "and", "of", "the" };

    /// <summary>
    /// The cards the Triple Triad opponents can give, each as the item that unlocks it, with where
    /// its opponent stands: what <see cref="SourceFinder"/> makes the duels of a card of.
    /// </summary>
    internal List<(uint ItemId, Place Place)> CardDuels { get; } = [];

    /// <summary>
    /// The Triple Triad opponents, in the order of the game's list. A row of the TripleTriad sheet is
    /// an event handler: the NPC is the one whose ENpcBase row carries that handler.
    ///
    /// Nothing dates an opponent: its patch is the one of the oldest card it can give (see
    /// EarliestPatch), by the data set of the item patches, in the expansion of its zone or of the
    /// quests it asks for, whichever is the latest. It is the right expansion, and an estimate of
    /// the patch: an opponent that came with cards older than itself is dated too early.
    /// </summary>
    private void LoadTripleTriadNpcs()
    {
        var listed = data.GetExcelSheet<TripleTriadResident>()
            .Where(r => r.Order != UnlistedTripleTriadNpc)
            .OrderBy(r => r.Order)
            .Select(r => r.RowId)
            .ToList();
        var wanted = listed.ToHashSet();

        // Some opponents have several ENpcBase rows (one per state of the place they stand in).
        var npcs = new Dictionary<uint, List<uint>>();
        foreach (var npc in data.GetExcelSheet<ENpcBase>())
        {
            foreach (var handler in npc.ENpcData)
            {
                if (!wanted.Contains(handler.RowId))
                    continue;

                if (!npcs.TryGetValue(handler.RowId, out var rows))
                    npcs[handler.RowId] = rows = [];
                rows.Add(npc.RowId);
            }
        }

        var candidates = npcs.Values.SelectMany(rows => rows).ToHashSet();
        var places = new Dictionary<uint, Level>();
        foreach (var level in data.GetExcelSheet<Level>())
        {
            if (level.Type == ENpcLevel && candidates.Contains(level.Object.RowId))
                places.TryAdd(level.Object.RowId, level);
        }

        var residents = data.GetExcelSheet<ENpcResident>();
        var aetherytes = new AetheryteFinder(data);
        var matches = data.GetExcelSheet<Lumina.Excel.Sheets.TripleTriad>();
        var patches = CsvLoader.LoadResource<ItemPatch>(CsvLoader.ItemPatchResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage);
        foreach (var id in listed)
        {
            if (!npcs.TryGetValue(id, out var rows))
                continue;

            // The row the game places in the world, when there is one.
            var npcId = rows.FirstOrDefault(places.ContainsKey, rows[0]);
            if (residents.GetRowOrDefault(npcId) is not { } resident)
                continue;

            var opponent = Add(
                CollectionKind.TripleTriadNpcs, id, NpcName(resident.Singular.ExtractText(), resident.Pronoun), TripleTriadNpcIcon,
                _ => TripleTriadNpcState.IsBeaten(id));
            if (opponent == null)
                continue;

            opponent.SourceType = SourceType.GoldSaucer;

            // ExVersion and Expansion start at 0 for A Realm Reborn (2.x).
            var expansion = 2;
            if (places.TryGetValue(npcId, out var place))
            {
                opponent.SourceDetail = Whereabouts(place);
                expansion += (int)(place.Territory.ValueNullable?.ExVersion.RowId ?? 0);
            }

            if (matches.GetRowOrDefault(id) is not { } match)
                continue;

            // Where the opponent stands is the place of the duel each of its cards is won in.
            if (places.TryGetValue(npcId, out var stands) && NpcPlace(stands, aetherytes) is { } duel)
            {
                foreach (var card in match.ItemPossibleReward)
                {
                    if (card.RowId != 0)
                        CardDuels.Add((card.RowId, duel));
                }
            }

            foreach (var quest in match.PreviousQuest)
            {
                if (quest.RowId != 0 && quest.ValueNullable is { } required)
                    expansion = Math.Max(expansion, (int)required.Expansion.RowId + 2);
            }

            opponent.ExpansionWithoutPatch = expansion;
            opponent.Patch = EarliestPatch(patches, match.ItemPossibleReward.Select(card => card.RowId), expansion);
        }
    }

    /// <summary>Where an NPC stands (ENpcResident row), by the Level sheet: empty when the sheet does not place it.</summary>
    internal IReadOnlyList<Place> NpcPlaces(uint npcId)
    {
        var aetherytes = new AetheryteFinder(data);
        foreach (var level in data.GetExcelSheet<Level>())
        {
            if (level.Type == ENpcLevel && level.Object.RowId == npcId && NpcPlace(level, aetherytes) is { } place)
                return [place];
        }

        return [];
    }

    /// <summary>
    /// Most opponents have a proper name, which is kept as it is; a few are common nouns ("idle imperial").
    /// English capitalises their words like the game's nameplates do, the other languages only the first one.
    /// </summary>
    private string NpcName(string singular, int gender)
    {
        if (!titleCase)
            return Loc.Capitalized(Loc.Noun(singular, gender));

        var words = singular.Split(' ');
        for (var i = 0; i < words.Length; i++)
        {
            if (i == 0 || !EnglishSmallWords.Contains(words[i]))
                words[i] = Loc.Capitalized(words[i]);
        }

        return string.Join(' ', words);
    }

    /// <summary>"Central Thanalan (19.1, 20.4)": the zone and the map coordinates of a Level row.</summary>
    private static string Whereabouts(Level level)
    {
        var zone = level.Territory.ValueNullable?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
        var map = level.Map.ValueNullable ?? level.Territory.ValueNullable?.Map.ValueNullable;
        if (zone.Length == 0)
            zone = map?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;

        if (map is not { SizeFactor: not 0 } m)
            return zone;

        // The vertical axis of a map is the Z axis of the world.
        var coordinates = string.Create(CultureInfo.InvariantCulture, $"({MapCoordinate(level.X, m.OffsetX, m.SizeFactor):0.0}, {MapCoordinate(level.Z, m.OffsetY, m.SizeFactor):0.0})");
        return zone.Length == 0 ? coordinates : $"{zone} {coordinates}";
    }

    /// <summary>A world position turned into the coordinate the map shows, cut to one decimal like the game does.</summary>
    private static double MapCoordinate(float world, short offset, ushort sizeFactor)
    {
        var scale = sizeFactor / 100.0;
        var coordinate = (41.0 / scale * (((world + offset) * scale + 1024.0) / 2048.0)) + 1.0;
        return Math.Floor(coordinate * 10.0) / 10.0;
    }
}

/// <summary>What Dalamud's IUnlockState does not cover for the Triple Triad opponents.</summary>
internal static unsafe class TripleTriadNpcState
{
    /// <summary>
    /// True once the character has beaten this opponent. The id is the row id of the TripleTriad sheet
    /// (the game finds the opponent's place in its list by itself). False when nobody is logged in.
    /// </summary>
    public static bool IsBeaten(uint tripleTriadId)
    {
        var state = UIState.Instance();
        return state != null && state->IsTripleTriadNpcBeaten(tripleTriadId);
    }
}
