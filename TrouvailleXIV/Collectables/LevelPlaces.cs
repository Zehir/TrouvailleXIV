using System;
using System.Globalization;
using Lumina.Excel.Sheets;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// The places the collections share: a row of the Level sheet, a point of the world or of a map,
/// or a zone, turned into a <see cref="Place"/>.
/// </summary>
public sealed partial class CollectableCatalog
{
    // Level.Type of the rows that place an NPC.
    private const byte ENpcLevel = 8;

    // Level.Type of the rows that place an event object.
    private const byte EObjLevel = 45;

    private AetheryteFinder? zoneAetherytes;

    /// <summary>
    /// The map a Level row is put on: the one the row names, the one of its zone otherwise. False
    /// when the row has no zone, or no map coordinates can be worked out on.
    /// </summary>
    private static bool LevelMap(Level level, out TerritoryType territory, out Map map)
    {
        territory = default;
        map = default;
        if (level.Territory.ValueNullable is not { } zone || (level.Map.ValueNullable ?? zone.Map.ValueNullable) is not { SizeFactor: not 0 } found)
            return false;

        (territory, map) = (zone, found);
        return true;
    }

    /// <summary>
    /// The place of an NPC the sheets give as a Level row: its zone, then its name and its map
    /// coordinates, with the closest aetheryte. Null when the row is not an NPC on a known map.
    /// </summary>
    private Place? NpcPlace(Level level, AetheryteFinder aetherytes)
        => level.Type == ENpcLevel
            ? LevelPlace(level, data.GetExcelSheet<ENpcResident>().GetRowOrDefault(level.Object.RowId) is { } resident ? NpcName(resident.Singular.ExtractText(), resident.Pronoun) : string.Empty, aetherytes)
            : null;

    /// <summary>
    /// The place of what the sheets give as a Level row, an NPC or an object, under the name given:
    /// its zone, its map coordinates after that name, if any, and the closest aetheryte. Null when
    /// the row is not on a known map: the caller says what stands for it then. The type of the row
    /// is not looked at, and the name is the caller's: the row does not always name what stands there.
    /// </summary>
    private static Place? LevelPlace(Level level, string name, AetheryteFinder aetherytes)
        => LevelMap(level, out var territory, out var map) ? PlaceAt(territory, map, level.X, level.Z, name, aetherytes) : null;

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

    /// <summary>
    /// A zone (TerritoryType row) as a place, with the aetheryte it is reached from: where a coffer
    /// of a field operation is found. Null when the zone has no name.
    /// </summary>
    internal Place? ZonePlace(uint territoryId)
        => data.GetExcelSheet<TerritoryType>().GetRowOrDefault(territoryId) is { } territory
            && ZoneOf(territory, zoneAetherytes ??= new AetheryteFinder(data)) is { Name.Length: > 0 } place ? place : null;

    /// <summary>A zone as a place, with the aetheryte it is reached from: what is known of what the sheets do not put on a map.</summary>
    private static Place ZoneOf(TerritoryType territory, AetheryteFinder aetherytes)
    {
        var aetheryte = territory.Map.ValueNullable is { } map ? aetherytes.Nearest(territory, map, 0, 0) : null;
        return new Place(
            territory.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty, string.Empty,
            aetheryte?.RowId ?? 0, aetheryte?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty);
    }

    /// <summary>A world position turned into the coordinate the map shows, cut to one decimal like the game does.</summary>
    private static double MapCoordinate(float world, short offset, ushort sizeFactor)
    {
        var scale = sizeFactor / 100.0;
        var coordinate = (41.0 / scale * (((world + offset) * scale + 1024.0) / 2048.0)) + 1.0;
        return Math.Floor(coordinate * 10.0) / 10.0;
    }
}
