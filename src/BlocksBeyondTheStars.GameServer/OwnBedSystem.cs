// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What the players' own beds ask of the server beyond <see cref="IServerHost"/> (ADR 0019).</summary>
internal interface IOwnBedHost : IServerHost
{
    /// <summary>The head cell of the bed at a cell of the active world (either half), canonical; null when no bed stands there.</summary>
    Vector3i? BedHeadAt(Vector3i cell);

    /// <summary>Whether a bed there belongs to a base of the player or of an ally: such a bed can be somebody's own.</summary>
    bool IsHomeBed(Vector3i head, string playerId);

    /// <summary>Whether two players are the same one or allies.</summary>
    bool OwnOrAllied(string ownerId, string playerId);

    /// <summary>A bed changed hands: the bases of that body count their beds anew.</summary>
    void RecountBeds(string body);

    /// <summary>Lets the residents of the base around the bed settle again right away.</summary>
    void SettleAround(Vector3i head, string playerId);

    /// <summary>A bed's cell as the save stores it, and back.</summary>
    string BedKey(Vector3i head);

    bool TryParseBed(string text, out Vector3i head);
}

/// <summary>
/// A player's own bed (#4744). Setting the respawn point at a bed in the own base (or an ally's) makes that bed the player's:
/// no resident takes it and it does not count for how many live there. The claim is one optional field beside the respawn
/// point (<see cref="PlayerState.CustomSpawnBed"/>), so an old save has none until the bed is used the next time. It ends when
/// the bed is gone or the respawn point moves. A bed has one owner; a second player who sets the point there keeps the point only.
/// </summary>
internal sealed class OwnBedSystem
{
    private readonly IOwnBedHost _host;
    private readonly IWorldRepository _repo;
    private readonly IGameLogger _log;
    private Dictionary<(string Body, Vector3i Head), string>? _owners; // bed → player, offline players too

    /// <summary>Stores the references only (the repository is only ready once the server has started).</summary>
    internal OwnBedSystem(IOwnBedHost host, IWorldRepository repo, IGameLogger log)
    {
        _host = host;
        _repo = repo;
        _log = log;
    }

    private Dictionary<(string Body, Vector3i Head), string> Owners => _owners ??= Load();

    /// <summary>Whether a bed is somebody's own in a base of <paramref name="baseOwner"/>. Somebody who is no ally any more has
    /// no say there.</summary>
    internal bool IsTaken(string body, Vector3i head, string baseOwner)
        => Owners.TryGetValue((body, head), out var player) && _host.OwnOrAllied(baseOwner, player);

    /// <summary>The respawn point was just set at <paramref name="cell"/> on the active world: the old bed is free again, and a
    /// bed at home is the player's own from now on. True when it is; the caller saves the player.</summary>
    internal bool SpawnPointSet(PlayerState player, Vector3i cell)
    {
        string body = _host.World.LocationId;
        var bed = _host.BedHeadAt(cell);
        if (bed is { } at && (!_host.IsHomeBed(at, player.PlayerId)
            || HeldBySomebodyElse(body, at, player.PlayerId)))
        {
            bed = null; // a bed to wake up at, no more
        }

        if (bed is { } same && Owners.ContainsKey((body, same)))
        {
            return true; // it is theirs already
        }

        Release(player.PlayerId);
        player.CustomSpawnBed = bed is { } head ? _host.BedKey(head) : string.Empty;
        if (bed is not { } mine)
        {
            return false;
        }

        Owners[(body, mine)] = player.PlayerId;
        _host.RecountBeds(body);
        _host.SettleAround(mine, player.PlayerId);
        return true;
    }

    /// <summary>Whether the bed is another player's own. A claim that does not count any more, because its player is no ally
    /// now, ends here: the bed is free for whoever uses it next.</summary>
    private bool HeldBySomebodyElse(string body, Vector3i head, string playerId)
    {
        if (!Owners.TryGetValue((body, head), out var other) || other == playerId)
        {
            return false;
        }

        if (_host.IsHomeBed(head, other))
        {
            return true;
        }

        EndClaim(body, head, other);
        return false;
    }

    /// <summary>A block changed: a bed that is gone is nobody's any more, whether its owner is online or not.</summary>
    internal void CellSet(string body, Vector3i cell, bool isBedHead)
    {
        if (!isBedHead && Owners.TryGetValue((body, cell), out var owner))
        {
            EndClaim(body, cell, owner);
        }
    }

    /// <summary>Takes a bed from its player, who may be offline.</summary>
    private void EndClaim(string body, Vector3i head, string owner)
    {
        Owners.Remove((body, head));
        try
        {
            var player = _host.FindSessionByPlayerId(owner)?.State ?? _repo.LoadPlayer(owner);
            if (player != null)
            {
                player.CustomSpawnBed = string.Empty; // the respawn point itself stays, as it always did
                _repo.SavePlayer(player);
            }
        }
        catch (InvalidDataException ex)
        {
            _log.Warn($"Own beds: player '{owner}' could not be read ({ex.Message}).");
        }
    }

    private void Release(string playerId)
    {
        foreach (var (bed, owner) in new List<KeyValuePair<(string Body, Vector3i Head), string>>(Owners))
        {
            if (owner == playerId)
            {
                Owners.Remove(bed);
                _host.RecountBeds(bed.Body);
            }
        }
    }

    /// <summary>Reads the beds of all stored players once; who is online counts with the live state.</summary>
    private Dictionary<(string Body, Vector3i Head), string> Load()
    {
        var owners = new Dictionary<(string Body, Vector3i Head), string>();
        foreach (string id in _repo.ListPlayerIds())
        {
            try
            {
                var player = _host.FindSessionByPlayerId(id)?.State ?? _repo.LoadPlayer(id);
                if (player is { CustomSpawnBodyId.Length: > 0, CustomSpawnBed.Length: > 0 } && _host.TryParseBed(player.CustomSpawnBed, out var head))
                {
                    owners[(player.CustomSpawnBodyId, head)] = id;
                }
            }
            catch (InvalidDataException ex)
            {
                _log.Warn($"Own beds: skipped player '{id}' (unreadable save: {ex.Message}).");
            }
        }

        return owners;
    }
}
