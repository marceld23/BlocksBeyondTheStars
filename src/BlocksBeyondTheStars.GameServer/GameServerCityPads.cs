// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The cities' landing fields (#4191, #4192, epic #4201 — docs/developer/CITY_SERVICES.md). From terrain generation 51
/// every city has a spaceport: an apron with six landing fields, each marked by a <see cref="CityLandingFields.Marker"/>.
/// <list type="bullet">
/// <item><b>A field is a public pad addressed by its cell</b> — a <see cref="ServerBasePad"/> without owner, base or block
/// (<see cref="ServerBasePad.IsCity"/>), in a list of its own beside the players' base pads. Every landing path already
/// asks for "the pad at this cell" (claim, placement height, the held pad, the trader's pad, the no-build volume), so a
/// city field lands a ship exactly like a base pad set to "everyone".</item>
/// <item><b>Server-wide, like the base pads.</b> The fields of a body are read from its settlements each time the body
/// loads and kept in one small named document (<see cref="CityPadsBlob"/>, written only on change), so the land chooser can
/// offer a spaceport of a body that is not loaded.</item>
/// <item><b>Only a player who has been to the city sees its spaceport</b> (Marcel 2026-12-03). Standing inside the city
/// writes the spaceport's key into the player's found places (<c>PlayerState.DiscoveredBases</c>, the same set the found
/// bases live in — a key of the form <c>port|body|x|z</c>); the pad list and the claim both ask it. A pilot right over a field
/// may land there all the same (<see cref="FliesOverField"/>) and so comes to the city.</item>
/// <item><b>Nobody builds on a field or digs it away</b> — the landing volume is kept clear like every pad's, the floor is
/// protected even in a settlement that lets players mine. An admin may (as on every pad); the field then reads "built
/// over" until it is cleared.</item>
/// <item><b>The planet's trader</b> takes a free field of a city a player stands near (<see cref="CityFieldForTrader"/>),
/// after a Market base pad and before a communal pad.</item>
/// </list>
/// A ruined city has no fields (a ruin keeps none of its markers), and neither has a city from before generation 51.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The named document the cities' landing fields are kept in.</summary>
    private const string CityPadsBlob = "city_pads";

    /// <summary>Seconds between two "who stands in a city with a spaceport" checks of one world.</summary>
    private const double CityPortBeatSeconds = 2.0;

    /// <summary>A trader takes a city field only when a player stands within this many blocks of it — the reach a Market
    /// base's communal fallback has.</summary>
    internal const int TraderCityFieldReach = TraderCommunalPadReach;

    /// <summary>The cities' landing fields of every body that was loaded once. Server-wide.</summary>
    private readonly List<ServerBasePad> _cityPads = new();

    /// <summary>Per world (location id): seconds until its next spaceport check.</summary>
    private readonly Dictionary<string, double> _cityPortClock = new();

    /// <summary>One stored landing field.</summary>
    private sealed class StoredCityPad
    {
        public string Body { get; set; } = string.Empty;
        public string Port { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int PortX { get; set; }
        public int PortY { get; set; }
        public int PortZ { get; set; }
    }

    /// <summary>City landing fields (body, cell, spaceport key, city name) for tests and inspection.</summary>
    public IReadOnlyList<(string Body, Vector3i Cell, string Port, string City)> CityPadSnapshots
        => _cityPads.Select(p => (p.Planet, p.Cell, p.Port, p.PortName)).ToList();

    /// <summary>Loads the stored landing fields at server start. Idempotent.</summary>
    private void LoadCityPads()
    {
        _cityPads.Clear();
        if (_repo.LoadNamedBlob(CityPadsBlob) is not { Length: > 0 } json)
        {
            return;
        }

        try
        {
            foreach (var p in JsonSerializer.Deserialize<List<StoredCityPad>>(json) ?? new List<StoredCityPad>())
            {
                _cityPads.Add(CityPad(p.Body, new Vector3i(p.X, p.Y, p.Z), p.Port, p.Name, new Vector3i(p.PortX, p.PortY, p.PortZ)));
            }
        }
        catch (JsonException e)
        {
            _log.Warn("The stored city landing fields could not be read (" + e.Message + ") — they are rebuilt as the worlds load.");
        }
    }

    private void SaveCityPads()
        => _repo.SaveNamedBlob(CityPadsBlob, JsonSerializer.Serialize(_cityPads.Select(p => new StoredCityPad
        {
            Body = p.Planet,
            Port = p.Port,
            Name = p.PortName,
            X = p.Cell.X,
            Y = p.Cell.Y,
            Z = p.Cell.Z,
            PortX = p.PortCell.X,
            PortY = p.PortCell.Y,
            PortZ = p.PortCell.Z,
        }).ToList()));

    private static ServerBasePad CityPad(string body, Vector3i cell, string port, string city, Vector3i portCell)
        => new() { Planet = body, Cell = cell, Access = BasePadAccess.Everyone, Port = port, PortName = city, PortCell = portCell };

    /// <summary>
    /// Reads the active world's landing fields from its settlements (called when they are committed): every
    /// <see cref="CityLandingFields.Marker"/> of an intact settlement is a field — its cell is the floor block under the
    /// marker. The body's part of the server-wide list is replaced, and stored when it changed.
    /// </summary>
    private void RegisterCityPads()
    {
        string body = _world.LocationId;
        int circ = _world.Circumference;
        var now = new List<ServerBasePad>();
        int ports = 0;
        foreach (var s in _settlements)
        {
            s.Port = string.Empty;
            if (s.Ruined)
            {
                continue;
            }

            var cells = new List<Vector3i>();
            foreach (var (type, pos) in s.Markers)
            {
                if (type == CityLandingFields.Marker)
                {
                    cells.Add(WorldConstants.CanonicalBlock(
                        new Vector3i((int)System.Math.Floor(pos.X), (int)System.Math.Floor(pos.Y) - 1, (int)System.Math.Floor(pos.Z)), circ));
                }
            }

            if (cells.Count == 0)
            {
                continue;
            }

            string port = CityLandingFields.KeyOf(body, s.Min.X, s.Min.Z);
            var first = cells[0];
            long sx = 0, sz = 0;
            foreach (var c in cells)
            {
                sx += WorldConstants.WrapDeltaX(c.X - first.X, circ); // the mean across the seam
                sz += c.Z - first.Z;
            }

            var middle = WorldConstants.CanonicalBlock(
                new Vector3i(first.X + (int)(sx / cells.Count), first.Y, first.Z + (int)(sz / cells.Count)), circ);
            now.AddRange(cells.Select(c => CityPad(body, c, port, s.Name, middle)));
            s.Port = port;
            ports++;
        }

        var before = _cityPads.Where(p => p.Planet == body).ToList();
        if (before.Count == now.Count && before.Zip(now, SameCityPad).All(same => same))
        {
            return;
        }

        _cityPads.RemoveAll(p => p.Planet == body);
        _cityPads.AddRange(now);
        SaveCityPads();
        if (now.Count > 0)
        {
            _log.Info($"Registered {now.Count} city landing field(s) in {ports} spaceport(s) on '{body}'.");
        }
    }

    private static bool SameCityPad(ServerBasePad a, ServerBasePad b)
        => a.Cell == b.Cell && a.Port == b.Port && a.PortName == b.PortName && a.PortCell == b.PortCell;

    // ---------------- who knows a spaceport ----------------

    /// <summary>Whether the player has been to the city this field belongs to.</summary>
    private static bool KnowsSpaceport(PlayerSession session, ServerBasePad pad)
        => session.State.DiscoveredBases.Contains(pad.Port);

    /// <summary>Whether a pilot is so close over a field that they see it: they may land there without having been to the city, and
    /// find its spaceport by that. From farther away, and in the land chooser, an unknown spaceport stays unknown.</summary>
    private bool FliesOverField(PlayerSession session, ServerBasePad pad)
    {
        const float range = AtmosphereFlightRules.PadTouchdownRange;
        var at = session.State.Position;
        return IsAirborne(session) && session.CurrentLocationId == pad.Planet
            && WorldConstants.WrapDistanceSquared(new Vector3f(at.X, 0f, at.Z), new Vector3f(pad.Cell.X + 0.5f, 0f, pad.Cell.Z + 0.5f),
                BodyCircumference(pad.Planet)) <= range * range;
    }

    /// <summary>The spaceport beat of the active world: a player standing inside a city finds its spaceport.</summary>
    private void TickCityPortVisits(double dt)
    {
        string loc = _world.LocationId;
        double left = _cityPortClock.TryGetValue(loc, out var c) ? c - dt : 0;
        if (left > 0)
        {
            _cityPortClock[loc] = left;
            return;
        }

        _cityPortClock[loc] = CityPortBeatSeconds;
        if (!_settlements.Exists(s => s.Port.Length > 0))
        {
            return;
        }

        foreach (var s in _sessions.Values)
        {
            if (s.Joined && !s.Spectating && s.CurrentLocationId == loc && !OffGround(s))
            {
                FindSpaceportsAt(s);
            }
        }
    }

    /// <summary>Notes every spaceport of a city the player stands in; tells them and re-sends the pad list.</summary>
    private void FindSpaceportsAt(PlayerSession s)
    {
        bool found = false;
        foreach (var city in _settlements)
        {
            if (city.Port.Length > 0 && !s.State.DiscoveredBases.Contains(city.Port) && PlayerInSettlement(s.State, city)
                && s.State.DiscoveredBases.Add(city.Port))
            {
                found = true;
                Send(s, new ServerMessage { Text = "@srv.cityport.found:" + city.Name });
            }
        }

        if (found)
        {
            _repo.SavePlayer(s.State);
            SendLandingPads(s);
        }
    }

    // ---------------- protection ----------------

    /// <summary>Whether a cell of the active world is the floor of a city's landing field (the field's square, the floor
    /// block and the two under it).</summary>
    private bool IsCityFieldFloor(Vector3i pos)
    {
        foreach (var pad in _cityPads)
        {
            if (pad.Planet == _world.LocationId && InBasePadSquare(pad, pos, 2, 0))
            {
                return true;
            }
        }

        return false;
    }

    // ---------------- the pad list ----------------

    /// <summary>The landing fields of a body as the receiver sees them: those of the spaceports they have been to, as the
    /// pads of a "base" that is the city (one marker in the land chooser, its fields listed when it is picked).</summary>
    private IEnumerable<NetLandingPad> CityPadsFor(string body, PlayerSession receiver)
    {
        foreach (var pad in _cityPads)
        {
            if (pad.Planet != body || !KnowsSpaceport(receiver, pad))
            {
                continue;
            }

            string holder = BasePadHolderName(body, pad.Cell, string.Empty) ?? string.Empty;
            bool mine = HoldsBasePad(receiver, body, pad.Cell) || (ReservesBasePad(receiver, pad.Cell) && receiver.CurrentLocationId == body);
            var entry = new NetLandingPad
            {
                Index = -1,
                X = pad.Cell.X,
                Z = pad.Cell.Z,
                Base = true,
                City = true,
                CellX = pad.Cell.X,
                CellY = pad.Cell.Y,
                CellZ = pad.Cell.Z,
                BaseX = pad.PortCell.X,
                BaseY = pad.PortCell.Y,
                BaseZ = pad.PortCell.Z,
                BaseName = pad.PortName,
                Relation = NetBase.RelationOther,
                Access = (int)BasePadAccess.Everyone,
                Mine = mine,
                Occupied = holder.Length > 0 && !mine,
                Occupant = holder,
            };
            if (!mine && holder.Length == 0 && BasePadBuiltOver(pad))
            {
                MarkBuiltOver(entry);
            }

            yield return entry;
        }
    }

    // ---------------- the trader ----------------

    /// <summary>#4192: the free landing field an arriving trader takes on a body — the one nearest a player standing there,
    /// no farther than <see cref="TraderCityFieldReach"/> from them, held by nobody and not built over; ties by cell. Null
    /// when no city field qualifies (the trader takes a communal pad, as before).</summary>
    private Vector3i? CityFieldForTrader(string bodyId, List<PlayerSession> present)
    {
        if (present.Count == 0 || !_cityPads.Any(p => p.Planet == bodyId))
        {
            return null;
        }

        int circ = BodyCircumference(bodyId);
        double reachSq = (double)TraderCityFieldReach * TraderCityFieldReach;
        ServerBasePad? best = null;
        double bestSq = double.MaxValue;
        foreach (var pad in _cityPads.Where(p => p.Planet == bodyId).OrderBy(p => p.Cell.X).ThenBy(p => p.Cell.Y).ThenBy(p => p.Cell.Z))
        {
            var centre = new Vector3f(pad.Cell.X + 0.5f, pad.Cell.Y, pad.Cell.Z + 0.5f);
            double sq = present.Min(s => WorldConstants.WrapDistanceSquared(s.State.Position, centre, circ));
            if (sq > reachSq || sq >= bestSq || BasePadHolderName(bodyId, pad.Cell, string.Empty) is not null || BasePadBuiltOver(pad))
            {
                continue;
            }

            best = pad;
            bestSq = sq;
        }

        return best?.Cell;
    }

    // ---------------- test seams ----------------

    /// <summary>Test seam: one spaceport check for the active world right now.</summary>
    public void TickCityPortVisitsForTest()
    {
        _cityPortClock.Remove(_world.LocationId);
        TickCityPortVisits(0);
    }

    /// <summary>Test seam: the city landing fields a player would receive for a body.</summary>
    public IReadOnlyList<NetLandingPad> CityPadListForTest(PlayerSession receiver, string body) => CityPadsFor(body, receiver).ToList();

    /// <summary>Test seam (#4192): the city field an arriving trader would take on the active world, with these players there.</summary>
    public Vector3i? CityFieldForTraderForTest(params PlayerSession[] present) => CityFieldForTrader(_world.LocationId, present.ToList());

    /// <summary>Test seam: registers a spaceport of the active world as the settlement stamp does — its fields at
    /// <paramref name="cells"/> (the floor block of each), in a city of that name whose box starts at
    /// <paramref name="corner"/> and is <paramref name="size"/> blocks wide. Replaces the world's settlement list.</summary>
    public void RegisterSpaceportForTest(string city, Vector3i corner, int size, params Vector3i[] cells)
    {
        var inst = new SettlementInstance
        {
            Name = city,
            Tier = "city",
            Min = corner,
            Max = new Vector3i(corner.X + size - 1, corner.Y + 16, corner.Z + size - 1),
            GroundY = corner.Y,
        };
        foreach (var c in cells)
        {
            inst.Markers.Add((CityLandingFields.Marker, new Vector3f(c.X + 0.5f, c.Y + 1.5f, c.Z + 0.5f)));
        }

        _settlements.Clear();
        _settlements.Add(inst);
        RegisterSettlementFootprint(inst, LandmarkRules.ProtectionAuto);
        RegisterCityPads();
    }
}
