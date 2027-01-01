// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="AsteroidFieldSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019).
/// Implemented in <c>GameServerAsteroidField.cs</c>.</summary>
internal interface IAsteroidFieldHost : IServerHost
{
    /// <summary>The rocks a field of this world has; 0 = the world has no fields.</summary>
    int RocksPerField { get; }

    /// <summary>The mined rocks of the save.</summary>
    Dictionary<string, RockWear> MinedRocks { get; }

    DateTime WallUtcNow { get; }

    IEnumerable<SpaceInstance> Flights { get; }

    /// <summary>Where ships and suits are in a flight right now, parked ships included — not where somebody was who has left.</summary>
    List<Vector3f> ShipsIn(SpaceInstance flight);

    /// <summary>The system's field; null for one that is to have none.</summary>
    AsteroidFieldSite? SiteIn(string systemId);

    uint FieldSeed(string fieldKey);

    /// <summary>What stands in the system without being part of it from the start — stations players built, old and giant
    /// wrecks — star at the origin: no rocks there.</summary>
    List<(Vector3f Middle, float Radius)> ThingsInTheWay(string systemId);

    /// <summary>Puts a rock into a flight; <paramref name="tell"/> = its pilots are told.</summary>
    void PlaceRock(SpaceInstance flight, string id, Vector3f at, RockBody body, ICollection<Vector3i> gone, bool tell);

    /// <summary>Other pilots' shots or drills changed this flight's copy of a rock.</summary>
    void MirrorRock(SpaceInstance flight, string id, List<Vector3i> gone);

    void TakeRock(SpaceInstance flight, string id);
}

/// <summary>
/// The asteroid field of a star system (#4922; docs/developer/ASTEROID_FIELDS.md): one per system, in every flight of that
/// system at the same place. Each flight holds its own copy of the rocks (a flight's origin is the body it started from);
/// what is mined in one is mined in all of them, and a rock's loot is paid once.
/// <para>Saved are only the rocks somebody has mined: which blocks are gone and when. A rock comes back two hours of real
/// time after it was last mined — not while a pilot is near it.</para>
/// </summary>
internal sealed class AsteroidFieldSystem
{
    /// <summary>Ships with no business in a field fly at least this high over the flight plane there.</summary>
    internal const float TrafficHeight = AsteroidFieldPlanner.HalfHeight + 15f;

    private const double RegrowCheckSeconds = 5.0;
    private const float RegrowDistance = 70f; // no rock appears in front of a ship
    private const float StationRoom = 14f;
    private const float TrafficRamp = 90f;
    private const float ShipRoom = 6f;

    private sealed class Field
    {
        public AsteroidFieldSite Site = null!;
        public string SystemId = string.Empty;
        public List<RockRecipe> Rocks = new();
        public Vector3f?[] Places = Array.Empty<Vector3f?>();
    }

    private readonly IAsteroidFieldHost _host;
    private readonly Dictionary<string, AsteroidFieldSite?> _sites = new(StringComparer.Ordinal); // system → its field
    private readonly Dictionary<string, Field> _fields = new(StringComparer.Ordinal);             // system → with its rocks
    private readonly Dictionary<string, RockBody> _bodies = new(StringComparer.Ordinal);          // the rocks of flying systems
    private readonly Dictionary<string, SpaceStructure> _unwritten = new(StringComparer.Ordinal); // mined since the last save
    private double _nextCheck;

    internal AsteroidFieldSystem(IAsteroidFieldHost host)
    {
        _host = host;
    }

    /// <summary>The system's field, or null. Cheap after the first time.</summary>
    internal AsteroidFieldSite? SiteIn(string? systemId)
    {
        if (string.IsNullOrEmpty(systemId) || _host.RocksPerField <= 0)
        {
            return null;
        }

        if (!_sites.TryGetValue(systemId, out var site))
        {
            _sites[systemId] = site = _host.SiteIn(systemId);
        }

        return site;
    }

    private Field? FieldIn(string? systemId)
    {
        if (SiteIn(systemId) is not { } site)
        {
            return null;
        }

        if (!_fields.TryGetValue(systemId!, out var field))
        {
            uint seed = _host.FieldSeed(site.Key);
            var rocks = AsteroidFieldRules.Rocks(seed, _host.RocksPerField);
            _fields[systemId!] = field = new Field
            {
                Site = site,
                SystemId = systemId!,
                Rocks = rocks,
                Places = AsteroidFieldPlanner.Places(site, rocks, seed),
            };
        }

        return field;
    }

    /// <summary>The world option changed: new flights get the new number of rocks.</summary>
    internal void SettingChanged() => _fields.Clear();

    private static Vector3f InFlight(SpaceInstance flight, Vector3f at)
    {
        const float Scale = SystemBodyLayout.FlightViewScale;
        var anchor = flight.Anchor!;
        return new Vector3f(at.X - (anchor.SystemX * Scale), at.Y, at.Z - (anchor.SystemZ * Scale));
    }

