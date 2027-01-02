using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // The row ids of MonsterNote are the class (or a million times the grand company) followed by
    // the number of the entry, from 1. The logs of the grand companies come after those of the
    // first eight classes in the game client.
    private const uint HuntingLogClassFactor = 10000;
    private const uint HuntingLogCompanyFactor = 1000000;
    private const int FirstCompanyHuntingLog = 7;
    private const uint Rogue = 29;

    // MapMarker.DataType of the markers that stand for an aetheryte.
    private const byte AetheryteMarker = 3;

    /// <summary>
    /// The monsters of the hunting log, class by class then the grand companies, in the order of
    /// its entries. One collectable per monster to slay: an entry asks for up to four of them.
    ///
    /// The log names a zone and a place in it for a monster, not where it stands. The data set of
    /// the monster spawns gives that: of the spawns of the monster in the zone, the one closest to
    /// the place the log names, by the marker the map has of that place.
    /// </summary>
    private void LoadHuntingLog()
    {
        var classes = data.GetExcelSheet<ClassJob>();
        var aetherytes = new AetheryteFinder(data);
        var territories = data.GetExcelSheet<TerritoryType>();
        var markers = data.GetSubrowExcelSheet<MapMarker>();
        var spawns = CsvLoader.LoadResource<MobSpawnPosition>(CsvLoader.MobSpawnResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage)
            .ToLookup(spawn => spawn.BNpcNameId);

        // Where a monster stands in a zone (PlaceName row), near a place of it (PlaceName row, 0 for
        // none): the spawn closest to the marker of that place, the first one without a marker.
        // Null when the data set has no spawn of the monster in the zone.
        (TerritoryType Territory, Map Map, float X, float Y)? Spawn(uint monster, uint zone, uint location)
        {
            (TerritoryType Territory, Map Map, float X, float Y)? best = null;
            var shortest = double.MaxValue;
            foreach (var spawn in spawns[monster])
            {
                if (territories.GetRowOrDefault(spawn.TerritoryTypeId) is not { } territory || territory.PlaceName.RowId != zone
                    || territory.Map.ValueNullable is not { SizeFactor: not 0 } map)
                    continue;

                // A marker is placed in pixels of the map picture, 2048 wide whatever its scale.
                var distance = 0.0;
                if (location != 0 && markers.HasRow(map.MapMarkerRange)
                    && markers.GetRow(map.MapMarkerRange).Where(m => m.PlaceNameSubtext.RowId == location).Cast<MapMarker?>().FirstOrDefault() is { } marker)
                {
                    var scale = map.SizeFactor / 100.0;
                    distance = Math.Pow((41.0 / scale * (marker.X / 2048.0)) + 1.0 - spawn.Position.X, 2) + Math.Pow((41.0 / scale * (marker.Y / 2048.0)) + 1.0 - spawn.Position.Y, 2);
                }

                if (distance < shortest)
                    (best, shortest) = ((territory, map, spawn.Position.X, spawn.Position.Y), distance);
            }

            return best;
        }

        foreach (var row in data.GetExcelSheet<MonsterNote>())
        {
            var company = row.RowId >= HuntingLogCompanyFactor;
            var owner = row.RowId / (company ? HuntingLogCompanyFactor : HuntingLogClassFactor);
            var number = (int)(row.RowId % HuntingLogClassFactor) - 1;
            var index = company ? FirstCompanyHuntingLog + (int)owner : (int)(classes.GetRowOrDefault(owner)?.MonsterNote.RowId ?? uint.MaxValue);
            if (number < 0 || index < 0)
                continue;

            var (rank, position) = (number / HuntingLogState.EntriesPerRank, number % HuntingLogState.EntriesPerRank);
            var entryName = row.Name.ExtractText();

            // The grand companies have fewer ranks than the classes: their last rows have no target.
            for (var i = 0; i < row.MonsterNoteTarget.Count; i++)
            {
                if (row.MonsterNoteTarget[i].RowId == 0 || row.MonsterNoteTarget[i].ValueNullable is not { } target || target.BNpcName.ValueNullable is not { } monster)
                    continue;

                var (slot, kills) = (i, row.Count[i]);
                var collectable = Add(
                    CollectionKind.HuntingLog, (row.RowId * 10) + (uint)i, Title(monster.Singular.ExtractText(), monster.Pronoun), (uint)Math.Max(0, target.Icon),
                    _ => HuntingLogState.Kills(index, rank, position, slot, kills) >= kills);
                if (collectable == null)
                    continue;

                collectable.LogEntry = entryName;
                collectable.Progress = () => HuntingLogState.Kills(index, rank, position, slot, kills);
                collectable.ProgressGoal = kills;

                // Up to three places, each a zone then a place inside it as the log of the game gives
                // them. The first ones are often empty, and the monsters that have no zone (those of
                // a dungeon) only have the place.
                var places = new List<Place>();
                var named = new HashSet<(string Zone, string Location)>();
                for (var p = 0; p < Math.Min(target.PlaceNameZone.Count, target.PlaceNameLocation.Count); p++)
                {
                    var (zone, location) = (target.PlaceNameZone[p], target.PlaceNameLocation[p]);
                    var names = new[] { zone, location }
                        .Select(place => place.ValueNullable?.Name.ExtractText() ?? string.Empty)
                        .Where(name => name.Length > 0).Distinct().ToList();
                    if (names.Count == 0 || !named.Add((names[0], names.ElementAtOrDefault(1) ?? string.Empty)))
                        continue;

                    // The place in the zone, then where the monster stands there: "Bentbranch (23.4, 18.2)".
                    var inZone = names.ElementAtOrDefault(1) ?? string.Empty;
                    if (Spawn(monster.RowId, zone.RowId, location.RowId) is { } spawn)
                    {
                        var coordinates = string.Create(CultureInfo.InvariantCulture, $"({spawn.X:0.0}, {spawn.Y:0.0})");
                        var near = aetherytes.Nearest(spawn.Territory, spawn.Map, spawn.X, spawn.Y);
                        places.Add(new Place(
                            names[0], inZone.Length == 0 ? coordinates : $"{inZone} {coordinates}",
                            near?.RowId ?? 0, near?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty)
                        {
                            Spot = new MapSpot(spawn.Territory.RowId, spawn.Map.RowId, spawn.X, spawn.Y),
                        });
                        continue;
                    }

                    var aetheryte = aetherytes.Nearest(zone.RowId, location.RowId);
                    places.Add(new Place(
                        names[0], inZone,
                        aetheryte?.RowId ?? 0, aetheryte?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty));
                }

                collectable.SourceType = SourceType.Monsters;
                collectable.Places = places;

                // The log came with A Realm Reborn, the rogue's with the class.
                collectable.Patch = !company && owner == Rogue ? 2.4m : 2.0m;
            }
        }
    }

    /// <summary>
    /// Finds the aetheryte closest to a place of a zone, going by the markers of the zone's map:
    /// the aetherytes and the named places are both on it.
    /// </summary>
    private sealed class AetheryteFinder(IDataManager data)
    {
        private readonly Dictionary<uint, List<MapMarker>> markersByZone = [];
        private Dictionary<uint, Aetheryte>? aetheryteByTerritory;
        private Dictionary<string, Aetheryte?>? aetheryteByArea;

        /// <summary>
        /// The aetheryte closest to a point of a map, given as the coordinates the map shows. When
        /// the map has none, the one of the zone, or the one its aethernet leads to (the upper
        /// decks of Limsa Lominsa are reached from the aetheryte of the lower decks). Failing
        /// those, the one the game gives as the way into the zone (Tuliyollal for the Phantom
        /// Village), or the one the whole area of the zone is reached from (see <see cref="OfArea"/>),
        /// or the one written by hand for its kind of zone (see <see cref="ManualData.WaysIntoKinds"/>).
        /// </summary>
        public Aetheryte? Nearest(TerritoryType territory, Map map, double x, double y)
        {
            var aetherytes = data.GetExcelSheet<Aetheryte>();
            var markers = data.GetSubrowExcelSheet<MapMarker>();
            if (map.SizeFactor != 0 && markers.HasRow(map.MapMarkerRange))
            {
                // A marker is placed in pixels of the map picture, 2048 wide whatever its scale.
                var scale = map.SizeFactor / 100.0;
                Aetheryte? nearest = null;
                var shortest = double.MaxValue;
                foreach (var marker in markers.GetRow(map.MapMarkerRange))
                {
                    if (marker.DataType != AetheryteMarker || aetherytes.GetRowOrDefault(marker.DataKey.RowId) is not { IsAetheryte: true } aetheryte)
                        continue;

                    var distance = Math.Pow((41.0 / scale * (marker.X / 2048.0)) + 1.0 - x, 2) + Math.Pow((41.0 / scale * (marker.Y / 2048.0)) + 1.0 - y, 2);
                    if (distance < shortest)
                        (nearest, shortest) = (aetheryte, distance);
                }

                if (nearest != null)
                    return nearest;
            }

            if (aetheryteByTerritory == null)
            {
                aetheryteByTerritory = [];
                var byNetwork = new Dictionary<byte, Aetheryte>();
                foreach (var aetheryte in aetherytes.Where(a => a.IsAetheryte))
                {
                    aetheryteByTerritory.TryAdd(aetheryte.Territory.RowId, aetheryte);
                    if (aetheryte.AethernetGroup != 0)
                        byNetwork.TryAdd(aetheryte.AethernetGroup, aetheryte);
                }

                foreach (var shard in aetherytes.Where(a => !a.IsAetheryte && a.AethernetGroup != 0))
                {
                    if (byNetwork.TryGetValue(shard.AethernetGroup, out var main))
                        aetheryteByTerritory.TryAdd(shard.Territory.RowId, main);
                }
            }

            if (aetheryteByTerritory.TryGetValue(territory.RowId, out var known))
                return known;

            return WayInto(territory) ?? OfArea(territory) ?? OfKind(territory);
        }

        /// <summary>The aetheryte written by hand for the kind of a zone, null when there is none.</summary>
        private Aetheryte? OfKind(TerritoryType territory)
            => ManualData.WaysIntoKinds.TryGetValue(territory.TerritoryIntendedUse.RowId, out var id) && data.GetExcelSheet<Aetheryte>().GetRowOrDefault(id) is { IsAetheryte: true } aetheryte ? aetheryte : null;

        /// <summary>The aetheryte the game gives as the way into a zone that has none of its own.</summary>
        private static Aetheryte? WayInto(TerritoryType territory)
            => territory.Aetheryte.RowId != 0 && territory.Aetheryte.ValueNullable is { IsAetheryte: true } aetheryte ? aetheryte : null;

        /// <summary>
        /// The aetheryte the area of a zone is reached from, when every zone of the area that
        /// gives a way in gives the same one: the South Horn gives none, but the Phantom Village
        /// and the ship that lead to it are both reached from Tuliyollal. An area whose zones are
        /// reached from several aetherytes (the First, for the Bozjan southern front) gives none.
        /// </summary>
        private Aetheryte? OfArea(TerritoryType territory)
        {
            if (aetheryteByArea == null)
            {
                aetheryteByArea = [];
                foreach (var other in data.GetExcelSheet<TerritoryType>())
                {
                    if (AreaOf(other) is not { } area || WayInto(other) is not { } aetheryte)
                        continue;

                    if (!aetheryteByArea.TryGetValue(area, out var first))
                        aetheryteByArea[area] = aetheryte;
                    else if (first?.RowId != aetheryte.RowId)
                        aetheryteByArea[area] = null;
                }
            }

            return AreaOf(territory) is { } key ? aetheryteByArea.GetValueOrDefault(key) : null;
        }

        /// <summary>The area of a zone: the folder its level is filed under ("ex5/03_ocn_o6" for the Occult Crescent).</summary>
        private static string? AreaOf(TerritoryType territory)
        {
            var parts = territory.Bg.ExtractText().Split('/');
            return parts.Length > 2 ? $"{parts[0]}/{parts[1]}" : null;
        }

        public Aetheryte? Nearest(uint zone, uint location)
        {
            if (zone == 0)
                return null;

            if (!markersByZone.TryGetValue(zone, out var markers))
                markersByZone[zone] = markers = MarkersOf(zone);

            var candidates = markers.Where(m => m.DataType == AetheryteMarker).ToList();
            if (candidates.Count == 0)
                return null;

            // Without a marker for the place, any aetheryte of the zone is as good as another.
            var chosen = candidates[0];
            if (location != 0 && markers.Where(m => m.PlaceNameSubtext.RowId == location).Cast<MapMarker?>().FirstOrDefault() is { } place)
                chosen = candidates.MinBy(m => Math.Pow(m.X - place.X, 2) + Math.Pow(m.Y - place.Y, 2));

            return data.GetExcelSheet<Aetheryte>().GetRowOrDefault(chosen.DataKey.RowId);
        }

        /// <summary>The markers of the first map of the zone that shows an aetheryte one can teleport to.</summary>
        private List<MapMarker> MarkersOf(uint zone)
        {
            var allMarkers = data.GetSubrowExcelSheet<MapMarker>();
            var aetherytes = data.GetExcelSheet<Aetheryte>();
            foreach (var territory in data.GetExcelSheet<TerritoryType>().Where(t => t.PlaceName.RowId == zone))
            {
                if (territory.Map.ValueNullable is not { } map || !allMarkers.HasRow(map.MapMarkerRange))
                    continue;

                var markers = allMarkers.GetRow(map.MapMarkerRange)
                    .Where(m => m.DataType != AetheryteMarker || aetherytes.GetRowOrDefault(m.DataKey.RowId) is { IsAetheryte: true })
                    .ToList();
                if (markers.Any(m => m.DataType == AetheryteMarker))
                    return markers;
            }

            return [];
        }
    }
}

