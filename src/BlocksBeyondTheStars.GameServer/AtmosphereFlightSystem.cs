// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Why a flight over a planet ends.</summary>
internal enum FlightEnd : byte
{
    Landed,
    Climbed,
    WorldChange,
    Respawn,
    AdminMove,

    /// <summary>The player leaves the server; the save keeps <c>PlayerState.InAirFlight</c> for the next join.</summary>
    Left,
}

/// <summary>What <see cref="AtmosphereFlightSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019); implemented
/// explicitly by <c>GameServer</c> in <c>GameServerAtmosphereFlight.cs</c>.</summary>
internal interface IAtmosphereFlightHost : IServerHost
{
    /// <summary>Points the world and the ship cursor at a player.</summary>
    void Serve(PlayerSession session);

    int WorldIdOf(string? locationId);

    IEnumerable<PlayerSession> JoinedInActiveWorld();

    // ---- The dive ----

    /// <summary>Why this pilot cannot dive into the body right now (a "@srv…" text), or null.</summary>
    string? DiveProblem(PlayerSession session, string bodyId);

    /// <summary>The column a dive arrives over: canonical, and not too near a pole.</summary>
    (int X, int Z) EntryColumn(string bodyId, int x, int z);

    bool BeginWorldLoad(string bodyId);

    WorldLoadRun? FindWorldLoad(string bodyId);

    void CancelWorldLoad(string bodyId);

    double LastWorldLoadProgressAt();

    void SendWorldLoadProgress(PlayerSession session, string bodyId);

    /// <summary>Moves the diving pilot into the ready world.</summary>
    void EnterBodyWorld(PlayerSession session);

    // ---- The lift-off and the climb ----

    /// <summary>Why this player cannot take off by hand here (a "@srv…" text), or null.</summary>
    string? LiftOffProblem(PlayerSession session);

    /// <summary>Takes the parked ship and its pilot off the ground.</summary>
    void LeaveGround(PlayerSession session);

    /// <summary>The radius of the drawn body in its own space scene.</summary>
    float HomeRadiusOf(string bodyId);

    /// <summary>Ends the flight and opens the space scene with the ship at <paramref name="pose"/>.</summary>
    void ClimbIntoSpace(PlayerSession session, SpacePlayerPose pose);

    // ---- In the air ----

    /// <summary>The server's clock with the running tick counted in. What the clients sent is read before <c>Uptime</c> goes on: after
    /// a tick that hung, their messages of all that time come at once.</summary>
    double TickEnd { get; }

    int HighestTerrainOf(LoadedWorld world);

    /// <summary>What the served ship makes of the top speed.</summary>
    float ShipFactor { get; }

    /// <summary>Whether a column of the active world lies close to a place of this pilot: the one the ship has on the ground, a held
    /// spot or a reserved pad.</summary>
    bool NearOwnPlace(PlayerSession session, Vector3f at);

    /// <summary>The client is put back to <paramref name="at"/>: forget what it no longer keeps there.</summary>
    void ForgetChunksAwayFrom(PlayerSession session, Vector3f at);

    void ShipAiOnAirTick(PlayerSession session);
}

/// <summary>
/// Flying over a planet (#4790): the dive from space, the lift-off from the ground, the pose of the flying ship, the climb back
/// into orbit and the end of a flight. The state lives in <see cref="PlayerSessionFlight"/>.
/// </summary>
internal sealed class AtmosphereFlightSystem
{
    private const string BusyText = "@srv.flight.busy";
    private const string FailedText = "@srv.flight.entry_failed";
    private const string ClimbHigherText = "@srv.flight.climb_higher";
    private const string FlightDisabledText = "@srv.space.flight_disabled";

    /// <summary>A climb may begin this far below the climb band: the last pose the server has is a moment old.</summary>
    private const float ClimbPoseLag = 6f;

    /// <summary>A due time counts as reached this early, so that adding up ticks never costs a whole one.</summary>
    private const double ClockSlack = 1e-6;

    private readonly IAtmosphereFlightHost _host;
    private readonly GameContent _content;
    private readonly IGameLogger _log;
    private readonly List<PlayerSession> _entering = new();
    private readonly List<PlayerSession> _flying = new();

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal AtmosphereFlightSystem(IAtmosphereFlightHost host, GameContent content, IGameLogger log)
    {
        _host = host;
        _content = content;
        _log = log;
    }

    // ---------------- The dive (#4793) ----------------

