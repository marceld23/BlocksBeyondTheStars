// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The server's side of the asteroid fields (#4922): the host of <see cref="AsteroidFieldSystem"/>. No state here.</summary>
public sealed partial class GameServer : IAsteroidFieldHost
{
    private const float WormholeRoom = 71f;

    int IAsteroidFieldHost.RocksPerField => AsteroidFieldRules.RocksFor(_meta.Description.AsteroidFields);

    Dictionary<string, RockWear> IAsteroidFieldHost.MinedRocks => _meta.AsteroidFieldRocks;

    DateTime IAsteroidFieldHost.WallUtcNow => WallUtcNow;

    IEnumerable<SpaceInstance> IAsteroidFieldHost.Flights => _spaceInstances.Values;

    List<Vector3f> IAsteroidFieldHost.ShipsIn(SpaceInstance flight)
    {
        var ships = new List<Vector3f>();
        foreach (var p in OtherPlayersInSpace(string.Empty, flight))
        {
            ships.Add(new Vector3f(p.X, p.Y, p.Z));
            if (p.HasShipPose)
            {
                ships.Add(new Vector3f(p.ShipX, p.ShipY, p.ShipZ)); // on a spacewalk: the suit and the ship
            }
        }

        return ships;
    }

    /// <summary>Only the systems a world rolled have a field: not the Guardian's, no story's and no fixed one (Sol keeps the
    /// bodies it was drawn with).</summary>
    AsteroidFieldSite? IAsteroidFieldHost.SiteIn(string systemId)
    {
        if (_galaxy?.Systems.FirstOrDefault(s => s.Id == systemId) is not { IsRolled: true } system || IsStoryLockedSystem(systemId)
            || system.Bodies.Any(b => IsGuardianSystemLocation(b.Id)))
        {
            return null;
        }

        const float Scale = SystemBodyLayout.FlightViewScale;
        return AsteroidFieldPlanner.Site(system, VisibleDiameterOf, _galaxy.Wormholes.Where(w => w.SystemId == systemId)
            .Select(w => (w.SystemX * Scale, w.SystemZ * Scale, WormholeRoom)));
    }

    uint IAsteroidFieldHost.FieldSeed(string fieldKey)
        => unchecked((uint)(_meta.Seed ^ (_meta.Seed >> 32)) ^ (uint)WorldGenerator.StableHash("asteroidfield:" + fieldKey));

