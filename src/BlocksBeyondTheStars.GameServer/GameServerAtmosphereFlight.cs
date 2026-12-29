// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Sounders;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Flying over a planet (#4790) on the server: the facade of <see cref="AtmosphereFlightSystem"/> (ADR 0019) and the two questions
/// everybody asks. <see cref="IsAirborne(string)"/> = flies a ship inside a body's world; <see cref="OffGround(string)"/> = that or
/// in space. Every rule about people on the ground asks <see cref="OffGround(string)"/>: a pilot's <c>AboardShip</c> stays true,
/// but no ship of theirs is placed. The lift-off, the climb and the parking of the ship after a flight that did not end with a
/// landing are here too: they move things in the world. How a pilot gets in from space is in <c>GameServerAtmosphereEntry.cs</c>.
/// </summary>
public sealed partial class GameServer : IAtmosphereFlightHost
{
    private const string BoardFirstText = "@srv.space.board_first";
    private const string NoFlightHereText = "@srv.flight.no_flight_here";

    /// <summary>What a pilot gets back per second of flight, as aboard the parked ship.</summary>
    private const float FlightOxygenPerSecond = 25f;
    private const float FlightEnergyPerSecond = 20f;

    /// <summary>Whether this player flies a ship inside a body's world.</summary>
    public bool IsAirborne(string playerId) => FindSessionByPlayerId(playerId) is { } session && IsAirborne(session);

    private bool IsAirborne(PlayerSession session) => session.Flight.Airborne;

    /// <summary>Whether this player is not on the ground: flying over a planet or in space.</summary>
    public bool OffGround(string playerId) => IsAirborne(playerId) || InSpace(playerId);

    private bool OffGround(PlayerSession session) => IsAirborne(session) || InSpace(session.State.PlayerId);

    /// <summary>Whether this pilot in space dives: the ship then takes no damage, does not shoot and reports no moves.</summary>
    private static bool IsDiving(PlayerSession? session) => session?.Flight.Phase == AirFlightPhase.Entering;

    private void HandleEnterAtmosphere(PlayerSession session, EnterAtmosphereIntent intent) => _atmosphereFlightSystem.Enter(session, intent);

    private void HandleCancelEntry(PlayerSession session) => _atmosphereFlightSystem.CancelEntry(session, string.Empty);

    private void HandleEntryCoverClosed(PlayerSession session) => _atmosphereFlightSystem.CoverClosed(session);

    private void HandleLiftOff(PlayerSession session) => _atmosphereFlightSystem.LiftOff(session);

    private void HandleFlightPose(PlayerSession session, FlightPoseIntent intent) => _atmosphereFlightSystem.Pose(session, intent);

    private void HandleClimbToOrbit(PlayerSession session, ClimbToOrbitIntent intent) => _atmosphereFlightSystem.Climb(session, intent);

    private void HandleLandHere(PlayerSession session, LandHereIntent intent) => _landingSpotSystem.LandHere(session, intent);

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

    // ---------------- The end of a flight ----------------

    /// <summary>The one way a flight ends; a dive that still loads is called off, and without either nothing happens. With
    /// <paramref name="parkShip"/> the ship then stands at the pilot's own place again, with the pilot aboard.</summary>
    private void EndAtmosphereFlight(PlayerSession session, FlightEnd reason, bool parkShip = false)
    {
        bool flew = IsAirborne(session);
        bool freesPad = reason != FlightEnd.Landed && ReservesAPad(session);
        _atmosphereFlightSystem.End(session, reason);
        if (freesPad)
        {
            ShowPadsOf(session.CurrentLocationId);
        }

        if (!flew)
        {
            return;
        }

        if (parkShip)
        {
            ParkFromAir(session);
        }
        else if (reason is FlightEnd.Climbed or FlightEnd.Left)
        {
            // In space, and in the save, a player's position is a place on the ground — never the ship's place in the sky.
            session.State.Position = GroundPlaceOf(session);
        }
    }

    /// <summary>Puts a ship that was in the air down at the pilot's own place, or on a free pad, without a landing: a death, an admin's
    /// move, a climb that was refused at the last moment. On a body the pilot dived into this is the first landing all the same.
    /// </summary>
    private void ParkFromAir(PlayerSession session)
    {
        RelocateToAssignedPad(session, fromAir: true);
        if (session.Flight.BodyNotBooked)
        {
            BookTouchdown(session);
        }

        QueueFaunaSeed(session);
        SpawnCompanionsForSession(session);
        BroadcastCreatures(); // the pets are out again, for everybody here
    }

