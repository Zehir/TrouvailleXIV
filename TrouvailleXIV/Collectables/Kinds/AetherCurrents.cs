using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // The main menu icon of the Aether Currents window: the currents have no icon of their own.
    private const uint AetherCurrentIcon = 64;

    // Level.Type of the rows that place an event object.
    private const byte EObjLevel = 45;

    // The row ids of AetherCurrent are event handler ids: this type, then the number of the current.
    private const uint AetherCurrentHandlerType = 0x2B;

    /// <summary>
    /// The aether currents, zone by zone, those of the field then those a quest gives. A zone is an
    /// AetherCurrentCompFlgSet row, which lists its currents in the slots of the game's window: the
    /// quest ones, then the field ones, with empty slots where currents were removed.
    /// </summary>
    private void LoadAetherCurrents()
    {
        // A field current is an event object, which the Level sheet places.
        var objects = new Dictionary<uint, uint>();
        foreach (var eobj in data.GetExcelSheet<EObj>())
        {
            if (eobj.Data.RowId >> 16 == AetherCurrentHandlerType)
                objects.TryAdd(eobj.RowId, eobj.Data.RowId);
        }

        var spots = new Dictionary<uint, Level>();
        foreach (var level in data.GetExcelSheet<Level>())
        {
            if (level.Type == EObjLevel && objects.TryGetValue(level.Object.RowId, out var current))
                spots.TryAdd(current, level);
        }

        var aetherytes = new AetheryteFinder(data);
        var residents = data.GetExcelSheet<ENpcResident>();

        // The sheet has the zones in the order of the story. The window has them region by region,
        // which is the order their currents were numbered in. The flight of A Realm Reborn is a
        // row too, under Mor Dhona, with the quest that gives it as its only current: it is not
        // in the window, and has no aether current.
        var zones = data.GetExcelSheet<AetherCurrentCompFlgSet>()
            .Where(set => set.Territory.RowId != 0 && set.Territory.ValueNullable is { ExVersion.RowId: not 0 })
            .Select(set => (Territory: set.Territory.Value, Currents: set.AetherCurrents.Where(c => c.RowId != 0 && c.ValueNullable != null).Select(c => c.Value).ToList()))
            .Where(zone => zone.Currents.Count > 0)
            .OrderBy(zone => zone.Currents.Min(c => c.RowId));

        foreach (var (territory, currents) in zones)
        {
            var zone = territory.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
            var expansion = (int)territory.ExVersion.RowId + 2;

            var number = 0;
            foreach (var row in currents.Where(c => c.Quest.RowId == 0))
            {
                number++;
                var current = Add(CollectionKind.AetherCurrents, row.RowId, Loc.AetherCurrentField(zone, number), AetherCurrentIcon, u => u.IsAetherCurrentUnlocked(row));
                if (current == null)
                    continue;

                current.SourceType = SourceType.Other;
                current.SourceDetail = Loc.AetherCurrentInField;
                current.ExpansionWithoutPatch = expansion;
                current.Places = [spots.TryGetValue(row.RowId, out var level) ? PlaceOf(level, string.Empty, aetherytes, territory) : ZoneOf(territory, aetherytes)];
            }

            number = 0;
            foreach (var row in currents.Where(c => c.Quest.RowId != 0))
            {
                number++;
                var current = Add(CollectionKind.AetherCurrents, row.RowId, Loc.AetherCurrentQuest(zone, number), AetherCurrentIcon, u => u.IsAetherCurrentUnlocked(row));
                if (current == null)
                    continue;

                var quest = row.Quest.ValueNullable;
                current.SourceType = SourceType.Quest;
                current.SourceDetail = SourceFinder.Clean(quest?.Name.ExtractText() ?? string.Empty);
                current.SourceQuestId = row.Quest.RowId;
                current.ExpansionWithoutPatch = expansion;

                // The place is where the quest starts, which is not always the zone of the current.
                if (quest is { IssuerLocation.RowId: not 0 } q && q.IssuerLocation.ValueNullable is { } start)
                {
                    var giver = residents.GetRowOrDefault(q.IssuerStart.RowId) is { } resident ? NpcName(resident.Singular.ExtractText(), resident.Pronoun) : string.Empty;
                    current.Places = [PlaceOf(start, giver, aetherytes, territory)];
                }
                else
                {
                    current.Places = [ZoneOf(territory, aetherytes)];
                }
            }
        }
    }

    /// <summary>
    /// The place of a Level row: its zone, its map coordinates after the name of what stands
    /// there, if any, and the closest aetheryte. The zone alone when the row cannot be put on a map.
    /// </summary>
    private static Place PlaceOf(Level level, string name, AetheryteFinder aetherytes, TerritoryType fallback)
    {
        if (level.Territory.ValueNullable is not { } territory || (level.Map.ValueNullable ?? territory.Map.ValueNullable) is not { SizeFactor: not 0 } map)
            return ZoneOf(fallback, aetherytes);

        return PlaceAt(territory, map, level.X, level.Z, name, aetherytes);
    }

    /// <summary>
    /// The place of a point of the world: its zone, its map coordinates after the name of what
    /// stands there, if any, and the closest aetheryte.
    /// </summary>
    /// <param name="worldX">The X axis of the world.</param>
    /// <param name="worldZ">The Z axis of the world, which is the vertical axis of a map.</param>
    private static Place PlaceAt(TerritoryType territory, Map map, float worldX, float worldZ, string name, AetheryteFinder aetherytes)
        => PlaceOnMap(territory, map, MapCoordinate(worldX, map.OffsetX, map.SizeFactor), MapCoordinate(worldZ, map.OffsetY, map.SizeFactor), name, aetherytes);

    /// <summary>
    /// The place of a point of a map, given as the coordinates the map shows: its zone, those
    /// coordinates after the name of what stands there, if any, and the closest aetheryte.
    /// </summary>
    private static Place PlaceOnMap(TerritoryType territory, Map map, double x, double y, string name, AetheryteFinder aetherytes)
    {
        var zone = territory.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
        if (zone.Length == 0)
            zone = map.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;

        var coordinates = string.Create(CultureInfo.InvariantCulture, $"({x:0.0}, {y:0.0})");
        var detail = name.Length == 0 ? coordinates : $"{name} {coordinates}";
        if (zone.Length == 0)
            (zone, detail) = (detail, string.Empty);

        var aetheryte = aetherytes.Nearest(territory, map, x, y);
        return new Place(zone, detail, aetheryte?.RowId ?? 0, aetheryte?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty)
        {
            Spot = new MapSpot(territory.RowId, map.RowId, (float)x, (float)y),
        };
    }

    private AetheryteFinder? zoneAetherytes;

    /// <summary>
    /// A zone (TerritoryType row) as a place, with the aetheryte it is reached from: where a coffer
    /// of a field operation is found. Null when the zone has no name.
    /// </summary>
    internal Place? ZonePlace(uint territoryId)
        => data.GetExcelSheet<TerritoryType>().GetRowOrDefault(territoryId) is { } territory
            && ZoneOf(territory, zoneAetherytes ??= new AetheryteFinder(data)) is { Name.Length: > 0 } place ? place : null;

    /// <summary>A zone as a place, with the aetheryte it is reached from: what is known of a current the sheets do not place.</summary>
    private static Place ZoneOf(TerritoryType territory, AetheryteFinder aetherytes)
    {
        var aetheryte = territory.Map.ValueNullable is { } map ? aetherytes.Nearest(territory, map, 0, 0) : null;
        return new Place(
            territory.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty, string.Empty,
            aetheryte?.RowId ?? 0, aetheryte?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty);
    }
}