    /// <summary>A pilot in space wants to dive into a body's atmosphere. A second wish during a dive or in the air is an echo and
    /// changes nothing.</summary>
    public void Enter(PlayerSession session, EnterAtmosphereIntent intent)
    {
        var flight = session.Flight;
        if (flight.Phase != AirFlightPhase.None)
        {
            return;
        }

        _host.Serve(session);
        string bodyId = string.IsNullOrEmpty(intent.BodyId) ? session.CurrentLocationId : intent.BodyId;
        if (_host.DiveProblem(session, bodyId) is { } problem)
        {
            SendEntry(session, bodyId, EntryPhases.Refused, problem);
            return;
        }

        flight.Clear();
        flight.Phase = AirFlightPhase.Entering; // first: only a pilot who dives is told how far the load is
        flight.EntryBodyId = bodyId;
        (flight.EntryX, flight.EntryZ) = _host.EntryColumn(bodyId, intent.X, intent.Z);
        flight.EntryHeading = float.IsFinite(intent.Heading) ? intent.Heading : 0f;
        flight.EntryStartedAt = _host.Uptime;
        flight.EntryReasonSent = _host.BeginWorldLoad(bodyId) ? string.Empty : BusyText;
        SendEntry(session, bodyId, EntryPhases.Loading, flight.EntryReasonSent);
        _host.SendWorldLoadProgress(session, bodyId);
    }

    /// <summary>The dive is called off and the pilot stays in space; <paramref name="reason"/> is a "@srv…" text or empty.</summary>
    public void CancelEntry(PlayerSession session, string reason)
    {
        if (session.Flight.Phase != AirFlightPhase.Entering)
        {
            return;
        }

        string bodyId = session.Flight.EntryBodyId;
        session.Flight.Clear();
        SendEntry(session, bodyId, EntryPhases.Cancelled, reason);
        _host.CancelWorldLoad(bodyId);
    }

    /// <summary>The client's clouds are closed: from here on the change of world cannot be seen.</summary>
    public void CoverClosed(PlayerSession session)
    {
        if (session.Flight.Phase == AirFlightPhase.Entering)
        {
            session.Flight.CoverClosed = true;
        }
    }

    /// <summary>Once per tick, before the worlds: the pilots whose world is still loading.</summary>
    public void TickEntries(double dt)
    {
        _entering.Clear();
        _entering.AddRange(_host.Sessions.Values.Where(s => s.Joined && s.Flight.Phase == AirFlightPhase.Entering));
        foreach (var session in _entering)
        {
            TickEntry(session);
        }
    }

    /// <summary>What was asked at the start is asked again every tick: leaving the helm, docking, a jump or a landing by the list are
    /// not blocked during a dive, they end it.</summary>
    private void TickEntry(PlayerSession session)
    {
        _host.Serve(session);
        var flight = session.Flight;
        string bodyId = flight.EntryBodyId;
        if (_host.DiveProblem(session, bodyId) is not null)
        {
            CancelEntry(session, string.Empty);
            return;
        }

        var run = LoadFor(session, bodyId);
        double now = _host.Uptime;
        if (run is { Ready: true })
        {
            if (flight.CoverClosed || now - flight.EntryStartedAt >= AtmosphereFlightRules.CoverWaitSeconds - ClockSlack)
            {
                _host.EnterBodyWorld(session);
            }

            return;
        }

        double progressAt = Math.Max(flight.EntryStartedAt, _host.LastWorldLoadProgressAt()); // another body's load counts too
        if (run is { Failed: true } || now - progressAt >= AtmosphereFlightRules.EntryStallSeconds)
        {
            _log.Info($"The dive of '{session.State.Name}' into '{bodyId}' ended: the world did not load.");
            CancelEntry(session, FailedText);
        }
    }

    /// <summary>The load of the body a pilot dives into. While another body's load runs it cannot begin (null): the pilot hears so
    /// once, and it is tried again every tick.</summary>
    private WorldLoadRun? LoadFor(PlayerSession session, string bodyId)
    {
        var flight = session.Flight;
        bool waiting = flight.EntryReasonSent.Length > 0;
        if (!waiting && _host.FindWorldLoad(bodyId) is { } run)
        {
            return run;
        }

        string reason = _host.BeginWorldLoad(bodyId) ? string.Empty : BusyText;
        if (!string.Equals(reason, flight.EntryReasonSent, StringComparison.Ordinal))
        {
            flight.EntryReasonSent = reason;
            SendEntry(session, bodyId, EntryPhases.Loading, reason);
        }

        return reason.Length == 0 ? _host.FindWorldLoad(bodyId) : null;
    }

