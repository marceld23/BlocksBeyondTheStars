// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>One ship that flies over this planet.</summary>
public sealed class FlyingShipTrack
{
    private const float TiltFollowRate = 6f;

    private readonly RemoteEntityInterpolator _way = new RemoteEntityInterpolator();
    private float _pitch;
    private float _bank;
    private double _drawnAt = double.NaN;

    /// <summary>The newest pose the server sent.</summary>
    public AirPose Pose { get; internal set; }

    /// <summary>When the server last named the ship (the client's clock, seconds).</summary>
    public double SeenAt { get; internal set; }

    /// <summary>The pilot's name as the server gives it; empty while it has not (an older server never does).</summary>
    public string Name { get; internal set; } = string.Empty;

    internal void Push(in AirPose pose, double now)
    {
        Pose = pose;
        SeenAt = now;
        _way.Push(now, new Vector3f(pose.X, pose.Y, pose.Z), pose.Yaw);
    }

    internal AirPose At(double now, int circumference)
    {
        _way.Sample(now, circumference, out var at, out float yaw);
        if (double.IsNaN(_drawnAt))
        {
            (_pitch, _bank) = (Pose.Pitch, Pose.Bank);
        }
        else
        {
            float share = FlightFeel.Follow(TiltFollowRate, (float)(now - _drawnAt));
            _pitch += (Pose.Pitch - _pitch) * share;
            _bank += (Pose.Bank - _bank) * share;
        }

        _drawnAt = now;
        return new AirPose(at.X, at.Y, at.Z, yaw, _pitch, _bank, Pose.Speed);
    }
}

/// <summary>The ships over this planet from the server's lists (<see cref="FlyingShips"/>), by player id. The lists come ten times
/// a second; <see cref="Sample"/> makes a smooth flight of them, a moment behind the newest one.</summary>
public sealed class FlyingShipTracks
{
    private const double GoneAfterSeconds = 2;

    private readonly Dictionary<string, FlyingShipTrack> _tracks = new Dictionary<string, FlyingShipTrack>(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, FlyingShipTrack> All => _tracks;

    public void Take(FlyingShips message, double now)
    {
        foreach (var ship in message.Ships)
        {
            if (!_tracks.TryGetValue(ship.PlayerId, out var track))
            {
                _tracks[ship.PlayerId] = track = new FlyingShipTrack();
            }

            track.Name = string.IsNullOrEmpty(ship.Name) ? track.Name : ship.Name;
            track.Push(new AirPose(ship.X, ship.Y, ship.Z, ship.Yaw, ship.Pitch, ship.Roll, ship.Speed), now);
        }
    }

    /// <summary>Forgets the ships the server has not named for two seconds.</summary>
    public void Drop(double now)
    {
        // Every frame asks: the list is only made when a ship is really gone.
        bool gone = false;
        foreach (var track in _tracks.Values)
        {
            gone |= now - track.SeenAt > GoneAfterSeconds;
        }

        if (gone)
        {
            foreach (string id in _tracks.Where(t => now - t.Value.SeenAt > GoneAfterSeconds).Select(t => t.Key).ToList())
            {
                _tracks.Remove(id);
            }
        }
    }

    /// <summary>Where a ship is to be drawn now, on the canonical map.</summary>
    public bool Sample(string playerId, double now, int circumference, out AirPose pose)
    {
        bool known = _tracks.TryGetValue(playerId, out var track);
        pose = known ? track!.At(now, circumference) : default;
        return known;
    }

    public void Clear() => _tracks.Clear();
}
