// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #4911: tells a player who is carried over ground their client does not have yet from one who is sealed in. Where a chunk is
/// late the client walks on over a stand-in floor (<c>StandInGround</c> in Client.Core) — through what is rock or a building
/// here. Digging that player out would stop the walk and throw them onto the roof of the hill; the client puts itself right when
/// the chunk is there. One per session, RAM only; asked once a second by <c>TickVoidRescue</c>.
/// <para>The server knows what it has SENT, not what has arrived and been given its collision. So a chunk counts as there only
/// <see cref="ArrivalSeconds"/> after it went out, and a body that still walks through the rock after that shows by itself that
/// its client has no collision there (a slow browser) — for <see cref="PatienceSeconds"/>.</para>
/// <para>Held back is only a rescue from a place the client itself reported: whom the server put into rock (a respawn, a beam, a
/// landing) is dug out at once, as ever, until the client has adopted the place.</para>
/// </summary>
internal sealed class GroundArrival
{
    /// <summary>A chunk sent this long ago (s) has its collision on the client; before, it may still be under way.</summary>
    internal const double ArrivalSeconds = 10.0;

    /// <summary>The longest wait (s) for a body that stands still, whatever the chunks say, and for one that walks through chunks
    /// that should be there.</summary>
    internal const double PatienceSeconds = 30.0;

    /// <summary>A body that came at least this far (blocks) since the last look walks; one sealed in cannot.</summary>
    private const double WalkedBlocks = 0.5;

    private readonly Queue<(ChunkCoord Coord, double At)> _underWay = new();
    private Vector3f? _reported;
    private Vector3f? _looked;
    private bool _sealedIn;
    private double _walkedAt;
    private double _missingAt;

    /// <summary>A chunk went out to this client.</summary>
    internal void Sent(ChunkCoord coord, double now)
    {
        while (_underWay.Count > 0 && now - _underWay.Peek().At >= ArrivalSeconds)
        {
            _underWay.Dequeue();
        }

        _underWay.Enqueue((coord, now));
    }

    /// <summary>The client reported this position and the server took it over.</summary>
    internal void Reported(Vector3f position) => _reported = position;

    /// <summary>The once-a-second look at the body: true while a rescue from the rock has to wait.</summary>
    internal bool HoldsRescue(Vector3f position, bool sealedIn, HashSet<ChunkCoord> sent, int circumference, double now)
    {
        bool walks = _looked is { } last && WorldConstants.WrapDistanceSquared(last, position, circumference) >= WalkedBlocks * WalkedBlocks;
        bool begins = sealedIn && !_sealedIn;
        _looked = position;
        _sealedIn = sealedIn;
        if (!sealedIn || _reported is not { } reported || !reported.Equals(position))
        {
            return false;
        }

        bool missing = !HasArrived(position, sent, circumference, now);
        _walkedAt = walks || begins ? now : _walkedAt;
        _missingAt = missing || begins ? now : _missingAt;
        return missing ? now - _walkedAt < PatienceSeconds : walks && now - _missingAt < PatienceSeconds;
    }

    /// <summary>Whether the client has had the chunks of the feet, of what is right under them, and of the head for a while.</summary>
    private bool HasArrived(Vector3f feet, HashSet<ChunkCoord> sent, int circumference, double now)
    {
        var under = ChunkAt(-0.05f);
        var body = ChunkAt(0f);
        var head = ChunkAt(1f);
        if (!sent.Contains(under) || !sent.Contains(body) || !sent.Contains(head))
        {
            return false;
        }

        foreach (var (coord, at) in _underWay)
        {
            if (now - at < ArrivalSeconds && (coord == under || coord == body || coord == head))
            {
                return false;
            }
        }

        return true;

        ChunkCoord ChunkAt(float up)
            => WorldConstants.CanonicalChunk(WorldConstants.WorldToChunk(new Vector3f(feet.X, feet.Y + up, feet.Z).ToBlock()), circumference);
    }
}
