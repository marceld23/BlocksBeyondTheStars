// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Flight;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="LandingSpotSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019); implemented
/// explicitly by <c>GameServer</c> in <c>GameServerLandingSpots.cs</c>.</summary>
internal interface ILandingSpotHost : IServerHost
{
}

/// <summary>A running search for the next good spot around a wish, spread over several ticks.</summary>
internal sealed class LandingSearch
{
    public int CentreX { get; set; }
    public int CentreZ { get; set; }

    /// <summary>The next entry of <c>LandingSpotRules.SearchOrder</c>.</summary>
    public int Next { get; set; }

    /// <summary>The best columns so far, by the generated ground alone.</summary>
    public List<(int X, int Z, int Score)> Best { get; } = new();

    public double StartedAt { get; set; }
}

/// <summary>
/// Landing anywhere (#4795): judges a spot under a ship, shows the pilot the best one near by and finds the next good one when
/// they ask to land.
/// </summary>
internal sealed class LandingSpotSystem
{
    private readonly ILandingSpotHost _host;
    private readonly GameContent _content;
    private readonly IWorldRepository _repo;
    private readonly IGameLogger _log;

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal LandingSpotSystem(ILandingSpotHost host, GameContent content, IWorldRepository repo, IGameLogger log)
    {
        _host = host;
        _content = content;
        _repo = repo;
        _log = log;
    }

    /// <summary>Whether the player's ship may stand with its middle over this column of the active world.</summary>
    /// <param name="session">The pilot.</param>
    /// <param name="cx">The centre column, as for a pad.</param>
    /// <param name="cz">The centre column, as for a pad.</param>
    /// <param name="exceptShipKey">A parked ship that does not count as an obstacle (the pilot's own).</param>
    public LandingVerdict Check(PlayerSession session, int cx, int cz, string? exceptShipKey = null) => new(LandingRefusal.NoSpot, 0, 0);

    /// <summary>The landing ring of a low, slow pilot.</summary>
    public void TickRing(PlayerSession session)
    {
    }

    /// <summary>The next slice of a running search.</summary>
    public void TickSearch(PlayerSession session)
    {
    }

    /// <summary>The pilot wants to land: first the spot is held, at the second step the ship is put down.</summary>
    public void LandHere(PlayerSession session, LandHereIntent intent)
    {
    }

    /// <summary>The nearest good spot around a column, searched at once; null when there is none.</summary>
    public FreeLandingSpot? BestNear(PlayerSession session, int cx, int cz, int radius, string? exceptShipKey) => null;
}
