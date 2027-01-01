using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using TrouvailleXIV.Localization;

namespace TrouvailleXIV.Collectables;

public sealed partial class CollectableCatalog
{
    // BannerCondition.UnlockType1 values: what unlocks an element of a portrait or of an adventurer plate.
    private const byte QuestCondition = 1;
    private const byte DutyCondition = 4;
    private const byte EmoteCondition = 5;
    private const byte MinionCondition = 6;
    private const byte FramerKitCondition = 9;
    private const byte AlwaysUnlockedCondition = 10;
    private const byte RankedFramerKitCondition = 11;

    // The id of a framer's kit is the row of its item, and the id of a portrait background that is
    // alone under its condition is the row of that condition. Every other element has the row of
    // its own sheet, moved past both by a step per sheet: the rows of two sheets can be the same.
    private const uint ElementIdStep = 1_000_000;
    private const uint BackgroundIds = 1 * ElementIdStep;
    private const uint FrameIds = 2 * ElementIdStep;
    private const uint AccentIds = 3 * ElementIdStep;
    private const uint ExpressionIds = 4 * ElementIdStep;
    private const uint PoseIds = 5 * ElementIdStep;
    private const uint BasePlateIds = 6 * ElementIdStep;
    private const uint PlateDecorationIds = 7 * ElementIdStep;
    private const uint PlateBorderIds = 8 * ElementIdStep;

    // The icons the portrait editor gives its tabs. The plate editor has none: its elements take
    // the icon of the portrait element they are closest to.
    private const uint BackgroundIcon = 82091;
    private const uint FrameIcon = 82092;
    private const uint AccentIcon = 82093;
    private const uint ExpressionIcon = 82095;

    // CharaCardDecoration.Component values, as the columns of CharaCardDesignPreset use them.
    private const byte BackingComponent = 1;
    private const byte PatternOverlayComponent = 2;
    private const byte PortraitFrameComponent = 3;
    private const byte PlateFrameComponent = 4;
    private const byte PlateAccentComponent = 5;

    /// <summary>The framer's kits: the items that unlock a set of portrait and plate elements when used.</summary>
    private void LoadFramerKits(List<Item> framerKitItems)
    {
        // The picture of a kit is the portrait background it unlocks, for the kits that have one.
        // The condition of the background names the kit by the additional data of its item.
        var backgrounds = new Dictionary<uint, uint>();
        foreach (var background in data.GetExcelSheet<BannerBg>())
        {
            if (background.UnlockCondition.ValueNullable is { UnlockType1: FramerKitCondition } condition)
                backgrounds.TryAdd(condition.UnlockCriteria1[0].RowId, (uint)Math.Max(0, background.Image));
        }

        foreach (var item in framerKitItems)
        {
            var kit = Add(CollectionKind.FramerKits, item.RowId, item.Name.ExtractText(), item.Icon, u => u.IsItemUnlocked(item), item);
            if (kit != null && backgrounds.TryGetValue(item.AdditionalData.RowId, out var image))
                kit.ImageId = image;
        }
    }

