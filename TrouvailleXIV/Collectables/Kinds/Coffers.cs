using System;
using System.Collections.Generic;
using System.Linq;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>
    /// The coffers: the items that give one of several others at random when opened, the Triple
    /// Triad card packs first, then the materiel containers and the venture coffer. They are the
    /// items the data set lists what comes out of, with how often (ItemSupplement, its CardPacks
    /// and Coffer kinds): each is an entry, with every item it holds, collectable or not.
    ///
    /// A coffer is not owned: it is done with once every entry of the other collections it holds
    /// is owned. Its own sources are those of its item, as for what an item unlocks.
    /// </summary>
    private void LoadCoffers()
    {
        var items = data.GetExcelSheet<Item>();
        var rows = CsvLoader.LoadResource<ItemSupplement>(CsvLoader.ItemSupplementResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage)
            .Where(row => row.ItemSupplementSource is ItemSupplementSource.CardPacks or ItemSupplementSource.Coffer)
            .ToList();

        var coffers = new List<(Collectable Coffer, List<ItemSupplement> Rows)>();
        foreach (var found in rows.GroupBy(row => row.SourceItemId).OrderBy(found => found.Min(row => row.ItemSupplementSource)).ThenBy(found => found.Key))
        {
            if (items.GetRowOrDefault(found.Key) is not { } item)
                continue;

            Collectable? coffer = null;
            coffer = Add(CollectionKind.Coffers, item.RowId, Loc.Capitalized(item.Name.ExtractText()), item.Icon, _ => coffer!.DutyLoot.All(c => c.Owned), item);
            if (coffer != null)
                coffers.Add((coffer, found.ToList()));
        }

        // What a coffer holds needs the entries of every other collection: an item is one of them, or a plain item.
        afterKinds.Add(() =>
        {
            var byItem = All.Where(c => c.ItemId != 0).ToLookup(c => c.ItemId);
            foreach (var (coffer, held) in coffers)
            {
                var contents = new List<CofferItem>();
                foreach (var row in held.DistinctBy(row => row.ItemId))
                {
                    if (items.GetRowOrDefault(row.ItemId) is { } item && item.Name.ExtractText() is { Length: > 0 } name)
                        contents.Add(new CofferItem(item.RowId, item.Icon, Loc.Capitalized(name), Convert.ToSingle(row.Probability), byItem[item.RowId].FirstOrDefault()));
                }

                // The likeliest first, as the odds are what tells the items of a coffer apart.
                coffer.Contents = contents.OrderByDescending(item => item.Probability).ThenBy(item => item.Name, Loc.Comparer).ToList();
                coffer.DutyLoot = coffer.Contents.Select(item => item.Entry).OfType<Collectable>().Distinct().ToList();
            }
        });
    }
}