    /// <summary>Where this player would stand on the body they fly over: aboard the ship at its place there, else at a landing
    /// pad.</summary>
    private Vector3f GroundPlaceOf(PlayerSession session)
    {
        Serve(session);
        if (session.Claim != new PadClaim(-1, string.Empty, string.Empty)) // a dive into another body gives the old place up
        {
            return session.State.RespawnPoint;
        }

        if (_landingPads.Count == 0)
        {
            return session.State.Position;
        }

        var pad = _landingPads[0];
        return new Vector3f(pad.CenterX + 0.5f, PadSurfaceY(pad.CenterX, pad.CenterZ) + 2f, pad.CenterZ + 0.5f);
    }

    /// <summary>The needs of a pilot in the air (from the per-player survival tick, in place of everything after the god-mode check):
    /// the ship gives air and power, and nothing hurts — no weather, no cold, no hunger.</summary>
    private void HoldVitalsInFlight(PlayerSession s, double dt)
    {
        var p = s.State;
        p.Oxygen = Math.Min(MaxOxygen(p), p.Oxygen + (float)(dt * FlightOxygenPerSecond));
        p.SuitEnergy = Math.Min(MaxSuitEnergy(p), p.SuitEnergy + (float)(dt * FlightEnergyPerSecond));
        p.LifeSupportSource = 1;
        p.AboveAtmosphere = false;
        p.SuitClimateActive = false;
        s.Hazards.HazardDeathReason = null;
        s.Sync.VitalsSyncTimer += dt;
        if (s.Sync.VitalsSyncTimer < 0.5)
        {
            return;
        }

        s.Sync.VitalsSyncTimer = 0;
        if (Math.Abs(p.Oxygen - s.Sync.LastSentOxygen) > 0.4f || Math.Abs(p.SuitEnergy - s.Sync.LastSentEnergy) > 0.4f
            || Math.Abs(p.Health - s.Sync.LastSentHealth) > 0.4f)
        {
            MarkPlayerStateDirty(s);
        }
    }

    // ---------------- The lift-off and the climb (#4798) ----------------

    string? IAtmosphereFlightHost.LiftOffProblem(PlayerSession session)
    {
        var p = session.State;
        if (!Rules.FreeSpaceFlight)
        {
            return "@srv.space.flight_disabled";
        }

        if (InSpace(p.PlayerId) || InShipInterior(p.PlayerId) || InStation(p.PlayerId) || IsVisitingShip(p.PlayerId) || !CanFlyOver(session.CurrentLocationId))
        {
            return NoFlightHereText;
        }

        if (!p.AboardShip || !_shipPlaced || session.Spectating || session.OtherSide || p.InSpeeder.Length > 0 || p.InTrain.Length > 0)
        {
            return BoardFirstText;
        }

        return ShipLaunchProblem();
    }

    /// <summary>Whether a body has a sky to fly in.</summary>
    private bool CanFlyOver(string bodyId)
        => _galaxy?.FindBody(bodyId) is { } body
           && AtmosphereFlightRules.CanDiveInto(body.Id, body.Kind.ToString(), _content.GetPlanet(body.PlanetType ?? string.Empty));

    /// <summary>The ship goes up from where it stands. Its place stays the pilot's, as after any launch; who knows flying ships sees it
    /// fly, an older client sees the take-off it always saw.</summary>
    void IAtmosphereFlightHost.LeaveGround(PlayerSession session)
    {
        SendShipGuestHome(session, "@srv.visit.host_moving");
        Serve(session); // the way home may have loaded another world
        EndGroundDoings(session);
        var origin = CurLanded.Origin;
        var hull = CurLanded.Structure;
        var at = new Vector3f(origin.X + (hull.Width / 2f), origin.Y, origin.Z + (hull.Length / 2f));
        SendShipDesign(session, BuildShipStructure(session.State.PlayerId)); // first: the pilot's own hatch and doors are shut from the start
        _atmosphereFlightSystem.BeginFlight(session, at, yaw: 0f, speed: 0f, AirborneSources.LiftOff);
        BroadcastShipTransit(session, session.CurrentLocationId, at.X, at.Y - 1f, at.Z, landing: false, onlyWithoutFlight: true);
        RemoveLandedShip(session);
        SendShipStations(session); // none any more: they flew off with the ship
        ShowShipInTheAir(session);
        RaiseGameEvent(session, GameEventKeys.AirLiftOff, session.CurrentLocationId);
        ShipAiOnAirborne(session);
        _log.Info($"Player '{session.State.Name}' took off by hand on '{session.CurrentLocationId}'.");
    }

