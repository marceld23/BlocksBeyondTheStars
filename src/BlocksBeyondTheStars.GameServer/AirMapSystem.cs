// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="AirMapSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019); implemented explicitly by
/// <c>GameServer</c> in <c>GameServerAirMap.cs</c>.</summary>
internal interface IAirMapHost : IServerHost
{
    /// <summary>The joined players on the active world.</summary>
    IEnumerable<PlayerSession> PlayersHere { get; }

    /// <summary>Whether the active world is a body with a planet map (no station, no ship interior).</summary>
    bool HasPlanetMap { get; }

    /// <summary>How many placement records the save holds, of all bodies.</summary>
    int PlacementCount { get; }

    /// <summary>The places of the active world that show from the air.</summary>
    List<AirPlace> CollectAirPlaces();

    /// <summary>Whether a place is no place any more: the camp is cleared, somebody took the wreck home. Or it has a mark of its own
    /// that moves with it.</summary>
    bool AirPlaceGone(AirPlace place);

    /// <summary>How high a point of the active world is over the ground, the water or a roof below it.</summary>
    float HeightOverLand(Vector3f at);

    void SendPlanetPois(PlayerSession session);

    string Localize(string localeCode, string key);
}

/// <summary>A place of a body that a pilot can see from the air. <c>Key</c> is its key in <c>PlayerState.PlaceSightings</c>,
/// <c>Kind</c> the structure kind, the column its middle.</summary>
internal readonly record struct AirPlace(string Key, string Kind, int X, int Z, int HalfExtent);

/// <summary>
/// The planet map from the air (#4800): flying over the land uncovers it for this player and marks places as unknown; only being
/// there on foot gives them their name. Nothing here pays or finds anything — that stays with the code for people on foot.
/// </summary>
internal sealed class AirMapSystem
{
    /// <summary>The type of a place that was only seen from the air, and of one the player has been to.</summary>
    internal const string UnknownPoi = "unknown";
    internal const string PlacePoi = "place";

    /// <summary>The values of <c>PlayerState.PlaceSightings</c>.</summary>
    internal const int SeenFromAir = 1;
    internal const int BeenThere = 2;

    /// <summary>Somebody on foot has been to a place within this many blocks of its edge.</summary>
    internal const int BeenThereMargin = 48;

    /// <summary>A place needs no mark of its own this close to one with a name.</summary>
    private const double NamedMarkRange = 64;

    /// <summary>The list of places goes to one player at most this often.</summary>
    private const double PoiSeconds = 1;

    private readonly IAirMapHost _host;

    /// <summary>Stores the reference only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal AirMapSystem(IAirMapHost host) => _host = host;

    /// <summary>Once per tick and occupied world: every player looks around once a second, then hears what is due.</summary>
    public void Tick(double dt)
    {
        foreach (var session in _host.PlayersHere)
        {
            var map = session.AirMap;
            if (_host.Uptime >= map.SweepAt)
            {
                map.SweepAt = _host.Uptime + (1.0 / AtmosphereFlightRules.SeeHz);
                LookAround(session);
            }

            if (map.PoisDirty && _host.Uptime >= map.PoisSentAt + PoiSeconds)
            {
                _host.SendPlanetPois(session); // clears the flag
            }
        }
    }

    private void LookAround(PlayerSession session)
    {
        if (!_host.HasPlanetMap || session.Watching)
        {
            return;
        }

        if (session.Flight.Airborne)
        {
            LookDown(session);
        }
        else if (!_host.OffGround(session.State.PlayerId))
        {
            VisitPlaces(session);
        }
    }

    // ---------------- In the air ----------------

    private void LookDown(PlayerSession session)
    {
        int circumference = _host.World.Circumference;
        var (cols, rows) = ExploredMap.GridFor(circumference);
        if (SeenCells(session, cols, rows) is not { } seen)
        {
            return;
        }

        var at = session.State.Position;
        var added = session.AirMap.Added;
        added.Clear();
        UncoverCells(seen, at, AtmosphereFlightRules.SeeRadius(_host.HeightOverLand(at)), circumference, added);
        foreach (var place in Places())
        {
            if (Sighting(session, place) == 0 && ExploredMap.GetBit(seen, CellOf(place.X, place.Z, circumference)))
            {
                session.State.PlaceSightings[place.Key] = SeenFromAir;
                session.AirMap.PoisDirty = true;
            }
        }

        if (added.Count > 0 && session.SupportsAtmosphereFlight)
        {
            _host.Send(session, new SeenFromAirData { BodyId = _host.World.LocationId, Cols = cols, Rows = rows, Added = added.ToArray() });
        }

        added.Clear();
    }

