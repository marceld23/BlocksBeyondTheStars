// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="UnfinishedBodySystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019); implemented
/// explicitly by <c>GameServer</c> in <c>GameServerUnfinishedBodies.cs</c>.</summary>
internal interface IUnfinishedBodyHost : IServerHost
{
    /// <summary>The save's metadata (the server's <c>_meta</c>) — replaced when the server starts, so read it at use time.</summary>
    WorldMetadata Metadata { get; }

    /// <summary>Whether anybody has ever been on this body.</summary>
    bool BodyVisited(string locationId);
}

/// <summary>
/// Bodies whose first world load never came to its end (#4789): the save keeps an open record while it runs, so after a crash or an
/// error the next start takes away what half a load has written.
/// </summary>
internal sealed class UnfinishedBodySystem
{
    private readonly IUnfinishedBodyHost _host;
    private readonly IWorldRepository _repo;
    private readonly IGameLogger _log;

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal UnfinishedBodySystem(IUnfinishedBodyHost host, IWorldRepository repo, IGameLogger log)
    {
        _host = host;
        _repo = repo;
        _log = log;
    }

    /// <summary>The first load of a body begins.</summary>
    internal void Begin(LoadedWorld world)
    {
    }

    /// <summary>The load is through; without a record nothing happens.</summary>
    internal void End(string locationId)
    {
    }

    /// <summary>The running load has marked a loot place as filled.</summary>
    internal void NoteLoot(string locationId, string key)
    {
    }

    /// <summary>The running load has used up the save's promise of a guide tower.</summary>
    internal void NoteTowerGuarantee(string locationId)
    {
    }

    /// <summary>At the start of the server: takes back every load the save knows as unfinished.</summary>
    internal void ForgetAll()
    {
    }

    /// <summary>Takes back what the unfinished load of one body has written; without a record nothing happens.</summary>
    internal void Forget(string locationId)
    {
    }
}
