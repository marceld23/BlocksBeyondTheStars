// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.GameServer;

/// <summary>Flying over a planet (#4790): how a pilot gets into a body's world, and what a leave and a join in the middle of a
/// flight do.</summary>
public sealed partial class GameServer
{
    /// <summary>Moves a diving pilot from space into the sky of the body, once its world is ready.</summary>
    private void EnterBodyWorld(PlayerSession session)
    {
    }

    /// <summary>The player leaves the server in the air: a place to stand goes into the save, not the ship's place in the sky.</summary>
    private void AirFlightOnLeave(PlayerSession session)
    {
    }

    /// <summary>The last step of setting up a joining player's ship: who left or crashed in the air wakes up aboard the parked
    /// ship.</summary>
    private void AirFlightOnLoad(PlayerSession session)
    {
    }
}
