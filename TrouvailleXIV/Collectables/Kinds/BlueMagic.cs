using System.Linq;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // AozActionTransient.LocationKey: how a spell is learned, and so what its Location is.
    private const byte SpellLearnedInZone = 1;
    private const byte SpellLearnedWithTotem = 2;
    private const byte SpellLearnedFirst = 3;
    private const byte SpellLearnedInDuty = 4;

    // Addon rows: what the spellbook writes for the spells that are not learned from a monster.
    private const uint SpellLearnedWithTotemText = 12269;
    private const uint SpellLearnedFirstText = 12270;

    // The sheets do not date the spells. They came in four batches that follow the numbers of the
    // spellbook: the last number of each batch, and its patch.
    private static readonly (int LastNumber, decimal Patch)[] SpellPatches = [(49, 4.5m), (80, 5.15m), (104, 5.45m), (124, 6.45m)];

    /// <summary>
    /// The spells of the blue magic spellbook. The id of an entry is its number in the spellbook,
    /// so that the default sort is the order of the spellbook: the rows of the sheet are not.
    /// </summary>
    private void LoadBlueMagic()
    {
        var transients = data.GetExcelSheet<AozActionTransient>();
        var texts = data.GetExcelSheet<Addon>();
        var zones = data.GetExcelSheet<PlaceName>();
        var duties = data.GetExcelSheet<ContentFinderCondition>();
        var aetherytes = new AetheryteFinder(data);

        var spells = data.GetExcelSheet<AozAction>()
            .Select(row => (Row: row, Details: transients.GetRowOrDefault(row.RowId)))
            .Where(s => s.Row.RowId != 0 && s.Details is { Number: > 0 })
            .OrderBy(s => s.Details!.Value.Number);

        foreach (var (row, found) in spells)
        {
            if (found is not { } details || row.Action.ValueNullable is not { } action)
                continue;

            // Learned once and for all: the game asks the unlock link of the action, whatever the current job.
            var spell = Add(CollectionKind.BlueMagic, details.Number, Loc.Capitalized(action.Name.ExtractText()), action.Icon, u => u.IsAozActionUnlocked(row));
            if (spell == null)
                continue;

            // The tooltip is the only place that has room for the number.
            spell.LogEntry = Loc.SpellNumber(details.Number);
            spell.ImageId = details.Icon;
            Describe(spell, () => details.Description);

            if (SpellPatches.Where(batch => details.Number <= batch.LastNumber).Cast<(int, decimal Patch)?>().FirstOrDefault() is { } known)
                spell.Patch = known.Patch;

            // The spellbook names the duty or the zone of the monster to learn from, not the monster.
            switch (details.LocationKey)
            {
                case SpellLearnedInDuty when duties.GetRowOrDefault(details.Location.RowId) is { } duty:
                    spell.SourceType = duty.ContentType.RowId switch
                    {
                        DungeonContent => SourceType.Dungeon,
                        TrialContent => SourceType.Trial,
                        RaidContent or ChaoticRaidContent or UltimateRaidContent => SourceType.Raid,
                        _ => SourceType.Duty,
                    };
                    spell.SourceDetail = Loc.Capitalized(duty.Name.ExtractText());
                    spell.SourceDuties = [duty.RowId];
                    break;

                case SpellLearnedInZone when zones.GetRowOrDefault(details.Location.RowId) is { } zone:
                    spell.SourceType = SourceType.Monsters;
                    if (zone.Name.ExtractText() is { Length: > 0 } zoneName)
                    {
                        var aetheryte = aetherytes.Nearest(zone.RowId, 0) ?? WayIntoZone(aetherytes, zone.RowId);
                        spell.Places = [new Place(zoneName, string.Empty, aetheryte?.RowId ?? 0, aetheryte?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty)];
                    }

                    break;

                case SpellLearnedWithTotem:
                    spell.SourceType = SourceType.Other;
                    spell.SourceDetail = SourceFinder.Clean(texts.GetRowOrDefault(SpellLearnedWithTotemText)?.Text.ExtractText() ?? string.Empty);
                    break;

                case SpellLearnedFirst:
                    spell.SourceType = SourceType.Other;
                    spell.SourceDetail = SourceFinder.Clean(texts.GetRowOrDefault(SpellLearnedFirstText)?.Text.ExtractText() ?? string.Empty);
                    break;
            }
        }
    }

    /// <summary>
    /// The aetheryte a zone is reached from when its map shows none: Idyllshire for the Dravanian
    /// Hinterlands.
    /// </summary>
    private Aetheryte? WayIntoZone(AetheryteFinder aetherytes, uint zone)
    {
        foreach (var territory in data.GetExcelSheet<TerritoryType>().Where(t => t.PlaceName.RowId == zone))
        {
            // The point does not matter: the map has no aetheryte to be close to.
            if (territory.Map.ValueNullable is { } map && aetherytes.Nearest(territory, map, 0, 0) is { } aetheryte)
                return aetheryte;
        }

        return null;
    }
}
