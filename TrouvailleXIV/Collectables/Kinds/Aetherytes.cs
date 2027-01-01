using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lumina.Excel.Sheets;
using UIState = FFXIVClientStructs.FFXIV.Client.Game.UI.UIState;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // The first two rows of the Aetheryte sheet are not aetherytes: they only hold the names the
    // game gives to the two sorts, "aetheryte" and "aethernet shard".
    private const uint AetheryteTermRow = 0;
    private const uint AethernetShardTermRow = 1;

    // Icons of the map markers of an aetheryte and of an aethernet shard.
    private const uint AetheryteMapIcon = 60453;
    private const uint AethernetShardMapIcon = 60430;

    // The ids are the place of the aetheryte in the Teleport window (its Order), then for a shard
    // its row, so that the default sort follows the window, each city before its shards.
    private const uint AetheryteOrderFactor = 10000;

    // MapMarker.DataType of the markers that stand for an aetheryte (DataKey is its row) and for
    // an aethernet shard (DataKey is the row of its name, a PlaceName).
    private const byte AetheryteMarkerType = 3;
    private const byte AethernetShardMarkerType = 4;

    /// <summary>
    /// The aetherytes the character attunes to: those of the Teleport window, in its order (region
    /// by region), each city followed by the shards of its aethernet. Where tells the two apart.
    ///
    /// Left out: the rows nobody attunes to. Those are the estate halls of the housing wards (no
    /// aethernet), and the ways out of an aethernet that are not shards (the city gates, the
    /// airship landings, Gangos, the Phantom Village: Invisible in the sheet).
    /// </summary>
    private void LoadAetherytes()
    {
        var sheet = data.GetExcelSheet<Aetheryte>();
        var aetheryteTerm = AetheryteTerm(AetheryteTermRow);
        var shardTerm = AetheryteTerm(AethernetShardTermRow);

        // The aetheryte a shard belongs to, by the aethernet they share.
        var cities = new Dictionary<byte, Collectable>();
        var cityRows = new Dictionary<byte, Aetheryte>();

        foreach (var row in sheet.Where(r => r.IsAetheryte && !r.Invisible && r.Order != 0).OrderBy(r => r.Order))
        {
            var aetheryte = AddAetheryte(row, row.Order * AetheryteOrderFactor, row.PlaceName.ValueNullable?.Name.ExtractText(), AetheryteMapIcon, aetheryteTerm);
            if (aetheryte == null)
                continue;

            aetheryte.Places = AetherytePlace(row, row, aetheryte);
            if (row.AethernetGroup != 0 && cities.TryAdd(row.AethernetGroup, aetheryte))
                cityRows[row.AethernetGroup] = row;
        }

        foreach (var row in sheet.Where(r => !r.IsAetheryte && !r.Invisible && r.AethernetGroup != 0))
        {
            // A shard without an aetheryte to reach its aethernet from is not one of a city.
            if (!cities.TryGetValue(row.AethernetGroup, out var city))
                continue;

            var cityRow = cityRows[row.AethernetGroup];
            var shard = AddAetheryte(row, (cityRow.Order * AetheryteOrderFactor) + row.RowId, row.AethernetName.ValueNullable?.Name.ExtractText(), AethernetShardMapIcon, shardTerm);
            if (shard != null)
                shard.Places = AetherytePlace(row, cityRow, city);
        }

        // Back in the order of the ids: each city followed by its shards.
        byKind[CollectionKind.Aetherytes].Sort((a, b) => a.Id.CompareTo(b.Id));
    }

    private Collectable? AddAetheryte(Aetheryte row, uint id, string? name, uint icon, string term)
    {
        var rowId = row.RowId;
        var collectable = Add(CollectionKind.Aetherytes, id, name ?? string.Empty, icon, _ => AetheryteState.IsAttuned(rowId));
        if (collectable == null)
            return null;

        collectable.SourceType = SourceType.Other;
        collectable.SourceDetail = term;
        if (AetheryteSpot(row) is { } spot)
        {
            collectable.SourceSpot = spot;
            collectable.SourceSpotText = string.Create(CultureInfo.InvariantCulture, $"({spot.X:0.0}, {spot.Y:0.0})");
        }

        // The sheets give the expansion of a zone, not its patch. ExVersion starts at 0 for A Realm Reborn (2.x).
        if (row.Territory.ValueNullable is { } territory)
            collectable.ExpansionWithoutPatch = (int)territory.ExVersion.RowId + 2;

        return collectable;
    }

    /// <summary>
    /// Where an aetheryte or a shard stands, by its marker on the map: the sheets give it no
    /// position in the world. The map is the one of its row, else the one of its zone, else any
    /// map of its zone (the cities with two maps). The marker is the symbol the map draws, so the
    /// coordinates can be a tenth off those of the crystal itself.
    /// </summary>
    private MapSpot? AetheryteSpot(Aetheryte row)
    {
        if (row.Territory.ValueNullable is not { } territory)
            return null;

        var (type, key) = row.IsAetheryte ? (AetheryteMarkerType, row.RowId) : (AethernetShardMarkerType, row.AethernetName.RowId);
        var markers = data.GetSubrowExcelSheet<MapMarker>();
        MapSpot? On(Map map)
        {
            if (map.SizeFactor == 0 || !markers.HasRow(map.MapMarkerRange))
                return null;

            foreach (var marker in markers.GetRow(map.MapMarkerRange))
            {
                if (marker.DataType != type || marker.DataKey.RowId != key)
                    continue;

                // A marker is placed in pixels of the map picture, 2048 wide whatever its scale.
                // Cut to one decimal like the game does.
                var scale = map.SizeFactor / 100.0;
                double Coordinate(int pixels) => Math.Floor(((41.0 / scale * (pixels / 2048.0)) + 1.0) * 10.0) / 10.0;
                return new MapSpot(territory.RowId, map.RowId, (float)Coordinate(marker.X), (float)Coordinate(marker.Y));
            }

            return null;
        }

        if (row.Map.RowId != 0 && row.Map.ValueNullable is { } own && On(own) is { } onOwn)
            return onOwn;
        if (territory.Map.ValueNullable is { } main && On(main) is { } onMain)
            return onMain;

        return data.GetExcelSheet<Map>().Where(m => m.TerritoryType.RowId == territory.RowId).Select(On).FirstOrDefault(spot => spot != null);
    }

    /// <summary>The name the game gives to a sort of aetheryte, from one of the two rows that hold them.</summary>
    private string AetheryteTerm(uint termRow)
        => data.GetExcelSheet<Aetheryte>().GetRowOrDefault(termRow) is { } row ? Title(row.Singular.ExtractText(), row.Pronoun) : string.Empty;

    /// <summary>
    /// The zone of an aetheryte or of a shard, with the aetheryte to teleport to: itself, or for a
    /// shard the one of its city.
    /// </summary>
    private static IReadOnlyList<Place> AetherytePlace(Aetheryte row, Aetheryte destination, Collectable destinationEntry)
    {
        var zone = row.Territory.ValueNullable?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
        if (zone.Length == 0)
            return [];

        return new AttunedPlace(
            new Place(zone, string.Empty, destination.RowId, destination.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty),
            destinationEntry);
    }

    /// <summary>
    /// The one place of an aetheryte. Its teleport button is there only while the character is
    /// attuned to the aetheryte it leads to: the Teleporter plugin ignores, without a word, a
    /// request for an aetheryte the Teleport window does not list.
    /// </summary>
    private sealed class AttunedPlace(Place place, Collectable destination) : IReadOnlyList<Place>
    {
        private readonly Place withoutTeleport = place with { AetheryteId = 0, AetheryteName = string.Empty };

        public int Count => 1;

        public Place this[int index]
            => index != 0 ? throw new ArgumentOutOfRangeException(nameof(index)) : destination.Owned ? place : withoutTeleport;

        public IEnumerator<Place> GetEnumerator()
        {
            yield return this[0];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

/// <summary>
/// Which aetherytes and aethernet shards the character is attuned to, which the unlock state of
/// Dalamud does not cover: it is read from the game client, which holds it for the whole sheet
/// wherever the character stands.
/// </summary>
internal static unsafe class AetheryteState
{
    /// <param name="aetheryte">The row of the Aetheryte sheet.</param>
    public static bool IsAttuned(uint aetheryte)
    {
        var state = UIState.Instance();
        return state != null && state->IsAetheryteUnlocked(aetheryte);
    }
}
