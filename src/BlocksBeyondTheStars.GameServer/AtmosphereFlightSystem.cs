// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;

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
}

/// <summary>
/// Flying over a planet (#4790): the dive from space, the lift-off from the ground, the pose of the flying ship, the climb back
/// into orbit and the end of a flight. The state lives in <see cref="PlayerSessionFlight"/>.
/// </summary>
internal sealed class AtmosphereFlightSystem
{
    private readonly IAtmosphereFlightHost _host;
    private readonly GameContent _content;
    private readonly IGameLogger _log;

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal AtmosphereFlightSystem(IAtmosphereFlightHost host, GameContent content, IGameLogger log)
    {
        _host = host;
        _content = content;
        _log = log;
    }

    /// <summary>A pilot in space wants to dive into a body's atmosphere.</summary>
    public void Enter(PlayerSession session, EnterAtmosphereIntent intent)
    {
    }

    /// <summary>The dive is called off and the pilot stays in space; <paramref name="reason"/> is a "@srv…" text or empty.</summary>
    public void CancelEntry(PlayerSession session, string reason)
    {
    }

    /// <summary>The client's clouds are closed: from here on the change of world cannot be seen.</summary>
    public void CoverClosed(PlayerSession session)
    {
    }

    /// <summary>The pilot of a parked ship takes off by hand.</summary>
    public void LiftOff(PlayerSession session)
    {
    }

    /// <summary>A pose of the flying ship as the client reports it.</summary>
    public void Pose(PlayerSession session, FlightPoseIntent intent)
    {
    }

    /// <summary>The pilot leaves the top of the sky for orbit.</summary>
    public void Climb(PlayerSession session, ClimbToOrbitIntent intent)
    {
    }

    /// <summary>Ends a flight or a dive, whatever the reason.</summary>
    public void End(PlayerSession session, FlightEnd reason) => session.Flight.Phase = AirFlightPhase.None;

    /// <summary>Once per tick, before the worlds: the pilots whose world is still loading.</summary>
    public void TickEntries(double dt)
    {
    }

    /// <summary>Once per tick and occupied world: who flies there, told to everybody in it.</summary>
    public void TickWorld(double dt)
    {
    }

    /// <summary>The height at which the sky of a world ends.</summary>
    public float CeilingOf(LoadedWorld world) => 0f;
}