/// <summary>
/// Progress of the hunting log, which the unlock state of Dalamud does not cover: it is read
/// from the game client. A log (one per class or grand company) has ranks of ten entries; the
/// client only keeps the kill counts of the rank in progress, the ranks below it being complete.
/// </summary>
internal static unsafe class HuntingLogState
{
    public const int EntriesPerRank = 10;

    /// <param name="log">Index of the log, as in the MonsterNote column of the ClassJob sheet.</param>
    /// <param name="rank">Rank of the entry, from 0.</param>
    /// <param name="entry">Position of the entry in its rank, from 0.</param>
    /// <param name="target">Position of the monster in its entry, from 0.</param>
    /// <param name="required">Kills asked of that monster.</param>
    /// <returns>The kills done, from 0 to <paramref name="required"/>.</returns>
    public static int Kills(int log, int rank, int entry, int target, byte required)
    {
        var manager = MonsterNoteManager.Instance();
        if (manager == null)
            return 0;

        var logs = manager->RankData;
        if (log < 0 || log >= logs.Length)
            return 0;

        ref var progress = ref logs[log];
        if (rank != progress.Rank)
            return rank < progress.Rank ? required : 0;

        var kills = progress.RankData[entry].Counts;
        return target < kills.Length ? Math.Min(kills[target], required) : 0;
    }
}
