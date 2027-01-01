using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // The log came with patch 2.1 and its first twenty vistas; the other vistas of A Realm Reborn
    // followed in 2.2. Every later expansion shipped all of its vistas at launch.
    private const int VistasOfPatch21 = 20;
    private const decimal FirstVistasPatch = 2.1m;
    private const decimal OtherRealmRebornVistasPatch = 2.2m;

    /// <summary>The vistas of the sightseeing log, in the order of the log: the sheet has one row per vista, in that order.</summary>
    private void LoadSightseeingLog()
    {
        var number = 0;
        foreach (var row in data.GetExcelSheet<Adventure>())
        {
            var territory = row.Level.ValueNullable?.Territory.ValueNullable;
            var vista = Add(
                CollectionKind.SightseeingLog, row.RowId, row.Name.ExtractText(), (uint)System.Math.Max(0, row.IconList),
                u => u.IsAdventureComplete(row));
            if (vista == null)
                continue;

            number++;
            vista.ImageId = (uint)System.Math.Max(0, row.IconDiscovered);

            // The description is what the log says once the vista is found, the impression the clue it gives before.
            Describe(vista, () => row.Description, () => row.Impression);

            // The log names a whole city where the territory is one of its districts: keep the name of the log.
            var zone = row.PlaceName.ValueNullable?.Name.ExtractText();
            if (string.IsNullOrEmpty(zone))
                zone = territory?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;

            vista.SourceType = SourceType.Other;
            vista.SourceDetail = Loc.VistaDetail(zone, row.Emote.ValueNullable?.Name.ExtractText() ?? string.Empty);

            // The log is split by expansion, and so are the zones: ExVersion is 0 for A Realm Reborn, whose patches are 2.x.
            if (territory?.ExVersion.RowId is { } expansion)
                vista.Patch = expansion > 0 ? expansion + 2 : number <= VistasOfPatch21 ? FirstVistasPatch : OtherRealmRebornVistasPatch;
        }
    }
}