    /// <summary>Tells a pilot where the dive stands.</summary>
    internal void SendEntry(PlayerSession session, string bodyId, byte phase, string reason)
        => _host.Send(session, new AtmosphereEntryState
        {
            BodyId = bodyId,
            Phase = phase,
            Reason = reason,
            SameWorld = session.AnnouncedWorldId == _host.WorldIdOf(bodyId),
        });

    // ---------------- The lift-off and the climb (#4798) ----------------

    /// <summary>The pilot of a parked ship takes off by hand.</summary>
    public void LiftOff(PlayerSession session)
    {
        if (session.Flight.Phase != AirFlightPhase.None)
        {
            return;
        }

        _host.Serve(session);
        if (_host.LiftOffProblem(session) is { } problem)
        {
            SendEnded(session, problem);
            return;
        }

        _host.LeaveGround(session);
    }

    /// <summary>The ship is in the air from now on, at this pose; the client hears it here and nowhere else. The active world is the
    /// one it flies over.</summary>
    internal void BeginFlight(PlayerSession session, Vector3f at, float yaw, float speed, byte source)
    {
        var flight = session.Flight;
        flight.Clear();
        flight.Phase = AirFlightPhase.Airborne;
        flight.Yaw = yaw;
        flight.Speed = speed;
        flight.Ceiling = CeilingOf(_host.Worlds.Active);
        flight.AirborneSince = _host.Uptime;
        flight.PoseBudget = AtmosphereFlightRules.PoseSlack;
        flight.PoseBudgetAt = _host.TickEnd;
        flight.LastCorrectionAt = double.NegativeInfinity;

        var state = session.State;
        state.Position = at;
        state.Yaw = yaw;
        state.AboardShip = true;
        state.InAirFlight = true;
        session.AwaitingSpawnAdopt = false; // no ground to be snapped to
        SendAirborne(session, source, string.Empty);
    }

    /// <summary>The pilot leaves the top of the sky for orbit. A refusal always has an answer: the client waits for it behind its
    /// clouds.</summary>
    public void Climb(PlayerSession session, ClimbToOrbitIntent intent)
    {
        var flight = session.Flight;
        if (!flight.Airborne)
        {
            return;
        }

        _host.Serve(session);
        string? problem = !_host.Rules.FreeSpaceFlight ? FlightDisabledText
            : session.State.Position.Y < flight.Ceiling - AtmosphereFlightRules.ClimbBand - ClimbPoseLag ? ClimbHigherText
            : null;
        if (problem is not null)
        {
            flight.LastCorrectionAt = _host.Uptime;
            SendAirborne(session, AirborneSources.Correction, problem);
            return;
        }

        _host.ClimbIntoSpace(session, OrbitPose(session, intent));
    }

    /// <summary>Where the ship comes out of a climb: the client's proposal, held to a shell around the home body; without one straight
    /// above it.</summary>
    private SpacePlayerPose OrbitPose(PlayerSession session, ClimbToOrbitIntent intent)
    {
        float radius = _host.HomeRadiusOf(session.CurrentLocationId);
        double least = radius + AtmosphereFlightRules.OrbitShellMin;
        double most = radius + AtmosphereFlightRules.OrbitShellMax;
        double dx = 0, dy = most, dz = 0;
        if (intent.HasOrbitPose && float.IsFinite(intent.OrbitX) && float.IsFinite(intent.OrbitY) && float.IsFinite(intent.OrbitZ))
        {
            double x = (double)intent.OrbitX - SystemBodyLayout.HomeX;
            double y = (double)intent.OrbitY - SystemBodyLayout.HomeY;
            double z = (double)intent.OrbitZ - SystemBodyLayout.HomeZ;
            double length = Math.Sqrt((x * x) + (y * y) + (z * z));
            if (length > 0.01)
            {
                double scale = Math.Clamp(length, least, most) / length;
                (dx, dy, dz) = (x * scale, y * scale, z * scale);
            }
        }

        var at = new Vector3f((float)(SystemBodyLayout.HomeX + dx), (float)(SystemBodyLayout.HomeY + dy), (float)(SystemBodyLayout.HomeZ + dz));
        return new SpacePlayerPose(at, intent.HasOrbitPose && float.IsFinite(intent.OrbitYaw) ? intent.OrbitYaw : session.Flight.Yaw, Eva: false);
    }

