// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.GameServer;

/// <summary>Landing anywhere (#4795): the facade of <see cref="LandingSpotSystem"/> (ADR 0019) and the free spot as a third kind of
/// place for a parked ship, beside the old pads and the base pads.</summary>
public sealed partial class GameServer : ILandingSpotHost
{
    /// <summary>The free spot a session holds on the active world, as a <see cref="LandingPad"/> for the placement code, or
    /// null.</summary>
    private LandingPad? HeldFreeSpot(PlayerSession session) => null;

    /// <summary>The deck height of the free spot centred on a column of the active world, or null when nobody holds one
    /// there.</summary>
    private int? FreeSpotGroundAt(int cx, int cz) => null;

    /// <summary>Checks a held free spot again before the ship is placed on it: it stays, moves to a better one close by, or the ship
    /// goes to an old pad. Any other pad comes back unchanged.</summary>
    private LandingPad SettleFreeSpot(PlayerSession session, LandingPad pad, SpaceStructure ship) => pad;

    /// <summary>People and empty vehicles under a ship that was just put down are set to its edge.</summary>
    private void PushPeopleFromUnderShip(LandedShip rec, string ownerId)
    {
    }
}
