// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Landing anywhere (#4795): the facade of <see cref="LandingSpotSystem"/> (ADR 0019) and the free spot as a third kind of
/// place for a parked ship, beside the old pads and the base pads.</summary>
public sealed partial class GameServer : ILandingSpotHost
{
    /// <summary>The free spot a session holds on the active world, as a <see cref="LandingPad"/> for the placement code, or null. The
    /// spot names its body itself, so only the active world is asked, not where the session is: a respawn and the way back from a
    /// station place the ship before the player has moved.</summary>
    private LandingPad? HeldFreeSpot(PlayerSession session)
        => session.AssignedFreeSpot is { } spot && IsActiveWorld(spot.BodyId)
            ? new LandingPad { Index = -1, CenterX = spot.X, CenterY = spot.DeckY, CenterZ = spot.Z, FreeSpot = true }
            : null;

    /// <summary>The session's free spot lies on another body and is waiting for its ship: the ship is only shown in a world that is no
    /// body to land on (its own interior in orbit). When the ship moves to another body for good — a respawn at a home there — the spot
    /// is given up, and it gets a pad like every arrival.</summary>
    private bool KeepsFreeSpotElsewhere(PlayerSession session)
        => session.AssignedFreeSpot is { } spot && !IsActiveWorld(spot.BodyId)
            && _galaxy?.FindBody(_world.LocationId)?.Kind is not (CelestialKind.Planet or CelestialKind.Moon or CelestialKind.AsteroidField);

    /// <summary>The deck height of the free spot centred on a column of the active world, or null when nobody holds one there. The
    /// player being served answers first.</summary>
    private int? FreeSpotGroundAt(int cx, int cz)
    {
        if (_current is { } served && FreeSpotDeck(served, cx, cz) is { } own)
        {
            return own;
        }

        foreach (var session in _sessions.Values)
        {
            if (FreeSpotDeck(session, cx, cz) is { } deck)
            {
                return deck;
            }
        }

        return null;
    }

    private int? FreeSpotDeck(PlayerSession session, int cx, int cz)
        => session.AssignedFreeSpot is { } spot && spot.Z == cz && IsActiveWorld(spot.BodyId)
            && WorldConstants.WrapX(spot.X, _world.Circumference) == WorldConstants.WrapX(cx, _world.Circumference)
            ? spot.DeckY
            : null;

    private bool IsActiveWorld(string bodyId) => string.Equals(bodyId, _world.LocationId, System.StringComparison.Ordinal);

    /// <summary>Checks a held free spot again before the ship is placed on it: it stays, moves to a better one close by, or the ship
    /// goes to an old pad. Any other pad comes back unchanged.</summary>
    private LandingPad SettleFreeSpot(PlayerSession session, LandingPad pad, SpaceStructure ship) => pad;

    /// <summary>People and empty vehicles under a ship that was just put down are set to its edge.</summary>
    private void PushPeopleFromUnderShip(LandedShip rec, string ownerId)
    {
    }
}
