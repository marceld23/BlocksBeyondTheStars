// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The planet map from the air (#4800): the facade of <see cref="AirMapSystem"/> (ADR 0019), the list of places it looks
/// for, and which of the places that used to be on every map a player knows.</summary>
public sealed partial class GameServer : IAirMapHost
{
    /// <summary>The half extent of a place whose size nobody recorded.</summary>
    private const int AirPlaceDefaultHalf = 16;

    /// <summary>A large town is on the map as soon as the player has walked near any of its parts: one point every this many
    /// blocks.</summary>
    private const int TownPartStep = 64;

    private void TickAirMap(double dt) => _airMapSystem.Tick(dt);

    private void SendSeenFromAir(PlayerSession session, string bodyId) => _airMapSystem.SendSeen(session, bodyId);

    /// <summary>For an arrival on the ground: somebody who has never flown over this body hears nothing of it.</summary>
    private void SendSeenFromAirIfAny(PlayerSession session, string bodyId)
    {
        if (session.State.AirSeenCells.ContainsKey(bodyId))
        {
            SendSeenFromAir(session, bodyId);
        }
    }

    /// <summary>Whether this player's map may name what stands in this column of the active world.</summary>
    private bool MapShows(PlayerSession session, int x, int z) => _airMapSystem.Shows(session, x, z);

    // ---------------- The places that are on the map only once the player knows them ----------------

    /// <summary>Whether this player's map names a settlement: they have walked near a part of it, or a lit guide tower shows
    /// everybody the settlements of its world.</summary>
    private bool MapShowsSettlement(PlayerSession session, SettlementInstance town)
        => GuideTowerLitHere() || PartsOf(town).Any(part => MapShows(session, part.X, part.Z));

    private bool GuideTowerLitHere() => _meta.SpsTowers.Exists(t => t.Lit && t.LocationId == _world.LocationId);

    /// <summary>The middle of a town and one point in every part of it.</summary>
    private static IEnumerable<(int X, int Z)> PartsOf(SettlementInstance town)
    {
        yield return ((town.Min.X + town.Max.X) / 2, (town.Min.Z + town.Max.Z) / 2);
        for (int x = town.Min.X + (TownPartStep / 2); x <= town.Max.X - (TownPartStep / 2); x += TownPartStep)
        {
            for (int z = town.Min.Z + (TownPartStep / 2); z <= town.Max.Z - (TownPartStep / 2); z += TownPartStep)
            {
                yield return (x, z);
            }
        }
    }

    /// <summary>Whether a map cell of the active world holds something that gets its name on the map when the cell is walked.</summary>
    private bool MapCellHoldsPlace(int cell)
    {
        bool Holds(float x, float z) => AirMapSystem.CellOf((int)MathF.Floor(x), (int)MathF.Floor(z), _world.Circumference) == cell;

        return _settlements.Exists(s => PartsOf(s).Any(part => Holds(part.X, part.Z)))
               || _factories.Exists(f => Holds(f.TerminalPos.X, f.TerminalPos.Z))
               || _vaultEntrances.Exists(v => Holds(v.X, v.Z))
               || Intercity.Stations.Exists(st => Holds(st.Centre.X, st.Centre.Z))
               || (_worlds.Active.HasCoreChamber && Holds(_worlds.Active.CoreChamberCenter.X, _worlds.Active.CoreChamberCenter.Z));
    }

    // ---------------- The places a pilot sees ----------------

    /// <summary>The structures of the active world that stand in the open (the kinds the Guardian scanner counts), each with its
    /// middle and its size. The key names the record, so two places never share one.</summary>
    private List<AirPlace> CollectAirPlaces()
    {
        var places = new List<AirPlace>();
        foreach (var rec in _meta.Placements)
        {
            if (rec.LocationId != _world.LocationId || _content.StructureScan.ShownKind(rec) is not { } kind)
            {
                continue;
            }

            var (x, z, half) = AirPlaceArea(rec, kind);
            var middle = WorldConstants.CanonicalBlock(new Vector3i(x, 0, z), _world.Circumference);
            string key = _world.LocationId + "|" + rec.Kind + "#" + rec.Index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            places.Add(new AirPlace(key, kind, middle.X, middle.Z, half));
        }

        return places;
    }

