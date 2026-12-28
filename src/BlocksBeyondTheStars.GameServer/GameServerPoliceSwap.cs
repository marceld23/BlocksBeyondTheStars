// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The police officer swaps a job (#4742): whoever asks for one while holding a job from another city or world, or one whose
/// robber has no hideout that can be found, may hand it back for one of this station's. No penalty — and nothing to fish for:
/// <list type="bullet">
/// <item>the new job is the one this station would offer anyway (<see cref="EnsurePoliceMission"/>), with its normal reward;
/// only where the open job is this station's own is it the next number whose robber has a hideout. The one handed back is
/// that station's next job again, the very same;</item>
/// <item>one swap per player, station and in-game day, kept as a milestone like the doctor's visit.</item>
/// </list>
/// The offer is the talk's second step (<c>data/dialogs.json</c>, <c>police_officer</c>, node <see cref="PoliceSwapNode"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The dialogue consequence "yes, swap it".</summary>
    internal const string PoliceSwapConsequence = "policeswap";

    /// <summary>The step of the officer's talk that asks for the swap.</summary>
    internal const int PoliceSwapNode = 1;

    /// <summary>Milestone of a swap: <c>police:swapped:&lt;day&gt;:&lt;place key&gt;</c>. Only today's are kept.</summary>
    internal const string PoliceSwapMilestonePrefix = "police:swapped:";

    /// <summary>How many job numbers are tried for a robber with a hideout.</summary>
    private const int PoliceSwapSlots = 8;

    /// <summary>The player asked for a job while his robber is still at large: the officer names him, and offers the swap when
    /// the job is not one of here to be done now.</summary>
    private void AnswerWithRobberAtLarge(PlayerSession session, SettlementInstance s, string missionId, PoliceMissionIds.Parsed parts)
    {
        string boardKey = SettlementPlaceKey(s);
        string key = RobberAtLargeKey(missionId, parts, boardKey, "dlg.police_officer.r_busy");
        string again = string.Empty;
        if (key != "dlg.police_officer.r_busy" && PoliceSwapJob(session.State, s) is not null)
        {
            if (session.State.Milestones.Contains(PoliceSwapMilestone(boardKey)))
            {
                again = " " + Localize(session.Locale, "dlg.police_officer.r_swap_again");
            }
            else
            {
                key = key == "dlg.police_officer.r_hidden" ? "dlg.police_officer.r_swap_hidden" : "dlg.police_officer.r_swap_far";
                session.Npc.Conversation!.NextNode = PoliceSwapNode;
            }
        }

        _dialogResponseOverride = Localize(session.Locale, key)
            .Replace("{name}", Localize(session.Locale, ArrestRules.NicknameKey(parts.Nickname))) + again;
    }

    /// <summary>The step a reply leads to: the one its consequence named (<paramref name="led"/>; its answer opens that step), else
    /// the reply's own.</summary>
    private static int TakeNextNode(NpcConversation talk, int next, out bool led)
    {
        led = talk.NextNode is not null;
        next = talk.NextNode ?? next;
        talk.NextNode = null;
        return next;
    }

    /// <summary>"Yes, swap it": the open job goes back and this station's is taken. Checked again from the start — the talk may
    /// have stood open for a while.</summary>
    private void ApplyPoliceSwapConsequence(PlayerSession session, ServerNpc npc)
    {
        var p = session.State;
        _dialogResponseOverride = Localize(session.Locale, "dlg.police_officer.r_quiet");
        if (OfficerSettlement(npc) is not { } s || OpenPoliceMission(p) is not { } old || !PoliceMissionIds.TryParse(old.MissionId, out var oldParts))
        {
            return;
        }

        string boardKey = SettlementPlaceKey(s);
        if (RobberAtLargeKey(old.MissionId, oldParts, boardKey, string.Empty).Length == 0
            || p.Milestones.Contains(PoliceSwapMilestone(boardKey))
            || PoliceSwapJob(p, s) is not { } offered || !PoliceMissionIds.TryParse(offered, out var parts))
        {
            return;
        }

        int at = p.Missions.IndexOf(old);
        p.Missions.RemoveAt(at);
        HandleAcceptMission(session, offered, fromOfficer: true);
        if (HeldPoliceMission(p)?.MissionId != offered)
        {
            p.Missions.Insert(at, old); // refused: nothing changed
            SendMissionList(session);
            return;
        }

        string today = PoliceSwapMilestonePrefix + MarketDay.ToString(CultureInfo.InvariantCulture) + ":";
        p.Milestones.RemoveWhere(m => m.StartsWith(PoliceSwapMilestonePrefix, StringComparison.Ordinal) && !m.StartsWith(today, StringComparison.Ordinal));
        p.Milestones.Add(PoliceSwapMilestone(boardKey));
        SayPoliceJobTaken(session, parts);
    }

    private string PoliceSwapMilestone(string boardKey)
        => PoliceSwapMilestonePrefix + MarketDay.ToString(CultureInfo.InvariantCulture) + ":" + boardKey;

    /// <summary>The job this station gives for the one the player holds, or null: the next number the player has not had here, and
    /// where that very station's robbers do not all find a hideout the first of the following numbers that has one.</summary>
    private string? PoliceSwapJob(PlayerState player, SettlementInstance s)
    {
        if (!BanditsActive)
        {
            return null;
        }

        string boardKey = SettlementPlaceKey(s);
        int slot = 0;
        bool own = false;
        foreach (var m in player.Missions)
        {
            if (PoliceMissionIds.TryParse(m.MissionId, out var parsed) && parsed.Place == boardKey)
            {
                slot = Math.Max(slot, parsed.Slot + 1);
                own |= m.Status != MissionStatus.TurnedIn;
            }
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < (own ? PoliceSwapSlots : 1); i++)
        {
            if (TryOfferPoliceSlot(boardKey, s, slot + i, ids) is { } id)
            {
                return id;
            }
        }

        return null;
    }
}
