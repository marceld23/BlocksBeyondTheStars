// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.GameServer;

/// <summary>The planet map from the air (#4800): the facade of <see cref="AirMapSystem"/> (ADR 0019).</summary>
public sealed partial class GameServer : IAirMapHost
{
    private void TickAirMap(double dt) => _airMapSystem.Tick(dt);

    private void SendSeenFromAir(PlayerSession session, string bodyId) => _airMapSystem.SendSeen(session, bodyId);

    /// <summary>Whether this player's map may name what stands in this column of the active world.</summary>
    private bool MapShows(PlayerSession session, int x, int z) => true;
}
