using System;
using System.Collections.Generic;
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
    /// A duty no quest unlocks, which opens once another is cleared, names that duty instead: the
    /// trial an extreme trial is the harder version of, and what <see cref="ManualData.DutyUnlockDuties"/> holds.
    /// A raid past the first of its tier is unlocked by what unlocks the first.
    ///
    /// Left out: the duties that are not instances (the game only tracks completion for those),
    /// PvP, Gold Saucer, deep dungeons and the other contents that are entered, not cleared, and
    /// the trials kept for special events (<see cref="ManualData.EventDuties"/>).
    /// </summary>
    private void LoadDuties()
    {
        var unlockQuests = DutyUnlockQuests();
        var instances = data.GetExcelSheet<InstanceContent>();
        var transients = data.GetExcelSheet<ContentFinderConditionTransient>();
        var duties = data.GetExcelSheet<ContentFinderCondition>()
            .Where(r => r.ContentLinkType == InstanceContentLink && (r.IsInDutyFinder || r.HighEndDuty) && DutyContentTypes.Contains(r.ContentType.RowId) && !ManualData.EventDuties.Contains(r.RowId))
            .OrderBy(r => Array.IndexOf(DutyContentTypes, r.ContentType.RowId)).ThenBy(r => r.SortKey).ThenBy(r => r.RowId);

        var entries = new Dictionary<uint, Collectable>();
        var trials = new List<(ContentFinderCondition Row, Collectable Entry)>();
        var byInstance = new Dictionary<uint, Collectable>();
        var tierFirsts = new Dictionary<uint, uint>();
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

            entries[row.RowId] = duty;
            byInstance[instanceId] = duty;
            if (instance.ReqInstance.RowId != 0)
                tierFirsts[row.RowId] = instance.ReqInstance.RowId;
            if (contentType.RowId == TrialContent)
                trials.Add((row, duty));
            Describe(duty, () => transients.GetRowOrDefault(row.RowId)?.Description);
            duty.ImageId = row.Image;
            duty.IsDutyUnlocked = u => u.IsInstanceContentUnlocked(instance);
            duty.SourceType = DutySource(contentType.RowId);
            duty.Level = row.ClassJobLevelRequired;

            // The quest that unlocks the duty is its detail: the kind of duty is its icon, its level a column.
            // Several quests can unlock one duty, any of which does: the first until the state says which is done.
            var quests = unlockQuests.Find(row.RowId, instanceId, row.ClassJobLevelRequired)
                .Select(quest => (quest.RowId, SourceFinder.Clean(quest.Name.ExtractText()))).ToList();
            if (quests.Count > 0)
            {
                (duty.SourceQuestId, duty.SourceDetail) = quests[0];
                if (quests.Count > 1)
                    duty.SourceQuestOptions = quests;
            }

            // The sheets give the expansion of a duty, not its patch. ExVersion starts at 0 for A Realm Reborn (2.x).
            if (row.TerritoryType.ValueNullable is { } territory)
                duty.ExpansionWithoutPatch = (int)territory.ExVersion.RowId + 2;
        }

        // The duties no quest unlocks, which open once another is cleared: that duty is their detail.
        foreach (var (id, before) in ManualData.DutyUnlockDuties)
        {
            if (entries.TryGetValue(id, out var duty) && entries.TryGetValue(before, out var previous))
                OpenAfter(duty, previous);
        }

        // An extreme trial opens once the trial it is the harder version of is cleared. No sheet ties
        // the two, but both are fought in the same place (the same map file, TerritoryType.Bg): the
        // first trial the sheet lists there is the normal one. The extreme trials fought in a place
        // of their own are written by hand, above.
        foreach (var place in trials.Where(t => !t.Row.TerritoryType.Value.Bg.IsEmpty).GroupBy(t => t.Row.TerritoryType.Value.Bg.ExtractText()))
        {
            var normal = place.OrderBy(t => t.Row.SortKey).ThenBy(t => t.Row.RowId).First();
            foreach (var (_, harder) in place.Where(t => t.Row.SortKey > normal.Row.SortKey))
                OpenAfter(harder, normal.Entry);
        }

        // The NPC to speak to is where a duty is unlocked from, once its quest or the duty before it is done.
        var unlockedBy = DutyUnlockNpcs(entries.Keys.ToHashSet(), instances);
        foreach (var (id, place) in unlockedBy)
            entries[id].Places = [place];

        // What unlocks the first raid of a tier unlocks the others: they have its quest, or its NPC.
        // The sheets name the first raid of the tier of the later savage raids, as an instance; the
        // tiers before are written by hand.
        var firsts = tierFirsts.Where(t => byInstance.ContainsKey(t.Value)).Select(t => (t.Key, First: byInstance[t.Value]))
            .Concat(ManualData.DutyTierFirsts.Where(t => entries.ContainsKey(t.Value)).Select(t => (t.Key, First: entries[t.Value])));
        foreach (var (id, first) in firsts)
        {
            if (!entries.TryGetValue(id, out var duty) || duty == first || duty.SourceQuestId != 0 || duty.UnlockDuty != null)
                continue;

            (duty.SourceQuestId, duty.SourceDetail, duty.SourceQuestOptions) = (first.SourceQuestId, first.SourceDetail, first.SourceQuestOptions);
            if (unlockedBy.TryGetValue(first.Id, out var npc) && duty.Places.Count == 0)
                duty.Places = [npc];
        }

        // A duty that names a quest, or a duty already, keeps it.
        static void OpenAfter(Collectable duty, Collectable previous)
        {
            if (duty.SourceQuestId != 0 || duty.UnlockDuty != null)
                return;

            duty.UnlockDuty = previous;
            duty.SourceDetail = previous.Name;
        }
    }

    // What the talk script of an NPC calls a duty it unlocks: as a ContentFinderCondition row, then as an InstanceContent row.
    private static readonly string[] TalkDutyInstructions = ["ID_BATTLE", "ID_RAID", "ID_WEAPON", "CFC_"];
    private static readonly string[] TalkInstanceInstructions = ["INSTANCECONTENT", "IC_RAID", "CONTENT_CHECK"];

    /// <summary>
    /// Where the NPC that unlocks a duty stands, for the duties asked for (ContentFinderCondition
    /// rows): the Wandering Minstrel of an expansion for its extreme trials and its ultimate raids,
    /// the NPC of a raid series for the first savage raid of each of its tiers. No sheet says so
    /// outright, but the talk script of such an NPC (CustomTalk) names the duties it unlocks. A
    /// script no NPC has is the one of an object, which the sheets do not tie to it: the terminal
    /// of Omega, written by hand (<see cref="ManualData.TalkObjects"/>).
    /// </summary>
    private Dictionary<uint, Place> DutyUnlockNpcs(HashSet<uint> wanted, Lumina.Excel.ExcelSheet<InstanceContent> instances)
    {
        var dutiesByTalk = new Dictionary<uint, List<uint>>();
        foreach (var talk in data.GetExcelSheet<CustomTalk>())
        {
            foreach (var param in talk.Script)
            {
                var instruction = param.ScriptInstruction.ExtractText();
                var duty = TalkDutyInstructions.Any(prefix => instruction.StartsWith(prefix, StringComparison.Ordinal)) ? param.ScriptArg
                    : TalkInstanceInstructions.Any(prefix => instruction.StartsWith(prefix, StringComparison.Ordinal)) ? instances.GetRowOrDefault(param.ScriptArg)?.ContentFinderCondition.RowId ?? 0
                    : 0;
                if (!wanted.Contains(duty))
                    continue;

                if (!dutiesByTalk.TryGetValue(talk.RowId, out var known))
                    dutiesByTalk[talk.RowId] = known = [];
                known.Add(duty);
            }
        }

        var dutiesByNpc = new Dictionary<uint, List<uint>>();
        foreach (var npc in data.GetExcelSheet<ENpcBase>())
        {
            foreach (var handler in npc.ENpcData)
            {
                if (!dutiesByTalk.TryGetValue(handler.RowId, out var duties))
                    continue;

                if (!dutiesByNpc.TryGetValue(npc.RowId, out var known))
                    dutiesByNpc[npc.RowId] = known = [];
                known.AddRange(duties);
            }
        }

        var dutiesByObject = new Dictionary<uint, List<uint>>();
        foreach (var (talk, eobj) in ManualData.TalkObjects)
        {
            if (dutiesByTalk.TryGetValue(talk, out var duties))
                dutiesByObject[eobj] = duties;
        }

        var places = new Dictionary<uint, Place>();
        if (dutiesByNpc.Count == 0 && dutiesByObject.Count == 0)
            return places;

        var aetherytes = new AetheryteFinder(data);
        var objectNames = data.GetExcelSheet<EObjName>();
        foreach (var level in data.GetExcelSheet<Level>())
        {
            List<uint>? duties;
            Place? place;
            if (level.Type == ENpcLevel && dutiesByNpc.TryGetValue(level.Object.RowId, out duties))
                place = NpcPlace(level, aetherytes);
            else if (level.Type == EObjLevel && dutiesByObject.TryGetValue(level.Object.RowId, out duties))
                place = LevelPlace(level, Loc.Capitalized(objectNames.GetRowOrDefault(level.Object.RowId)?.Singular.ExtractText() ?? string.Empty), aetherytes);
            else
                continue;

            if (place == null)
                continue;

            foreach (var duty in duties)
                places.TryAdd(duty, place);
        }

        return places;
    }

    // What the script of a quest calls a duty it names, and what it calls what it unlocks.
    private const string DutyInstruction = "INSTANCEDUNGEON";
    private const string UnlockInstruction = "UNLOCK";

    // How many duties a quest can name and still lead into each: more, and it only asks for them.
    private const int MaxDutiesLedInto = 3;

    /// <summary>
    /// The quests that unlock each duty (InstanceContent row), any one of which does. No sheet ties every duty to its quest:
    /// the Quest sheet names the duty a quest unlocks for a few of them (InstanceContentUnlock), which
    /// is taken first: every quest that names it, as the quest of each city for the first guildhest. For the others, the quest is read from the scripts of the quests: a quest names
    /// the duties it deals with (QuestParams). A quest that unlocks something unlocks the duty it
    /// names first; one that unlocks nothing and names a few (the last quest of a story names its
    /// dungeon and its trial) leads into each, while one that names many (a relic step) only asks
    /// for them. That is a guess, right for the duties a quest of the story leads into. The duties it
    /// gets wrong or misses are written by hand (<see cref="ManualData.DutyUnlockQuests"/>), and the
    /// duties an NPC unlocks without a quest of their own have none.
    /// </summary>
    private DutyQuests DutyUnlockQuests()
    {
        var named = new Dictionary<uint, List<Quest>>();
        var guessed = new Dictionary<uint, List<(Quest Quest, bool Unlocks)>>();
        foreach (var quest in data.GetExcelSheet<Quest>())
        {
            // A quest without a genre is one the journal no longer has: an older variant of another.
            if (quest.Name.IsEmpty || quest.JournalGenre.RowId == 0)
                continue;

            if (quest.InstanceContentUnlock.RowId != 0)
            {
                if (!named.TryGetValue(quest.InstanceContentUnlock.RowId, out var known))
                    named[quest.InstanceContentUnlock.RowId] = known = [];
                known.Add(quest);
            }

            var unlocks = false;
            var duties = new List<uint>();
            foreach (var param in quest.QuestParams)
            {
                var instruction = param.ScriptInstruction.ExtractText();
                unlocks |= instruction.Contains(UnlockInstruction, StringComparison.Ordinal);
                if (param.ScriptArg != 0 && instruction.StartsWith(DutyInstruction, StringComparison.Ordinal) && !duties.Contains(param.ScriptArg))
                    duties.Add(param.ScriptArg);
            }

            // Past the first, a duty is one the quest leads into at best: never one it is known to unlock.
            var kept = duties.Count <= MaxDutiesLedInto ? duties.Count : unlocks ? 1 : 0;
            for (var i = 0; i < kept; i++)
            {
                if (!guessed.TryGetValue(duties[i], out var candidates))
                    guessed[duties[i]] = candidates = [];
                candidates.Add((quest, unlocks && i == 0));
            }
        }

        return new DutyQuests(data.GetExcelSheet<Quest>(), named, guessed);
    }

    private sealed class DutyQuests(Lumina.Excel.ExcelSheet<Quest> sheet, Dictionary<uint, List<Quest>> named, Dictionary<uint, List<(Quest Quest, bool Unlocks)>> guessed)
    {
        /// <summary>
        /// The quests that unlock the duty (ContentFinderCondition row, InstanceContent row) entered
        /// at that level, any one of which does. Empty when none is known.
        /// </summary>
        public IReadOnlyList<Quest> Find(uint duty, uint instance, int level)
        {
            if (ManualData.DutyUnlockQuests.TryGetValue(duty, out var written))
                return written.Select(id => sheet.GetRowOrDefault(id)).OfType<Quest>().ToList();

            if (named.TryGetValue(instance, out var quests))
                return quests;

            // Every quest that unlocks something, as each unlocks the duty. Else one the character can
            // take before the duty, which leaves out a later quest that sends back into it: the
            // lowest level, the first of the sheet.
            var candidates = guessed.GetValueOrDefault(instance)?
                .Where(c => c.Unlocks || c.Quest.ClassJobLevel[0] <= level)
                .OrderByDescending(c => c.Unlocks).ThenBy(c => c.Quest.ClassJobLevel[0]).ThenBy(c => c.Quest.RowId)
                .ToList() ?? [];
            return candidates.Where((c, i) => i == 0 || c.Unlocks).Select(c => c.Quest).ToList();
        }
    }
}
