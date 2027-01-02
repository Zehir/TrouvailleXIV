using System;
using System.Collections.Generic;
using System.Linq;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// A branch of the tree of the Zone filter, an entry that picks all the zones under it at once:
/// the world and its regions ("La Noscea"), the instances and their kinds of duty ("Dungeons").
/// </summary>
/// <param name="Name">What the branch is, in the interface language.</param>
/// <param name="Groups">The branches under it: the regions of the world, the kinds of duty of the instances.</param>
/// <param name="Zones">The zones right under it, by name.</param>
public sealed record ZoneGroup(string Name, IReadOnlyList<ZoneGroup> Groups, IReadOnlyList<string> Zones)
{
    /// <summary>Every zone under the branch, those of its branches included.</summary>
    public IReadOnlyList<string> AllZones { get; } = [.. Zones, .. Groups.SelectMany(group => group.AllZones)];
}

public sealed partial class CollectableCatalog
{
    /// <summary>
    /// The zones the sources are found in, as a tree: the world with its regions, the instances
    /// with their kinds of duty, then the zones that are neither, each level by name.
    /// </summary>
    public IReadOnlyList<ZoneGroup> ZoneGroupsPresent { get; private set; } = [];

    /// <summary>
    /// Gives each source the zones it is found in (<see cref="Collectable.Zones"/>) and lists them
    /// all. A zone is named as the game names the place of its territory: the zone of a place of
    /// the source, of a vendor or of its own spot, and the place a duty of the source happens in.
    /// A place the sheets give no spot for is taken by its name.
    /// </summary>
    private void FindZones()
    {
        var territories = data.GetExcelSheet<TerritoryType>();
        static string ZoneName(TerritoryType? territory) => territory?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;

        // The territory of each duty, and the kind of duty a territory is.
        var dutyZones = new Dictionary<uint, string>();
        var dutyKinds = new Dictionary<uint, string>();
        foreach (var duty in data.GetExcelSheet<ContentFinderCondition>())
        {
            if (duty.TerritoryType.RowId == 0 || duty.TerritoryType.ValueNullable is not { } territory || ZoneName(territory) is not { Length: > 0 } zone)
                continue;

            dutyZones[duty.RowId] = zone;
            if (duty.ContentType.ValueNullable?.Name.ExtractText() is { Length: > 0 } kind)
                dutyKinds.TryAdd(territory.RowId, kind);
        }

        // What each zone is filed under: the kind of duty when a duty happens there, else its region.
        var parents = new Dictionary<string, (string Name, bool Duty)>(StringComparer.OrdinalIgnoreCase);
        foreach (var territory in territories)
        {
            if (ZoneName(territory) is not { Length: > 0 } zone)
                continue;

            if (dutyKinds.TryGetValue(territory.RowId, out var kind))
                parents[zone] = (kind, true);
            else if (territory.PlaceNameRegion.ValueNullable?.Name.ExtractText() is { Length: > 0 } region)
                parents.TryAdd(zone, (region, false));
        }

        var zoneNames = new Dictionary<uint, string>();
        string OfTerritory(uint id)
        {
            if (!zoneNames.TryGetValue(id, out var name))
                zoneNames[id] = name = ZoneName(territories.GetRowOrDefault(id));
            return name;
        }

        string OfPlace(Place place) => place.Spot != null && OfTerritory(place.Spot.TerritoryId) is { Length: > 0 } zone ? zone : place.Name;

        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in AllSources)
        {
            if (c.Places.Count == 0 && c.Vendors.Count == 0 && c.SourceSpot == null && c.SourceDuties.Count == 0 && c.Kind != CollectionKind.Duties)
                continue;

            var zones = c.Places.Select(OfPlace).Concat(c.Vendors.Select(OfPlace))
                .Concat((c.Kind == CollectionKind.Duties ? [c.Id] : c.SourceDuties).Select(duty => dutyZones.GetValueOrDefault(duty) ?? string.Empty));
            if (c.SourceSpot != null)
                zones = zones.Append(OfTerritory(c.SourceSpot.TerritoryId));

            c.Zones = zones.Where(zone => zone.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            present.UnionWith(c.Zones);
        }

        // Three levels: the world or the instances, the region or the kind of duty, the zone.
        var groups = present
            .GroupBy(zone => parents.TryGetValue(zone, out var parent) ? (parent.Name, Order: parent.Duty ? 1 : 0) : (Name: Loc.ZoneGroupOther, Order: 2))
            .OrderBy(group => group.Key.Name, Loc.Comparer)
            .Select(group => (group.Key.Order, Group: new ZoneGroup(group.Key.Name, [], group.OrderBy(zone => zone, Loc.Comparer).ToList())))
            .ToList();
        var tree = new List<ZoneGroup>();
        foreach (var (order, name) in new[] { (0, Loc.ZoneGroupWorld), (1, Loc.ZoneGroupInstances) })
        {
            if (groups.Where(g => g.Order == order).Select(g => g.Group).ToList() is { Count: > 0 } branches)
                tree.Add(new ZoneGroup(name, branches, []));
        }

        // The zones that are neither have no second level to be filed under.
        tree.AddRange(groups.Where(g => g.Order == 2).Select(g => g.Group));
        ZoneGroupsPresent = tree;
    }
}