    List<(Vector3f Middle, float Radius)> IAsteroidFieldHost.ThingsInTheWay(string systemId)
    {
        const float Scale = SystemBodyLayout.FlightViewScale;
        var stations = new List<(Vector3f, float)>();
        if (_galaxy?.Systems.FirstOrDefault(s => s.Id == systemId) is not { } system)
        {
            return stations;
        }

        foreach (var body in system.Bodies)
        {
            // A player's station has its own place below; its star map body only stands at the world it was built at.
            if (!AsteroidFieldPlanner.IsGenerated(system, body) && !body.Id.StartsWith("pstation:", StringComparison.Ordinal))
            {
                stations.Add((new Vector3f(body.SystemX * Scale, 0f, body.SystemZ * Scale),
                    GiantShipRules.IsGiantWreckId(body.Id) ? AsteroidFieldPlanner.GiantWreckRoom : AsteroidFieldPlanner.StationRoom));
            }
        }

        foreach (var (location, rows) in _persistedStationsByLocation)
        {
            if (_galaxy?.FindBody(location) is not { } body || body.SystemId != systemId)
            {
                continue;
            }

            foreach (var row in rows)
            {
                if (_playerStationCells.TryGetValue(row.Id, out var s) && s.Cells.Count > 0)
                {
                    var (min, max) = s.CellBox();
                    float dx = max.X - min.X + 1, dy = max.Y - min.Y + 1, dz = max.Z - min.Z + 1;
                    stations.Add((new Vector3f(s.Position.X + (body.SystemX * Scale), s.Position.Y, s.Position.Z + (body.SystemZ * Scale)),
                        MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz)) * 0.5f));
                }
            }
        }

        return stations;
    }

    void IAsteroidFieldHost.PlaceRock(SpaceInstance flight, string id, Vector3f at, RockBody body, ICollection<Vector3i> gone, bool tell)
    {
        var s = MakeRockStructure(id, at, body.Recipe!.Value);
        foreach (var cell in gone)
        {
            s.Set(cell, BlockId.Air);
        }

        var entity = new CombatEntity { Id = id, Kind = CombatEntityKind.Asteroid, Hostile = false, AsteroidTier = 0, Position = at };
        FitRock(entity, s, body);
        flight.Entities.Add(entity);
        flight.Structures[id] = s;
        if (!tell)
        {
            return;
        }

        foreach (string pilot in flight.Players)
        {
            if (FindSessionByPlayerId(pilot) is { } session)
            {
                SendShipDesign(session, s);
            }
        }

        BroadcastSpaceState(flight);
    }

    void IAsteroidFieldHost.MirrorRock(SpaceInstance flight, string id, List<Vector3i> gone)
    {
        if (!flight.Structures.TryGetValue(id, out var s) || s.Rock is not { } rock || flight.Entities.Find(e => e.Id == id) is not { } entity)
        {
            return;
        }

        foreach (var cell in gone)
        {
            s.Set(cell, BlockId.Air);
        }

        SendRockCellsGone(flight, s, gone);
        entity.Hull = rock.HullOf(s.Cells.Count);
        if (s.Cells.Count == 0)
        {
            ((IAsteroidFieldHost)this).TakeRock(flight, id);
            BroadcastToInstance(flight, new SpaceEntityDestroyed { Id = id });
        }

        BroadcastSpaceState(flight);
    }

    void IAsteroidFieldHost.TakeRock(SpaceInstance flight, string id)
    {
        flight.Entities.RemoveAll(e => e.Id == id);
        flight.Structures.Remove(id);
    }

    /// <summary>A flight that starts at the field's own asteroid has the field's rocks around it and no others.</summary>
    private bool IsFieldAsteroid(CelestialBody? body)
        => body is not null && _asteroidFieldSystem.SiteIn(body.SystemId) is { } site && site.BodyId == body.Id;

    /// <summary>The world option from <c>SetWorldRulesIntent.AsteroidFields</c>; empty or unknown = unchanged. A flight that is
    /// on its way keeps its rocks, the next one has the new number.</summary>
    private void ApplyAsteroidFieldRule(string? word)
    {
        if (!string.IsNullOrEmpty(word) && Enum.TryParse<Frequency>(word, ignoreCase: true, out var rule) && Enum.IsDefined(typeof(Frequency), rule))
        {
            _meta.Description.AsteroidFields = rule;
            _asteroidFieldSystem.SettingChanged();
        }
    }

    /// <summary>Brings the mined rocks of the fields into the world's metadata, which the caller is about to write.</summary>
    private void NoteMinedRocks() => _asteroidFieldSystem.Write();

    private void EndFlightInField(SpaceInstance flight)
    {
        if (_asteroidFieldSystem.Left(flight))
        {
            _repo.SaveMetadata(_meta);
        }
    }

    /// <summary>Hostiles on patrol fly over the field; one that hunts a pilot comes in, but not through the rocks.</summary>
    private void KeepHostilesOutOfRocks(SpaceInstance flight, double dt)
    {
        foreach (var e in flight.Entities)
        {
            if (!e.Hostile || e.Hull <= 0f || !GuardianTruceSystem.IsGuardianKind(e.Kind) && e.Kind != CombatEntityKind.BanditShip)
            {
                continue;
            }

            var (aggro, _, speed) = HostileProfileOf(e);
            bool hunts = e.Position.DistanceSquared(ChasePosition(flight, e)) <= aggro * aggro;
            e.Position = _asteroidFieldSystem.ClearOfRocks(flight,
                hunts ? e.Position : _asteroidFieldSystem.OverField(flight, e.Position, null, (float)(speed * 2f * dt)));
        }
    }

    /// <summary>A trader passes over the field and comes down only where it docks or lands.</summary>
    private void KeepTraderOverField(SpaceInstance flight, NpcTrader trader, double dt)
    {
        bool calls = trader.Phase is NpcTraderPhase.Docked or NpcTraderPhase.Descending || trader.DestStationId.Length > 0 || trader.DestBodyId.Length > 0;
        trader.Pos = _asteroidFieldSystem.OverField(flight, trader.Pos, calls ? trader.Target : null, (float)(TraderCruiseSpeed * 1.5 * dt));
    }

    /// <summary>Test seam: the field of the system a pilot flies in (null = none).</summary>
    internal AsteroidFieldSite? AsteroidFieldForTest(string systemId) => _asteroidFieldSystem.SiteIn(systemId);

    /// <summary>Test seam: what the save knows of a rock.</summary>
    internal RockWear? MinedRockForTest(string id) => _meta.AsteroidFieldRocks.GetValueOrDefault(id);
}
