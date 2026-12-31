// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.Core;

/// <summary>What the docking key does inside the own floating ship.</summary>
public enum ShipNeighbourPrompt
{
    None,

    /// <summary>Ask the pilot beside us to dock.</summary>
    Dock,

    /// <summary>Docked, and the friend's ship floats parked: go over.</summary>
    GoOver,

    /// <summary>Docked, but the friend sits at the helm: ask to come over.</summary>
    Ask,
}

/// <summary>#4897: the docking key inside the own floating ship, from what the server says about the ship beside it
/// (<see cref="ShipNeighbour"/>). The flight view has rules of its own (<see cref="ShipVisitRules"/>); the server decides.</summary>
public static class ShipNeighbourRules
{
    /// <param name="neighbour">The last word of the server; null or empty = nobody there.</param>
    /// <param name="docked">Docked with anybody.</param>
    /// <param name="partner">With whom.</param>
    /// <param name="visits">The server can do visits.</param>
    public static ShipNeighbourPrompt Prompt(ShipNeighbour? neighbour, bool docked, string? partner, bool visits)
    {
        if (neighbour == null || string.IsNullOrEmpty(neighbour.PlayerId))
        {
            return ShipNeighbourPrompt.None;
        }

        if (!docked)
        {
            return ShipNeighbourPrompt.Dock;
        }

        if (!visits || !string.Equals(partner, neighbour.PlayerId, StringComparison.Ordinal))
        {
            return ShipNeighbourPrompt.None;
        }

        return neighbour.Ship switch
        {
            NeighbourShips.Parked => ShipNeighbourPrompt.GoOver,
            NeighbourShips.Flying => ShipNeighbourPrompt.Ask,
            _ => ShipNeighbourPrompt.None, // one seat: no room for a guest
        };
    }
}