    /// <summary>The middle of a recorded structure and how far it reaches: from the record when it knows its size, else from what
    /// stands in the loaded world (an older record holds only the corner).</summary>
    private (int X, int Z, int Half) AirPlaceArea(StructurePlacementRecord rec, string kind)
    {
        bool SameCorner(Vector3i min) => min.X == rec.X && min.Z == rec.Z;

        if (rec.Width <= 0 || rec.Length <= 0)
        {
            if (_settlements.Find(s => SameCorner(s.Min)) is { } town)
            {
                return Box(town.Min, town.Max);
            }

            if (_factories.Find(f => SameCorner(f.Min)) is { } factory)
            {
                return Box(factory.Min, factory.Max);
            }

            if (_banditCamps.Find(c => SameCorner(c.Min)) is { } camp)
            {
                return Box(camp.Min, camp.Max);
            }

            if (Intercity.Stations.Find(st => SameCorner(st.Origin)) is { } station)
            {
                return Box(station.Origin, new Vector3i(station.Origin.X + station.W, station.Origin.Y, station.Origin.Z + station.L));
            }

            if (_lodges.Find(l => SameCorner(l.Origin)) is { } lodge)
            {
                return ((int)lodge.Center.X, (int)lodge.Center.Z, AirPlaceDefaultHalf);
            }
        }

        var (x, z) = SiteMiddle(rec, kind);
        int half = kind == StructureScanRules.CityKind
            ? (CityLayoutSpec.TryParse(rec.KitLayout, out var grid) ? grid : CityLayoutSpec.Default).Footprint / 2
            : Math.Max(rec.Width, rec.Length) / 2;
        return (x, z, half > 0 ? half : AirPlaceDefaultHalf);

        static (int X, int Z, int Half) Box(Vector3i min, Vector3i max)
            => ((min.X + max.X) / 2, (min.Z + max.Z) / 2, Math.Max(max.X - min.X, max.Z - min.Z) / 2);
    }

    /// <summary>How high a point is over the ground, the water or a roof below it; over land that is not loaded, over the generated
    /// surface.</summary>
    private float HeightOverLand(Vector3f at)
    {
        int x = (int)MathF.Floor(at.X), z = (int)MathF.Floor(at.Z);
        int top = ColumnTopY(x, z);
        if (top == int.MinValue)
        {
            top = Math.Max(_generator.SurfaceHeight(_world.Planet, x, z), _generator.SeaLevel(_world.Planet));
        }

        return Math.Max(0f, at.Y - (top + 1));
    }

    // ---------------- IAirMapHost ----------------

    IEnumerable<PlayerSession> IAirMapHost.PlayersHere => JoinedInActiveWorld();

    bool IAirMapHost.HasPlanetMap => _galaxy?.FindBody(_world.LocationId) is not null;

    int IAirMapHost.PlacementCount => _meta.Placements.Count;

    List<AirPlace> IAirMapHost.CollectAirPlaces() => CollectAirPlaces();

    bool IAirMapHost.AirPlaceGone(AirPlace place) => place.Kind switch
    {
        "wreck" => _wreckClaimed,
        "banditcamp" => _banditCamps.Exists(c => c.Cleared && (int)c.Center.X == place.X && (int)c.Center.Z == place.Z),
        "guardian_giant" => GuardianGiantsHere().Exists(g => g.Found && place.Key.EndsWith("#" + g.Index, StringComparison.Ordinal)),
        _ => false,
    };

    float IAirMapHost.HeightOverLand(Vector3f at) => HeightOverLand(at);

    void IAirMapHost.SendPlanetPois(PlayerSession session) => SendPlanetPois(session);

    string IAirMapHost.Localize(string localeCode, string key) => Localize(localeCode, key);

    // ---------------- Test seams ----------------

    /// <summary>Test seam: the places of the active world a pilot can see.</summary>
    internal IReadOnlyList<AirPlace> AirPlacesForTest() => _airMapSystem.Places();

    /// <summary>Test seam: a player has walked everywhere on the active world.</summary>
    public void UncoverMapForTest(string playerId)
    {
        var (cols, rows) = ExploredMap.GridFor(_world.Circumference);
        var map = new byte[ExploredMap.ByteSize(cols, rows)];
        for (int cell = 0; cell < cols * rows; cell++)
        {
            ExploredMap.SetBit(map, cell);
        }

        FindSessionByPlayerId(playerId)!.State.ExploredCells[_world.LocationId] = map;
    }

    /// <summary>Test seam: the map alone, after some time.</summary>
    internal void TickAirMapForTest(double seconds)
    {
        _uptime += seconds;
        TickAirMap(seconds);
    }

    internal float HeightOverLandForTest(Vector3f at) => HeightOverLand(at);
}
