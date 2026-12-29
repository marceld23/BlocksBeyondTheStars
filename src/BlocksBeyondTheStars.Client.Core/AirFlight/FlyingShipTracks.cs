// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>One ship that flies over this planet.</summary>
public sealed class FlyingShipTrack
{
    /// <summary>The newest pose the server sent.</summary>
    public AirPose Pose { get; internal set; }

    /// <summary>When the server last named the ship (the client's clock, seconds).</summary>
    public double SeenAt { get; internal set; }
}

/// <summary>The ships over this planet from the server's lists (<see cref="FlyingShips"/>), by player id.</summary>
public sealed class FlyingShipTracks
{
    private const double GoneAfterSeconds = 2;

    private readonly Dictionary<string, FlyingShipTrack> _tracks = new Dictionary<string, FlyingShipTrack>(System.StringComparer.Ordinal);

    public IReadOnlyDictionary<string, FlyingShipTrack> All => _tracks;

    public void Take(FlyingShips message, double now)
    {
        foreach (var ship in message.Ships)
        {
            if (!_tracks.TryGetValue(ship.PlayerId, out var track))
            {
                _tracks[ship.PlayerId] = track = new FlyingShipTrack();
            }

            track.Pose = new AirPose(ship.X, ship.Y, ship.Z, ship.Yaw, ship.Pitch, ship.Roll, ship.Speed);
            track.SeenAt = now;
        }
    }

    /// <summary>Forgets the ships the server has not named for two seconds.</summary>
    public void Drop(double now)
    {
        foreach (string id in _tracks.Where(t => now - t.Value.SeenAt > GoneAfterSeconds).Select(t => t.Key).ToList())
        {
            _tracks.Remove(id);
        }
    }

    /// <summary>Where a ship is to be drawn now.</summary>
    public bool Sample(string playerId, double now, int circumference, out AirPose pose)
    {
        bool known = _tracks.TryGetValue(playerId, out var track);
        pose = known ? track!.Pose : default;
        return known;
    }

    public void Clear() => _tracks.Clear();
}
