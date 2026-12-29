// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Bodies whose first load never came to its end (#4789): the explicit <see cref="IUnfinishedBodyHost"/> implementation of
/// <see cref="UnfinishedBodySystem"/> (ADR 0019).</summary>
public sealed partial class GameServer : IUnfinishedBodyHost
{
    WorldMetadata IUnfinishedBodyHost.Metadata => _meta;

    /// <summary>The start body carries the mark from the first boot on, before anybody has joined: in a save without any player
    /// nobody was anywhere. The save is asked too — at the start of the server there is no galaxy yet.</summary>
    bool IUnfinishedBodyHost.BodyVisited(string locationId)
        => (_sessions.Count > 0 || _repo.ListPlayerIds().Count > 0)
           && (ResolveLocationBody(locationId) is { Status: GenerationStatus.Visited }
               || (_repo.LoadLocationStatuses().TryGetValue(locationId, out var status)
                   && string.Equals(status, nameof(GenerationStatus.Visited), StringComparison.OrdinalIgnoreCase)));
}
