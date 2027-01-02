using Lumina.Excel.Sheets;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    /// <summary>
    /// The orchestrion rolls: the rows of the Orchestrion sheet, each with the item that unlocks it.
    /// How long a roll lasts is read later, from its sound file (<see cref="OrchestrionDurations"/>).
    /// </summary>
    private void LoadOrchestrionRolls()
    {
        foreach (var row in data.GetExcelSheet<Orchestrion>())
        {
            if (row.RowId == 0)
                continue;

            var item = ItemFor(OrchestrionAction, row.RowId);
            var roll = Add(CollectionKind.OrchestrionRolls, row.RowId, row.Name.ExtractText(), item?.Icon ?? OrchestrionRollIcon, u => u.IsOrchestrionUnlocked(row), item);
            Describe(roll, () => row.Description);
        }
    }
}
