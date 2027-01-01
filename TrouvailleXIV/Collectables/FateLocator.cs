using System;
using System.Collections.Generic;
using System.Linq;
using Lumina.Data.Files;
using Lumina.Excel.Sheets;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // The layout file of a zone that holds its events, next to the one the TerritoryType sheet names.
    private const string EventLayoutFile = "planevent.lgb";

    /// <summary>
    /// Where FATEs take place: the zone, the coordinates of the FATE on its map and the closest
    /// aetheryte. The sheets do not place a FATE: its row only names an object of the layout of a
    /// zone (<c>Fate.Location</c>), without the zone. The object is looked for in the event layout
    /// of every zone, until each FATE asked for is found. A FATE no layout holds has no place.
    /// </summary>
    /// <param name="fateIds">The Fate rows to place.</param>
    internal Dictionary<uint, Place> LocateFates(IEnumerable<uint> fateIds)
    {
        // Several FATEs can share an object of the layout.
        var fates = data.GetExcelSheet<Fate>();
        var wanted = fateIds.Distinct()
            .Select(id => fates.GetRowOrDefault(id))
            .OfType<Fate>()
            .Where(fate => fate.Location != 0)
            .ToLookup(fate => fate.Location, fate => fate.RowId);

        var places = new Dictionary<uint, Place>();
        var left = wanted.Count;
        if (left == 0)
            return places;

        var aetherytes = new AetheryteFinder(data);
        var read = new HashSet<string>(StringComparer.Ordinal);
        foreach (var territory in data.GetExcelSheet<TerritoryType>())
        {
            if (left == 0)
                break;

            // "ffxiv/sea_s1/fld/s1f1/level/s1f1": the layout files are in the same folder. The
            // instances of a zone share its layout: it is read once, for the first of them.
            var layout = territory.Bg.ExtractText();
            var folder = layout.LastIndexOf('/');
            if (folder < 0 || territory.Map.ValueNullable is not { SizeFactor: not 0 } map || !read.Add(layout))
                continue;

            LgbFile? file;
            try
            {
                file = data.GetFile<LgbFile>($"bg/{layout[..folder]}/{EventLayoutFile}");
            }
            catch (Exception)
            {
                // A layout the parser does not read: its FATEs have no place.
                continue;
            }

            if (file == null)
                continue;

            foreach (var layer in file.Layers)
            {
                foreach (var instance in layer.InstanceObjects)
                {
                    if (!wanted.Contains(instance.InstanceId))
                        continue;

                    var at = instance.Transform.Translation;
                    var place = PlaceAt(territory, map, at.X, at.Z, string.Empty, aetherytes);
                    var found = false;
                    foreach (var fate in wanted[instance.InstanceId])
                        found |= places.TryAdd(fate, place);
                    if (found)
                        left--;
                }
            }
        }

        return places;
    }
}