    private static Vector3f InSystem(SpaceInstance flight, Vector3f at)
    {
        const float Scale = SystemBodyLayout.FlightViewScale;
        var anchor = flight.Anchor!;
        return new Vector3f(at.X + (anchor.SystemX * Scale), at.Y, at.Z + (anchor.SystemZ * Scale));
    }

    private IEnumerable<SpaceInstance> FlightsIn(string systemId) => _host.Flights.Where(f => f.Anchor?.SystemId == systemId);

    // ---------------------------------------------------------------- the rocks of a flight

    /// <summary>Puts the system's field into a new flight.</summary>
    internal void AddTo(SpaceInstance flight)
    {
        if (FieldIn(flight.Anchor?.SystemId) is not { } field)
        {
            return;
        }

        Write();
        var stations = _host.ThingsInTheWay(field.SystemId);
        for (int i = 0; i < field.Rocks.Count; i++)
        {
            AddRock(field, flight, i, stations, tell: false);
        }
    }

    private void AddRock(Field field, SpaceInstance flight, int index, List<(Vector3f Middle, float Radius)> stations, bool tell)
    {
        if (field.Places[index] is not { } place || !HasRoom(field, index, place, stations))
        {
            return;
        }

        string id = AsteroidFieldRules.RockId(field.Site.Key, index);
        var wear = WearOf(id, field.Rocks[index]);
        if (wear?.Gone == RockWear.All)
        {
            return;
        }

        var whole = RockShape.Build(field.Rocks[index]);
        var gone = RockShape.UnpackGone(whole, wear?.Gone);
        if (!_bodies.TryGetValue(id, out var body))
        {
            _bodies[id] = body = new RockBody(field.Rocks[index].Radius, whole.Count)
            {
                Recipe = field.Rocks[index],
                FieldKey = field.Site.Key,
                FieldIndex = index,
            };
            body.Restore(whole.Count - gone.Count, wear?.Owed);
        }

        _host.PlaceRock(flight, id, InFlight(flight, place), body, gone, tell);
    }

    private static bool HasRoom(Field field, int index, Vector3f place, List<(Vector3f Middle, float Radius)> stations)
        => !stations.Exists(s => Near(place, s.Middle, s.Radius + field.Rocks[index].Radius + StationRoom));

    /// <summary>What the save knows of a rock, if it still holds: not once the rock has grown back. While a flight is under way in
    /// the system only <see cref="Regrow"/> brings a rock back, in all its flights at once and with its loot.</summary>
    private RockWear? WearOf(string id, RockRecipe recipe)
    {
        if (!_host.MinedRocks.TryGetValue(id, out var wear))
        {
            return null;
        }

        if (wear.Recipe == recipe.ToString() && (_bodies.ContainsKey(id) || !HasRegrown(wear)))
        {
            return wear;
        }

        _host.MinedRocks.Remove(id);
        return null;
    }

    private long Now => new DateTimeOffset(DateTime.SpecifyKind(_host.WallUtcNow, DateTimeKind.Utc)).ToUnixTimeSeconds();

    private bool HasRegrown(RockWear wear) => Math.Abs(Now - wear.MinedAt) >= AsteroidFieldRules.RegrowSeconds; // a clock set back counts too

    private static bool Near(Vector3f a, Vector3f b, float distance) => a.DistanceSquared(b) < distance * distance;

    // ---------------------------------------------------------------- mined

    /// <summary>Blocks left a field's rock in this flight: the save notes it and the system's other flights lose them too.</summary>
    internal void Mined(SpaceInstance flight, SpaceStructure rock, List<Vector3i> gone)
    {
        if (rock.Rock is not { Recipe: { } recipe } body || body.FieldKey.Length == 0)
        {
            return;
        }

        if (!_host.MinedRocks.TryGetValue(rock.Id, out var wear))
        {
            _host.MinedRocks[rock.Id] = wear = new RockWear { Recipe = recipe.ToString() };
        }

        wear.MinedAt = Now;
        _unwritten[rock.Id] = rock;
        foreach (var other in FlightsIn(flight.Anchor?.SystemId ?? string.Empty).ToList())
        {
            if (other != flight)
            {
                _host.MirrorRock(other, rock.Id, gone);
            }
        }
    }

    /// <summary>Brings the save's list up to date: call before the world's metadata is written. True when it changed.</summary>
    internal bool Write()
    {
        bool changed = _unwritten.Count > 0;
        foreach (var (id, rock) in _unwritten)
        {
            if (rock.Rock is { Recipe: { } recipe } body && _host.MinedRocks.TryGetValue(id, out var wear))
            {
                wear.Gone = rock.Cells.Count == 0 ? RockWear.All : RockShape.PackGone(RockShape.Build(recipe), c => rock.Cells.ContainsKey(c));
                wear.Owed = body.Unpaid.Count > 0 ? new Dictionary<string, int>(body.Unpaid) : null;
            }
        }

        _unwritten.Clear();
        return changed;
    }

