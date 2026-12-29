// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="AirMapSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019); implemented explicitly by
/// <c>GameServer</c> in <c>GameServerAirMap.cs</c>.</summary>
internal interface IAirMapHost : IServerHost
{
}

/// <summary>A place of a body that a pilot can see from the air. <c>Key</c> is its key in <c>PlayerState.PlaceSightings</c>,
/// <c>Kind</c> the structure kind, the column its middle.</summary>
internal readonly record struct AirPlace(string Key, string Kind, int X, int Z, int HalfExtent);

/// <summary>
/// The planet map from the air (#4800): flying over the land uncovers it for this player and marks places as unknown; only being
/// there on foot gives them their name.
/// </summary>
internal sealed class AirMapSystem
{
    private readonly IAirMapHost _host;
    private readonly GameContent _content;

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal AirMapSystem(IAirMapHost host, GameContent content)
    {
        _host = host;
        _content = content;
    }

    /// <summary>Once per tick and occupied world.</summary>
    public void Tick(double dt)
    {
    }

    /// <summary>Sends everything the player has seen of a body from the air.</summary>
    public void SendSeen(PlayerSession session, string bodyId)
    {
    }

    /// <summary>The marks of the places this player has seen, except where one of the <paramref name="named"/> marks already
    /// stands.</summary>
    public IEnumerable<NetPoi> PoisFor(PlayerSession session, IReadOnlyList<NetPoi> named) => Array.Empty<NetPoi>();
}
