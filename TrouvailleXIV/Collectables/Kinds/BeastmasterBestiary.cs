using System;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // Columns of the XBMPet sheet. Lumina's definition of it does not match the game data, so the
    // typed sheet cannot be loaded: it is read by column.
    private const int BeastmasterPetColumn = 0;
    private const int BeastmasterIconColumn = 4;

    // The row of the beastmaster in the ClassJob sheet.
    private const uint BeastmasterJob = 43;

    /// <summary>
    /// The creatures of the Master's Bestiary, the log of the beastmaster.
    ///
    /// Nothing dates a creature, and it comes with no item. Its patch is the one of the job, which is
    /// the one of its soul crystal by the data set of the item patches: every creature so far came
    /// with the job. A creature a later patch adds would need a table of its own.
    /// </summary>
    private void LoadBeastmasterBestiary()
    {
        var names = data.GetExcelSheet<Pet>();
        var patches = CsvLoader.LoadResource<ItemPatch>(CsvLoader.ItemPatchResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage);
        var patch = ItemPatch(patches, data.GetExcelSheet<ClassJob>().GetRowOrDefault(BeastmasterJob)?.ItemSoulCrystal.RowId ?? 0);
        foreach (var row in data.Excel.GetSheet<RawRow>(name: "XBMPet"))
        {
            if (row.RowId == 0)
                continue;

            var id = row.RowId;
            var name = names.GetRowOrDefault((uint)Math.Max(0, row.ReadInt32Column(BeastmasterPetColumn)))?.Name.ExtractText() ?? string.Empty;
            var creature = Add(CollectionKind.BeastmasterBestiary, id, Title(name, 0), row.ReadUInt32Column(BeastmasterIconColumn), _ => BeastmasterState.IsTamed(id));
            if (creature != null)
                creature.Patch = patch;
        }
    }
}

/// <summary>
/// Which creatures of the Master's Bestiary are tamed, read from the game client: the unlock
/// state of Dalamud wants a row of the XBMPet sheet, which cannot be loaded yet.
/// </summary>
internal static unsafe class BeastmasterState
{
    public static bool IsTamed(uint pet)
    {
        var manager = XBMManager.Instance();
        return manager != null && manager->IsPetUnlocked(pet);
    }
}
