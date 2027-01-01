using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>
    /// The records of the variant dungeons: the endings each one keeps in its survey record, twelve
    /// or thirteen by dungeon. VVDNotebookSeries has one row per dungeon, with its records in the
    /// order of the in-game record; an entry is a row of VVDNotebookContents, and its id is that row.
    ///
    /// The dungeon of a series is the row of VVDData with the lowest Sequence: the others are the
    /// criterion dungeons of the same series, which give no record.
    /// </summary>
    private void LoadVariantDungeonRecords()
    {
        var dungeons = data.GetExcelSheet<VVDData>()
            .Where(r => r.Series != 0 && r.ContentFinderCondition.RowId != 0)
            .GroupBy(r => (uint)r.Series)
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Sequence).First().ContentFinderCondition.ValueNullable);

        foreach (var series in data.GetExcelSheet<VVDNotebookSeries>())
        {
            var dungeon = dungeons.GetValueOrDefault(series.RowId);

            // Without its dungeon, the record still has a name of its own: "Sil'dih Survey Record".
            var dungeonName = Loc.Capitalized(dungeon?.Name.ExtractText() ?? string.Empty);
            if (dungeonName.Length == 0)
                dungeonName = series.Name.ExtractText();

            var number = 0;
            foreach (var content in series.Contents)
            {
                // The series all have thirteen slots: the unused ones point to the empty row 0.
                if (content.RowId == 0 || content.ValueNullable is not { } row)
                    continue;

                var id = row.RowId;
                var record = Add(
                    CollectionKind.VariantDungeonRecords, id, row.Name.ExtractText(), (uint)Math.Max(0, row.Icon),
                    _ => VariantDungeonState.IsRecordObtained(id));
                if (record == null)
                    continue;

                number++;
                record.ImageId = (uint)Math.Max(0, row.Image);
                Describe(record, () => row.Description);

                record.SourceType = SourceType.Dungeon;
                record.SourceDetail = Loc.VariantRecordDetail(dungeonName, number);
                if (dungeon is not { } duty)
                    continue;

                // The variant dungeons are entered from their own window (V&C Dungeon Finder), not from the
                // Duty Finder: the catalog keeps no FinderDuty for them, and the button of Where opens that window.
                record.SourceDuties = [duty.RowId];
                record.VariantDungeon = true;

                // The sheets give the expansion of a duty, not its patch. ExVersion starts at 0 for A Realm Reborn (2.x).
                if (duty.TerritoryType.ValueNullable is { } territory)
                    record.ExpansionWithoutPatch = (int)territory.ExVersion.RowId + 2;
            }
        }
    }
}

/// <summary>
/// Which records of the variant dungeons are obtained, read from the game client: the unlock state
/// of Dalamud does not have them. The game keeps them with the character, so the answer is the same
/// wherever it stands, without opening the record.
/// </summary>
internal static unsafe class VariantDungeonState
{
    /// <summary>The record is a row of VVDNotebookContents. Its bit is its row minus one: row 0 is empty.</summary>
    public static bool IsRecordObtained(uint record)
    {
        var state = PlayerState.Instance();
        return record != 0 && state != null && state->IsLoaded
            && state->CompletedVVDNotebookContentsBitArray.TryGet((int)record - 1, out var obtained) && obtained;
    }
}
