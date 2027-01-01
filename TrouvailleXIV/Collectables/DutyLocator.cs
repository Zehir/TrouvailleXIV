using System;
using System.Collections.Generic;
using System.Linq;
using Lumina.Excel.Sheets;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    private DutyLocator? dutyLocator;

    /// <summary>Where the duties are entered from. Built on first use, then shared: it reads the markers of every map.</summary>
    internal DutyLocator LocateDuties() => dutyLocator ??= new(this);

    /// <summary>
    /// Finds where a duty is entered from in the world, which its row does not say. A dungeon or an
    /// alliance raid has a marker on the map of the zone its entrance is in, named as the duty is.
    /// A deep dungeon is entered through an NPC, the one that runs its entrance script. A duty
    /// with neither (most trials and raids, which have no entrance) has no place.
    /// </summary>
    internal sealed class DutyLocator
    {
        // The icons (MapSymbol.Icon) of the markers that stand for the entrance of a duty.
        private const ushort DungeonMarkerIcon = 60414;
        private const ushort RaidMarkerIcon = 60428;

        // The CustomTalk an NPC enters a deep dungeon with is named "CtsDdd2Entrance_00824": the
        // number is the DeepDungeon row.
        private const string DeepDungeonScript = "CtsDdd";
        private const string EntranceScript = "Entrance";

        // A marker is placed in pixels of the map picture, 2048 wide whatever its scale.
        private const double MapPictureSize = 2048.0;

        private readonly CollectableCatalog catalog;
        private readonly AetheryteFinder aetherytes;
        private readonly Dictionary<string, List<(Map Map, MapMarker Marker)>> entrances = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<uint, Place?> deepDungeons = [];
        private readonly Dictionary<uint, Place?> placesByDuty = [];

        public DutyLocator(CollectableCatalog catalog)
        {
            this.catalog = catalog;
            aetherytes = new AetheryteFinder(catalog.data);
            ReadEntrances();
            PlaceDeepDungeons();
        }

        /// <summary>Where a duty (ContentFinderCondition row) is entered from, null when the sheets do not say.</summary>
        public Place? Place(uint dutyId)
        {
            if (placesByDuty.TryGetValue(dutyId, out var known))
                return known;

            return placesByDuty[dutyId] = catalog.data.GetExcelSheet<ContentFinderCondition>().GetRowOrDefault(dutyId) is { } duty ? Locate(duty) : null;
        }

        /// <summary>Where a deep dungeon (DeepDungeon row) is entered from: the NPC to speak to. Null when none is known.</summary>
        public Place? DeepDungeon(uint deepDungeonId) => deepDungeons.GetValueOrDefault(deepDungeonId);

        private Place? Locate(ContentFinderCondition duty)
        {
            if (duty.TerritoryType.ValueNullable is not { } territory)
                return null;

            // The floors of a deep dungeon are as many duties, all named after it.
            var zone = territory.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
            foreach (var deepDungeon in catalog.data.GetExcelSheet<DeepDungeon>())
            {
                if (zone.Length > 0 && string.Equals(deepDungeon.Name.ExtractText(), zone, StringComparison.OrdinalIgnoreCase) && DeepDungeon(deepDungeon.RowId) is { } entrance)
                    return entrance;
            }

            // The marker names the place the duty takes place in, or the duty itself: "Sohm Al (Hard)".
            foreach (var name in new[] { zone, duty.Name.ExtractText() })
            {
                if (name.Length == 0 || !entrances.TryGetValue(name, out var markers))
                    continue;

                // Not a marker of the duty's own map, which stands for another duty reached from inside it.
                foreach (var (map, marker) in markers)
                {
                    if (map.TerritoryType.RowId == territory.RowId || map.TerritoryType.ValueNullable is not { } outside)
                        continue;

                    var scale = map.SizeFactor / 100.0;
                    return PlaceOnMap(outside, map, MapPosition(marker.X, scale), MapPosition(marker.Y, scale), string.Empty, aetherytes);
                }
            }

            return null;
        }

        /// <summary>A position of a marker, in pixels of the map picture, as the coordinate the map shows.</summary>
        private static double MapPosition(short pixels, double scale) => (41.0 / scale * (pixels / MapPictureSize)) + 1.0;

        private void ReadEntrances()
        {
            var allMarkers = catalog.data.GetSubrowExcelSheet<MapMarker>();
            foreach (var map in catalog.data.GetExcelSheet<Map>())
            {
                if (map.SizeFactor == 0 || !allMarkers.HasRow(map.MapMarkerRange))
                    continue;

                foreach (var marker in allMarkers.GetRow(map.MapMarkerRange))
                {
                    if (marker.Icon is not (DungeonMarkerIcon or RaidMarkerIcon) || marker.PlaceNameSubtext.ValueNullable?.Name.ExtractText() is not { Length: > 0 } name)
                        continue;

                    if (!entrances.TryGetValue(name, out var markers))
                        entrances[name] = markers = [];
                    markers.Add((map, marker));
                }
            }
        }

        private void PlaceDeepDungeons()
        {
            var data = catalog.data;

            // The entrance script of each deep dungeon, then the NPC that runs it.
            var scripts = new Dictionary<uint, uint>();
            foreach (var talk in data.GetExcelSheet<CustomTalk>())
            {
                var name = talk.Name.ExtractText();
                if (!name.StartsWith(DeepDungeonScript, StringComparison.Ordinal))
                    continue;

                var digits = new string(name.Skip(DeepDungeonScript.Length).TakeWhile(char.IsAsciiDigit).ToArray());
                if (digits.Length > 0 && name.AsSpan(DeepDungeonScript.Length + digits.Length).StartsWith(EntranceScript, StringComparison.Ordinal) && uint.TryParse(digits, out var deepDungeon))
                    scripts[talk.RowId] = deepDungeon;
            }

            var npcs = new Dictionary<uint, uint>();
            foreach (var npc in data.GetExcelSheet<ENpcBase>())
            {
                foreach (var offered in npc.ENpcData)
                {
                    if (scripts.TryGetValue(offered.RowId, out var deepDungeon))
                        npcs.TryAdd(npc.RowId, deepDungeon);
                }
            }

            if (npcs.Count == 0)
                return;

            var residents = data.GetExcelSheet<ENpcResident>();
            foreach (var level in data.GetExcelSheet<Level>())
            {
                if (level.Type != ENpcLevel || !npcs.TryGetValue(level.Object.RowId, out var deepDungeon) || deepDungeons.ContainsKey(deepDungeon))
                    continue;
                if (level.Territory.ValueNullable is not { } territory || (level.Map.ValueNullable ?? territory.Map.ValueNullable) is not { SizeFactor: not 0 } map)
                    continue;

                var name = residents.GetRowOrDefault(level.Object.RowId) is { } resident ? catalog.NpcName(resident.Singular.ExtractText(), resident.Pronoun) : string.Empty;
                deepDungeons[deepDungeon] = PlaceAt(territory, map, level.X, level.Z, name, aetherytes);
            }
        }
    }
}
