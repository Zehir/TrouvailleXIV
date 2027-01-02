using System;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using LuminaSupplemental.Excel.Model;
using LuminaSupplemental.Excel.Services;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // Columns of the XBMPet sheet. Lumina's definition of it does not match the game data, so the
    // typed sheet cannot be loaded: it is read by column.
    private const int BeastmasterPetColumn = 0;
    private const int BeastmasterIconColumn = 4;
    private const int BeastmasterLocationKeyColumn = 6;
    private const int BeastmasterLocationColumn = 7;
    private const int BeastmasterDescriptionColumn = 8;

    // XBMPet.LocationKey: how a creature is tamed, and so what its Location is.
    private const byte CreatureTamedInQuest = 0;
    private const byte CreatureTamedInZone = 1;
    private const byte CreatureTamedInDuty = 2;

    // The row of the beastmaster in the ClassJob sheet.
    private const uint BeastmasterJob = 43;

    /// <summary>
    /// The creatures of the Master's Bestiary, the log of the beastmaster.
    ///
    /// Nothing dates a creature. Its patch is the one of the job, which is the one of its soul
    /// crystal by the data set of the item patches: every creature so far came with the job. A
    /// creature a later patch adds would need a table of its own.
    ///
    /// A creature is tamed from a monster, or comes out of a gourd, an item a quest gives or a
    /// shop sells: the gourd is the item of the entry, whose sources <see cref="SourceFinder"/>
    /// finds. The bestiary names no monster, only the zone or the duty to look in, as the blue
    /// magic spellbook does for a spell. The monsters are in <see cref="ManualData.TamedMonsters"/>,
    /// each a source of the creature; what the bestiary says is one more when no monster of the
    /// table is in that zone or that duty.
    /// </summary>
    private void LoadBeastmasterBestiary()
    {
        var names = data.GetExcelSheet<Pet>();
        var zones = data.GetExcelSheet<PlaceName>();
        var duties = data.GetExcelSheet<ContentFinderCondition>();
        var tamed = new MonsterSources(this, ManualData.TamedMonsters);

        var patches = CsvLoader.LoadResource<ItemPatch>(CsvLoader.ItemPatchResourceName, true, out _, out _, data.GameData, data.GameData.Options.DefaultExcelLanguage);
        var patch = ItemPatch(patches, data.GetExcelSheet<ClassJob>().GetRowOrDefault(BeastmasterJob)?.ItemSoulCrystal.RowId ?? 0);
        foreach (var row in data.Excel.GetSheet<RawRow>(name: "XBMPet"))
        {
            if (row.RowId == 0)
                continue;

            var id = row.RowId;
            var name = names.GetRowOrDefault((uint)Math.Max(0, row.ReadInt32Column(BeastmasterPetColumn)))?.Name.ExtractText() ?? string.Empty;
            var gourd = ItemFor(CreatureAction, id);
            var creature = Add(CollectionKind.BeastmasterBestiary, id, Title(name, 0), row.ReadUInt32Column(BeastmasterIconColumn), _ => BeastmasterState.IsTamed(id), gourd);
            if (creature == null)
                continue;

            creature.Patch = patch;
            Describe(creature, () => row.ReadStringColumn(BeastmasterDescriptionColumn));

            // What the bestiary says, then the monsters. The quest of a creature a quest gives is the
            // one that gives its gourd: the sheets name no other.
            var location = row.ReadUInt16Column(BeastmasterLocationColumn);
            var key = row.ReadUInt8Column(BeastmasterLocationKeyColumn);
            tamed.Add(creature, id, key == CreatureTamedInZone ? zones.GetRowOrDefault(location) : null, key == CreatureTamedInDuty ? duties.GetRowOrDefault(location) : null);
            if (key == CreatureTamedInQuest && gourd == null && !tamed.Knows(id))
                LoaderSources.Add(new LoaderSource(creature, MonsterPriority, SourceType.Quest, Loc.CreatureTamedInQuest));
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