    // ---------------- In the air (#4790) ----------------

    /// <summary>A pose of the flying ship as the client reports it. The server knows no obstacles; it holds the ship to its top speed
    /// and to the heights between the ground and the sky.</summary>
    public void Pose(PlayerSession session, FlightPoseIntent intent)
    {
        var flight = session.Flight;
        if (!flight.Airborne || intent.WorldId != _host.WorldIdOf(session.CurrentLocationId) || intent.Sequence <= flight.LastSequence)
        {
            return;
        }

        flight.LastSequence = intent.Sequence;
        _host.Serve(session);
        if (!IsFinite(intent))
        {
            Correct(session);
            return;
        }

        var world = _host.World;
        int circumference = world.Circumference;
        var from = session.State.Position;
        var at = new Vector3f((float)WorldConstants.WrapX((double)intent.X, circumference), intent.Y, (float)WorldConstants.WrapZ((double)intent.Z, circumference));
        float ground = GroundUnder(world, at);
        at = new Vector3f(at.X, HeldHeight(session, at, ground), at.Z);

        var limits = AtmosphereFlightRules.LimitsFor(FlightTier.Desktop, AtmosphereFlightRules.IsSmallBody(circumference));
        float height = Math.Max(at.Y - ground, from.Y - GroundUnder(world, from)); // a dive to the ground begins fast
        float topSpeed = AtmosphereFlightRules.MaxSpeed(limits, height, _host.ShipFactor) * AtmosphereFlightRules.PoseSpeedFactor;
        if (!TakeFromBudget(flight, topSpeed, Math.Sqrt(WorldConstants.WrapDistanceSquared(from, at, circumference))))
        {
            Correct(session);
            return;
        }

        session.State.Position = at;
        session.State.Yaw = intent.Yaw;
        flight.Yaw = intent.Yaw;
        flight.Pitch = intent.Pitch;
        flight.Roll = intent.Roll;
        flight.Speed = Math.Clamp(intent.Speed, 0f, topSpeed);
    }

    /// <summary>One budget for all poses of a pilot, however many come and whenever: it grows with the time, not with their number.
    /// False when the way is longer than what is left.</summary>
    private bool TakeFromBudget(PlayerSessionFlight flight, float topSpeed, double distance)
    {
        double now = Math.Max(_host.TickEnd, flight.PoseBudgetAt);
        double most = AtmosphereFlightRules.PoseSlack + (topSpeed * AtmosphereFlightRules.PoseMaxSeconds);
        flight.PoseBudget = Math.Min(most, flight.PoseBudget + (topSpeed * (now - flight.PoseBudgetAt)));
        flight.PoseBudgetAt = now;
        if (distance > flight.PoseBudget)
        {
            return false;
        }

        flight.PoseBudget -= distance;
        return true;
    }

    private static bool IsFinite(FlightPoseIntent pose)
        => float.IsFinite(pose.X) && float.IsFinite(pose.Y) && float.IsFinite(pose.Z)
            && float.IsFinite(pose.Yaw) && float.IsFinite(pose.Pitch) && float.IsFinite(pose.Roll) && float.IsFinite(pose.Speed);

    /// <summary>The generated ground of a column, or the sea over it.</summary>
    private static float GroundUnder(ServerWorld world, Vector3f at)
    {
        var cell = at.ToBlock();
        return Math.Max(world.Generator.SurfaceHeight(world.Planet, cell.X, cell.Z), world.Generator.SeaLevel(world.Planet));
    }

    /// <summary>The height a reported pose gets: under the lid of the sky and over the ground, and the ground wins. Close to a place of
    /// the pilot's own the ground is not asked: a pad may lie in a pit.</summary>
    private float HeldHeight(PlayerSession session, Vector3f at, float ground)
    {
        float y = Math.Min(at.Y, session.Flight.Ceiling + AtmosphereFlightRules.OverCeiling);
        float lowest = ground + AtmosphereFlightRules.MinOverGround;
        return y >= lowest || _host.NearOwnPlace(session, at) ? y : lowest;
    }

    /// <summary>The pose was refused: the ship stays where it was, and the client is told, but not for every one of them.</summary>
    private void Correct(PlayerSession session)
    {
        double now = _host.Uptime;
        if (now - session.Flight.LastCorrectionAt < AtmosphereFlightRules.CorrectionMinSeconds)
        {
            return;
        }

        session.Flight.LastCorrectionAt = now;
        SendAirborne(session, AirborneSources.Correction, string.Empty);
        _host.ForgetChunksAwayFrom(session, session.State.Position); // the client dropped what it left behind on its way
    }