    /// <summary>What a player was doing on the ground ends when their ship leaves it.</summary>
    private void EndGroundDoings(PlayerSession session)
    {
        var p = session.State;
        EndNpcConversation(session, tellClient: true);
        EndCreatureDuelOf(p.PlayerId, DuelEnd.WalkedAway);
        if (_melodyRuns.TryGetValue(p.PlayerId, out var run))
        {
            EndMelodyRun(session, run, MelodyPuzzleResult.Cancelled);
        }

        StopHeldBeam(p.PlayerId, tellShooter: true);
        p.Seated = false;
        p.SeatCell = null;
        p.RestPlace = null;
        p.RopeAnchor = null;
        p.Jetpacking = false;
        p.Gliding = false;
    }

    /// <summary>Everybody on the body who knows flying ships gets the look of this one and the list with it.</summary>
    private void ShowShipInTheAir(PlayerSession session)
    {
        SpaceStructure? design = null;
        foreach (var other in JoinedInActiveWorld())
        {
            if (other != session && other.SupportsAtmosphereFlight)
            {
                design ??= BuildShipStructure(session.State.PlayerId);
                SendShipDesign(other, design, "ship_remote");
            }
        }

        _atmosphereFlightSystem.ShowShips();
    }

    float IAtmosphereFlightHost.HomeRadiusOf(string bodyId)
        => _galaxy?.FindBody(bodyId) is { } body ? SystemBodyLayout.HomeDiameter(VisibleDiameterOf(body)) / 2f : 0f;

    void IAtmosphereFlightHost.ClimbIntoSpace(PlayerSession session, SpacePlayerPose pose)
    {
        EndAtmosphereFlight(session, FlightEnd.Climbed);
        EnterSpace(session.State.PlayerId, skipLaunch: true, resume: pose, fromAir: true);
        if (!InSpace(session.State.PlayerId))
        {
            ParkFromAir(session); // refused, and the flight is over already
            return;
        }

        RaiseGameEvent(session, GameEventKeys.AirClimbed, session.CurrentLocationId);
        _log.Info($"Player '{session.State.Name}' climbed into orbit over '{session.CurrentLocationId}'.");
    }

    // ---------------- IAtmosphereFlightHost: the rest delegates ----------------

    void IAtmosphereFlightHost.Serve(PlayerSession session) => Serve(session);

    int IAtmosphereFlightHost.WorldIdOf(string? locationId) => WorldIdOf(locationId);

    double IAtmosphereFlightHost.TickEnd => SnapshotTime;

    IEnumerable<PlayerSession> IAtmosphereFlightHost.JoinedInActiveWorld() => JoinedInActiveWorld();

    bool IAtmosphereFlightHost.BeginWorldLoad(string bodyId) => BeginWorldLoad(bodyId);

    WorldLoadRun? IAtmosphereFlightHost.FindWorldLoad(string bodyId) => FindWorldLoad(bodyId);

    void IAtmosphereFlightHost.CancelWorldLoad(string bodyId) => CancelWorldLoad(bodyId);

    double IAtmosphereFlightHost.LastWorldLoadProgressAt() => LastWorldLoadProgressAt();

    void IAtmosphereFlightHost.SendWorldLoadProgress(PlayerSession session, string bodyId) => SendWorldLoadProgress(session, bodyId);

    void IAtmosphereFlightHost.EnterBodyWorld(PlayerSession session) => EnterBodyWorld(session);

    int IAtmosphereFlightHost.HighestTerrainOf(LoadedWorld world) => HighestTerrainOf(world);

    float IAtmosphereFlightHost.ShipFactor => AtmosphereFlightRules.ShipFactor(_shipFlightSpeed);

    void IAtmosphereFlightHost.ForgetChunksAwayFrom(PlayerSession session, Vector3f at)
        => PruneSentChunks(session, ViewerAt(session, at, EffectiveViewRadius(session)));

    void IAtmosphereFlightHost.ShipAiOnAirTick(PlayerSession session) => ShipAiOnAirTick(session);

    bool IAtmosphereFlightHost.NearOwnPlace(PlayerSession session, Vector3f at)
    {
        var flight = session.Flight;
        return Near(HeldBasePad(session)) || Near(HeldFreeSpot(session)) || Near(PadOf(session.AssignedPadIndex)) || Near(PadOf(flight.ReservedPadIndex))
            || (flight.HeldSpot is { } spot && NearColumn(spot.X, spot.Z))
            || (flight.ReservedBasePad is { } cell && NearColumn(cell.X, cell.Z));

        LandingPad? PadOf(int index) => index >= 0 && index < _landingPads.Count ? _landingPads[index] : null;

        bool Near(LandingPad? pad) => pad is not null && NearColumn(pad.CenterX, pad.CenterZ);

        bool NearColumn(int x, int z)
        {
            const float range = AtmosphereFlightRules.FloorFreeRange;
            return WorldConstants.WrapDistanceSquared(new Vector3f(x + 0.5f, 0f, z + 0.5f), new Vector3f(at.X, 0f, at.Z), _world.Circumference) <= range * range;
        }
    }
}
