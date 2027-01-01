using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using Lumina.Text.ReadOnly;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>
    /// The fish of the fish guide, caught with a rod first, then with a spear: the two tabs of the game's window.
    /// The fish itself is not passed to Add as the item: nothing is unlocked by using it, and the
    /// source finder would present the shops and recipes that happen to give the fish as the way to get the entry.
    /// </summary>
    private void LoadFishGuide()
    {
        var items = data.GetExcelSheet<Item>();
        var patches = CsvLoader.LoadResource<ItemPatch>(
            CsvLoader.ItemPatchResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage);

        // The id is the row of the fish in its sheet. Spearfishing rows start at 20000, far above the
        // last fishing row, so the two sheets never give the same id.
        void AddFish(uint id, uint itemId, bool spearfishing, int level, string place, string zone, Func<ReadOnlySeString?> guideText)
        {
            if (items.GetRowOrDefault(itemId) is not { } item)
                return;

            var fish = spearfishing
                ? Add(CollectionKind.FishGuide, id, item.Name.ExtractText(), item.Icon, _ => FishGuideState.IsSpearfishCaught(id))
                : Add(CollectionKind.FishGuide, id, item.Name.ExtractText(), item.Icon, _ => FishGuideState.IsFishCaught(id));
            if (fish == null)
                return;

            // What the guide says of the fish, or failing that what the item says.
            Describe(fish, guideText, () => item.Description);
            fish.SourceType = SourceType.Other;
            fish.SourceDetail = Loc.FishCaught(spearfishing, level, place, zone);
            fish.Patch = patches.FirstOrDefault(range => itemId >= range.StartItemId && itemId <= range.EndItemId)?.PatchNo;
        }

        // The sheets also hold what a rod or a spear brings up without being a fish of the guide (maps,
        // quest items, ocean fishing spoils): those rows are not flagged as listed. The guide follows
        // the order of the rows.
        foreach (var row in data.GetExcelSheet<FishParameter>().Where(r => r.IsInLog && r.Item.RowId != 0))
        {
            var hole = row.FishingSpot.ValueNullable;
            AddFish(
                row.RowId, row.Item.RowId, false, row.GatheringItemLevel.ValueNullable?.GatheringItemLevel ?? 0,
                hole?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty,
                hole?.TerritoryType.ValueNullable?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty,
                () => row.Text);
        }

        // The column Lumina calls TerritoryType holds in fact a row of SpearfishingNotebook: the
        // gathering point the guide gives for the fish.
        var notebooks = data.GetExcelSheet<SpearfishingNotebook>();
        foreach (var row in data.GetExcelSheet<SpearfishingItem>().Where(r => r.IsVisible && r.Item.RowId != 0))
        {
            var point = notebooks.GetRowOrDefault(row.TerritoryType.RowId);
            AddFish(
                row.RowId, row.Item.RowId, true, row.GatheringItemLevel.ValueNullable?.GatheringItemLevel ?? 0,
                point?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty,
                point?.TerritoryType.ValueNullable?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty,
                () => row.Description);
        }
    }
}

/// <summary>
/// What the character has caught, which Dalamud's unlock state does not cover. These are the bits
/// PlayerState.IsFishCaught and IsSpearfishCaught read; they are read here directly because those
/// two throw on an index past the end, and the window asks for every fish every two seconds.
/// </summary>
internal static unsafe class FishGuideState
{
    // SpearfishingItem rows start here; the game keeps one bit per row from this one on.
    private const uint FirstSpearfish = 20000;

    /// <summary>The argument is a FishParameter row listed in the guide: its bit is at the row id.</summary>
    public static bool IsFishCaught(uint fishParameterId)
    {
        var player = PlayerState.Instance();
        return player != null && player->IsLoaded && IsSet(player->CaughtFish, fishParameterId);
    }

    /// <summary>The argument is a SpearfishingItem row.</summary>
    public static bool IsSpearfishCaught(uint spearfishingItemId)
    {
        var player = PlayerState.Instance();
        return spearfishingItemId >= FirstSpearfish && player != null && player->IsLoaded
            && IsSet(player->CaughtSpearfish, spearfishingItemId - FirstSpearfish);
    }

    /// <summary>A fish added by a game patch the structures do not know yet is past the end: not caught.</summary>
    private static bool IsSet(System.Span<byte> bits, uint index)
        => index / 8 < (uint)bits.Length && (bits[(int)(index / 8)] & (1 << (int)(index % 8))) != 0;
}
