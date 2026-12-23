// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The tavern's counter (#4591): a settlement's innkeeper sells food and drinks. The person stays who it always was — a
/// resident with the role <c>settler</c> and the job <c>innkeeper</c>, the same name, look, bed, wishes and day — so no cast
/// of any world moves and every existing tavern has a counter at once. Buying is one more answer of the innkeeper's talk
/// (<c>data/dialogs.json</c>, consequence <see cref="TradeConsequence"/>): the closing line carries
/// <see cref="NpcDialogState.ActionTrade"/> and the client opens the trade screen bound to that person.
/// <para>The market resolves the innkeeper as the counter <see cref="MarketCounters.TavernTheme"/> of its settlement
/// (<see cref="TavernPlace"/>), served only while the innkeeper is at work behind the tavern's counter — asleep, at a
/// festival or on the way somewhere, the counter is closed.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The talk's consequence that opens the speaker's counter.</summary>
    internal const string TradeConsequence = "trade";

    /// <summary>The job of a tavern's keeper.</summary>
    private const string InnkeeperJob = "innkeeper";

    /// <summary>How far from its post behind the counter the innkeeper still serves (it steps about a little).</summary>
    private const double TavernCounterRange = 4.0;

    /// <summary>Whether this is the keeper of a settlement's tavern.</summary>
    private static bool IsInnkeeper(ServerNpc npc) => npc.Job == InnkeeperJob && npc.BaseId == 0 && npc.Settlement.Length > 0;

    /// <summary>Whether the innkeeper serves right now: awake, on duty (by day and in the evening — or not yet reached by the
    /// first routine pass after a boot, when everybody still stands at the post they spawned at) and at the counter.</summary>
    private bool TavernServes(ServerNpc npc)
        => !npc.VisitingAway && npc.Pose == 0 && npc.HasWork && (npc.Phase is NpcPhase.Unset or NpcPhase.Day)
           && WrapDistSq(npc.Pos, npc.Work) <= TavernCounterRange * TavernCounterRange;

    /// <summary>The innkeeper <paramref name="npcId"/> within vendor reach of the player, or null.</summary>
    private ServerNpc? InnkeeperInReach(PlayerState player, int npcId)
        => _npcs.FirstOrDefault(n => n.Id == npcId && IsInnkeeper(n)
            && WrapDistSq(player.Position, n.Pos) <= MarketStock.VendorReach * (double)MarketStock.VendorReach);

    /// <summary>The tavern's counter behind <paramref name="innkeeper"/>, or null with the refusal while it is closed. Its
    /// place key and purse are the settlement's, like those of a stall (<see cref="GroundVendorPlace"/>).</summary>
    private MarketPlace? TavernPlace(ServerNpc innkeeper, out string refusal)
    {
        refusal = TavernServes(innkeeper) ? string.Empty : "@srv.market.tavern_closed";
        return refusal.Length == 0
            ? GroundVendorPlace(new MarketPlace { Theme = MarketCounters.TavernTheme, Vendor = innkeeper }, innkeeper)
            : null;
    }

    /// <summary>"What is there to eat and drink?": the trade screen opens after the line, or the innkeeper says that the
    /// counter is closed.</summary>
    private void ApplyTradeConsequence(PlayerSession session, ServerNpc npc)
    {
        if (IsInnkeeper(npc) && TavernServes(npc))
        {
            _dialogAction = NpcDialogState.ActionTrade;
        }
        else
        {
            _dialogResponseOverride = Localize(session.Locale, "dlg.innkeeper.r_closed");
        }
    }

    /// <summary>A trade at the tavern goes on the innkeeper's own memory, not on that of a vendor who happens to stand near.</summary>
    private bool RecordTavernTrade(PlayerSession session, MarketPlace place)
    {
        if (place.Vendor is not { } innkeeper || !IsInnkeeper(innkeeper))
        {
            return false;
        }

        RecordNpcInteraction(session.State, DialogNpcKey(session, innkeeper), innkeeper.Name, innkeeper.Role, NpcInteractionKind.Trade, innkeeper.Settlement);
        return true;
    }
}
