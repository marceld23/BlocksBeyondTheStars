// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Flying over a planet (#4790): how a pilot gets into a body's world, and what a leave and a join in the middle of a
/// flight do.</summary>
public sealed partial class GameServer
{
    private const string NoDiveHereText = "@srv.flight.no_dive_here";

    /// <summary>Everything that must hold for a dive (#4793), at its start and on every tick until the world changes.</summary>
    string? IAtmosphereFlightHost.DiveProblem(PlayerSession session, string bodyId)
    {
        var p = session.State;
        if (!Rules.FreeSpaceFlight)
        {
            return "@srv.space.flight_disabled";
        }

        if (p.InEva)
        {
            return BoardFirstText;
        }

        if (!InSpace(p.PlayerId) || session.Spectating || session.Transit.AutomaticTransit || IsVisitingShip(p.PlayerId)
            || !CanFlyOver(bodyId) || !WithinReach(session, bodyId))
        {
            return NoDiveHereText;
        }

        return ShipLaunchProblem();
    }

    /// <summary>Whether a pilot at a place in space can fly to the body. In a system that is hidden from them (#2506) only the body they
    /// are at is left, so that nobody is stranded.</summary>
    private bool WithinReach(PlayerSession session, string bodyId)
        => ResolveLocationBody(session.CurrentLocationId) is { } here && _galaxy?.FindBody(bodyId) is { } there
           && string.Equals(here.SystemId, there.SystemId, StringComparison.Ordinal)
           && (string.Equals(session.CurrentLocationId, bodyId, StringComparison.Ordinal) || !SystemHiddenFor(session, there.SystemId));

    (int X, int Z) IAtmosphereFlightHost.EntryColumn(string bodyId, int x, int z)
    {
        int circumference = WorldCircumferenceOf(_galaxy!.FindBody(bodyId)!);
        return (WorldConstants.WrapX(x, circumference), AtmosphereFlightRules.ClampEntryZ(z, circumference));
    }

    /// <summary>
    /// Moves a diving pilot from space into the sky of the body, once its world is ready. Nothing is booked and nothing is saved: the
    /// body counts as visited with the first landing. The phase changes first, so that leaving space does not call off the dive it
    /// belongs to.
    /// </summary>
    private void EnterBodyWorld(PlayerSession session)
    {
        var flight = session.Flight;
        var body = _galaxy!.FindBody(flight.EntryBodyId)!;
        var (x, z, heading) = (flight.EntryX, flight.EntryZ, flight.EntryHeading);
        string oldLoc = session.CurrentLocationId;
        bool sameBody = string.Equals(oldLoc, body.Id, StringComparison.Ordinal);

        flight.Phase = AirFlightPhase.Airborne;
        _atmosphereFlightSystem.SendEntry(session, body.Id, EntryPhases.Switching, string.Empty);
        MoveSessionToBody(session, body);
        SetCurrent(session);
        if (!sameBody)
        {
            session.HoldNoPad(); // the ship is here now: its place on the other body is free
        }

        flight.BodyNotBooked |= !sameBody || !session.State.LandedBodies.Contains(body.Id); // a landing clears it, a second dive never
        session.Streaming.SentChunks.Clear(); // what changed below while the pilot was in space, only those present were told
        if (session.AnnouncedWorldId != WorldIdOf(body.Id))
        {
            var (systemName, planetName) = ActiveLocationNames();
            Send(session, new WorldReset { PlanetType = body.PlanetType!, PlanetName = planetName, SystemName = systemName, LocationId = body.Id, Airborne = true });
        }

        float y = _atmosphereFlightSystem.CeilingOf(_worlds.Active) - AtmosphereFlightRules.EntryBelowCeiling;
        _atmosphereFlightSystem.BeginFlight(session, new Vector3f(x + 0.5f, y, z + 0.5f), heading, AtmosphereFlightRules.EntrySpeed, AirborneSources.Dive);
        SendWorldSnapshot(session, session.State.Position, airborne: true);
        ShowShipInTheAir(session);
        RaiseGameEvent(session, GameEventKeys.AirEntered, body.Id);
        ShipAiOnAirborne(session);
        _log.Info($"Player '{session.State.Name}' dived into '{body.Name}' ({body.Id}).");
        if (!sameBody && !string.IsNullOrEmpty(oldLoc) && !OccupiedLocations().Contains(oldLoc) && !_worldLoadSystem.SomebodyComes(oldLoc))
        {
            _worlds.Unload(oldLoc); // as after any travel: its edits are persisted
        }
    }

    /// <summary>The player leaves the server in the air: a place to stand goes into the save, not the ship's place in the sky.</summary>
    private void AirFlightOnLeave(PlayerSession session) => EndAtmosphereFlight(session, FlightEnd.Left);

    /// <summary>The last step of setting up a joining player's ship: who left or crashed in the air wakes up aboard the parked
    /// ship. <paramref name="newBody"/>: they had flown over this body without ever landing on it — their next landing is the first.
    /// </summary>
    private void AirFlightOnLoad(PlayerSession session, bool newBody)
    {
        var p = session.State;
        if (!p.InAirFlight)
        {
            return;
        }

        p.InAirFlight = false;
        p.AboardShip = true;
        session.Flight.BodyNotBooked = newBody;
        p.Position = _shipPlaced ? _healTank : GroundPlaceOf(session);
    }

    /// <summary>Test seam: a whole dive at once — the load runs to its end and the clouds are closed.</summary>
    internal void EnterAtmosphereForTest(string playerId, string bodyId, int x, int z)
    {
        var session = FindSessionByPlayerId(playerId)!;
        HandleEnterAtmosphere(session, new EnterAtmosphereIntent { BodyId = bodyId, X = x, Z = z });
        if (IsDiving(session) && _galaxy!.FindBody(session.Flight.EntryBodyId) is { } body)
        {
            LoadWorld(body.PlanetType!, body.Id);
            HandleEntryCoverClosed(session);
            TickAtmosphereEntries(0);
        }
    }

    /// <summary>Test seam.</summary>
    internal PlayerSessionFlight FlightOfForTest(string playerId) => FindSessionByPlayerId(playerId)!.Flight;

    /// <summary>Test seam: the ships in the air over a body, by player.</summary>
    internal string[] FlyingOverForTest(string bodyId)
        => _sessions.Values.Where(s => s.Joined && s.CurrentLocationId == bodyId && IsAirborne(s)).Select(s => s.State.PlayerId).ToArray();
}