    /// <summary>A flight is over and has been taken down. True when the save has to be written.</summary>
    internal bool Left(SpaceInstance flight)
    {
        bool changed = Write();
        string systemId = flight.Anchor?.SystemId ?? string.Empty;
        if (_sites.TryGetValue(systemId, out var site) && site is not null && !FlightsIn(systemId).Any(f => f != flight))
        {
            // The last flight of the system: forget its rocks, those shot to nothing too, or a rock that grew back would count as paid.
            foreach (string id in _bodies.Where(b => b.Value.FieldKey == site.Key).Select(b => b.Key).ToList())
            {
                _bodies.Remove(id);
            }
        }

        foreach (string id in _host.MinedRocks.Where(r => HasRegrown(r.Value) && !_bodies.ContainsKey(r.Key)).Select(r => r.Key).ToList())
        {
            _host.MinedRocks.Remove(id); // grown back while nobody was there
            changed = true;
        }

        return changed;
    }

    // ---------------------------------------------------------------- growing back

    /// <summary>Every few seconds: rocks whose time has come are whole again.</summary>
    internal void Tick()
    {
        if (_host.Uptime < _nextCheck || _host.MinedRocks.Count == 0)
        {
            return;
        }

        _nextCheck = _host.Uptime + RegrowCheckSeconds;
        foreach (string systemId in _host.Flights.Select(f => f.Anchor?.SystemId ?? string.Empty).Distinct().ToList())
        {
            if (FieldIn(systemId) is { } field)
            {
                Regrow(field);
            }
        }
    }

    private void Regrow(Field field)
    {
        List<(Vector3f Middle, float Radius)>? stations = null;
        var flights = FlightsIn(field.SystemId).ToList();
        var ships = new Lazy<List<Vector3f>>(() => flights.SelectMany(f => _host.ShipsIn(f).Select(s => InSystem(f, s))).ToList());
        for (int i = 0; i < field.Rocks.Count; i++)
        {
            string id = AsteroidFieldRules.RockId(field.Site.Key, i);
            if (!_host.MinedRocks.TryGetValue(id, out var wear) || !HasRegrown(wear) || field.Places[i] is not { } place)
            {
                continue;
            }

            stations ??= _host.ThingsInTheWay(field.SystemId);
            if (ships.Value.Exists(s => Near(s, place, RegrowDistance)) || !HasRoom(field, i, place, stations))
            {
                continue; // what is left of a rock beside a new station stays as it is until the flight is over
            }

            _host.MinedRocks.Remove(id);
            _unwritten.Remove(id);
            _bodies.Remove(id);
            foreach (var flight in flights)
            {
                _host.TakeRock(flight, id);
                AddRock(field, flight, i, stations, tell: true);
            }
        }
    }

    // ---------------------------------------------------------------- other ships

    /// <summary>Lifts a ship that only passes over the field, smoothly from its edge on; near <paramref name="goal"/> (where it
    /// docks or lands) not at all. <paramref name="climb"/> is the most it can rise now.</summary>
    internal Vector3f OverField(SpaceInstance flight, Vector3f at, Vector3f? goal, float climb)
    {
        if (SiteIn(flight.Anchor?.SystemId) is not { } site)
        {
            return at;
        }

        var middle = InFlight(flight, new Vector3f(site.X, 0f, site.Z));
        float outX = Math.Max(0f, Math.Abs(at.X - middle.X) - site.HalfX), outZ = Math.Max(0f, Math.Abs(at.Z - middle.Z) - site.HalfZ);
        float share = 1f - (MathF.Sqrt((outX * outX) + (outZ * outZ)) / TrafficRamp);
        if (goal is { } g)
        {
            float gx = at.X - g.X, gz = at.Z - g.Z;
            share = Math.Min(share, (MathF.Sqrt((gx * gx) + (gz * gz)) - 20f) / TrafficRamp);
        }

        float least = TrafficHeight * Math.Min(1f, share);
        return share <= 0f || at.Y >= least ? at : new Vector3f(at.X, Math.Min(least, at.Y + climb), at.Z);
    }

    /// <summary>A place a passing ship heads for, lifted over the field if it lies in it.</summary>
    internal Vector3f GoalOverField(SpaceInstance flight, Vector3f goal) => OverField(flight, goal, null, float.MaxValue);

    /// <summary>Keeps a ship that hunts in the field out of its rocks.</summary>
    internal Vector3f ClearOfRocks(SpaceInstance flight, Vector3f at)
    {
        if (SiteIn(flight.Anchor?.SystemId) is null)
        {
            return at;
        }

        foreach (var e in flight.Entities)
        {
            if (e.Kind != CombatEntityKind.Asteroid || !e.Id.StartsWith(AsteroidFieldRules.RockIdPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            float room = e.BodyRadius + ShipRoom, d2 = at.DistanceSquared(e.Position);
            if (d2 < room * room && d2 > 0.0001f)
            {
                float k = room / MathF.Sqrt(d2);
                at = new Vector3f(
                    e.Position.X + ((at.X - e.Position.X) * k),
                    e.Position.Y + ((at.Y - e.Position.Y) * k),
                    e.Position.Z + ((at.Z - e.Position.Z) * k));
            }
        }

        return at;
    }
}
