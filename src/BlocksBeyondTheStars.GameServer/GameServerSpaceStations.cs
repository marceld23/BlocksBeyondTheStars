// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using BlocksBeyondTheStars.WorldGeneration.Sources;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Boardable procedural space stations. Stations appear as neutral contacts in the local space
/// instance; when the player boards one, the server stamps its voxel interior into a reserved
/// world area and moves the player inside. The client still only renders blocks and sends intents.
/// </summary>
public sealed partial class GameServer
{
    private const float StationBoardRange = 70f;
    private const float StationMarkerReach = 4f;

    /// <summary>Planet type of the void world that backs every orbital station (space sky, life support,
    /// no terrain/weather/clouds). See data/planets.json.</summary>
    private const string StationPlanetType = "orbital_station";

    private readonly Dictionary<string, BoardableStation> _stationsById = new();
    private readonly Dictionary<string, string> _boardedStation = new();
    // Where to send a player back when they leave a station: (planet location id, planet type key).
    private readonly Dictionary<string, (string Loc, string Type)> _boardedReturn = new();
    // Players who docked a station while on an EVA: their ship stayed floating at this pose, so undocking
    // returns them to the float (not a re-launch). Keyed by player id → the ship's parked space pose (position +
    // heading) — the SHIP's, not the suit's (#2702).
    private readonly Dictionary<string, SpacePlayerPose> _dockedFromEva = new();
    private readonly HashSet<string> _stationMissionIds = new();

    private sealed class BoardableStation
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string SizeTier { get; init; } = "medium";

        /// <summary>Where the station floats in its space instance (the centre of its hull box). A generated station is
        /// laid out by its real hull size (#1917, <see cref="LayoutStationHulls"/>).</summary>
        public Vector3f SpacePosition { get; set; }

        /// <summary>Where the structure's cell (0,0,0) is stamped in the void world. A kit station replayed with an
        /// exterior margin it was not composed with sits that much further out (#1918), so its modules stay put.</summary>
        public Vector3i Origin { get; set; }

        public bool Stamped { get; set; }
        public StationStructure? Structure { get; set; }

        /// <summary>#1917: the generated station's hull as flown — its visible cells 1:1, sent to pilots like a player
        /// station's build. Null for player stations (their own cell grid is the hull) and before the first sight.</summary>
        public SpaceStructure? Hull { get; set; }

        /// <summary>#1917: half the hull box (flight units = blocks), centred on <see cref="SpacePosition"/>.</summary>
        public Vector3f HullHalf { get; set; }

        /// <summary>#1917: the hangar mouth centre relative to <see cref="SpacePosition"/>, and its outward direction.</summary>
        public Vector3f DockOffset { get; set; }
        public int DockOutX { get; set; }
        public int DockOutZ { get; set; } = -1;
        public List<(string Type, Vector3f Pos)> Markers { get; } = new();
        public Vector3f Spawn { get; set; }

        /// <summary>#1874: the kit composition this station was baked from (null = a template or the procedural
        /// generator). A kit station's crew lives in its cabins (<see cref="SpawnKitStationCrew"/>).</summary>
        public StationComposition? Kit { get; set; }

        /// <summary>World-space box of the stamped build (player stations; #1473 sealed-air reach box).</summary>
        public Vector3i BoundsMin { get; set; }
        public Vector3i BoundsMax { get; set; }

        /// <summary>Player stations (#1481): whether the interior world already holds a stamp from an earlier
        /// session, and the build cell that stamp anchored at <see cref="Origin"/>. Fixed for the life of the
        /// station once set, so interior edits map back onto the cell grid and a later stamp never shifts.</summary>
        public bool Materialised { get; set; }
        public Vector3i StampMin { get; set; }

