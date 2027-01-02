using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    private ShopLocator? shopLocator;

    /// <summary>Where the NPCs of the shops stand. Built on first use, then shared: it reads every NPC of the game.</summary>
    internal ShopLocator LocateShops() => shopLocator ??= new(this);

    /// <summary>
    /// Finds where the NPCs that keep a shop stand. An NPC lists what it offers (ENpcBase.ENpcData):
    /// a shop, or a menu, a dialogue or a group of shops that leads to one. The supplemental data
    /// set adds the shops the sheets do not tie to an NPC, and the places of the NPCs the Level
    /// sheet does not hold. What neither knows (most seasonal vendors) has no place.
    /// </summary>
    internal sealed class ShopLocator
    {
        // A shop kept by many NPCs (one per city, per grand company...) shows the first ones only.
        private const int MaxPlaces = 3;

        // How many menus deep a shop is looked for.
        private const int MaxDepth = 3;

        private readonly CollectableCatalog catalog;
        private readonly AetheryteFinder aetherytes;
        private readonly Dictionary<uint, List<uint>> npcsByShop = [];
        private readonly Dictionary<uint, Spot> spots = [];
        private readonly Dictionary<uint, IReadOnlyList<Place>> placesByShop = [];

        /// <summary>Where an NPC stands: the map, and the coordinates the map shows.</summary>
        private readonly record struct Spot(TerritoryType Territory, Map Map, double X, double Y);

        public ShopLocator(CollectableCatalog catalog)
        {
            this.catalog = catalog;
            aetherytes = new AetheryteFinder(catalog.data);
            LinkShops();
            PlaceNpcs();
        }

        /// <summary>The places of the NPCs that keep a GilShop, a SpecialShop or the shop of a grand company (GCShop), empty when none is known.</summary>
        public IReadOnlyList<Place> Places(uint shopId)
        {
            if (placesByShop.TryGetValue(shopId, out var known))
                return known;

            var places = new List<Place>();
            var residents = catalog.data.GetExcelSheet<ENpcResident>();
            foreach (var npcId in npcsByShop.GetValueOrDefault(shopId) ?? [])
            {
                if (places.Count == MaxPlaces)
                    break;
                if (!spots.TryGetValue(npcId, out var spot))
                    continue;

                var zone = spot.Territory.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
                if (zone.Length == 0)
                    zone = spot.Map.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;

                var name = residents.GetRowOrDefault(npcId) is { } resident ? catalog.NpcName(resident.Singular.ExtractText(), resident.Pronoun) : string.Empty;
                var coordinates = string.Create(CultureInfo.InvariantCulture, $"({spot.X:0.0}, {spot.Y:0.0})");
                var detail = name.Length == 0 ? coordinates : $"{name} {coordinates}";
                if (zone.Length == 0)
                    (zone, detail) = (detail, string.Empty);

                // The same NPC often has several rows, one per state of the place it stands in.
                if (places.Any(p => p.Name == zone && p.Detail.StartsWith(name, StringComparison.Ordinal)))
                    continue;

                var aetheryte = aetherytes.Nearest(spot.Territory, spot.Map, spot.X, spot.Y);
                places.Add(new Place(zone, detail, aetheryte?.RowId ?? 0, aetheryte?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty)
                {
                    Spot = new MapSpot(spot.Territory.RowId, spot.Map.RowId, (float)spot.X, (float)spot.Y),
                });
            }

            return placesByShop[shopId] = places;
        }

        private void LinkShops()
        {
            var data = catalog.data;
            var gilShops = data.GetExcelSheet<GilShop>();
            var specialShops = data.GetExcelSheet<SpecialShop>();
            var menus = data.GetExcelSheet<TopicSelect>();
            var preHandlers = data.GetExcelSheet<PreHandler>();
            var talks = data.GetExcelSheet<CustomTalk>();
            var groups = data.GetExcelSheet<InclusionShop>();
            var categories = data.GetExcelSheet<InclusionShopCategory>();
            var series = data.GetSubrowExcelSheet<InclusionShopSeries>();
            var companyShops = data.GetExcelSheet<GCShop>();

            // The shops an event handler of an NPC leads to. The row ids of these sheets do not overlap.
            void Shops(uint handler, int depth, List<uint> found)
            {
                if (handler == 0 || depth > MaxDepth)
                    return;

                if (gilShops.HasRow(handler) || specialShops.HasRow(handler) || companyShops.HasRow(handler))
                {
                    found.Add(handler);
                }
                else if (menus.GetRowOrDefault(handler) is { } menu)
                {
                    foreach (var choice in menu.Shop)
                        Shops(choice.RowId, depth + 1, found);
                }
                else if (preHandlers.GetRowOrDefault(handler) is { } preHandler)
                {
                    Shops(preHandler.Target.RowId, depth + 1, found);
                }
                else if (talks.GetRowOrDefault(handler) is { } talk)
                {
                    foreach (var script in talk.Script)
                        Shops(script.ScriptArg, depth + 1, found);
                    Shops(talk.SpecialLinks.RowId, depth + 1, found);
                }
                else if (groups.GetRowOrDefault(handler) is { } group)
                {
                    foreach (var category in group.Category)
                    {
                        if (category.RowId == 0 || categories.GetRowOrDefault(category.RowId) is not { } row || !series.HasRow(row.InclusionShopSeries.RowId))
                            continue;

                        foreach (var entry in series.GetRow(row.InclusionShopSeries.RowId))
                        {
                            if (entry.SpecialShop.RowId != 0)
                                found.Add(entry.SpecialShop.RowId);
                        }
                    }
                }
            }

            var found = new List<uint>();
            foreach (var npc in data.GetExcelSheet<ENpcBase>())
            {
                found.Clear();
                foreach (var handler in npc.ENpcData)
                    Shops(handler.RowId, 0, found);
                foreach (var shop in found)
                    Link(shop, npc.RowId);
            }

            // The vendors of a zone's shared FATE rank: the row is the NPC.
            foreach (var row in data.GetExcelSheet<FateShop>())
            {
                foreach (var shop in row.SpecialShop)
                {
                    if (shop.RowId != 0)
                        Link(shop.RowId, row.RowId);
                }
            }

            foreach (var row in Load<ENpcShop>(CsvLoader.ENpcShopResourceName))
                Link(row.ShopId, row.ENpcResidentId);

            // The shops neither ties to an NPC, whose currency names the one that keeps them.
            foreach (var shop in specialShops)
            {
                if (npcsByShop.ContainsKey(shop.RowId))
                    continue;

                var keeper = shop.Item
                    .SelectMany(entry => entry.ItemCosts)
                    .Where(cost => cost.CurrencyCost != 0)
                    .Select(cost => ManualData.CurrencyKeepers.GetValueOrDefault(cost.ItemCost.RowId))
                    .FirstOrDefault(npc => npc != 0);
                if (keeper != 0)
                    Link(shop.RowId, keeper);
            }
        }

        private void Link(uint shop, uint npc)
        {
            if (!npcsByShop.TryGetValue(shop, out var npcs))
                npcsByShop[shop] = npcs = [];
            if (!npcs.Contains(npc))
                npcs.Add(npc);
        }

        private void PlaceNpcs()
        {
            var data = catalog.data;
            var wanted = npcsByShop.Values.SelectMany(npcs => npcs).ToHashSet();
            foreach (var level in data.GetExcelSheet<Level>())
            {
                if (level.Type != ENpcLevel || !wanted.Contains(level.Object.RowId) || spots.ContainsKey(level.Object.RowId))
                    continue;
                if (level.Territory.ValueNullable is not { } territory || (level.Map.ValueNullable ?? territory.Map.ValueNullable) is not { SizeFactor: not 0 } map)
                    continue;

                // The vertical axis of a map is the Z axis of the world.
                spots[level.Object.RowId] = new Spot(
                    territory, map, MapCoordinate(level.X, map.OffsetX, map.SizeFactor), MapCoordinate(level.Z, map.OffsetY, map.SizeFactor));
            }

            // The data set gives its places as map coordinates already.
            var territories = data.GetExcelSheet<TerritoryType>();
            var maps = data.GetExcelSheet<Map>();
            foreach (var row in Load<ENpcPlace>(CsvLoader.ENpcPlaceResourceName))
            {
                if (!wanted.Contains(row.ENpcResidentId) || spots.ContainsKey(row.ENpcResidentId))
                    continue;
                if (territories.GetRowOrDefault(row.TerritoryTypeId) is not { } territory || (maps.GetRowOrDefault(row.MapId) ?? territory.Map.ValueNullable) is not { } map)
                    continue;

                spots[row.ENpcResidentId] = new Spot(territory, map, row.Position.X, row.Position.Y);
            }
        }

        private List<T> Load<T>(string resourceName)
            where T : ICsv, new()
        {
            var game = catalog.data.GameData;
            var rows = CsvLoader.LoadResource<T>(resourceName, true, out var failedLines, out var exceptions, game, game.Options.DefaultExcelLanguage);
            if (failedLines.Count > 0 || exceptions.Count > 0)
                catalog.log.Warning($"{resourceName}: {failedLines.Count} lines could not be read.");
            return rows;
        }
    }
}
