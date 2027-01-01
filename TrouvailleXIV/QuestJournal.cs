using System.Collections.Generic;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace TrouvailleXIV;

/// <summary>
/// Opens the journal of the game on a quest, and links a quest in the chat log, the way the game's
/// own links to a quest do. The journal only holds the quests the character has accepted or completed.
/// </summary>
internal static unsafe class QuestJournal
{
    /// <summary>The journal entry type of a quest, as opposed to a levequest.</summary>
    private const uint QuestType = 1;

    /// <summary>The color of the game's own links in the chat log (UIColor row).</summary>
    private const ushort LinkColor = 500;

    /// <param name="quest">The Quest row of the quest.</param>
    public static void Open(uint quest)
    {
        var agent = AgentQuestJournal.Instance();
        if (agent == null)
            return;

        // The journal knows a quest by its number: its row without the 65536 every row of the sheet starts from.
        agent->OpenForQuest(quest & 0xFFFF, QuestType, 0, true);
    }

    /// <summary>
    /// Of the given Quest rows, the first that is in the journal of the character, accepted and
    /// not completed yet. 0 when none is.
    /// </summary>
    public static uint Accepted(IReadOnlyList<uint> quests)
    {
        var manager = QuestManager.Instance();
        if (manager == null)
            return 0;

        foreach (var quest in quests)
        {
            if (manager->IsQuestAccepted((ushort)(quest & 0xFFFF)))
                return quest;
        }

        return 0;
    }

    /// <summary>Writes a link to the quest in the chat log, where only the player sees it.</summary>
    /// <param name="quest">The Quest row of the quest.</param>
    /// <param name="name">The name of the quest, the text of the link.</param>
    public static void Link(uint quest, string name)
        => Plugin.ChatGui.Print(new SeStringBuilder()
            .AddQuestLink(quest)
            .AddUiForeground(LinkColor)
            .AddText($"{(char)SeIconChar.LinkMarker}{name}")
            .AddUiForegroundOff()
            .Add(RawPayload.LinkTerminator)
            .Build());
}
