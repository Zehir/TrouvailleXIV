using System;
using System.Linq;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;
using UIState = FFXIVClientStructs.FFXIV.Client.Game.UI.UIState;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // ContentFinderCondition.ContentLinkType of the duties that are rows of InstanceContent.
    private const byte InstanceContentLink = 1;

    // ContentType rows, in the order the duties are listed.
    private const uint DungeonContent = 2;
    private const uint GuildhestContent = 3;
    private const uint TrialContent = 4;
    private const uint RaidContent = 5;
    private const uint ChaoticRaidContent = 37;
    private const uint UltimateRaidContent = 28;

    private static readonly uint[] DutyContentTypes = [DungeonContent, GuildhestContent, TrialContent, RaidContent, ChaoticRaidContent, UltimateRaidContent];

    /// <summary>The source a duty is, by its content type (ContentType row).</summary>
    private static SourceType DutySource(uint contentType) => contentType switch
    {
        DungeonContent => SourceType.Dungeon,
        TrialContent => SourceType.Trial,
        RaidContent or ChaoticRaidContent or UltimateRaidContent => SourceType.Raid,
        _ => SourceType.Duty,
    };

    /// <summary>
    /// The duties of the Duty Finder: dungeons, guildhests, trials and raids, with the high-end ones
    /// (savage of the current tier, unreal, chaotic, ultimate) the sheet lists apart from the others.
    /// An entry is owned once the duty is completed; whether it is unlocked is its second state.
    /// Its id is its ContentFinderCondition row, which is what the duty drops refer to.
    ///
    /// Left out: the duties that are not instances (the game only tracks completion for those),
    /// and PvP, Gold Saucer, deep dungeons and the other contents that are entered, not cleared.
    /// </summary>
    private void LoadDuties()
    {
        var instances = data.GetExcelSheet<InstanceContent>();
        var transients = data.GetExcelSheet<ContentFinderConditionTransient>();
        var duties = data.GetExcelSheet<ContentFinderCondition>()
            .Where(r => r.ContentLinkType == InstanceContentLink && (r.IsInDutyFinder || r.HighEndDuty) && DutyContentTypes.Contains(r.ContentType.RowId))
            .OrderBy(r => Array.IndexOf(DutyContentTypes, r.ContentType.RowId)).ThenBy(r => r.SortKey).ThenBy(r => r.RowId);

        foreach (var row in duties)
        {
            // Both states are asked for by InstanceContent row, not by ContentFinderCondition row.
            if (instances.GetRowOrDefault(row.Content.RowId) is not { } instance || row.ContentType.ValueNullable is not { } contentType)
                continue;

            var instanceId = instance.RowId;
            var duty = Add(
                CollectionKind.Duties, row.RowId, Loc.Capitalized(row.Name.ExtractText()), contentType.Icon,
                _ => UIState.IsInstanceContentCompleted(instanceId));
            if (duty == null)
                continue;

            Describe(duty, () => transients.GetRowOrDefault(row.RowId)?.Description);
            duty.ImageId = row.Image;
            duty.IsDutyUnlocked = u => u.IsInstanceContentUnlocked(instance);
            duty.SourceType = DutySource(contentType.RowId);
            duty.SourceDetail = Loc.DutyDetail(contentType.Name.ExtractText(), row.ClassJobLevelRequired);

            // The sheets give the expansion of a duty, not its patch. ExVersion starts at 0 for A Realm Reborn (2.x).
            if (row.TerritoryType.ValueNullable is { } territory)
                duty.ExpansionWithoutPatch = (int)territory.ExVersion.RowId + 2;
        }
    }
}