    /// <summary>The player's map of the active world as seen from the air; a missing one is begun, one of a wrong length begins
    /// anew. Null when the body has no legal map.</summary>
    private byte[]? SeenCells(PlayerSession session, int cols, int rows)
    {
        int bytes = ExploredMap.ByteSize(cols, rows);
        if (bytes > ExploredMap.MaxBytesPerBody)
        {
            return null;
        }

        var maps = session.State.AirSeenCells;
        if (!maps.TryGetValue(_host.World.LocationId, out var seen) || seen.Length != bytes)
        {
            seen = new byte[bytes];
            maps[_host.World.LocationId] = seen;
        }

        return seen;
    }

    /// <summary>Sets every cell whose middle lies within <paramref name="radius"/> of a point, and the cell below it.</summary>
    private static void UncoverCells(byte[] seen, Vector3f at, int radius, int circumference, List<int> added)
    {
        const int size = ExploredMap.CellChunks * WorldConstants.ChunkSize;
        int around = WorldConstants.ChunksAroundOf(circumference) * WorldConstants.ChunkSize;
        int band = WorldConstants.LatitudePeriodFor(circumference);
        var (cols, rows) = ExploredMap.GridFor(circumference);
        int own = CellOf((int)MathF.Floor(at.X), (int)MathF.Floor(at.Z), circumference);
        for (int row = 0; row < rows; row++)
        {
            // The last column and row of the grid can be narrower than a cell.
            double midZ = (row * size) + (Math.Min(size, band - (row * size)) / 2.0) - (band / 2);
            double dz = WorldConstants.WrapDeltaZ(midZ - at.Z, circumference);
            for (int col = 0; col < cols; col++)
            {
                double midX = (col * size) + (Math.Min(size, around - (col * size)) / 2.0);
                double dx = WorldConstants.WrapDeltaX(midX - at.X, circumference);
                int cell = (row * cols) + col;
                if ((cell == own || (dx * dx) + (dz * dz) <= (double)radius * radius) && ExploredMap.SetBit(seen, cell))
                {
                    added.Add(cell);
                }
            }
        }
    }

    // ---------------- On foot ----------------

    private void VisitPlaces(PlayerSession session)
    {
        var at = session.State.Position;
        int circumference = _host.World.Circumference;
        foreach (var place in Places())
        {
            double reach = place.HalfExtent + BeenThereMargin;
            if (Math.Abs(WorldConstants.WrapDeltaX(place.X - (double)at.X, circumference)) > reach
                || Math.Abs(WorldConstants.WrapDeltaZ(place.Z - (double)at.Z, circumference)) > reach
                || Sighting(session, place) == BeenThere)
            {
                continue;
            }

            session.State.PlaceSightings[place.Key] = BeenThere;
            if (SeenOnMap(session, place, circumference) || !Walked(session, place.X, place.Z, circumference))
            {
                session.AirMap.PoisDirty = true; // else nothing on the map changes
            }
        }
    }

    // ---------------- What the map shows ----------------

    /// <summary>Whether this player knows the ground of a column of the active world: they have walked there, or been to the place
    /// it belongs to.</summary>
    public bool Shows(PlayerSession session, int x, int z)
    {
        int circumference = _host.World.Circumference;
        if (Walked(session, x, z, circumference))
        {
            return true;
        }

        foreach (var place in Places())
        {
            if (Math.Abs(WorldConstants.WrapDeltaX(place.X - x, circumference)) <= place.HalfExtent
                && Math.Abs(WorldConstants.WrapDeltaZ(place.Z - z, circumference)) <= place.HalfExtent
                && Sighting(session, place) == BeenThere)
            {
                return true;
            }
        }

        return false;
    }

    private bool Walked(PlayerSession session, int x, int z, int circumference)
        => HasBit(session.State.ExploredCells, x, z, circumference);

