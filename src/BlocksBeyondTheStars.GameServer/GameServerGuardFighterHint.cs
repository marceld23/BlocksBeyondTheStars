// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Where the Guard Fighter comes from (#4855; canon C20 in docs/developer/LORE_STRUCTURE.md): VEGA says once per player that the
/// guard ships of the SPS looked like this. It is one of her one-time hints, in every game mode. It waits for the player to be in
/// their own Guard Fighter in a quiet moment, so an owner from an older save hears it too.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The ship it is about.</summary>
    internal const string GuardFighterShip = "star_dart";

    /// <summary>The once-flag id of the hint.</summary>
    internal const string GuardFighterHint = "guard_fighter";

    /// <summary>Once a second per player of the active world.</summary>
    private void TickGuardFighterHint(PlayerSession session)
    {
        if (ShipOf(session).ShipType == GuardFighterShip
            && !session.State.Milestones.Contains("vega:hint:" + GuardFighterHint)
            && InOwnShip(session)
            && !session.Liveness.WantsPause && !VegaJustSpoke(session)
            && QuietForAirTalk(session) && IncidentFlightRefusal(session) is null)
        {
            ShipAiHintOnce(session, GuardFighterHint);
        }
    }

    /// <summary>Whether the player is in the ship they fly: at its helm, standing up in it, or inside the parked hull. Not on a
    /// spacewalk, and not in somebody else's ship.</summary>
    private bool InOwnShip(PlayerSession session)
    {
        var p = session.State;
        if (!p.AboardShip || p.InEva || IsVisitingShip(p.PlayerId))
        {
            return false;
        }

        return OffGround(session) || InShipInterior(p.PlayerId)
            || (_worlds.Active.LandedFor(p.PlayerId) is { Placed: true } parked && LandedBoundsContain(parked, p.Position));
    }
}