    private void SendAirborne(PlayerSession session, byte source, string reason)
    {
        var world = _host.World;
        var at = session.State.Position;
        _host.Send(session, new AirborneState
        {
            Active = true,
            Source = source,
            Reason = reason,
            WorldId = _host.WorldIdOf(session.CurrentLocationId),
            BodyId = session.CurrentLocationId,
            X = at.X,
            Y = at.Y,
            Z = at.Z,
            Yaw = session.Flight.Yaw,
            Speed = session.Flight.Speed,
            Ceiling = session.Flight.Ceiling,
            ShipFactor = _host.ShipFactor,
            SmallBody = AtmosphereFlightRules.IsSmallBody(world.Circumference),
            LandingMode = world.Planet.IsGasWorld ? LandingModes.DecksOnly : LandingModes.Anywhere,
        });
    }

    private void SendEnded(PlayerSession session, string reason)
        => _host.Send(session, new AirborneState
        {
            Active = false,
            Source = AirborneSources.Ended,
            Reason = reason,
            WorldId = _host.WorldIdOf(session.CurrentLocationId),
            BodyId = session.CurrentLocationId,
        });

    /// <summary>Ends a flight or a dive, whatever the reason; nothing when there is neither. Whether the body still waits for its first
    /// landing (<see cref="PlayerSessionFlight.BodyNotBooked"/>) stays.</summary>
    public void End(PlayerSession session, FlightEnd reason)
    {
        if (!session.Flight.Airborne)
        {
            CancelEntry(session, string.Empty);
            return;
        }

        session.Flight.Clear();
        if (reason != FlightEnd.Left)
        {
            session.State.InAirFlight = false;
            SendEnded(session, string.Empty);
        }

        if (_host.Worlds.Find(session.CurrentLocationId) is { } world)
        {
            world.FlyingShipsAt = 0; // the others see the ship go with the next tick
        }
    }

    /// <summary>Once per tick and occupied world: who flies there, told to everybody in it.</summary>
    public void TickWorld(double dt)
    {
        var world = _host.Worlds.Active;
        double now = _host.Uptime;
        CollectFlying();
        foreach (var session in _flying)
        {
            double flown = now - session.Flight.AirborneSince;
            if (Math.Floor(flown) > Math.Floor(flown - dt))
            {
                _host.ShipAiOnAirTick(session);
            }
        }

        if ((_flying.Count > 0 || world.FlyingShipsSent) && now >= world.FlyingShipsAt - ClockSlack)
        {
            SendShips(world);
        }
    }

    /// <summary>The ships over the active world, to everybody in it, at once: a ship has just come.</summary>
    internal void ShowShips()
    {
        CollectFlying();
        SendShips(_host.Worlds.Active);
    }

    private void CollectFlying()
    {
        _flying.Clear();
        _flying.AddRange(_host.JoinedInActiveWorld().Where(s => s.Flight.Airborne));
    }

    private void SendShips(LoadedWorld world)
    {
        world.FlyingShipsAt = _host.Uptime + (1.0 / AtmosphereFlightRules.FlyingShipsHz);
        world.FlyingShipsSent = _flying.Count > 0; // the last list says that the sky is empty
        var list = new FlyingShips
        {
            WorldId = _host.WorldIdOf(world.LocationId),
            Ships = _flying.Select(ShipOf).ToArray(),
        };
        foreach (var session in _host.JoinedInActiveWorld())
        {
            if (session.SupportsAtmosphereFlight)
            {
                _host.Send(session, list);
            }
        }
    }

    private static NetFlyingShip ShipOf(PlayerSession session)
        => new()
        {
            PlayerId = session.State.PlayerId,
            Name = session.State.Name,
            X = session.State.Position.X,
            Y = session.State.Position.Y,
            Z = session.State.Position.Z,
            Yaw = session.Flight.Yaw,
            Pitch = session.Flight.Pitch,
            Roll = session.Flight.Roll,
            Speed = session.Flight.Speed,
        };

    /// <summary>The height at which the sky of a world ends.</summary>
    public float CeilingOf(LoadedWorld world) => AtmosphereFlightRules.Ceiling((float)world.AtmosphereHeight, _host.HighestTerrainOf(world));
}
