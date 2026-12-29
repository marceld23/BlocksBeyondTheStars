// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Configuration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="WorldLoadSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019); implemented explicitly
/// by <c>GameServer</c> in <c>GameServerWorldPrepare.cs</c>.</summary>
internal interface IWorldLoadHost : IServerHost
{
    /// <summary>The calculation of a body somebody waits for; null when nothing is left to calculate.</summary>
    BodyPreparation? PrepareForLoad(string bodyId);

    /// <summary>Whether this is a known body with a world to build.</summary>
    bool CanLoadInSteps(string bodyId);

    /// <summary>Creates the world of a run and its list of steps.</summary>
    void OpenWorldLoad(WorldLoadRun run);

    /// <summary>The last step is done: the world is resident from here on.</summary>
    void AdoptWorld(WorldLoadRun run);

    /// <summary>A step threw: the half world goes away.</summary>
    void FailWorldLoad(WorldLoadRun run, Exception error);

    /// <summary>Whether nobody needs a resident world any more.</summary>
    bool MayDropWorld(string locationId);

    void SaveBeforeUnload();

    /// <summary>Sends the body's land (<c>BodyLandInfo</c>) to a pilot who heads for it.</summary>
    void SendLandInfo(PlayerSession session, string bodyId);
}

/// <summary>
/// Loads a world in steps while the others play on (#4789) — one at a time for the whole server — tells the waiting pilots how far
/// it is, and drops worlds nobody uses.
/// </summary>
internal sealed class WorldLoadSystem
{
    private readonly IWorldLoadHost _host;
    private readonly ServerConfig _config;
    private readonly IGameLogger _log;

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal WorldLoadSystem(IWorldLoadHost host, ServerConfig config, IGameLogger log)
    {
        _host = host;
        _config = config;
        _log = log;
    }

    /// <summary>The server's uptime at the last progress of any open run.</summary>
    internal double LastProgressAt => 0;

    /// <summary>Starts to load a body's world. True: it is resident or its load runs; false: unknown body, or another load runs.</summary>
    internal bool Begin(string bodyId) => false;

    /// <summary>The load of a body; null when there is none.</summary>
    internal WorldLoadRun? Find(string bodyId) => null;

    /// <summary>Nobody waits for this body any more.</summary>
    internal void Cancel(string bodyId)
    {
    }

    /// <summary>Hands a body's open run to somebody who finishes it at once; null when there is none.</summary>
    internal WorldLoadRun? TakeRun(string bodyId) => null;

    /// <summary>A pilot in space heads for a body; empty = turned away.</summary>
    internal void Approach(PlayerSession session, string bodyId)
    {
    }

    internal void SendProgress(PlayerSession session, string bodyId)
    {
    }

    internal void Tick(double dt)
    {
    }

    /// <summary>The open load in a few words, for logs and reports; empty when there is none.</summary>
    internal string Describe() => string.Empty;
}
