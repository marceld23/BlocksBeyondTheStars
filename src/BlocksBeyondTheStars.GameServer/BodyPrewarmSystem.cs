// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Configuration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="BodyPrewarmSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019); implemented
/// explicitly by <c>GameServer</c> in <c>GameServerBodyPrewarm.cs</c>.</summary>
internal interface IBodyPrewarmHost : IServerHost
{
    /// <summary>The job of a body, or null when there is nothing to calculate.</summary>
    BodyPreparation? CreatePreparation(string bodyId);

    /// <summary>Keeps the pads a finished job has searched for the whole process.</summary>
    void KeepSearchedPads(BodyPreparation job);

    /// <summary>Answers a pad request that waited for the calculation.</summary>
    void AnswerLandingPads(PlayerSession session, string requestedId, string bodyId);
}

/// <summary>
/// Calculates a body ahead of time (#4789): a pilot who heads for it, looks at its pad list or waits for its world gets the slow part
/// done in small pieces, on a background thread or in the tick.
/// </summary>
internal sealed class BodyPrewarmSystem : IDisposable
{
    private readonly IBodyPrewarmHost _host;
    private readonly ServerConfig _config;
    private readonly IGameLogger _log;

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal BodyPrewarmSystem(IBodyPrewarmHost host, ServerConfig config, IGameLogger log)
    {
        _host = host;
        _config = config;
        _log = log;
    }

    /// <summary>The body a pilot heads for; empty = none. Replaces the pilot's older wish.</summary>
    internal void Wish(string playerId, string bodyId)
    {
    }

    /// <summary>The job of a body, started when it is not running yet; null when there is nothing to calculate.</summary>
    internal BodyPreparation? Ensure(string bodyId, bool waiting) => null;

    /// <summary>0 to 1; 1 when nothing is left to calculate.</summary>
    internal float ProgressOf(string bodyId) => 1f;

    /// <summary>Lets a pad request wait for the calculation. True: the answer follows by itself.</summary>
    internal bool Park(PlayerSession session, string requestedId, string bodyId) => false;

    /// <summary>Runs the rest of a body's job at once; without a job nothing happens.</summary>
    internal void FinishNow(string bodyId)
    {
    }

    internal void Tick(double dt)
    {
    }

    /// <summary>Stops the background work.</summary>
    public void Dispose()
    {
    }
}
