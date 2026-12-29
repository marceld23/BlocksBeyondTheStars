// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.GameServer;

/// <summary>What VEGA says about flying over a planet and about the old landing pads (#4801).</summary>
public sealed partial class GameServer
{
    /// <summary>A flight begins, by a dive or a lift-off.</summary>
    private void ShipAiOnAirborne(PlayerSession session)
    {
    }

    /// <summary>Once a second while the player flies.</summary>
    private void ShipAiOnAirTick(PlayerSession session)
    {
    }

    /// <summary>The ship was put down from the air; <paramref name="kind"/> is one of <c>GameEventKeys.AirLanded*</c>.</summary>
    private void ShipAiOnAirLanded(PlayerSession session, string kind)
    {
    }
}
