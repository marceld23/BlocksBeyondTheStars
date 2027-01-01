// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The test seams of the NPC dialogs (<c>GameServerNpcDialogs.cs</c>).</summary>
public sealed partial class GameServer
{
    /// <summary>Test seam: talks to the given NPC as the player (mirrors <see cref="TalkToNpcIntent"/>), on the player's
    /// own world as the dispatcher would.</summary>
    public void TalkToNpcForTest(string playerId, int npcId)
    {
        if (FindSessionByPlayerId(playerId) is { } s)
        {
            Serve(s);
            HandleTalkToNpc(s, new TalkToNpcIntent { NpcId = npcId });
        }
    }

    /// <summary>Test seam: picks a reply in the player's active dialogue (#2616: <paramref name="npcId"/> 0 = the
    /// current conversation, like an older client).</summary>
    public void ChooseDialogForTest(string playerId, int choiceIndex, int npcId = 0)
    {
        if (FindSessionByPlayerId(playerId) is { } s)
        {
            Serve(s);
            HandleNpcDialogChoice(s, new NpcDialogChoiceIntent { ChoiceIndex = choiceIndex, NpcId = npcId });
        }
    }

    /// <summary>Test seam (#2616): the player closes the panel of <paramref name="npcId"/> (the client's leave).</summary>
    public void LeaveDialogForTest(string playerId, int npcId)
        => ChooseDialogForTest(playerId, NpcDialogChoiceIntent.Leave, npcId);

    /// <summary>Test/inspection: the key + node of the player's active dialogue, or null.</summary>
    public (string Key, int Node)? ActiveDialogForTest(string playerId)
        => FindSessionByPlayerId(playerId)?.Npc.Conversation is { } c ? (c.Dialog.Key, c.Node) : null;

    /// <summary>Test/inspection (#2616): the NPC id the player is talking with, or null.</summary>
    public int? ConversationNpcForTest(string playerId)
        => FindSessionByPlayerId(playerId)?.Npc.Conversation?.Npc.Id;

    /// <summary>Test seam (#2616): runs the active world's conversation sweep now (skips the 1 Hz throttle).</summary>
    public void SweepNpcConversationsForTest() => SweepNpcConversations();

    /// <summary>Test/inspection (#2616): whether a player's talk holds this NPC (standing still, the routine waiting).</summary>
    public bool NpcTalkHeldForTest(int npcId) => _npcs.FirstOrDefault(n => n.Id == npcId) is { } npc && _uptime < npc.TalkHoldUntil;

    /// <summary>Test/inspection: NPC ids + names + roles + character ids on the active world.</summary>
    public IReadOnlyList<(int Id, string Name, string Role, string CharacterId)> NpcRosterForTest()
        => _npcs.Select(n => (n.Id, n.Name, n.Role, n.CharacterId)).ToList();

    /// <summary>Test seam: runs the due-radio drain immediately.</summary>
    public void TickDialogRadioForTest() => TickDialogRadio();

    /// <summary>Test seam: queues a dialog-promised radio call that is due right away.</summary>
    public void QueueDialogRadioForTest(string playerId, string npcKey, string npcName, string place,
        string bodyId, string lineKey)
        => _dialogRadioPending.Add((playerId, npcKey, npcName, place, bodyId, lineKey, _uptime,
            _uptime + DialogRadioGiveUpSeconds));

    /// <summary>Test/inspection: how many dialog-promised calls are still waiting to fire.</summary>
    public int DialogRadioPendingForTest => _dialogRadioPending.Count;

    /// <summary>Test seam: clears the repeatable-dialogue reward cooldowns (#1162), as if an hour passed.</summary>
    public void SkipDialogRewardCooldownForTest(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            session.Npc.DialogRewardCooldownUntil.Clear();
        }
    }
}