        /// <summary>Terrain generation 39: the station's template or generator entry says <c>open</c> — its hull is free to
        /// mine and build on (<see cref="IsStationBlock"/> lets it go); false everywhere else.</summary>
        public bool Unguarded { get; set; }
    }

    /// <summary>Station markers for tests/inspection; empty until the station is stamped.</summary>
    public IReadOnlyList<(string Type, Vector3f Pos)> SpaceStationMarkers
        => _stationsById.Values.SelectMany(s => s.Markers).ToList();

    /// <summary>True while the player is walking inside a boarded station.</summary>
    public bool InStation(string playerId) => _boardedStation.ContainsKey(playerId);

    /// <summary>The galaxy body a location id stands for (#1856). A boarded station's world is keyed
    /// <c>station:&lt;id&gt;</c> — a value <c>Galaxy.FindBody</c> never matches, so every lookup that went straight
    /// through it (the Visited stamp, the location names, the star colour, the star map's "you are here") came
    /// back empty on stations. This strips the prefix and resolves the station BODY (<c>sys3-st</c> /
    /// <c>pstation:&lt;owner&gt;:&lt;n&gt;</c>); plain body ids resolve as before. Null for ids the galaxy does
    /// not carry (ship interiors, the synthesised <c>-st-local</c> fallback station).</summary>
    private CelestialBody? ResolveLocationBody(string? locationId)
    {
        if (string.IsNullOrEmpty(locationId))
        {
            return null;
        }

        string bodyId = locationId.StartsWith(StationLocationIdPrefix, System.StringComparison.Ordinal)
            ? locationId.Substring(StationLocationIdPrefix.Length)
            : locationId;
        return _galaxy?.FindBody(bodyId);
    }

    /// <summary>The body whose sky a location shares (#1856): for a player station the body it orbits (its host,
    /// when the galaxy knows it), for anything else the location's own body. Null when unresolved.</summary>
    private CelestialBody? ResolveLocationHostBody(string? locationId)
    {
        var body = ResolveLocationBody(locationId);
        if (body is { Kind: CelestialKind.SpaceStation } && _stationHostBody.TryGetValue(body.Id, out var host)
            && _galaxy?.FindBody(host) is { } hostBody)
        {
            return hostBody;
        }

        return body;
    }

    /// <summary>Stamps the body behind a location id Visited and persists the status — the star map's "charted"
    /// state (#1856: stations and wrecks never got it, so they stayed "Uncharted" after docking). Accepts a body
    /// id or a <c>station:</c> world id; no-op for unknown ids and for bodies already visited.</summary>
    private void MarkBodyVisited(string? locationId)
    {
        if (ResolveLocationBody(locationId) is { } body && body.Status != GenerationStatus.Visited)
        {
            body.Status = GenerationStatus.Visited;
            _repo.SetLocationStatus(body.Id, body.Status.ToString());
        }
    }

    /// <summary>Test seam (#1856): the galaxy body id behind a location id (empty when unresolved).</summary>
    public string ResolveLocationBodyIdForTest(string locationId) => ResolveLocationBody(locationId)?.Id ?? string.Empty;

    /// <summary>Test seam (#1856): the friendly (system, body) names a location id resolves to.</summary>
    public (string System, string Planet) LocationNamesForTest(string locationId) => LocationNamesFor(locationId);

    /// <summary>Name of the station the player is boarded on, or empty when not on one — in the language of
    /// <paramref name="receiver"/> when it is sent to a player.</summary>
    private string CurrentStationName(string playerId, PlayerSession? receiver = null)
        => _boardedStation.TryGetValue(playerId, out var id) && _stationsById.TryGetValue(id, out var st)
            ? receiver is null ? st.Name : StationNameFor(receiver, st)
            : string.Empty;

    /// <summary>Mission ids offered by station boards (test/inspection).</summary>
    public IReadOnlyCollection<string> StationMissionIds => _stationMissionIds;

    /// <summary>Adds station contacts to the given space instance, derived from the galaxy when possible. A
    /// player-built station is a contact only in the orbit it was built in (#1480): the system-wide body list
    /// used to hand every orbit of the system the same station at its instance-local position, so a builder found
    /// "his" station — dockable — inside the rings of the next moon over.</summary>
    private void AddStationContacts(SpaceInstance instance)
    {
        string anchorId = StationHostKey(instance.Id);
        var stations = StationContactsForCurrentSystem(anchorId).ToList();

        // #1917: a generated station is seen as it really is — its layout is decided (and pinned) the moment it first
        // shows up in flight, and its visible hull flies 1:1 like a player station's build.
        foreach (var station in stations)
        {
            if (!_playerStationCells.ContainsKey(station.Id))
            {
                EnsureStationHull(station);
            }
        }

        LayoutStationHulls(stations);
        foreach (var station in stations)
        {
            instance.Entities.Add(new CombatEntity
            {
                Id = station.Id,
                Kind = CombatEntityKind.SpaceStation,
                Name = station.Name,
                Hostile = false,
                Hull = 1f,
                HullMax = 1f,
                Position = station.SpacePosition,
                Scale = StationModelScale(station.SizeTier), // the placeholder model's size, for a client without the hull
            });

            if (station.Hull is { } hull)
            {
                instance.Structures[hull.Id] = hull; // sent to every pilot with the other voxel bodies on entry
            }
        }
    }

    /// <summary>The lowest hull block of a generated station floats at least this high over the flight plane, clear of
    /// every planet sphere down there (a lone giant reaches a radius of about 41).</summary>
    private const float StationHullFloorY = 44f;

    /// <summary>Clear space between the hulls of two generated stations of one orbit.</summary>
    private const float StationHullGap = 30f;

    /// <summary>
    /// Lays the generated stations of an orbit out by their real hull size (#1917): the classic three lanes ahead of the
    /// launch point, each station behind the previous one with <see cref="StationHullGap"/> of clear space, its lowest
    /// block at <see cref="StationHullFloorY"/> or higher. Player stations keep the position they were built at.
    /// </summary>
    private void LayoutStationHulls(List<BoardableStation> stations)
    {
        var flown = stations.Where(s => s.Hull != null).ToList();
        var centres = LayoutHullCentres(flown.Select(s => s.HullHalf).ToList());
        for (int i = 0; i < flown.Count; i++)
        {
            flown[i].SpacePosition = centres[i];
            flown[i].Hull!.Position = centres[i];
        }
    }

    /// <summary>The centres of an orbit's station hulls, in order, from their half sizes (#1917) — see
    /// <see cref="LayoutStationHulls"/>.</summary>
    internal static Vector3f[] LayoutHullCentres(IReadOnlyList<Vector3f> halves)
    {
        var centres = new Vector3f[halves.Count];
        float lastFar = float.NaN;
        for (int i = 0; i < halves.Count; i++)
        {
            var half = halves[i];
            float x = (i % 3 - 1) * 70f;
            float y = System.MathF.Max(40f, StationHullFloorY + half.Y);
            float z = System.MathF.Max(90f + i * 45f, 50f + half.Z);
            if (!float.IsNaN(lastFar))
            {
                z = System.MathF.Max(z, lastFar + StationHullGap + half.Z);
            }

            centres[i] = new Vector3f(x, y, z);
            lastFar = z + half.Z;
        }

        return centres;
    }

    /// <summary>Test seam (#1917): a generated station's flown hull — cell count, centre, half size and the dock point
    /// in front of its hangar mouth with the mouth's outward direction — or null before it was first seen.</summary>
    public (int Cells, Vector3f Centre, Vector3f Half, Vector3f Dock, int OutX, int OutZ)? StationHullForTest(string stationId)
        => _stationsById.TryGetValue(stationId, out var st) && st.Hull is { } hull
            ? (hull.Cells.Count, st.SpacePosition, st.HullHalf, StationDockPoint(stationId, standOff: 0f), st.DockOutX, st.DockOutZ)
            : null;

    /// <summary>Test seam (#1917): where a station's structure cell (0,0,0) is stamped in its void world.</summary>
    public Vector3i StationStampOriginForTest(string stationId)
        => _stationsById.TryGetValue(stationId, out var st) ? st.Origin : default;

    /// <summary>Builds a generated station's structure (pinned at first sight) and its flown hull, once per server run.</summary>
    private void EnsureStationHull(BoardableStation station)
    {
        if (station.Hull != null)
        {
            return;
        }

        var structure = EnsureStationStructure(station);
        var cells = StationHull.VisibleCells(structure, _content);
        if (cells.Count == 0)
        {
            return;
        }

        var hull = new SpaceStructure
        {
            Id = station.Id,
            Kind = "station",
            OwnerId = string.Empty, // a game station: nobody's — EVA building and mining on it are refused
            Name = station.Name,
            Boardable = true,
        };

        int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue;
        foreach (var c in cells)
        {
            hull.Cells[c] = new BlockId(structure.Get(c.X, c.Y, c.Z));
            var (tint, glow) = structure.GetModifier(c.X, c.Y, c.Z);
            if (tint != 0 || glow != 0)
            {
                hull.Mods[c] = (tint, glow);
            }

            int shape = structure.GetShape(c.X, c.Y, c.Z);
            if (shape != 0)
            {
                hull.Shapes[c] = shape;
            }

            minX = System.Math.Min(minX, c.X); minY = System.Math.Min(minY, c.Y); minZ = System.Math.Min(minZ, c.Z);
            maxX = System.Math.Max(maxX, c.X); maxY = System.Math.Max(maxY, c.Y); maxZ = System.Math.Max(maxZ, c.Z);
        }

        hull.Width = maxX - minX + 1;
        hull.Height = maxY - minY + 1;
        hull.Length = maxZ - minZ + 1;

        // The client centres a design on its cells' box — so does everything measured here.
        float cx = (minX + maxX + 1) / 2f, cy = (minY + maxY + 1) / 2f, cz = (minZ + maxZ + 1) / 2f;
        var dock = StationHull.FindDock(structure, _content);
        hull.HasDock = true;
        hull.DockX = dock.X;
        hull.DockY = dock.Y;
        hull.DockZ = dock.Z;
        hull.DockOutX = dock.OutX;
        hull.DockOutZ = dock.OutZ;

        station.Hull = hull;
        station.HullHalf = new Vector3f(hull.Width / 2f, hull.Height / 2f, hull.Length / 2f);
        station.DockOffset = new Vector3f(dock.X - cx, dock.Y - cy, dock.Z - cz);
        station.DockOutX = dock.OutX;
        station.DockOutZ = dock.OutZ;
        hull.Position = station.SpacePosition;
    }

    /// <summary>A pilot's distance to a station in flight (#1917): to the box of its hull — a generated station's flown
    /// hull or a player station's build, centred where the client draws it — else to its centre.</summary>
    private float StationFlightDistance(BoardableStation station, Vector3f pilot)
    {
        Vector3f half;
        if (station.Hull != null)
        {
            half = station.HullHalf;
        }
        else if (_playerStationCells.TryGetValue(station.Id, out var build) && build.Cells.Count > 0)
        {
            // #3614: the cached cell box — a giant wreck holds a few hundred thousand cells, and this runs on every boarding.
            var (min, max) = build.CellBox();
            half = new Vector3f((max.X - min.X + 1) / 2f, (max.Y - min.Y + 1) / 2f, (max.Z - min.Z + 1) / 2f);
        }
        else
        {
            return (float)System.Math.Sqrt(station.SpacePosition.DistanceSquared(pilot));
        }

        float dx = System.MathF.Max(0f, System.MathF.Abs(pilot.X - station.SpacePosition.X) - half.X);
        float dy = System.MathF.Max(0f, System.MathF.Abs(pilot.Y - station.SpacePosition.Y) - half.Y);
        float dz = System.MathF.Max(0f, System.MathF.Abs(pilot.Z - station.SpacePosition.Z) - half.Z);
        return System.MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>#1917: where a ship docks with a station in flight — just outside its hangar mouth — or the station's
    /// centre when it has no flown hull.</summary>
    private Vector3f StationDockPoint(string stationId, float standOff)
    {
        if (!_stationsById.TryGetValue(stationId, out var station))
        {
            return Vector3f.Zero;
        }

        if (station.Hull == null)
        {
            return station.SpacePosition;
        }

        return new Vector3f(
            station.SpacePosition.X + station.DockOffset.X + station.DockOutX * standOff,
            station.SpacePosition.Y + station.DockOffset.Y,
            station.SpacePosition.Z + station.DockOffset.Z + station.DockOutZ * standOff);
    }

    /// <summary>The stations that belong in a space instance. <paramref name="anchorBodyId"/> is the body whose
    /// orbit the instance is (its key without the <c>space:</c> prefix); stations that remember a host body
    /// (player-built ones, the derelict) are listed only when it IS that body. Without an anchor the list is the
    /// whole system's, as the star map wants it.</summary>
    private IEnumerable<BoardableStation> StationContactsForCurrentSystem(string? anchorBodyId = null)
    {
        var current = (anchorBodyId is not null ? _galaxy.FindBody(anchorBodyId) : null) ?? _galaxy.FindBody(_meta.ActiveLocationId);
        string systemId = current?.SystemId ?? _galaxy.Systems.FirstOrDefault()?.Id ?? "sys0";
        string? hostFilter = anchorBodyId is null ? null : (current?.Id ?? anchorBodyId);
        var bodies = _galaxy.Systems.FirstOrDefault(s => s.Id == systemId)?.Bodies
            .Where(b => b.Kind == CelestialKind.SpaceStation)
            .Where(b => hostFilter is null || !_stationHostBody.TryGetValue(b.Id, out var host) || host == hostFilter) // #1480
            .ToList() ?? new List<CelestialBody>();
        bodies.RemoveAll(b => GiantWreckMissing(b.Id)); // #3614: a giant wreck that has to stay away is no contact (it is built here otherwise)

        // The synthesised fallback station used to appear in EVERY station-less system, which defeated the
        // generator's per-system station gate entirely. With system variance (#547) it survives only in the
        // home system ("sys0" — where the start planet lands, see BuildGalaxy): a fresh save always has one
        // reachable station for missions/trade, while Desolate or Pirate Haven systems out there genuinely
        // have none. Pre-variance saves keep the old always-a-station behaviour.
        bool fallbackHere = !_meta.Description.SystemVariance || systemId == "sys0";
        // #2632: a derelict is no station to trade at — a system holding only derelicts still gets its fallback.
        if (bodies.All(b => IsDerelictId(b.Id)) && fallbackHere && _meta.Description.SpaceStations != Frequency.Off)
        {
            bodies.Add(new CelestialBody
            {
                Id = systemId + "-st-local",
                Name = "Orbital Station",
                Kind = CelestialKind.SpaceStation,
                SystemId = systemId,
            });
        }

        int i = 0;
        foreach (var body in bodies)
        {
            // A derelict is registered at start (RegisterDerelicts) and keeps its own spot — it takes no lane index.
            yield return GetOrCreateStation(body.Id, body.Name, IsGeneratedDerelictId(body.Id) ? 0 : i++);
        }
    }

    /// <summary>The stations of the current system a player can trade at, dock with for the lesson and count as "a
    /// station in the system" (#2632): <see cref="StationContactsForCurrentSystem"/> without the derelicts.</summary>
    private IEnumerable<BoardableStation> TradingStationsForCurrentSystem(string? anchorBodyId = null)
        => StationContactsForCurrentSystem(anchorBodyId).Where(s => !IsDerelictId(s.Id));

    private BoardableStation GetOrCreateStation(string id, string name, int index)
    {
        if (_stationsById.TryGetValue(id, out var existing))
        {
            return existing;
        }

        if (IsGeneratedDerelictId(id) && EnsureDerelict(id) is { } derelict)
        {
            return derelict; // #2632: a derelict is built on first need, never as a procedural NPC station
        }

        long sSeed = _meta.Seed ^ WorldGenerator.StableHash("station:" + id);
        string tier = StationTier(sSeed);
        var station = new BoardableStation
        {
            Id = id,
            Name = string.IsNullOrWhiteSpace(name) ? "Orbital Station" : name,
            SizeTier = tier,
            // Above the orbital plane but back in VIEW: bodies sit at y=0 with radii ≤ ~31, so y=40
            // still clears every possible body sphere wherever the client's layout puts them — while
            // a pilot cruising the plane sees the station ~25° up ahead instead of straight overhead
            // (at the old y=55/z=80+ they were invisible from the cockpit yet still dock-promptable).
            SpacePosition = new Vector3f((index % 3 - 1) * 70f, 40f, 90f + index * 45f),
            // The station lives in its own void world now, so a clean grounded origin is fine (the void
            // gives it the free-floating-in-space look; no planet terrain anywhere near).
            Origin = new Vector3i(8, 64, 8),
        };
        _stationsById[id] = station;
        return station;
    }

    /// <summary>Visual scale of the client's space model per size tier (the interior already scales;
    /// from the cockpit a colossal station should dwarf a small one too).</summary>
    private static float StationModelScale(string tier) => tier switch
    {
        "small" => 1f,
        "medium" => 1.25f,
        "large" => 1.55f,
        "huge" => 1.9f,
        "colossal" => 2.3f,
        _ => 1f,
    };

    private static string StationTier(long seed)
    {
        int roll = (int)(System.Math.Abs(seed) % 100);
        return roll switch
        {
            < 38 => "small",
            < 68 => "medium",
            < 85 => "large",
            < 95 => "huge",
            _ => "colossal", // the rare mega-station: double halls, 4 floors, big crew
        };
    }

    /// <summary>True if a player may board a station. NPC/procedural stations (no owner) are open to everyone; a
    /// player-built station is private (Q4) — only its owner, their allies, or an admin may board it.</summary>
    private bool CanBoardStation(PlayerSession session, string stationId)
    {
        string owner = StationOwnerName(stationId); // empty for NPC/procedural stations
        return string.IsNullOrEmpty(owner)
               || session.State.IsAdmin
               || owner == session.State.PlayerId
               || AreAllied(owner, session.State.PlayerId);
    }

    /// <summary>Boards a station from the player's current space instance, after range validation.</summary>
    public void BoardStation(string playerId, string stationId)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null)
        {
            return;
        }

        if (!_playerInstance.TryGetValue(playerId, out var instanceId) ||
            !_spaceInstances.TryGetValue(instanceId, out var instance))
        {
            Reject(session, "station", "@srv.station.not_in_space");
            return;
        }

        var contact = instance.Entities.FirstOrDefault(e => e.Id == stationId && e.Kind == CombatEntityKind.SpaceStation);
        if (contact is null || !_stationsById.TryGetValue(stationId, out var station))
        {
            Reject(session, "station", "@srv.station.no_contact");
            return;
        }

        // #1917: measured to the station's hull box — a colossal hull can be docked from any side, not just near its middle.
        if (StationFlightDistance(station, PilotPositionIn(instance, playerId)) > StationBoardRange)
        {
            Reject(session, "station", "@srv.station.closer"); // #994: measured from THIS pilot's ship
            return;
        }

        if (!CanBoardStation(session, stationId))
        {
            Reject(session, "station", "@srv.station.private");
            return;
        }

        // Remember the planet to return to, then leave the space instance.
        _boardedReturn[playerId] = (session.CurrentLocationId, _world.PlanetKey);

        // Docking on an EVA: the ship stays floating where it is — remember its spot so undocking returns you
        // to the float next to it, rather than re-launching. #2607: floating beside one of the station's doors, E boards
        // through that door — the server decides from the suit's position, so the board intent stays as it was.
        Vector3i? throughDoor = null;
        Vector3i? throughBreach = null;
        if (session.State.InEva)
        {
            // #994: THIS pilot's ship. #2702: its own pose — on an EVA the pilot's pose is the suit's (beside the station's
            // door), and an undock that resumed the ship there parked it against the hull, where E boarded the station again.
            _dockedFromEva[playerId] = instance.ShipPoses.TryGetValue(playerId, out var shipPose)
                ? shipPose
                : new SpacePlayerPose(PilotPositionIn(instance, playerId), 0f, false);
            if (_playerStationCells.TryGetValue(stationId, out var build))
            {
                throughDoor = StationDoorNearSuit(instance, playerId, build);
                if (IsGeneratedDerelictId(stationId) && DerelictBreachNearSuit(instance, playerId, build, throughDoor) is { } breach)
                {
                    throughBreach = breach; // #2636: in through the hole it floats at — nearer than any door
                    throughDoor = null;
                }
            }
        }

        // #2723: a host on a spacewalk boards a station or a derelict — they leave their floating ship (and the flight), so
        // a docked friend visiting it goes home first, like on any other way out of the flight (LeaveSpace).
        SendShipGuestHome(session, "@srv.visit.host_left");
        instance.Players.Remove(playerId);
        _playerInstance.Remove(playerId);

        EnterBoardedStation(session, station, throughDoor: throughDoor, throughBreach: throughBreach);
    }

    /// <summary>The world-transition half of boarding (shared by in-space docking and the travel-screen "board a
    /// visited station" path): switches the player into the station's own free-floating void world, stamps its
    /// interior, spawns the crew, marks it visited and tells the client to reload. The caller has already arranged
    /// the return location (<see cref="_boardedReturn"/>) and torn down any prior presence (space instance / station).
    /// <paramref name="at"/> wakes the player at that spot instead of the arrivals point (a rejoin, #1925).
    /// <paramref name="throughDoor"/> (#2607, a player station's door record the suit floated beside) puts the player on
    /// that door's sealed inside — judged after the stamp, with the doors hung — or, when it has none, at the arrival
    /// next to the core (#2606). <paramref name="throughBreach"/> (#2636, a generated derelict's deck cell behind the
    /// opening the suit floated at) puts the player on that deck — else at the usual arrival.</summary>
    private void EnterBoardedStation(PlayerSession session, BoardableStation station, Vector3f? at = null, Vector3i? throughDoor = null,
        Vector3i? throughBreach = null)
    {
        string playerId = session.State.PlayerId;
        EndGuardianTruceFlight(playerId); // #4436: docking ends the flight — the next one starts with the Guardian truce back

        // Boarding is a world transition into the station's own free-floating void world (space all around,
        // life support, no weather) — the same robust WorldReset path planet travel uses, so the player no
        // longer falls through to the planet.
        string stationLoc = "station:" + station.Id;
        ClearStationZeroG(session); // #1842: every boarding starts walking
        LoadWorld(StationPlanetType, stationLoc); // loads/creates the void world + sets the Active cursor
        SetCurrent(session);
        if (_playerStationCells.TryGetValue(station.Id, out var playerCells))
        {
            StampPlayerStation(station, playerCells); // item 20 S4: the player's own build is the interior
            SpawnDerelictLoot(station); // #1129: "The Long Quiet" holds salvage on first boarding
        }
        else
        {
            StampStation(station);                 // procedural station: stamps the structure once; computes Spawn
        }
        RegisterStationDoors(station.Markers);     // sliding doors fill the station's module doorways
        if (_npcs.Count == 0 && !IsDerelictId(station.Id)) // #2632: nobody lives on a derelict — no crew, no visiting trader
        {
            SpawnStationNpcs(station);             // (re)populate the crew when the station world is fresh
        }

        if (at is null && throughDoor is { } door && playerCells is not null)
        {
            at = StationDoorArrival(station, playerCells, door); // #2607: in through the door it floated at
        }

        if (at is null && throughBreach is { } breach)
        {
            at = DerelictBreachArrival(station, breach); // #2636: in through the hole it floated at
        }

        _boardedStation[playerId] = station.Id;
        if (IsPlayerStationId(station.Id) && StationHasUnstaffedPost(station))
        {
            Send(session, new ServerMessage { Text = "@srv.station.staff_needs_air" }); // #1487: the post stands in the vacuum
        }

        session.CurrentLocationId = stationLoc;
        session.State.Position = at ?? station.Spawn;
        session.State.AboardShip = false;
        session.State.InEva = false; // docking ends any spacewalk — the station has life support
        session.Streaming.SentChunks.Clear();
        session.AwaitingSpawnAdopt = true; // #1833: like every other server teleport — the client's stale stream must not drag them back (#865)
        MarkArrivedOnBody(session, station.Id); // boarding marks the station visited → a travel-screen target
        MarkBodyVisited(station.Id); // #1856: …and charted for everyone — the galaxy status, not just this player's list

        Send(session, new SpaceClosed { Reason = "@srv.station.docked", ShipDisabled = false });
        // #1856: the station's own system, so the client labels "System · Station" and keys the sun colour right.
        Send(session, new WorldReset { PlanetType = StationPlanetType, PlanetName = StationNameFor(session, station), SystemName = LocationNamesFor(stationLoc).System, Hyperjump = false, LocationId = session.CurrentLocationId });
        SendPlayerState(session);
        SendEnvironment(session);
        SendInventory(session);
        SendNpcs(session); // the station's crew (vendor / quartermaster / dockhands)
        SendLandmarks(session); // #3519: the station's sound emitters — and it clears the emitters of the world the player left
        QueueWorldPosters(session); // #4141: a boarded station is a world — its walls take posters
        // The station's doors — to everyone aboard (#2607): the registry was rebuilt above with fresh ids (and the doors
        // hung since), so a player already inside would otherwise keep stale door ids.
        BroadcastDoors();
        SendShipStations(session); // #2606: no ship here — an empty list clears the ship's decor and prompts on the client
        Send(session, new StationBoarded
        {
            StationId = station.Id,
            Name = StationNameFor(session, station),
            X = session.State.Position.X,
            Y = session.State.Position.Y,
            Z = session.State.Position.Z,
        });
        SendStarMap(session); // refresh markers/owner/visited now that this station counts as visited
        SyncAppearance(session); // faces + body paintings both ways on the station world (#982)
        OnDerelictBoarded(session, station); // #2632: VEGA's word on the first boarding (+ the crate/spawner hooks)
        RaiseGameEvent(session, GameEventKeys.StationBoarded, station.Id); // #2465 (a rejoin onto a station raises nothing)
        _log.Info($"Player '{session.State.Name}' boarded station '{station.Name}' (own world '{stationLoc}').");
        CheckpointSave($"docked at {station.Name}"); // auto-save when docking a station
    }

    /// <summary>Travel-screen path: board a station picked from the Map menu (Q1 decision: "board directly"). Gated
    /// like planet quick-travel — only stations you've already visited are reachable unless Instant Travel is on.
    /// Loads the station interior straight away; leaving it later undocks into that system's space flight.</summary>
    private void TravelToStation(PlayerSession session, string stationId, bool quickTravel)
    {
        string playerId = session.State.PlayerId;
        var body = _galaxy?.FindBody(stationId);
        if (body is null || body.Kind != CelestialKind.SpaceStation)
        {
            Reject(session, "travel", "@srv.station.none");
            return;
        }

        if (quickTravel && !Rules.InstantTravel && !session.State.LandedBodies.Contains(stationId) && session.CurrentLocationId != stationId)
        {
            Reject(session, "travel", "@srv.station.not_visited");
            return;
        }

        if (session.CurrentLocationId == stationId)
        {
            Reject(session, "travel", "@srv.travel.already_there");
            return;
        }

        if (!CanBoardStation(session, stationId))
        {
            Reject(session, "travel", "@srv.station.private");
            return;
        }

        if (GiantWreckMissing(stationId))
        {
            Reject(session, "travel", "@srv.station.none"); // #3614: a giant wreck that has to stay away this run
            return;
        }

        // Ensure the station is registered (player stations load at start; an NPC station registers on demand).
        if (!_stationsById.TryGetValue(stationId, out var station))
        {
            station = GetOrCreateStation(body.Id, body.Name, 0);
        }

        // Tear down any current presence: a flight, a space instance, or another boarded station.
        EndAtmosphereFlight(session, FlightEnd.WorldChange); // #4790
        if (_playerInstance.TryGetValue(playerId, out var iid) && _spaceInstances.TryGetValue(iid, out var inst))
        {
            inst.Players.Remove(playerId);
            _playerInstance.Remove(playerId);
        }

        _boardedStation.Remove(playerId);
        _dockedFromEva.Remove(playerId);

        // Leaving the station later undocks into space flight around a real body in its system, so set that up.
        SetStationReturn(session, StationReturnLocation(stationId, body));

        EnterBoardedStation(session, station);
    }

    /// <summary>Remembers the body leaving this station leads to. When that is another one than the player was at, they have yet to land
    /// on it (#4790).</summary>
    private void SetStationReturn(PlayerSession session, (string Loc, string Type) back)
    {
        session.Flight.BodyNotBooked |= back.Loc != BodyUnder(session);
        _boardedReturn[session.State.PlayerId] = back;
    }

    /// <summary>Where leaving a menu-boarded station drops the player: the body the station or wreck belongs to if known, else the
    /// first landable body in the station's system (so the undock re-launch enters that system's space flight).</summary>
    private (string Loc, string Type) StationReturnLocation(string stationId, CelestialBody stationBody)
    {
        string hostId = _stationHostBody.TryGetValue(stationId, out var host) ? host : stationBody.ParentId; // #4731: the planet its windows show
        if (!string.IsNullOrEmpty(hostId) && _galaxy?.FindBody(hostId) is { } hb && !string.IsNullOrEmpty(hb.PlanetType))
        {
            return (hb.Id, hb.PlanetType!);
        }

        var sys = _galaxy?.Systems.FirstOrDefault(s => s.Id == stationBody.SystemId);
        var land = sys?.Bodies.FirstOrDefault(b => !string.IsNullOrEmpty(b.PlanetType));
        return land is not null ? (land.Id, land.PlanetType!) : (_meta.ActiveLocationId, _meta.DefaultPlanetType);
    }

    /// <summary>The station a saved location (<c>station:&lt;id&gt;</c>) names, if it is still a station of this galaxy
    /// (NPC stations and player-built ones alike) — null for every other location (#1925).</summary>
    private CelestialBody? SavedStationBody(string? locationId)
        => !string.IsNullOrEmpty(locationId) && locationId.StartsWith(StationLocationIdPrefix, System.StringComparison.Ordinal)
           && _galaxy?.FindBody(locationId.Substring(StationLocationIdPrefix.Length)) is { Kind: CelestialKind.SpaceStation } body
            ? body
            : null;

    /// <summary>#1925 ("I quit on a space station and came back on the planet"): a player whose save stands aboard a
    /// station is boarded again once the join is through — through the same transition docking uses, at the saved spot
    /// when it is still standing room, else at the arrivals point. The join itself placed them (and their ship) on the
    /// planet the station undocks to (<see cref="RestoreJoinBody"/>), so a station that is gone or no longer open to
    /// them simply leaves them there, like before.</summary>
    private void RestoreStationOnJoin(PlayerSession session, string savedLocation, Vector3f savedPosition)
    {
        if (SavedStationBody(savedLocation) is not { } body || !CanBoardStation(session, body.Id) || GiantWreckMissing(body.Id)) // #3614
        {
            return;
        }

        string playerId = session.State.PlayerId;
        if (!_stationsById.TryGetValue(body.Id, out var station))
        {
            station = GetOrCreateStation(body.Id, body.Name, 0);
        }

        LeaveSpace(playerId);
        _boardedStation.Remove(playerId);
        _dockedFromEva.Remove(playerId);
        _boardedReturn[playerId] = StationReturnLocation(body.Id, body);
        EnterBoardedStation(session, station);
        if (StandingRoomAt(savedPosition))
        {
            // The spot rides the RespawnNotice channel (Died=false), like every server-side relocation — a plain
            // PlayerStateUpdate position is ignored by the client (#414 N17).
            session.State.Position = savedPosition;
            Send(session, new RespawnNotice
            {
                X = savedPosition.X,
                Y = savedPosition.Y,
                Z = savedPosition.Z,
                Reason = "@srv.station.rejoined:" + StationNameFor(session, station),
            });
            SendPlayerState(session);
        }

        _log.Info($"Player '{session.State.Name}' rejoined aboard station '{station.Name}'.");
    }

    /// <summary>Feet and head in air above a solid block within reach below, on the active world (#1925).</summary>
    private bool StandingRoomAt(Vector3f pos)
    {
        var feet = pos.ToBlock();
        if (!WithinBuildHeight(feet.Y) || !WithinBuildHeight(feet.Y + 1)
            || !_world.GetBlock(feet).IsAir || !_world.GetBlock(new Vector3i(feet.X, feet.Y + 1, feet.Z)).IsAir)
        {
            return false;
        }

        for (int dy = 1; dy <= 3; dy++)
        {
            var below = new Vector3i(feet.X, feet.Y - dy, feet.Z);
            if (WithinBuildHeight(below.Y) && !_world.GetBlock(below).IsAir)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The disconnect half of #1925: forgets the boarding without <see cref="LeaveStation"/>'s undock — the
    /// player's save keeps the station location and spot, and the leaver is not relaunched into a space instance.</summary>
    private void ForgetStationBoarding(PlayerSession session)
    {
        string playerId = session.State.PlayerId;
        if (!_boardedStation.Remove(playerId))
        {
            return;
        }

        ClearStationZeroG(session);
        _boardedReturn.Remove(playerId);
        _dockedFromEva.Remove(playerId);
    }

    /// <summary>Leaves a boarded station and undocks straight back into <b>space flight</b> around the
    /// planet the station orbits — you return to your ship's view, not to the planet surface. The planet
    /// world is restored underneath (so a later landing drops you there), then the player relaunches into
    /// the system's space instance near where they docked.</summary>
    public void LeaveStation(string playerId) => LeaveStation(playerId, spacewalkFrom: null);

    /// <param name="spacewalkFrom">#2636: set when a derelict's boarder fell out through its hull — the suit's pose in the
    /// flight frame. The caller has put the ship's float spot into <see cref="_dockedFromEva"/>; the flight opens on an EVA
    /// with the suit there (the flight view is told the spot), and the undock's own line and lesson event stay out of it —
    /// this was no undock.</param>
    private void LeaveStation(string playerId, SpacePlayerPose? spacewalkFrom)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null || !_boardedStation.Remove(playerId, out var leftStationId))
        {
            return;
        }

        ClearStationZeroG(session); // #1842: zero-g construction mode is per boarding (also the disconnect path)

        string stationLoc = session.CurrentLocationId; // the station world being left
        var (returnLoc, returnType) = _boardedReturn.TryGetValue(playerId, out var r)
            ? r
            : (_meta.ActiveLocationId, _meta.DefaultPlanetType);
        _boardedReturn.Remove(playerId);

        // Restore the planet world the station orbits (the proven arrival path) and place the player at
        // their ship, so that if they later land from space they touch down here.
        LoadWorld(returnType, returnLoc);
        SetCurrent(session);
        if (_config.PlaceStarterShip)
        {
            PlaceLandedShip();
        }

        session.CurrentLocationId = returnLoc;
        MarkArrivedOnBody(session, returnLoc); // back on this body → a quick-travel target
        session.State.Position = _shipPlaced ? _healTank : session.State.RespawnPoint;
        session.State.AboardShip = true;
        session.Streaming.SentChunks.Clear();

        SendReturnWorldSnapshot(session, returnType);

        // Drop the now-empty station world from memory (its structure is persisted, NPCs re-spawn next visit).
        if (!OccupiedLocations().Contains(stationLoc))
        {
            _worlds.Unload(stationLoc);
        }

        // Undock into space flight. If you docked while on an EVA, your ship stayed floating where it was —
        // return you to the float next to it (no take-off); otherwise relaunch the ship as before. #2118: the
        // flight view is told where that float is, so it doesn't draw the ship back at the launch point.
        bool fromEva = _dockedFromEva.Remove(playerId, out var floatShip);
        EnterSpace(playerId, skipLaunch: fromEva, resume: fromEva ? floatShip with { Eva = false } : null,
            evaStart: fromEva ? spacewalkFrom : null);
        if (fromEva && _playerInstance.TryGetValue(playerId, out var iid) && _spaceInstances.TryGetValue(iid, out var inst))
        {
            inst.ShipPosition = floatShip.Pos;
            inst.ShipLastPosition = floatShip.Pos;
            session.State.InEva = true; // back outside the ship, floating where you left it
            SendPlayerState(session);
        }

        if (spacewalkFrom is not null)
        {
            return; // #2636: fell out, not undocked — the caller says VEGA's line
        }

        Send(session, new ServerMessage { Text = fromEva ? "@srv.station.back_outside" : UndockedText(session, returnLoc) });
        RaiseGameEvent(session, GameEventKeys.StationLeft, leftStationId); // #2479: the stations course's undock lesson
    }

    /// <summary>Tells the client that the body under the flight view is current again — the world the player just
    /// left (a station, the ship interior) is gone. A <see cref="WorldReset"/> re-arms the client's world-stream
    /// filter (#1534) and drops its per-world lists, so everything the body carries goes out again right behind it.
    /// Without it a later landing on this body streamed chunks the client discarded as "the world we just left"
    /// (#2117). Shared by undocking from a station and taking the helm again from the ship interior.</summary>
    private void SendReturnWorldSnapshot(PlayerSession session, string planetType)
    {
        var (systemName, planetName) = ActiveLocationNames();
        Send(session, new WorldReset { PlanetType = planetType, PlanetName = planetName, SystemName = systemName, Hyperjump = false, LocationId = session.CurrentLocationId });
        SendPlayerState(session);
        SendLandedShips(session); // the return world's parked ship objects
        SendShipPlacement(session);
        SendShipStations(session);
        SendPlanetPois(session);
        SendEnvironment(session);
        SendCreatures(session);
        SendContainers(session);
        SendNpcs(session);
        SendInventory(session);
        SendDoors(session); // the client drops all doors on WorldReset (#1429) — restock the return world's
        SendWorldScopedLists(session); // …and the teleporter pads etc. — Lyxette's "keine Auswahl E mehr" (#1560)
    }

    /// <summary>The void-world cell a station's structure cell (0,0,0) is stamped at (before any exterior shift).</summary>
    private static readonly Vector3i StationStampOrigin = new(8, 64, 8);

    /// <summary>
    /// Decides a generated station's layout, pins it and bakes its structure — once per server run. Runs the first time the
    /// station shows up in flight (#1917) or, at the latest, when it is boarded; the result is the same either way, because
    /// "fresh" asks the repository whether the station's void world holds anything instead of the loaded world.
    /// </summary>
    private StationStructure EnsureStationStructure(BoardableStation station)
    {
        if (station.Structure is { } built)
        {
            return built;
        }

        long sSeed = _meta.Seed ^ WorldGenerator.StableHash("station:" + station.Id);

        // Chance to stamp a hand-designed template from the pool (when one fits this tier + the world's
        // enabled packs) instead of generating. The roll uses its own RNG so it never disturbs the
        // procedural generator's determinism. Off use / empty sub-pool ⇒ always procedural.
        // #1115: the picked template is PINNED per station on first stamp — the interior blocks persist,
        // so a later, bigger pool must never re-pick a different layout under them. Stations pinned
        // before the feature (map entry absent, void world no longer virgin) replay the LEGACY pool,
        // which reproduces the pre-#1115 selection draw-for-draw.
        // #1874: modular stations are the standard — a FRESH station draws from one joint random table of the
        // complete templates and the kits of its tier (by weight; Off = the procedural generator as before) and pins
        // "kit:<key>" plus the composition. A pinned kit station replays its composition, never the kit. Pinned
        // templates and legacy replays keep the old path draw for draw.
        StationStructure structure;
        var roll = new System.Random(unchecked((int)(sSeed ^ (sSeed >> 32))));
        var packs = _meta.Description.EnabledStructurePacks;
        StructureTemplate? template = null;
        StationStructure? kitStructure = null;
        StationComposition? composition = null;
        bool pinned = _meta.StationTemplates.TryGetValue(station.Id, out var pinnedKey);
        bool pinnedKit = pinned && pinnedKey!.StartsWith("kit:", System.StringComparison.Ordinal);
        bool pinnedSource = pinned && SourceTemplates.IsRecord(pinnedKey); // #3518: a generator entry
        StationStructure? sourceStructure = null;
        StructureTemplate? pickedEntry = null;
        bool fresh = !pinned && !_repo.HasAnyBlockEdits(StationLocationIdPrefix + station.Id);
        double useP = _meta.Description.StationTemplateUse.Probability();
        bool legacyHit = roll.NextDouble() < useP; // consumed for every station: the legacy stream contract (#1115)
        if (pinnedKit)
        {
            if (_meta.StationKits.TryGetValue(station.Id, out var rec))
            {
                if (rec.Exterior is null)
                {
                    // #1918: a kit station composed before exterior detail existed gets its kit's detail now, pinned once.
                    var kitNow = _content.KitByKey(rec.Kit);
                    rec.Exterior = new StationKitExteriorRecord
                    {
                        SolarWings = kitNow?.SolarWings ?? 0,
                        Antennas = kitNow?.Antennas ?? 0,
                        Domes = kitNow?.Domes ?? 0,
                    };
                    _repo.SaveMetadata(_meta);
                }

                composition = FromRecord(rec);
                kitStructure = StationKitComposer.Replay(composition, key => _content.TemplateByKey(StructureKit.KindStation, key), _content, station.SizeTier, out var failure,
                    _meta.Description.TerrainGeneration); // #4341: the save's generation furnishes it every session alike
                if (kitStructure is null)
                {
                    _log.Warn($"Station '{station.Name}': pinned kit composition cannot be replayed ({failure}) — falling back to the procedural interior.");
                    composition = null;
                }
            }
            else
            {
                _log.Warn($"Station '{station.Name}' is pinned to a kit but has no composition record — falling back to the procedural interior.");
            }
        }
        else if (pinnedSource)
        {
            // #3518: a generator entry replays itself, never the legacy pick. One that is gone or no longer builds falls back
            // to the procedural interior, like a kit that no longer replays (a station is stamped every session).
            sourceStructure = BuildStationSource(station, SourceTemplates.KeyOfRecord(pinnedKey!), sSeed);
        }
        else if (fresh)
        {
            if (useP > 0)
            {
                // #1888: the option is the share of complete templates — the legacy roll above IS that coin (a
                // Bernoulli draw at the option's probability), then a weighted pick among the templates or the kits.
                // #3518: generation 38 appends the tier's generator entries after the kits (none: the same draw as before).
                var templates = _content.CompleteTemplatesFor(StructureKit.KindStation, station.SizeTier, packs, null);
                // The world's generation bounds the kits (as for settlements, #3583): a station an older world composes for
                // the first time never draws a kit made for a newer one.
                string purpose = NewStationPurpose(station.Id, sSeed); // the lively places ("" before generation 46)
                var kits = KitsOfPurpose(_content.KitsFor(StructureKit.KindStation, station.SizeTier, packs, null, _meta.Description.TerrainGeneration), purpose);
                var (pickedTemplate, kit, pickedSource) = PickTemplateKitOrSource(templates, kits, StationSourcesFor(station.SizeTier), legacyHit, roll);
                template = pickedTemplate;
                sourceStructure = pickedSource is null ? null : BuildStationSource(station, pickedSource.Key, sSeed);
                pickedEntry = sourceStructure is null ? null : pickedSource; // one that cannot be built: procedural, recorded so

                if (kit != null)
                {
                    kitStructure = StationKitComposer.Compose(kit, key => _content.TemplateByKey(StructureKit.KindStation, key), sSeed, _content, out composition, out var failure,
                        purpose, purpose.Length > 0 ? StationPurposes.ColourFor(sSeed) : 0, _meta.Description.TerrainGeneration);
                    if (kitStructure is null && purpose.Length > 0)
                    {
                        // The lively places: the purpose's own kit did not fit from this seed — the station keeps its purpose
                        // and is built from the tier's kit without one.
                        _log.Warn($"Station '{station.Name}': kit '{kit.Key}' could not be assembled ({failure}) — the tier's kit without a purpose instead.");
                        kitStructure = ComposeWithoutPurposeRooms(station, sSeed, purpose, out composition);
                    }

                    if (kitStructure is null)
                    {
                        _log.Warn($"Station '{station.Name}': kit '{kit.Key}' could not be assembled ({failure}) — procedural interior instead.");
                        composition = null;
                    }
                }
            }
        }
        else if (legacyHit)
        {
            template = _content.PickStationTemplate(station.SizeTier, packs, roll, legacyOnly: !pinned);
            if (pinned)
            {
                // The roll's draw is consumed above (stream contract); the pinned layout wins ("" = procedural).
                template = string.IsNullOrEmpty(pinnedKey) ? null : _content.StationTemplateByKey(pinnedKey!) ?? template;
            }
        }
        else if (pinned && !string.IsNullOrEmpty(pinnedKey) && TemplatePipelineWorld)
        {
            // A fresh pick takes a template even when the coin said no if the tier has templates but no kits (PickTemplateOrKit)
            // and pins it; its replay depended on the coin again and fell back to the procedural interior. From generation 38
            // the pinned template wins here too (older worlds keep the old replay exactly: their stations stamp it every session).
            template = _content.StationTemplateByKey(pinnedKey!);
        }

        if (!pinned)
        {
            if (composition != null)
            {
                _meta.StationTemplates[station.Id] = "kit:" + composition.KitKey;
                _meta.StationKits[station.Id] = ToRecord(composition);
            }
            else
            {
                _meta.StationTemplates[station.Id] = pickedEntry != null ? SourceTemplates.RecordOf(pickedEntry) : template?.Key ?? string.Empty;
            }

            _repo.SaveMetadata(_meta);
        }

        // #3519: from generation 38 a station template's material tokens become the station's hull blocks and its markers
        // carry their settings (chests, sounds, dens).
        structure = kitStructure
            ?? sourceStructure
            ?? (template != null
                ? StationGenerator.FromTemplate(template, _content, TemplatePipelineWorld ? ModuleMaterials.ForStation(_content) : null,
                    markerSettings: TemplatePipelineWorld, terrainGeneration: _meta.Description.TerrainGeneration)
                : StationGenerator.Generate(station.SizeTier, sSeed, _content, _meta.Description.TerrainGeneration));

        station.Structure = structure;
        station.Kit = kitStructure != null ? composition : null;
        station.Unguarded = kitStructure is null && ProtectionOnThisWorld(sourceStructure != null ? StationEntryOf(station) : template)
            == LandmarkRules.ProtectionOpen; // generation 39: the template's (or entry's) protection
        station.Origin = StationStampOrigin - structure.ModuleShift; // #1918: an old kit station's modules stay put
        return structure;
    }

    private void StampStation(BoardableStation station)
    {
        if (station.Stamped)
        {
            return;
        }

        var structure = EnsureStationStructure(station);

        // Stamp the whole station in one transaction (hundreds of voxels, otherwise one WAL commit each).
        ushort GetStructureCell(Vector3i p) =>
            (p.X >= 0 && p.Y >= 0 && p.Z >= 0 && p.X < structure.Width && p.Y < structure.Height && p.Z < structure.Length)
                ? structure.Get(p.X, p.Y, p.Z) : (ushort)0;
        _repo.RunInTransaction(() =>
        {
            for (int x = 0; x < structure.Width; x++)
                for (int y = 0; y < structure.Height; y++)
                    for (int z = 0; z < structure.Length; z++)
                    {
                        ushort b = structure.Get(x, y, z);
                        if (b == 0)
                        {
                            continue;
                        }

                        // Cheap insurance over the generator's own guarantee: never stamp a plant that opens onto
                        // the void (see-through / walk-through into space) — also covers hand-authored templates.
                        if (IsFlora(b) && FloraCellOpensToVoid(GetStructureCell, new Vector3i(x, y, z), IsHangingGrowth(b)))
                        {
                            continue;
                        }

                        var (tint, glow) = structure.GetModifier(x, y, z);
                        _world.SetBlock(new Vector3i(station.Origin.X + x, station.Origin.Y + y, station.Origin.Z + z),
                            new BlockId(b), tint, glow, structure.GetShape(x, y, z));
                    }
        });

        // #1901: the stamp above skips air, so furniture an older kit composer put where the current bake leaves air — a
        // chair in a cabin doorway — would stay in the persisted world forever. A replayed kit station clears it ONCE.
        if (station.Kit != null && _meta.StationKits.TryGetValue(station.Id, out var kitRecord)
            && kitRecord.Revision < StationKitRecord.CurrentRevision)
        {
            int cleared = ClearStaleKitFurniture(station, structure);
            kitRecord.Revision = StationKitRecord.CurrentRevision;
            _repo.SaveMetadata(_meta);
            _log.Info($"Station '{station.Name}': furnishing brought up to revision {StationKitRecord.CurrentRevision} ({cleared} stale piece(s) removed).");
        }

        station.Markers.Clear();
        var markerLife = TemplatePipelineWorld ? ResetMarkerLife(StationMarkerOwner) : null; // #3519: chests, sounds, dens
        foreach (var m in structure.Markers)
        {
            var pos = new Vector3f(station.Origin.X + m.LocalPos.X + 0.5f,
                station.Origin.Y + m.LocalPos.Y + 0.5f,
                station.Origin.Z + m.LocalPos.Z + 0.5f);
            station.Markers.Add((m.Type, pos));
            if (m.Type == TemplateDevices.Marker)
            {
                // #2260: a pre-built circuit (the airlock, the alarm) — the station world's net has loaded already
                RegisterWorldCircuitCell(new Vector3i(station.Origin.X + m.LocalPos.X, station.Origin.Y + m.LocalPos.Y, station.Origin.Z + m.LocalPos.Z), m.Data);
            }

            if (markerLife is not null)
            {
                _ = ApplyStructureMarker(markerLife, m.Type, m.Data,
                    new Vector3i(station.Origin.X + m.LocalPos.X, station.Origin.Y + m.LocalPos.Y, station.Origin.Z + m.LocalPos.Z));
            }
        }

        // Arrive in the enclosed central hub (solid floor, no open wall), NOT the hangar — the hangar's
        // -Z wall is opened to space, so spawning there can drop the player out into the void.
        var spawnMarker = station.Markers.FirstOrDefault(m => m.Type == "spawn");
        if (spawnMarker.Pos.Equals(Vector3f.Zero))
        {
            spawnMarker = station.Markers.FirstOrDefault(m => m.Type == "vendor" || m.Type == "heal_tank" || m.Type == "quarters");
        }

        station.Spawn = !spawnMarker.Pos.Equals(Vector3f.Zero)
            ? spawnMarker.Pos
            : new Vector3f(station.Origin.X + 3.5f, station.Origin.Y + 2f, station.Origin.Z + 3.5f);

        // Guarantee solid ground + headroom at the spawn so the player can never fall straight through the
        // station into the void (some markers sit in an open bay). A small hull pad does the job.
        var hull = _content.GetBlock("iron_wall")?.NumericId ?? BlockId.Air;
        if (!hull.IsAir)
        {
            var sp = station.Spawn.ToBlock();
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    _world.SetBlock(new Vector3i(sp.X + dx, sp.Y - 1, sp.Z + dz), hull); // floor pad
                }

            _world.SetBlock(sp, BlockId.Air);                                   // stand-in space
            _world.SetBlock(new Vector3i(sp.X, sp.Y + 1, sp.Z), BlockId.Air);   // headroom
        }

        // The station's mission board offers an endless rolling set of jobs: seed the first window now; the
        // per-player mission-giver window (item 13) slides it so it never runs dry.
        if (station.Markers.Any(m => m.Type == "mission_board"))
        {
            // #2688: the new jobs' own id stream, rolled per world (EnsureStationWindow keeps it topped up).
            StockBoard(StationBoardPrefix(station.Id) + MixedRollsInfix, station.Id, _stationMissionIds, StationGiverName(station.Id));
        }

        // NPCs are runtime (cleared when the station world reloads), so the caller (BoardStation) spawns
        // them per visit rather than here in the one-time structure stamp.
        station.Stamped = true;
        _log.Info($"Station '{station.Name}' stamped at ({station.Origin.X}, {station.Origin.Y}, {station.Origin.Z}) with {station.Markers.Count} markers.");
    }

    /// <summary>
    /// The one-time cleanup of a kit station stamped by an older composer (#1901): every cell where the current bake leaves
    /// air over its deck but the world still holds a piece the station furnisher places (a table, chair, bench or counter,
    /// a crate, a plant, a terminal) is emptied. Never a bed, a light, a wall, a door, a ladder or anything a player built
    /// or placed there (the cell's last editor is a player), and never a crate that holds a container. Returns the number
    /// of cells cleared.
    /// </summary>
    private int ClearStaleKitFurniture(BoardableStation station, StationStructure structure)
    {
        var palette = RoomFurnisher.PaletteFor(RoomFurnisher.Style.Station, _content);
        int cleared = 0;
        _repo.RunInTransaction(() =>
        {
            for (int x = 0; x < structure.Width; x++)
                for (int y = 1; y < structure.Height; y++)
                    for (int z = 0; z < structure.Length; z++)
                    {
                        if (structure.Get(x, y, z) != 0 || structure.Get(x, y - 1, z) == 0)
                        {
                            continue; // the bake builds here, or there is no deck a piece could have stood on
                        }

                        var cell = new Vector3i(station.Origin.X + x, station.Origin.Y + y, station.Origin.Z + z);
                        var id = _world.GetBlock(cell);
                        if (id.IsAir || !RoomFurnisher.IsFurnishingPiece(palette, id.Value, _world.GetShape(cell)))
                        {
                            continue;
                        }

                        if (_containers.Any(c => c.Position.Equals(cell)))
                        {
                            continue; // a crate somebody keeps things in
                        }

                        var editor = _repo.GetBlockAttribution(_world.LocationId, WorldConstants.CanonicalBlock(cell, _world.Circumference));
                        if (editor is { } e && !string.IsNullOrEmpty(e.Owner))
                        {
                            continue; // a player built or re-placed this piece
                        }

                        _world.SetBlock(cell, BlockId.Air);
                        cleared++;
                    }
        });

        return cleared;
    }

    /// <summary>
    /// Populates a boarded station with crew NPCs from its markers — a vendor at the trade post, a
    /// quartermaster at the mission board, and dockhands at the hangar/quarters. They live at the
    /// station's (far-away) interior coordinates, so they coexist with any planet-side settlement NPCs;
    /// only the ones near the player are visible. Deterministic from the station seed.
    /// </summary>
    private void SpawnStationNpcs(BoardableStation station)
    {
        if (station.Kit != null)
        {
            SpawnKitStationCrew(station); // #1874: one resident per cabin, the posts staffed by residents
            MaybeSpawnVisitingTrader(station);
            return;
        }

        _stationCrewSpotsTaken.Clear();
        var rng = new System.Random(unchecked((int)(_meta.Seed ^ WorldGenerator.StableHash("station-npc:" + station.Id))));
        int added = 0;
        int vendorIndex = 0;
        bool unstaffed = false;
        BeginAuthoredCasting(station.Id); // #1150: at most one authored face per place
        foreach (var (type, pos) in station.Markers)
        {
            var profession = NpcProfessions.ByMarker(type);
            string? role = type switch
            {
                "vendor" => "vendor",
                "mission_board" => "quartermaster",
                "quarters" => "settler",
                "hangar" => "settler", // a dockhand
                "greenhouse" => "settler", // the hydroponics bay's gardener (#628)
                _ => profession?.Role,
            };

            if (role is null)
            {
                continue; // heal-tank / structural markers don't get a crew member
            }

            // #1487: on a player-built station a post is only staffed while its room holds air. A trading post
            // in an unfinished wing open to space stood a trader in the vacuum ("Händler im Vakuum").
            if (!StationMarkerStaffable(station, type, pos))
            {
                unstaffed = true;
                continue;
            }

            // Each station vendor gets its own profession (B55) so multiple traders on one station sell different
            // goods; other crew stay "traders"-themed. The first vendor keeps the station's "traders" identity.
            // A profession keeps its own theme and never shifts the classic vendors' themes (no vendorIndex step).
            string npcTheme = profession is { Trades: true } ? profession.Theme
                : role == "vendor" ? StationVendorTheme(station.Id, vendorIndex++) : "traders";
            bool robotic = npcTheme == "researchers"; // research staff are service androids

            // Markers sit centred in the air cell above the floor (+0.5); drop the NPC's feet onto the
            // floor surface (the integer Y) so the crew stands on the deck instead of floating over it. On a
            // player station the marker is the vendor / board BLOCK itself, so the post keeper takes the nearest
            // standable cell beside it that holds air (#1775).
            var standing = StationCrewSpot(station, pos, rng, jitter: 0);
            var npc = MakeNpc(role, npcTheme, robotic, standing, rng);
            LabelStationCrew(npc); // #3768: "Crew", not "Trader" — a profession below still names its own job
            if (role == "quartermaster")
            {
                npc.Name = StationGiverName(station.Id); // the mission-giver's name matches its missions (item 13)
            }

            if (profession != null)
            {
                ApplyProfession(npc, profession);
                npc.Work = standing;
                npc.HasWork = true;
            }
            else
            {
                ApplyAuthoredCharacter(npc, "station", station.Id); // #1128: a pack face may claim this slot
            }

            npc.RoutineEnabled = true; // #1867: the crew keeps the station clock — a post by day, a bunk at night (any bed of
                                       // the station in a room with air, its post's room first — #2657, GameServerNpcBeds.cs)
            _npcs.Add(npc);
            added++;
        }

        // Extra wandering civilians/dockhands so the station feels populated — scaled by size, some are
        // maintenance androids, with a little size variation. Placed near existing markers (valid rooms).
        int extra = station.SizeTier switch { "small" => 2, "large" => 8, "huge" => 13, "colossal" => 18, _ => 4 };
        // #1472: a player-built station stays empty until its owner builds a crew space (trading post / mission
        // board) — the filler crew then gathers around those, never around the bare spawn pad.
        bool playerStation = station.Id.StartsWith("pstation:", System.StringComparison.Ordinal);
        var spots = station.Markers
            .Where(m => !playerStation || (NpcProfessions.IsStaffedPostMarker(m.Type) && StationMarkerStaffable(station, m.Type, m.Pos)))
            .Select(m => m.Pos).ToList();
        for (int i = 0; i < extra && spots.Count > 0; i++)
        {
            var b = spots[rng.Next(spots.Count)];
            var home = StationCrewSpot(station, b, rng, jitter: 2); // #1775: a standable cell in the post's air, never inside the hull
            bool robot = rng.NextDouble() < 0.3; // ~30% androids
            var npc = MakeNpc("settler", "traders", robot, home, rng);
            LabelStationCrew(npc); // #3768
            npc.Size = 0.9f + (float)rng.NextDouble() * 0.22f;
            npc.RoutineEnabled = true; // #1867
            _npcs.Add(npc);
            added++;
        }

        // Peaceful NPC traffic: if a trader ship has recently docked here, its pilot trades at the post too.
        MaybeSpawnVisitingTrader(station);

        if (playerStation)
        {
            _stationStaffSig[station.Id] = StationStaffSignature(station); // #1487: re-staffed only when a room seals/opens
            if (unstaffed)
            {
                foreach (var kv in _boardedStation)
                {
                    if (kv.Value == station.Id && FindSessionByPlayerId(kv.Key) is { } boarder)
                    {
                        Send(boarder, new ServerMessage { Text = "@srv.station.staff_needs_air" });
                    }
                }
            }
        }

        if (added > 0)
        {
            _log.Info($"Spawned {added} crew NPCs at station '{station.Name}'.");
        }
    }


    private bool NearStationMarker(Shared.State.PlayerState player, string type, float reach)
    {
        if (!_boardedStation.TryGetValue(player.PlayerId, out var stationId) ||
            !_stationsById.TryGetValue(stationId, out var station))
        {
            return false;
        }

        return station.Markers.Any(m => m.Type == type && player.Position.DistanceSquared(m.Pos) <= reach * reach);
    }

    /// <summary>True if the player is at a station vendor, enabling market barter there.</summary>
    public bool NearSpaceStationVendor(Shared.State.PlayerState player)
    {
        if (!_boardedStation.TryGetValue(player.PlayerId, out var stationId) || !_stationsById.TryGetValue(stationId, out var station))
        {
            return false;
        }

        // The classic trading post or a trading profession's post (2026-09).
        return station.Markers.Any(m => NpcProfessions.IsTradeMarker(m.Type) && player.Position.DistanceSquared(m.Pos) <= StationMarkerReach * StationMarkerReach);
    }

    /// <summary>True if the player is at a station mission board.</summary>
    public bool NearSpaceStationMissionBoard(Shared.State.PlayerState player)
        => NearStationMarker(player, "mission_board", StationMarkerReach);

    /// <summary>True if a mission is offered by a space station board.</summary>
    public bool IsStationMission(string missionId) => _stationMissionIds.Contains(missionId);

    /// <summary>True if the cell belongs to the stamped NPC station of the ACTIVE world. Every NPC station is stamped at
    /// the same origin in its own void world (<c>station:&lt;id&gt;</c>), so the box only means something while that
    /// station's world is the one being edited. #2514: the check used to loop over every station stamped this run,
    /// whatever world was active — after one docking the box (air included) protected the same coordinates on
    /// every planet ("This station is protected" on natural ground, the home pad among it). <c>Stamped</c> itself
    /// stays set: it also keeps a station from being re-stamped and its mission board from being re-stocked.</summary>
    private bool IsStationBlock(Vector3i pos)
    {
        string loc = _world.LocationId;
        if (!loc.StartsWith(StationLocationIdPrefix, System.StringComparison.Ordinal)
            || !_stationsById.TryGetValue(loc.Substring(StationLocationIdPrefix.Length), out var station)
            || !station.Stamped || station.Structure is null || station.Unguarded)
        {
            return false;
        }

        return pos.X >= station.Origin.X && pos.X < station.Origin.X + station.Structure.Width &&
               pos.Y >= station.Origin.Y && pos.Y < station.Origin.Y + station.Structure.Height &&
               pos.Z >= station.Origin.Z && pos.Z < station.Origin.Z + station.Structure.Length;
    }

    private void HandleBoardStation(PlayerSession session, BoardStationIntent intent)
        => BoardStation(session.State.PlayerId, intent.StationId);

    private void HandleLeaveStation(PlayerSession session)
        => LeaveStation(session.State.PlayerId);
}