    /// <summary>Whether a column's cell is set in the player's map of the active world; a map of a wrong length counts as empty.</summary>
    private bool HasBit(Dictionary<string, byte[]> maps, int x, int z, int circumference)
    {
        var (cols, rows) = ExploredMap.GridFor(circumference);
        return maps.TryGetValue(_host.World.LocationId, out var map) && map.Length == ExploredMap.ByteSize(cols, rows)
               && ExploredMap.GetBit(map, CellOf(x, z, circumference));
    }

    /// <summary>Sends everything the player has seen of a body from the air. Nothing for a client that does not know flights over
    /// planets.</summary>
    public void SendSeen(PlayerSession session, string bodyId)
    {
        if (!session.SupportsAtmosphereFlight || bodyId != _host.World.LocationId)
        {
            return;
        }

        var (cols, rows) = ExploredMap.GridFor(_host.World.Circumference);
        session.State.AirSeenCells.TryGetValue(bodyId, out var seen);
        _host.Send(session, new SeenFromAirData
        {
            BodyId = bodyId,
            Cols = cols,
            Rows = rows,
            Cells = seen is not null && seen.Length == ExploredMap.ByteSize(cols, rows) ? seen : Array.Empty<byte>(),
        });
    }

    /// <summary>The marks of the places this player has seen from the air, except where one of the <paramref name="named"/> marks
    /// already stands: a question mark, and the kind of place once they have been there. A place they never flew over gets none, so
    /// the map of somebody who only walks shows no new marks.</summary>
    public IEnumerable<NetPoi> PoisFor(PlayerSession session, IReadOnlyList<NetPoi> named)
    {
        if (!session.SupportsAtmosphereFlight || !_host.HasPlanetMap || !session.State.AirSeenCells.ContainsKey(_host.World.LocationId))
        {
            yield break;
        }

        int circumference = _host.World.Circumference;
        foreach (var place in Places())
        {
            int sighting = Sighting(session, place);
            if (sighting == 0 || !SeenOnMap(session, place, circumference) || HasNamedMark(place, named, circumference)
                || _host.AirPlaceGone(place))
            {
                continue;
            }

            yield return sighting == BeenThere
                ? new NetPoi { Type = PlacePoi, Name = _host.Localize(session.Locale, "ui.map.place." + place.Kind), State = place.Kind, X = place.X, Z = place.Z }
                : new NetPoi { Type = UnknownPoi, X = place.X, Z = place.Z };
        }
    }

    /// <summary>Whether the player has seen a place's middle from the air.</summary>
    private bool SeenOnMap(PlayerSession session, AirPlace place, int circumference)
        => HasBit(session.State.AirSeenCells, place.X, place.Z, circumference);

    private static bool HasNamedMark(AirPlace place, IReadOnlyList<NetPoi> named, int circumference)
    {
        foreach (var mark in named)
        {
            double dx = WorldConstants.WrapDeltaX(mark.X - (double)place.X, circumference);
            double dz = WorldConstants.WrapDeltaZ(mark.Z - (double)place.Z, circumference);
            if ((dx * dx) + (dz * dz) <= NamedMarkRange * NamedMarkRange)
            {
                return true;
            }
        }

        return false;
    }

    // ---------------- Helpers ----------------

    /// <summary>The places of the active world, listed anew when the save has gained a placement record.</summary>
    internal IReadOnlyList<AirPlace> Places()
    {
        var world = _host.Worlds.Active;
        if (world.AirPlaces is not { } places || world.AirPlacesStamp != _host.PlacementCount)
        {
            places = _host.CollectAirPlaces();
            world.AirPlaces = places;
            world.AirPlacesStamp = _host.PlacementCount;
        }

        return places;
    }

    private static int Sighting(PlayerSession session, AirPlace place)
        => session.State.PlaceSightings.TryGetValue(place.Key, out int sighting) ? sighting : 0;

    /// <summary>The map cell of a column, or -1 outside the map.</summary>
    internal static int CellOf(int x, int z, int circumference)
    {
        var chunk = WorldConstants.WorldToChunk(WorldConstants.CanonicalBlock(new Vector3i(x, 0, z), circumference));
        return ExploredMap.CellIndex(chunk.X, chunk.Z, circumference);
    }
}
