// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Bodies whose first load never came to its end (#4789): the explicit <see cref="IUnfinishedBodyHost"/> implementation of
/// <see cref="UnfinishedBodySystem"/> (ADR 0019).</summary>
public sealed partial class GameServer : IUnfinishedBodyHost
{
    WorldMetadata IUnfinishedBodyHost.Metadata => _meta;

    bool IUnfinishedBodyHost.BodyVisited(string locationId) => ResolveLocationBody(locationId) is { Status: GenerationStatus.Visited };
}