    /// <summary>
    /// The elements of portraits and adventurer plates that come from a quest, a duty or anything
    /// else than a framer's kit, one entry per element: a condition often unlocks several at once
    /// (a background, a frame, an accent, a base plate...), each of them a design of its own.
    ///
    /// Left out: what a framer's kit unlocks (it is part of that kit), the poses and expressions
    /// of an emote the emotes collection holds, the plate accents of a minion (owning the minion is
    /// all it takes), and what every character has from the start.
    /// </summary>
    private void LoadPortraitElements()
    {
        var quests = data.GetExcelSheet<Quest>();
        var instances = data.GetExcelSheet<InstanceContent>();

        // The condition of an element worth an entry, null for the ones left out.
        static BannerCondition? Collected(RowRef<BannerCondition> unlock)
            => unlock.RowId != 0 && unlock.ValueNullable is { } condition
                && condition.UnlockType1 is not (FramerKitCondition or RankedFramerKitCondition or EmoteCondition or MinionCondition or AlwaysUnlockedCondition)
                ? condition
                : null;

        void AddElement(uint id, string name, uint icon, int image, string element, BannerCondition condition, Func<IUnlockState, bool> isUnlocked)
        {
            var entry = Add(CollectionKind.FramerKits, id, name, icon, isUnlocked);
            if (entry == null)
                return;

            entry.ImageId = (uint)Math.Max(0, image);

            // Where says what the element is, then where it comes from when the game tells.
            var (type, detail, duty, quest) = BannerSource(condition, quests, instances);
            entry.SourceType = type;
            entry.SourceDetail = detail.Length > 0 ? $"{element} - {detail}" : element;
            entry.SourceQuestId = quest;
            entry.SourceQuestAt = quest != 0 ? entry.SourceDetail.Length - detail.Length : 0;
            if (duty != 0)
                entry.SourceDuties = [duty];
        }

        var backgrounds = data.GetExcelSheet<BannerBg>().Where(r => Collected(r.UnlockCondition) != null).ToList();
        var backgroundsPerCondition = backgrounds.GroupBy(r => r.UnlockCondition.RowId).ToDictionary(g => g.Key, g => g.Count());
        foreach (var row in backgrounds)
        {
            var condition = row.UnlockCondition.Value;
            var id = backgroundsPerCondition[condition.RowId] == 1 ? condition.RowId : BackgroundIds + row.RowId;
            AddElement(id, row.Name.ExtractText(), (uint)Math.Max(0, row.Icon), row.Image, Loc.PortraitBackground, condition, u => u.IsBannerBgUnlocked(row));
        }

        foreach (var row in data.GetExcelSheet<BannerFrame>())
        {
            if (Collected(row.UnlockCondition) is { } condition)
                AddElement(FrameIds + row.RowId, row.Name.ExtractText(), (uint)Math.Max(0, row.Icon), row.Image, Loc.PortraitFrame, condition, u => u.IsBannerFrameUnlocked(row));
        }

        foreach (var row in data.GetExcelSheet<BannerDecoration>())
        {
            if (Collected(row.UnlockCondition) is { } condition)
                AddElement(AccentIds + row.RowId, row.Name.ExtractText(), (uint)Math.Max(0, row.Icon), row.Image, Loc.PortraitAccent, condition, u => u.IsBannerDecorationUnlocked(row));
        }

        // An expression is an emote, and so are most poses. The ones of an emote that has to be
        // unlocked come with it, whatever their own condition says: the emotes collection has them.
        foreach (var row in data.GetExcelSheet<BannerFacial>())
        {
            if (Collected(row.UnlockCondition) is { } condition && row.Emote.ValueNullable is { UnlockLink: 0 } emote)
                AddElement(ExpressionIds + row.RowId, emote.Name.ExtractText(), ExpressionIcon, 0, Loc.PortraitExpression, condition, u => u.IsBannerFacialUnlocked(row));
        }

        foreach (var row in data.GetExcelSheet<BannerTimeline>())
        {
            if (Collected(row.UnlockCondition) is not { } condition)
                continue;

            // A pose without a name of its own has the name of its emote or of its action.
            var name = row.Name.ExtractText();
            if (row.AdditionalData.TryGetValue<Emote>(out var emote))
            {
                if (emote.UnlockLink != 0)
                    continue;

                if (name.Length == 0)
                    name = emote.Name.ExtractText();
            }
            else if (name.Length == 0 && row.AdditionalData.TryGetValue<Lumina.Excel.Sheets.Action>(out var action))
            {
                name = action.Name.ExtractText();
            }

            AddElement(PoseIds + row.RowId, name, (uint)Math.Max(0, row.Icon), 0, Loc.PortraitPose, condition, u => u.IsBannerTimelineUnlocked(row));
        }

        // The unlock state has no call for the elements of a plate: it is the one of their condition,
        // which is all the calls for the portrait elements look at as well.
        foreach (var row in data.GetExcelSheet<CharaCardBase>())
        {
            if (Collected(row.UnlockCondition) is { } condition)
                AddElement(BasePlateIds + row.RowId, row.Name.ExtractText(), BackgroundIcon, row.Image, Loc.PlateBase, condition, u => u.IsBannerConditionUnlocked(condition));
        }

        foreach (var row in data.GetExcelSheet<CharaCardDecoration>())
        {
            if (Collected(row.UnlockCondition) is not { } condition)
                continue;

            var (element, icon) = row.Component switch
            {
                BackingComponent => (Loc.PlateBacking, BackgroundIcon),
                PatternOverlayComponent => (Loc.PlatePatternOverlay, BackgroundIcon),
                PortraitFrameComponent => (Loc.PlatePortraitFrame, FrameIcon),
                PlateFrameComponent => (Loc.PlateFrame, FrameIcon),
                PlateAccentComponent => (Loc.PlateAccent, AccentIcon),
                _ => (Loc.PlateElement, AccentIcon),
            };
            AddElement(PlateDecorationIds + row.RowId, row.Name.ExtractText(), icon, row.Image, element, condition, u => u.IsBannerConditionUnlocked(condition));
        }

        // One row is both the top and the bottom border, or the top one alone.
        foreach (var row in data.GetExcelSheet<CharaCardHeader>())
        {
            if (Collected(row.UnlockCondition) is not { } condition)
                continue;

            var element = row.BottomImage == 0 ? Loc.PlateTopBorder : row.TopImage == 0 ? Loc.PlateBottomBorder : Loc.PlateBorders;
            AddElement(PlateBorderIds + row.RowId, row.Name.ExtractText(), FrameIcon, row.TopImage != 0 ? row.TopImage : row.BottomImage, element, condition, u => u.IsBannerConditionUnlocked(condition));
        }
    }

    /// <summary>
    /// Where what a BannerCondition unlocks comes from: the quest, or the duty with its
    /// ContentFinderCondition row. For anything else, the hint the game gives, when it has one:
    /// without it the source is unknown and the detail empty.
    /// </summary>
    private static (SourceType Type, string Detail, uint Duty, uint Quest) BannerSource(BannerCondition condition, ExcelSheet<Quest> quests, ExcelSheet<InstanceContent> instances)
    {
        var criterion = condition.UnlockCriteria1[0].RowId;
        switch (condition.UnlockType1)
        {
            case QuestCondition:
                var quest = SourceFinder.Clean(quests.GetRowOrDefault(criterion)?.Name.ExtractText() ?? string.Empty);
                if (quest.Length > 0)
                    return (SourceType.Quest, quest, 0, criterion);
                break;

            case DutyCondition:
                if (instances.GetRowOrDefault(criterion)?.ContentFinderCondition.ValueNullable is { } duty && Loc.Capitalized(duty.Name.ExtractText()) is { Length: > 0 } dutyName)
                {
                    var type = duty.ContentType.RowId switch
                    {
                        DungeonContent => SourceType.Dungeon,
                        TrialContent => SourceType.Trial,
                        RaidContent or ChaoticRaidContent or UltimateRaidContent => SourceType.Raid,
                        _ => SourceType.Duty,
                    };
                    return (type, dutyName, duty.RowId, 0);
                }

                break;
        }

        var hint = SourceFinder.Clean(condition.UnlockHint.ValueNullable?.Text.ExtractText() ?? string.Empty);
        return hint.Length > 0 ? (SourceType.Other, hint, 0u, 0u) : (SourceType.Unknown, string.Empty, 0u, 0u);
    }
}
