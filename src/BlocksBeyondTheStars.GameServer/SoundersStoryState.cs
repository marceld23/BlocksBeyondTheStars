// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What the Sounders' Song remembers in RAM, per world and per player (#4840, #4842, #4844). Every occupied world has a beat of
/// its own: the server ticks its worlds one after the other at the same uptime, so one shared "next pass at" let only the first
/// world of a tick have its Echoes, its choir and its companions. Nothing here is saved.
/// </summary>
internal sealed class SoundersStoryState
{
    /// <summary>Seconds between two story passes over one world.</summary>
    internal const double PassSeconds = 1.0;

    private readonly Dictionary<string, WorldBeat> _worlds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PlayerMemory> _players = new(StringComparer.Ordinal);

    private sealed class WorldBeat
    {
        public double DueAt;
        public readonly List<GameServer.ServerNpc> YoungVoices = new();
        public readonly HashSet<Vector3i> ChambersWithoutRoom = new();
        public readonly HashSet<Vector3i> BrokenShrines = new();
        public readonly HashSet<Vector3i> BrokenGates = new();
    }

    private sealed class PlayerMemory
    {
        public string ShrineLocation = string.Empty;
        public Vector3f? Shrine;
        public bool ShrineForDisc;
        public string WaitLocation = string.Empty;
        public Vector3f WaitAt;
        public double WaitSince;
        public double WaitLookAt;
        public readonly HashSet<string> Told = new(StringComparer.Ordinal);
    }

    /// <summary>True when the world's pass is due at <paramref name="now"/>; the next one is due a second later.</summary>
    public bool PassDue(string location, double now)
    {
        var world = World(location);
        if (now < world.DueAt)
        {
            return false;
        }

        world.DueAt = now + PassSeconds;
        return true;
    }

    /// <summary>The world's next pass runs whatever the clock says (test seam).</summary>
    public void ForcePass(string location) => World(location).DueAt = 0;

    /// <summary>Roll and the Young Voices that were put on this world's Choir Tower.</summary>
    public List<GameServer.ServerNpc> YoungVoicesOf(string location) => World(location).YoungVoices;

    /// <summary>The blaster found no room for a sound chamber under this monument: no marker leads there again.</summary>
    public void NoteNoRoom(string location, Vector3i monumentMin) => World(location).ChambersWithoutRoom.Add(monumentMin);

    /// <summary>See <see cref="NoteNoRoom"/>.</summary>
    public bool HasNoRoom(string location, Vector3i monumentMin) => World(location).ChambersWithoutRoom.Contains(monumentMin);

    /// <summary>What a look at a rune shrine's loaded stones said: a broken one is not marked again from afar, a mended one is.</summary>
    public void NoteShrineRing(string location, Vector3i altar, bool stands) => Note(World(location).BrokenShrines, altar, stands);

    /// <summary>See <see cref="NoteShrineRing"/>.</summary>
    public bool IsShrineBroken(string location, Vector3i altar) => World(location).BrokenShrines.Contains(altar);

    /// <summary>The same for a rune gate: fewer than three stones stood there at the last look.</summary>
    public void NoteGate(string location, Vector3i gate, bool stands) => Note(World(location).BrokenGates, gate, stands);

    /// <summary>See <see cref="NoteGate"/>.</summary>
    public bool IsGateBroken(string location, Vector3i gate) => World(location).BrokenGates.Contains(gate);

    private static void Note(HashSet<Vector3i> broken, Vector3i place, bool stands)
    {
        if (stands)
        {
            broken.Remove(place);
        }
        else
        {
            broken.Add(place);
        }
    }

    /// <summary>The shrine or ring whose echo game this player started last — a solved game does not say where it was
    /// played.</summary>
    public void NoteShrine(string playerId, string location, Vector3f centre, bool forDisc)
    {
        var player = Player(playerId);
        player.ShrineForDisc = forDisc;
        player.ShrineLocation = location;
        player.Shrine = centre;
    }

    /// <summary>See <see cref="NoteShrine"/>; null when it was on another world.</summary>
    public Vector3f? ShrineOf(string playerId, string location)
        => _players.TryGetValue(playerId, out var player) && string.Equals(player.ShrineLocation, location, StringComparison.Ordinal)
            ? player.Shrine
            : null;

    /// <summary>The game was started for a disc, not for chapter 2's reward.</summary>
    public bool PlayedForDisc(string playerId) => _players.TryGetValue(playerId, out var player) && player.ShrineForDisc;

    /// <summary>True once per player and <paramref name="what"/> until the server restarts: a word said once is not said again.</summary>
    public bool TellOnce(string playerId, string what) => Player(playerId).Told.Add(what);

    /// <summary>True when a new look at the stones around the player is due (every <paramref name="every"/> seconds).</summary>
    public bool WaitLookDue(string playerId, double now, double every)
    {
        var player = Player(playerId);
        if (now < player.WaitLookAt)
        {
            return false;
        }

        player.WaitLookAt = now + every;
        return true;
    }

    /// <summary>How long the player has been waiting at the rune stones around <paramref name="centre"/> (seconds); another
    /// place starts again from 0.</summary>
    public double WaitedAt(string playerId, string location, Vector3f centre, int circumference, double now)
    {
        var player = Player(playerId);
        if (!string.Equals(player.WaitLocation, location, StringComparison.Ordinal)
            || WorldConstants.WrapDistanceSquared(player.WaitAt, centre, circumference) > 12.0 * 12.0)
        {
            player.WaitLocation = location;
            player.WaitAt = centre;
            player.WaitSince = now;
        }

        return now - player.WaitSince;
    }

    /// <summary>The player walked away from the stones.</summary>
    public void StopWaiting(string playerId)
    {
        if (_players.TryGetValue(playerId, out var player))
        {
            player.WaitLocation = string.Empty;
        }
    }

    private WorldBeat World(string location)
    {
        if (!_worlds.TryGetValue(location, out var world))
        {
            _worlds[location] = world = new WorldBeat();
        }

        return world;
    }

    private PlayerMemory Player(string playerId)
    {
        if (!_players.TryGetValue(playerId, out var player))
        {
            _players[playerId] = player = new PlayerMemory();
        }

        return player;
    }
}
