// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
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
/// <para>Players' homes hang on one rule, and it is asked twice: a record is opened only for a body nobody has been to and nothing
/// was ever written for, and before anything is deleted the body is looked at again. In doubt the half body stays.</para>
/// </summary>
internal sealed class UnfinishedBodySystem
{
    private static readonly Vector3i Lowest = new(int.MinValue, int.MinValue, int.MinValue);
    private static readonly Vector3i Highest = new(int.MaxValue, int.MaxValue, int.MaxValue);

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

    /// <summary>A load begins. It gets a record only when it is the first one of a body nobody has been to.</summary>
    internal void Begin(LoadedWorld world)
    {
        string body = world.LocationId;
        if (world.World.Planet.Void || !world.VirginAtLoad || Find(body) is not null
            || HasEntries(_host.Metadata, body) || SomebodysPlace(body) is not null)
        {
            return;
        }

        (_host.Metadata.UnfinishedBodies ??= new List<UnfinishedBodyRecord>()).Add(new UnfinishedBodyRecord { LocationId = body });
        _repo.SaveMetadata(_host.Metadata);
    }

    /// <summary>The load is through; without a record nothing happens.</summary>
    internal void End(string locationId)
    {
        if (Find(locationId) is { } record)
        {
            Close(record);
            _repo.SaveMetadata(_host.Metadata);
        }
    }

    /// <summary>The running load has marked a loot place as filled.</summary>
    internal void NoteLoot(string locationId, string key) => Find(locationId)?.LootKeys.Add(key);

    /// <summary>The running load has used up the save's promise of a guide tower.</summary>
    internal void NoteTowerGuarantee(string locationId)
    {
        if (Find(locationId) is { } record)
        {
            record.TowerGuaranteeSpent = true;
        }
    }

    /// <summary>At the start of the server: takes back every load the save knows as unfinished.</summary>
    internal void ForgetAll()
    {
        foreach (string body in _host.Metadata.UnfinishedBodies?.Select(r => r.LocationId).ToList() ?? new List<string>())
        {
            Forget(body);
        }
    }

    /// <summary>Takes back what the unfinished load of one body has written; without a record nothing happens. A body that is
    /// somebody's place loses its record and nothing else.</summary>
    internal void Forget(string locationId)
    {
        if (Find(locationId) is not { } record)
        {
            return;
        }

        if (SomebodysPlace(locationId) is { } why)
        {
            Close(record);
            _repo.SaveMetadata(_host.Metadata);
            _log.Warn($"[world] The first load of '{locationId}' was not finished, but {why}: nothing is taken back.");
            return;
        }

        bool gone = false;
        try
        {
            _repo.RunInTransaction(() =>
            {
                _repo.DeleteBody(locationId);
                RemoveEntries(_host.Metadata, record);
                Close(record);
                _repo.SaveMetadata(_host.Metadata);
            });
            gone = true;
        }
        finally
        {
            if (!gone && Find(locationId) is null)
            {
                _host.Metadata.UnfinishedBodies?.Add(record); // the save still holds the half body, so it stays marked
            }
        }

        _log.Info($"[world] The first load of '{locationId}' was not finished: what it had written is gone, the next visit builds it anew.");
    }

    private UnfinishedBodyRecord? Find(string locationId)
        => _host.Metadata.UnfinishedBodies?.Find(r => string.Equals(r.LocationId, locationId, StringComparison.Ordinal));

    private void Close(UnfinishedBodyRecord record) => _host.Metadata.UnfinishedBodies?.Remove(record);

    /// <summary>What says that a body belongs to players, or null. A load writes none of it: its own blocks have no owner.</summary>
    private string? SomebodysPlace(string body)
        => _host.BodyVisited(body) ? "somebody has been there"
            : _repo.HasPlayerBlockEdits(body, Lowest, Highest) ? "somebody has built there"
            : _repo.ListAllBases().Any(b => b.Planet == body) || _repo.ListAllBasePads().Any(p => p.Planet == body) ? "somebody has a base there"
            : _host.Metadata.Claims.Any(c => c.Key.StartsWith(body + "|", StringComparison.Ordinal)) ? "somebody owns a place there"
            : null;

    // ------------------------------------------------------------------ what a load leaves in the metadata

    /// <summary>Whether an earlier load has left entries: the body was built before, whatever its blocks say.</summary>
    private static bool HasEntries(WorldMetadata meta, string body)
        => meta.BodySites.ContainsKey(body)
           || meta.Placements.Any(p => p.LocationId == body)
           || meta.StampedFeatures.Any(f => Names(f, body))
           || meta.StructureCounts.Keys.Any(k => Names(k, body));

    /// <summary>Removes what a load writes. The landing pads and the planet type stay (they are calculated before a load and are the
    /// same again), and so does what players were told about the body (<see cref="WorldMetadata.RevealedPois"/>): no load writes
    /// that.</summary>
    private static void RemoveEntries(WorldMetadata meta, UnfinishedBodyRecord record)
    {
        string body = record.LocationId;
        meta.StampedFeatures.RemoveAll(f => Names(f, body));
        meta.Placements.RemoveAll(p => p.LocationId == body);
        meta.SpsTowers.RemoveAll(t => t.LocationId == body);
        foreach (string key in meta.StructureCounts.Keys.Where(k => Names(k, body)).ToList())
        {
            meta.StructureCounts.Remove(key);
        }

        foreach (string key in meta.GuardianGiants.Where(g => g.Value.LocationId == body).Select(g => g.Key).ToList())
        {
            meta.GuardianGiants.Remove(key);
        }

        meta.BodySites.Remove(body);
        meta.RailGraphs.Remove(body);
        meta.Trains.Remove(body);
        meta.Hives.Remove(body);
        meta.CrystalLastTicked.Remove(body);
        meta.NpcRefills.Remove(body);
        var loot = record.LootKeys.ToHashSet(StringComparer.Ordinal);
        meta.GeneratedLoot.RemoveAll(loot.Contains);
        if (record.TowerGuaranteeSpent)
        {
            meta.SpsTowerGuaranteeSpent = false;
        }
    }

    private static bool Names(string key, string body) => key.StartsWith(body + "|", StringComparison.Ordinal);
}
