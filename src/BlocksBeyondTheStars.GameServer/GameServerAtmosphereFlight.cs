// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Flying over a planet (#4790) on the server: the facade of <see cref="AtmosphereFlightSystem"/> (ADR 0019) and the two questions
/// everybody asks. <see cref="IsAirborne(string)"/> = flies a ship inside a body's world; <see cref="OffGround(string)"/> = that or
/// in space. Every rule about people on the ground asks <see cref="OffGround(string)"/>: a pilot's <c>AboardShip</c> stays true,
/// but no ship of theirs is placed.
/// </summary>
public sealed partial class GameServer : IAtmosphereFlightHost
{
    /// <summary>Whether this player flies a ship inside a body's world.</summary>
    public bool IsAirborne(string playerId) => FindSessionByPlayerId(playerId) is { } session && IsAirborne(session);

    private bool IsAirborne(PlayerSession session) => session.Flight.Airborne;

    /// <summary>Whether this player is not on the ground: flying over a planet or in space.</summary>
    public bool OffGround(string playerId) => IsAirborne(playerId) || InSpace(playerId);

    private bool OffGround(PlayerSession session) => IsAirborne(session) || InSpace(session.State.PlayerId);

    private void HandleEnterAtmosphere(PlayerSession session, EnterAtmosphereIntent intent) => _atmosphereFlightSystem.Enter(session, intent);

    private void HandleCancelEntry(PlayerSession session) => _atmosphereFlightSystem.CancelEntry(session, string.Empty);

    private void HandleEntryCoverClosed(PlayerSession session) => _atmosphereFlightSystem.CoverClosed(session);

    private void HandleLiftOff(PlayerSession session) => _atmosphereFlightSystem.LiftOff(session);

    private void HandleFlightPose(PlayerSession session, FlightPoseIntent intent) => _atmosphereFlightSystem.Pose(session, intent);

    private void HandleClimbToOrbit(PlayerSession session, ClimbToOrbitIntent intent) => _atmosphereFlightSystem.Climb(session, intent);

    private void HandleLandHere(PlayerSession session, LandHereIntent intent) => _landingSpotSystem.LandHere(session, intent);

    /// <summary>The one way a flight ends. With <paramref name="parkShip"/> the ship then stands at the pilot's own place again.</summary>
    private void EndAtmosphereFlight(PlayerSession session, FlightEnd reason, bool parkShip = false) => _atmosphereFlightSystem.End(session, reason);

    private void TickAtmosphereEntries(double dt) => _atmosphereFlightSystem.TickEntries(dt);

    /// <summary>The pilots of the active world: who flies, where they could land, what they have reserved.</summary>
    private void TickAtmosphereFlight(double dt)
    {
        _atmosphereFlightSystem.TickWorld(dt);
        foreach (var session in JoinedInActiveWorld())
        {
            if (IsAirborne(session))
            {
                _landingSpotSystem.TickRing(session);
                _landingSpotSystem.TickSearch(session);
            }
        }

        TickReservations();
        TickParkedShips();
    }
}
