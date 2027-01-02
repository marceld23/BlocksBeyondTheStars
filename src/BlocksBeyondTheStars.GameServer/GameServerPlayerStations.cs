// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Player-built space stations (item 20 S4). The player deploys a <b>station core</b> on a spacewalk, builds a
/// hull + an airlock around it (the free-EVA build flow, S2), and once it has an airlock + a minimum size it is
/// <b>commissioned</b>: registered as a boardable body on the star map, given a dock contact, and persisted.
/// Boarding reuses the orbital-station void world, stamping the player's own voxel build as the interior.
/// </summary>
public sealed partial class GameServer
{
    private const int MinStationBlocks = 12;        // a core + a small hull + an airlock
    private const string StationCoreBlock = "station_core";

    private int _nextStationSeq;

    /// <summary>Commissioned player stations by id — their live voxel cells (for stamping the boardable interior
    /// + persistence).</summary>
    private readonly Dictionary<string, SpaceStructure> _playerStationCells = new();

    /// <summary>Persisted player stations grouped by the body whose space instance they float in, so they are
    /// re-created when that instance is next entered.</summary>
    private readonly Dictionary<string, List<StoredSpaceStructure>> _persistedStationsByLocation = new();

    /// <summary>Host body each player station orbits (station id → body id). Drives the travel-screen "you have a
    /// station here" badge and where a menu-boarded station undocks to.</summary>
    private readonly Dictionary<string, string> _stationHostBody = new();

    /// <summary>Deploys a station core a few units ahead of the suit: a new owned station structure seeded with
    /// the core block. The player then builds a hull + airlock around it to commission it.</summary>
    public void DeployStationCore(string playerId)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null)
        {
            return;
        }

        if (!_playerInstance.TryGetValue(playerId, out var iid) || !_spaceInstances.TryGetValue(iid, out var instance))
        {
            Reject(session, "station", "@srv.station.not_in_space");
            return;
        }

        if (!session.State.InEva)
        {
            Reject(session, "station", "@srv.station.eva_deploy");
            return;
        }

        var core = _content.GetBlock(StationCoreBlock)?.NumericId ?? BlockId.Air;
        if (core.IsAir)
        {
            Reject(session, "station", "@srv.station.core_missing");
            return;
        }

        bool free = !Rules.CraftingCostsMaterialsFor(session.State.ModeOverride) || session.State.InstantBuild;
        var pool = new MaterialPool(_content, session.State, _ship);
        if (!free)
        {
            if (pool.Count(StationCoreBlock) < 1)
            {
                Reject(session, "station", "@srv.station.need_core");
                return;
            }

            pool.Remove(new[] { new ItemAmount(StationCoreBlock, 1) });
            SendInventory(session);
        }

        // Place it a few units ahead of the suit, on its heading.
        float yaw = instance.PlayerPoses.TryGetValue(playerId, out var pose) ? pose.Yaw : 0f;
        double rad = yaw * System.Math.PI / 180.0;
        var suit = PilotPositionIn(instance, playerId); // #994: THIS suit, not whichever pilot moved last
        var at = new Vector3f(suit.X + (float)System.Math.Sin(rad) * 5f, suit.Y, suit.Z + (float)System.Math.Cos(rad) * 5f);

        var s = new SpaceStructure
        {
            Id = "pstation:" + playerId + ":" + (_nextStationSeq++),
            Kind = "station",
            OwnerId = playerId,
            Position = at,
        };
        s.Set(new Vector3i(0, 0, 0), core);
        s.Width = s.Height = s.Length = 1;
        instance.Structures[s.Id] = s;

        foreach (var pid in instance.Players)
        {
            if (FindSessionByPlayerId(pid) is { } sess)
            {
                SendShipDesign(sess, s);
            }
        }

        Send(session, new ServerMessage { Text = "@srv.station.core_deployed" });
        RaiseGameEvent(session, GameEventKeys.StationCoreDeployed, s.Id); // #2480: the station builder course's first step
    }

    private void HandleDeployStationCore(PlayerSession session) => DeployStationCore(session.State.PlayerId);

    /// <summary>Whether a station build has its airlock: a door — a door record (#2607: a door built on a spacewalk is a
    /// real door now) or a door BLOCK built before that, which stays a block.</summary>
    private bool StationHasAirlock(SpaceStructure s)
    {
        if (s.PlacedDoorAxes.Count > 0)
        {
            return true;
        }

        ushort slide = _content.GetBlock("door_slide")?.NumericId.Value ?? 0;
        ushort hinge = _content.GetBlock("door_hinge")?.NumericId.Value ?? 0;
        ushort energy = _content.GetBlock("door_energy")?.NumericId.Value ?? 0; // the airtight one (#793)
        if (slide == 0 && hinge == 0 && energy == 0)
        {
            return false;
        }

        foreach (var b in s.Cells.Values)
        {
            if ((b.Value == slide && slide != 0) || (b.Value == hinge && hinge != 0)
                || (b.Value == energy && energy != 0))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Commissions a station once it has a hull (min blocks) + an airlock: registers it as a boardable
    /// body on the star map + a dock contact, and persists it. The station is its OWNER's (#2460, N3): an ally may
    /// set the last block (<paramref name="placer"/>), but the default name, the "commissioned" message and the
    /// "Station Master" achievement go to the owner — to an online owner now (marked told, #2492); an offline one hears
    /// it at their next join (<see cref="TellOwnerOfStationsCommissionedAway"/>).</summary>
    private void TryCommissionStation(SpaceInstance instance, SpaceStructure s, PlayerSession placer)
    {
        // #2607: a door is a record now, no cell — it still counts as the one block its door block used to be, so a core,
        // ten hull blocks and a door commission as before.
        if (s.Boardable || s.Cells.Count + s.PlacedDoorAxes.Count < MinStationBlocks || !StationHasAirlock(s))
        {
            return;
        }

        var owner = string.IsNullOrEmpty(s.OwnerId) ? placer : FindSessionByPlayerId(s.OwnerId);
        string ownerName = owner?.State.Name ?? (string.IsNullOrEmpty(s.OwnerId) ? "Player" : s.OwnerId); // PlayerId == name
        s.Boardable = true;
        s.Name = string.IsNullOrEmpty(s.Name) ? ownerName + "'s Station" : s.Name;
        _playerStationCells[s.Id] = s;

        // Registry entry so BoardStation can dock it; its interior is stamped from the player's cells.
        _stationsById[s.Id] = new BoardableStation
        {
            Id = s.Id,
            Name = s.Name,
            SizeTier = "small",
            SpacePosition = s.Position,
            Origin = new Vector3i(8, 64, 8),
        };

        // A neutral dock contact so EVA "press E to board" works (like the NPC stations).
        if (!instance.Entities.Any(e => e.Id == s.Id))
        {
            instance.Entities.Add(new CombatEntity
            {
                Id = s.Id,
                Kind = CombatEntityKind.SpaceStation,
                Name = s.Name,
                Hostile = false,
                Hull = 1f,
                HullMax = 1f,
                Position = s.Position,
            });
        }

        AddStationBodyToGalaxy(s.Id, s.Name, StationHostKey(instance.Id));
        PersistStation(instance, s);
        PersistStationDoors(s); // #2607: the doors hung before the commission are saved from now on
        BroadcastSpaceState(instance);

        if (owner is not null)
        {
            Send(owner, new ServerMessage { Text = "@srv.station.commissioned:" + s.Name });
            Send(owner, new ServerMessage { Text = "@srv.station.crew_hint" }); // #1472: crew comes with a crew space
            AccrueStationYield(s.Id, out _); // #2999: the station's yield clock starts with the commission
            OnAchievementStationCommissioned(owner); // "Station Master" (#1102)
            owner.State.Milestones.Add(StationToldMilestone(s.Id)); // #2492: never told again at a join
            RaiseGameEvent(owner, GameEventKeys.StationCommissioned, s.Id); // #2465: the owner's, like the achievement
        }

        RecordStoryMilestone("station:first", owner); // the first station of the save advances the arc (#1105)
        _log.Info($"Player station '{s.Name}' ({s.Id}) commissioned with {s.Cells.Count} blocks.");
    }

    /// <summary>#2492: the player milestone that says the owner was told their station is commissioned.</summary>
    internal static string StationToldMilestone(string stationId) => "station:told:" + stationId;

    /// <summary>#2492: written at a player's first join with this build. Older builds wrote no told milestones (and the
    /// commission counter is younger than player stations), so every station the player owns by then is marked told
    /// silently, once — a station they commissioned themselves is never announced again. A commission an ally made under
    /// an older build stays untold, as it was then.</summary>
    internal const string StationToldBaselineMilestone = "station:told-baseline";

    /// <summary>#2492, at the join: a station of this player that an ally commissioned while they were away — the
    /// "commissioned" message and the "Station Master" achievement now, once (the told milestone). Live commissions
    /// write the milestone at once; stations from before this build are covered by <see cref="StationToldBaselineMilestone"/>.</summary>
    private void TellOwnerOfStationsCommissionedAway(PlayerSession session)
    {
        if (session.Spectating)
        {
            return;
        }

        var p = session.State;
        var untold = _playerStationCells.Values
            .Where(st => st.Boardable && st.OwnerId == p.PlayerId && !p.Milestones.Contains(StationToldMilestone(st.Id)))
            .OrderBy(st => st.Id, StringComparer.Ordinal)
            .ToList();
        if (!p.Milestones.Contains(StationToldBaselineMilestone))
        {
            p.Milestones.Add(StationToldBaselineMilestone);
            foreach (var station in untold)
            {
                p.Milestones.Add(StationToldMilestone(station.Id)); // owned before this build — told then, or never
            }

            _repo.SavePlayer(p);
            return;
        }

        if (untold.Count == 0)
        {
            return;
        }

        foreach (var station in untold)
        {
            p.Milestones.Add(StationToldMilestone(station.Id));
            Send(session, new ServerMessage { Text = "@srv.station.commissioned:" + station.Name });
            OnAchievementStationCommissioned(session); // "Station Master" (#1102)
            _log.Info($"Told '{p.Name}' that their station '{station.Name}' ({station.Id}) was commissioned while they were away.");
        }

        _repo.SavePlayer(p);
    }

    private void AddStationBodyToGalaxy(string id, string name, string? hostLocationId = null)
    {
        // #1474: anchor the station beside the body it actually orbits (the instance it was built in), not
        // whatever the save's active cursor points at — the star map and the window backdrop key on it.
        var current = (hostLocationId is not null ? _galaxy.FindBody(hostLocationId) : null) ?? _galaxy.FindBody(_meta.ActiveLocationId);
        var sys = _galaxy.Systems.FirstOrDefault(x => x.Id == current?.SystemId) ?? _galaxy.Systems.FirstOrDefault();
        if (sys is null || sys.Bodies.Any(b => b.Id == id))
        {
            return;
        }

        sys.Bodies.Add(new CelestialBody
        {
            Id = id,
            Name = name,
            Kind = CelestialKind.SpaceStation,
            SystemId = sys.Id,
            Status = GenerationStatus.Discovered,
            SystemX = current?.SystemX ?? 0f,
            SystemY = current?.SystemY ?? 0f,
            SystemZ = current?.SystemZ ?? 0f,
            // #1856: the host body, so the client's sky aboard the station is the host's sky without a coordinate
            // scan. Only the Moon pass of the space view reads ParentId, so a station carrying one is inert there.
            ParentId = current?.Id ?? string.Empty,
        });
    }

    private void PersistStation(SpaceInstance instance, SpaceStructure s)
        => PersistStation(StationHostKey(instance.Id), s);

    /// <summary>The body id a space instance orbits, for station bookkeeping (#1480): the instance key without its
    /// <c>space:</c> prefix, resolved through the galaxy — a never-launched ship's instance still carries the save's
    /// planet-TYPE placeholder as its key, which is no body at all, so that case falls back to the save's active
    /// body. Persisted rows, the per-location list and the contact filter all speak this one key.</summary>
    private string StationHostKey(string instanceOrBodyId)
    {
        string raw = instanceOrBodyId.StartsWith("space:", System.StringComparison.Ordinal) ? instanceOrBodyId.Substring("space:".Length) : instanceOrBodyId;
        return _galaxy?.FindBody(raw)?.Id ?? _galaxy?.FindBody(_meta.ActiveLocationId)?.Id ?? raw;
    }

    /// <summary>Writes a station's registry row + cells; <paramref name="loc"/> is the body it orbits. The stamp
    /// anchor (#1481) rides along from the boardable record once the interior has been materialised.</summary>
    private void PersistStation(string loc, SpaceStructure s)
    {
        if (s.Derived)
        {
            PersistDerivedStation(s); // #3612: only the players' changes, never the cell list
            return;
        }

        _stationHostBody[s.Id] = loc; // remember the body it orbits (travel-screen badge + menu-board return)
        var stamped = _stationsById.TryGetValue(s.Id, out var boardable) && boardable.Materialised ? boardable : null;
        var row = new StoredSpaceStructure
        {
            Id = s.Id,
            OwnerId = s.OwnerId,
            Name = s.Name,
            Location = loc,
            PosX = s.Position.X,
            PosY = s.Position.Y,
            PosZ = s.Position.Z,
            Boardable = s.Boardable,
            Blocks = SerializeCells(s.Cells),
            Stamped = stamped is not null,
            StampMinX = stamped?.StampMin.X ?? 0,
            StampMinY = stamped?.StampMin.Y ?? 0,
            StampMinZ = stamped?.StampMin.Z ?? 0,
        };
        _repo.SaveSpaceStructure(row);

        // #1470: register the row for THIS run too. Until now only a restart's LoadPlayerStations filled the
        // per-location list, so a station commissioned in this session vanished from its space the moment the
        // last pilot landed (the instance is torn down) — re-entry brought back the star-map contact only.
        if (!_persistedStationsByLocation.TryGetValue(loc, out var rows))
        {
            rows = _persistedStationsByLocation[loc] = new List<StoredSpaceStructure>();
        }

        rows.RemoveAll(r => r.Id == row.Id);
        rows.Add(row);
    }

    private static string SerializeCells(Dictionary<Vector3i, BlockId> cells)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var kv in cells)
        {
            if (sb.Length > 0)
            {
                sb.Append(';');
            }

            sb.Append(kv.Key.X).Append(':').Append(kv.Key.Y).Append(':').Append(kv.Key.Z).Append(':').Append(kv.Value.Value);
        }

        return sb.ToString();
    }

    private static void DeserializeCells(string blocks, SpaceStructure into)
    {
        if (string.IsNullOrEmpty(blocks))
        {
            return;
        }

        foreach (var cell in blocks.Split(';'))
        {
            var p = cell.Split(':');
            if (p.Length == 4
                && int.TryParse(p[0], out var x) && int.TryParse(p[1], out var y)
                && int.TryParse(p[2], out var z) && ushort.TryParse(p[3], out var b))
            {
                into.Set(new Vector3i(x, y, z), new BlockId(b));
            }
        }
    }

    /// <summary>Loads persisted player stations at startup: reconstructs each, registers it as boardable + on the
    /// star map, and groups them by location so they're re-created when their space instance is next entered.</summary>
    private void LoadPlayerStations()
    {
        _persistedStationsByLocation.Clear();
        _storedDerelictRows.Clear();
        foreach (var row in _repo.ListSpaceStructures())
        {
            if (IsDerelictId(row.Id))
            {
                _storedDerelictRows[row.Id] = row; // #2634: a derelict's edited build — RegisterDerelicts reads it, it is nobody's station
                continue;
            }

            // #1493: rows written before #1480 carry the launch instance's RAW key — for a ship that never landed
            // on another body that is the save's planet-TYPE placeholder, no body at all. Everything that finds a
            // station again (the per-location list, the contact filter, the instance lookup) resolves through
            // StationHostKey now, so the row is normalised here — and re-saved once — or the station would never
            // float in its orbit again after the update.
            string loc = StationHostKey(row.Location);
            if (loc != row.Location)
            {
                _log.Info($"Player station '{row.Name}' re-keyed from '{row.Location}' to body '{loc}'.");
                row.Location = loc;
                _repo.SaveSpaceStructure(row);
            }

            if (!_persistedStationsByLocation.TryGetValue(row.Location, out var list))
            {
                list = _persistedStationsByLocation[row.Location] = new List<StoredSpaceStructure>();
            }

            list.Add(row);
            _stationHostBody[row.Id] = row.Location; // host body for the travel-screen badge + menu-board return

            // #1478: the deploy counter is in-memory only — seed it past every persisted sequence so a station
            // deployed after a restart never reuses a stored id (same entity, boardable and interior-world key).
            int sep = row.Id.LastIndexOf(':');
            if (sep >= 0 && int.TryParse(row.Id.AsSpan(sep + 1), out int seq) && seq >= _nextStationSeq)
            {
                _nextStationSeq = seq + 1;
            }

            var s = new SpaceStructure
            {
                Id = row.Id,
                Kind = "station",
                OwnerId = row.OwnerId,
                Name = row.Name,
                Boardable = row.Boardable,
                Position = new Vector3f(row.PosX, row.PosY, row.PosZ),
            };
            DeserializeCells(row.Blocks, s);
            KeepStationOutOfPlanets(row, s); // #4757: a planet that moved may stand on it now
            ApplyPersistedStationDoors(s); // #2607: the door records (a door block in the cells stays a block)
            _playerStationCells[row.Id] = s;
            _stationsById[row.Id] = new BoardableStation
            {
                Id = row.Id,
                Name = row.Name,
                SizeTier = "small",
                SpacePosition = s.Position,
                Origin = new Vector3i(8, 64, 8),
                Materialised = row.Stamped, // #1481: the interior world already holds a stamp at this anchor
                StampMin = new Vector3i(row.StampMinX, row.StampMinY, row.StampMinZ),
            };
            AddStationBodyToGalaxy(row.Id, row.Name, row.Location);
        }

        if (_playerStationCells.Count > 0)
        {
            _log.Info($"Loaded {_playerStationCells.Count} persisted player station(s).");
        }
    }

    /// <summary>Re-creates persisted player stations in a freshly created space instance + their dock contacts.</summary>
    private void AddPersistedStations(SpaceInstance instance)
    {
        string loc = StationHostKey(instance.Id);
        if (!_persistedStationsByLocation.TryGetValue(loc, out var rows))
        {
            return;
        }

        foreach (var row in rows)
        {
            if (!_playerStationCells.TryGetValue(row.Id, out var s))
            {
                continue;
            }

            instance.Structures[s.Id] = s;
            if (!instance.Entities.Any(e => e.Id == s.Id))
            {
                instance.Entities.Add(new CombatEntity
                {
                    Id = s.Id,
                    Kind = CombatEntityKind.SpaceStation,
                    Name = s.Name,
                    Hostile = false,
                    Hull = 1f,
                    HullMax = 1f,
                    Position = s.Position,
                });
            }
        }
    }

    /// <summary>Stamps a player-built station's voxel cells into its void world for boarding — the void-world
    /// analogue of the procedural <see cref="StampStation"/>, using the player's build as the interior. Runs on EVERY
    /// boarding (#2607), and so does the arrival (#2606).
    /// <para>#2607: the stamp used to run once per server run (it returned early once <c>Stamped</c>), so walls and doors
    /// built from outside after the first boarding reached the inside only after a restart — Screelit's station still had
    /// its old open hull inside and no air until he flew to his ship and came back. Now every boarding refreshes the
    /// interior, in an order that loses nothing built inside: the doors first (<see cref="SyncStationDoors"/>: the records
    /// hang in the world, the doors built aboard become records), then the world's blocks are folded into the build
    /// (<see cref="AbsorbStampedWorldIntoCells"/> — interior edits are written back as they happen, so this only adds what
    /// an older release left in the world alone), then the build tops the world up (cells the world lacks or holds
    /// differently: the outside work since), then the bounds (the air search) and the arrival are judged on the result.
    /// A spacewalk edit reaches a materialised interior at once anyway (<see cref="MirrorStationCellOutside"/>), so the
    /// absorb pass never takes a block mined from outside back.</para></summary>
    private void StampPlayerStation(BoardableStation station, SpaceStructure src)
    {
        if (src.Derived)
        {
            StampDerivedStation(station, src); // #3612: one structure overlay, no cell-by-cell stamp or top-up
            return;
        }

        bool refresh = station.Stamped;
        var (min, max) = CellBox(src);

        // #1481: the stamp is anchored ONCE. The first stamp pins the build's cell minimum to the world origin
        // and persists that anchor; every later stamp (each server start recreates the boardable record) maps
        // through the same anchor, so interior edits written back into the cells (see WriteBackStationCell)
        // land where they were made and a wing added on the far side never shifts the whole interior. Before
        // this the minimum was recomputed from the cells every time and the original cells were stamped over
        // whatever the player had changed inside — a door built where glass was reverted on the next start.
        bool firstStamp = !station.Materialised;
        if (firstStamp)
        {
            station.StampMin = min;
            station.Materialised = true;
        }

        SyncStationDoors(station, src); // #2607: before the absorb, so a doorway's stale block never enters the build

        if (!firstStamp && AbsorbStampedWorldIntoCells(station, src))
        {
            (min, max) = CellBox(src); // the interior grew / shrank with what the world really holds (#1559)
        }

        RefreshStationBounds(station, min, max);

        // Stamp the whole build in one transaction: a station can be hundreds of voxels and each SetBlock is
        // otherwise its own WAL commit — that loop stalls the tick thread for as long as it runs.
        ushort GetCell(Vector3i p) => src.Get(p).Value;
        var toppedUp = new List<(Vector3i Cell, BlockId Block)>();
        _repo.RunInTransaction(() =>
        {
            foreach (var kv in src.Cells)
            {
                // A plant that opens onto the void (no opaque face, no collider) would be see-through and let a
                // boarder walk out into space — drop it rather than stamp it. Evaluated against the build's own
                // cells, so the verdict is independent of how it was authored (editor palette, import, etc.).
                if (IsFlora(kv.Value.Value) && FloraCellOpensToVoid(GetCell, kv.Key, IsHangingGrowth(kv.Value.Value)))
                {
                    continue;
                }

                var w = StationCellToWorld(station, kv.Key);
                if (!firstStamp && _world.GetBlock(w).Value == kv.Value.Value)
                {
                    continue; // already there — a materialised interior is only topped up with hull work done since
                }

                _world.SetBlock(w, kv.Value);
                if (!firstStamp)
                {
                    toppedUp.Add((w, kv.Value));
                }
            }
        });

        // #2607: someone already aboard (the world stayed loaded) sees the top-up too — the boarder streams it anyway.
        foreach (var (cell, block) in toppedUp)
        {
            var c = WorldConstants.CanonicalBlock(cell, _world.Circumference);
            BroadcastToWorld(new BlockChanged { X = c.X, Y = c.Y, Z = c.Z, Block = block.Value });
        }

        // The arrival is judged AFTER the top-up, so a block of the build restored there (the core, a wall built
        // since) never sits in the arrival column.
        station.Markers.Clear();
        PlacePlayerStationArrival(station, src);

        if (firstStamp && !PersistIfDerelict(src) && _stationHostBody.TryGetValue(station.Id, out var hostLoc))
        {
            PersistStation(hostLoc, src); // the anchor is part of the row from now on (#2634: a derelict's row too)
        }

        // Manual placeables (Feature 2): vendor / mission-board / container blocks the owner built into their
        // station become interaction points, reusing the SAME trade/mission/loot code paths procedural
        // stations use (SpawnStationNpcs staffs the vendor/board markers; placed containers are lootable).
        // #2632: never on a derelict — its old trading posts are broken, nobody staffs or trades at them.
        if (!IsDerelictId(station.Id))
        {
            RegisterPlayerStationPlaceables(station, src);
        }

        station.Structure = null; // player station: no procedural structure bounds
        station.Stamped = true;
        _log.Info(refresh
            ? $"Player station '{station.Name}' refreshed in its void world for boarding."
            : $"Player station '{station.Name}' stamped into its void world at ({station.Origin.X},{station.Origin.Y},{station.Origin.Z}).");
    }

    /// <summary>Extra blocks around the cell box the world scan covers per pass; anything found inside grows the
    /// box and the scan follows it, so a wing built far out is reached in a few passes.</summary>
    private const int StationAbsorbMargin = 16;

    /// <summary>Folds what the station's void world really holds into the cell grid (#1559). Interior edits
    /// reach the grid only since the write-back (#1481); everything a player built inside before that release
    /// — Lyxette's whole extension — existed as world edits only, so the cell box (the reach of the sealed-air
    /// fill and of the gravity volume) still described the EVA-built seed hull: a perfectly closed iron room
    /// 20 blocks from the core warned "not airtight" and the suit floated in it. Runs on every materialised
    /// boarding BEFORE the top-up stamp: a block the world has and the grid lacks is added, and the scan widens
    /// chunk by chunk until nothing new touches its margin. Air edits are left alone on purpose: the chunk-edit
    /// reader carries no attribution, so a cell the player mined before the write-back is indistinguishable from
    /// the first stamp's pad cut — and #1493 relies on the top-up restoring THAT one. Returns true when the grid
    /// changed (then persisted).</summary>
    private bool AbsorbStampedWorldIntoCells(BoardableStation station, SpaceStructure src)
    {
        string loc = _world.LocationId;
        int moved = NormaliseStationCells(station, src); // #1773: phantom east cells first, so the box below is the real one
        var (min, max) = CellBox(src);
        var wmin = StationCellToWorld(station, min);
        var wmax = StationCellToWorld(station, max);
        int minX = wmin.X, minY = wmin.Y, minZ = wmin.Z, maxX = wmax.X, maxY = wmax.Y, maxZ = wmax.Z;
        var scanned = new HashSet<ChunkCoord>();
        int added = 0;
        for (int pass = 0; pass < 64; pass++)
        {
            bool grew = false;
            var cMin = WorldConstants.WorldToChunk(new Vector3i(minX - StationAbsorbMargin, minY - StationAbsorbMargin, minZ - StationAbsorbMargin));
            var cMax = WorldConstants.WorldToChunk(new Vector3i(maxX + StationAbsorbMargin, maxY + StationAbsorbMargin, maxZ + StationAbsorbMargin));
            for (int cx = cMin.X; cx <= cMax.X; cx++)
                for (int cz = cMin.Z; cz <= cMax.Z; cz++)
                    for (int cy = cMin.Y; cy <= cMax.Y; cy++)
                    {
                        var coord = WorldConstants.CanonicalChunk(new ChunkCoord(cx, cy, cz), _world.Circumference);
                        if (!scanned.Add(coord))
                        {
                            continue;
                        }

                        foreach (var e in _repo.LoadChunkEdits(loc, coord))
                        {
                            if (e.Block == BlockId.AirValue)
                            {
                                continue; // see the summary: a mined cell and the pad cut look the same here
                            }

                            var w = StationLocalWorld(station, e.WorldPosition); // #1773: chunk edits are canonical, the build is not
                            var cell = WorldToStationCell(station, w);
                            if (src.Cells.ContainsKey(cell) && src.Get(cell).Value == e.Block)
                            {
                                continue; // the grid already says so
                            }

                            src.Set(cell, new BlockId(e.Block), e.Tint, e.Glow, e.Shape);
                            added++;
                            if (w.X < minX) { minX = w.X; grew = true; }
                            if (w.Y < minY) { minY = w.Y; grew = true; }
                            if (w.Z < minZ) { minZ = w.Z; grew = true; }
                            if (w.X > maxX) { maxX = w.X; grew = true; }
                            if (w.Y > maxY) { maxY = w.Y; grew = true; }
                            if (w.Z > maxZ) { maxZ = w.Z; grew = true; }
                        }
                    }

            if (!grew)
            {
                break;
            }
        }

        if (added == 0 && moved == 0)
        {
            return false;
        }

        if (!PersistIfDerelict(src) && _stationHostBody.TryGetValue(station.Id, out var hostLoc))
        {
            PersistStation(hostLoc, src);
        }

        if (moved > 0)
        {
            _log.Info($"Player station '{station.Name}': moved {moved} cell(s) built west of the origin back from a lap east (#1773).");
        }

        if (added > 0)
        {
            _log.Info($"Player station '{station.Name}': absorbed {added} interior block(s) from its world into the build (#1559).");
        }

        return true;
    }

    /// <summary>Re-derives a player station's box after a door was built or torn down inside it (#1559): doors
    /// are entities, not cells, so the cell grid alone never sees a doorway on the outer face of a room. #2607: the
    /// station's door records follow too, so the hull seen from a spacewalk shows the door (and loses it again).</summary>
    private void RefreshStationBoundsAfterDoorChange()
    {
        if (!IsPlayerStationWorld(_world.LocationId) && !IsGeneratedDerelictWorld(_world.LocationId)) // #2634: a derelict too
        {
            return;
        }

        string stationId = _world.LocationId.Substring("station:".Length);
        if (_stationsById.TryGetValue(stationId, out var station) && station.Materialised
            && _playerStationCells.TryGetValue(stationId, out var s))
        {
            SyncStationDoorRecordsFromWorld();
            var (min, max) = CellBox(s);
            RefreshStationBounds(station, min, max);
        }
    }

    /// <summary>The cell-grid bounding box of a build (both corners inclusive; the origin cell for an empty build). #3612:
    /// cached on the structure and kept by every cell write — it used to scan every cell, several times per edit.</summary>
    private static (Vector3i Min, Vector3i Max) CellBox(SpaceStructure src) => src.CellBox();

    /// <summary>Where a boarder of a player station arrives (#2606), judged on EVERY boarding against what the interior
    /// world holds now: the standable cell (feet cell with two free cells above) nearest to the station core, a sealed
    /// air pocket first (#1833). Before this the arrival was the bottom layer of the build's bounding-box centre, and
    /// the first boarding cut a 3×3 iron pad there: on a non-convex station (two wings, a corridor between them) that
    /// centre is empty space — Screelit docked at his "Blumenhall" and stood outside the hull, next to the previous
    /// ship's hologram decor. The pad, a block edit, was then folded into the build (#1559) and stayed standable, so
    /// every later boarding found him there again; the sealed-pocket-first search walks past it to the core room. A
    /// station whose core was mined searches from that old centre instead. Only a build with no standable cell at all
    /// gets the old pad cut — practically never, since the top face of any solid column stands; it stays the last
    /// resort it already was for a materialised station (#1493: a pad re-cut on every start carved two air cells into
    /// a wall, a hole the grid restored for the next start to carve again).</summary>
    private void PlacePlayerStationArrival(BoardableStation station, SpaceStructure src)
    {
        LoadStationBoxChunks(station);
        var (min, max) = CellBox(src);
        var centre = StationCellToWorld(station, new Vector3i((min.X + max.X) / 2, min.Y, (min.Z + max.Z) / 2)); // the bottom layer
        var core = StationCoreWorldCell(station, src);
        var near = core ?? DerelictArrivalHint(station) ?? new Vector3i(centre.X, centre.Y + 1, centre.Z); // #2632: a derelict's command room
        if (!TryFindStandableInStation(station, near, core, out var feet))
        {
            feet = new Vector3i(centre.X, centre.Y + 1, centre.Z);
            CutStationArrivalPad(feet);
        }

        station.Spawn = new Vector3f(feet.X + 0.5f, feet.Y, feet.Z + 0.5f);
        int marker = station.Markers.FindIndex(m => m.Type == "spawn");
        if (marker >= 0)
        {
            station.Markers[marker] = ("spawn", station.Spawn);
        }
        else
        {
            station.Markers.Insert(0, ("spawn", station.Spawn));
        }
    }

    /// <summary>The interior-world cell of the station core (#2606): build cell (0,0,0), where
    /// <see cref="DeployStationCore"/> seeds it — or, should the owner have set a core elsewhere, the core cell
    /// nearest to that origin. Null when the build holds no core any more.</summary>
    private Vector3i? StationCoreWorldCell(BoardableStation station, SpaceStructure src)
    {
        var core = _content.GetBlock(StationCoreBlock)?.NumericId ?? BlockId.Air;
        if (core.IsAir)
        {
            return null;
        }

        Vector3i? best = null;
        long bestD = long.MaxValue;
        foreach (var kv in src.Cells)
        {
            if (kv.Value.Value != core.Value)
            {
                continue;
            }

            var c = kv.Key;
            long d = (long)c.X * c.X + (long)c.Y * c.Y + (long)c.Z * c.Z;
            if (d < bestD || (d == bestD && best is { } b && (c.X, c.Y, c.Z).CompareTo((b.X, b.Y, b.Z)) < 0))
            {
                bestD = d;
                best = c; // ties broken by coordinate: the same core whatever order the grid enumerates in
            }
        }

        return best is { } cell ? StationCellToWorld(station, cell) : null;
    }

    /// <summary>Loads every chunk the arrival search reads (#2606): the station box with the support layer below and
    /// the headroom above. The search and the sealed-pocket fill read without loading, and a re-boarding in the same
    /// run finds the station world freshly reloaded (the last leaver unloaded it) — an unloaded box reads as empty
    /// space, and the search would cut a pad into the build.</summary>
    private void LoadStationBoxChunks(BoardableStation station)
    {
        var cMin = WorldConstants.WorldToChunk(new Vector3i(station.BoundsMin.X, station.BoundsMin.Y, station.BoundsMin.Z));
        var cMax = WorldConstants.WorldToChunk(new Vector3i(station.BoundsMax.X, station.BoundsMax.Y + 3, station.BoundsMax.Z));
        for (int cx = cMin.X; cx <= cMax.X; cx++)
            for (int cy = cMin.Y; cy <= cMax.Y; cy++)
                for (int cz = cMin.Z; cz <= cMax.Z; cz++)
                {
                    _world.GetOrLoadChunk(new ChunkCoord(cx, cy, cz));
                }
    }

    /// <summary>The last-resort arrival (a build with no standable cell at all): a 3×3 iron floor under
    /// <paramref name="feet"/> and two free cells above it, so the boarder never falls into the void.</summary>
    private void CutStationArrivalPad(Vector3i feet)
    {
        var hull = _content.GetBlock("iron_wall")?.NumericId ?? BlockId.Air;
        _repo.RunInTransaction(() =>
        {
            if (!hull.IsAir)
            {
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        _world.SetBlock(new Vector3i(feet.X + dx, feet.Y - 1, feet.Z + dz), hull);
                    }
            }

            _world.SetBlock(feet, BlockId.Air);
            _world.SetBlock(new Vector3i(feet.X, feet.Y + 1, feet.Z), BlockId.Air);
        });
    }

    /// <summary>Weight that keeps the arrival off the top of the station core (#2606): standing on the core is the
    /// nearest spot whenever the room's ceiling is high enough, but the boarder is meant to arrive BESIDE it — the
    /// cell is taken only when nothing else of its pass stands.</summary>
    private const long StandOnCorePenalty = 1L << 40;

    /// <summary>The standable cell (feet cell with two free cells above) inside a materialised station's box that
    /// lies nearest to <paramref name="near"/> — the boarder's arrival spot (#1493, #2606). A feet cell standing on
    /// <paramref name="core"/> comes last.</summary>
    private bool TryFindStandableInStation(BoardableStation station, Vector3i near, Vector3i? core, out Vector3i spot)
    {
        // #1833: two passes — a standable cell that HOLDS AIR first, any standable cell only when the build has no
        // sealed pocket at all. The roof's outer face is "standable" too (support below, two free cells of vacuum
        // above) and on a build whose centre column is walled in it was the NEAREST such cell: Lyxette docked and
        // was set down on top of her station, in the vacuum.
        _stationAir.Remove(station.Id); // the stamp or the owner's edits since rewrote the hull — judge the pockets on what the world holds now
        if (IsGeneratedDerelictId(station.Id))
        {
            // #2675: a derelict breathes nowhere, so its arrival needs no air — the deck nearest the layout's arrival under
            // the hull's roof (never its top face), else any standable cell.
            return TryFindStandableInStation(station, near, core, sealedOnly: false, out spot, roofedOnly: true)
                || TryFindStandableInStation(station, near, core, sealedOnly: false, out spot);
        }

        return TryFindStandableInStation(station, near, core, sealedOnly: true, out spot)
            || TryFindStandableInStation(station, near, core, sealedOnly: false, out spot);
    }

    private bool TryFindStandableInStation(BoardableStation station, Vector3i near, Vector3i? core, bool sealedOnly, out Vector3i spot,
        bool roofedOnly = false)
    {
        spot = default;
        long best = long.MaxValue;
        for (int x = station.BoundsMin.X; x <= station.BoundsMax.X; x++)
            for (int z = station.BoundsMin.Z; z <= station.BoundsMax.Z; z++)
                for (int y = station.BoundsMin.Y + 1; y <= station.BoundsMax.Y + 1; y++)
                {
                    if (!StandableAt(x, y, z) || InDoorway(x, y, z) // #2607: never inside a door (a closed hinge door is solid)
                        || (sealedOnly && !InSealedStationPocket(station, new Vector3i(x, y, z)))
                        || (roofedOnly && !RoofedInStation(station, x, y, z)))
                    {
                        continue;
                    }

                    long dx = x - near.X, dy = y - near.Y, dz = z - near.Z;
                    long d = dx * dx + dy * dy * 4 + dz * dz; // prefer the same deck over one above or below
                    if (core is { } c && x == c.X && y - 1 == c.Y && z == c.Z)
                    {
                        d += StandOnCorePenalty;
                    }

                    if (d < best)
                    {
                        best = d;
                        spot = new Vector3i(x, y, z);
                    }
                }

        return best != long.MaxValue;
    }

    /// <summary>#2675: whether a feet cell has a block somewhere above its head inside the station's box — under the hull's
    /// roof, not on top of it.</summary>
    private bool RoofedInStation(BoardableStation station, int x, int y, int z)
    {
        for (int yy = y + 2; yy <= station.BoundsMax.Y; yy++)
        {
            if (!_world.GetBlockIfLoaded(new Vector3i(x, yy, z)).IsAir)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The build's world-space box in its interior world: the sealed-air fill (#1473) treats anything
    /// beyond it (+ margin) as void. Follows the cells, so a wing built from inside widens the breathable reach;
    /// player-built doors count too (#1559) — a doorway is an entity, never a cell, yet it is part of the hull.</summary>
    private void RefreshStationBounds(BoardableStation station, Vector3i min, Vector3i max)
    {
        var bmin = StationCellToWorld(station, min);
        var bmax = StationCellToWorld(station, max);
        if (_world.LocationId == "station:" + station.Id)
        {
            foreach (var d in _doors)
            {
                if (!d.PlayerBuilt)
                {
                    continue;
                }

                var cell = StationLocalWorld(station, d.Pos.ToBlock()); // a door west of the origin is stored a lap east (#1773)
                bmin = new Vector3i(System.Math.Min(bmin.X, cell.X), System.Math.Min(bmin.Y, cell.Y), System.Math.Min(bmin.Z, cell.Z));
                bmax = new Vector3i(System.Math.Max(bmax.X, cell.X), System.Math.Max(bmax.Y, cell.Y + 2), System.Math.Max(bmax.Z, cell.Z));
            }
        }

        station.BoundsMin = bmin;
        station.BoundsMax = bmax;
    }

    /// <summary>Build cell → interior-world cell through the station's stamp anchor (#1481).</summary>
    private static Vector3i StationCellToWorld(BoardableStation station, Vector3i cell)
        => new(station.Origin.X + cell.X - station.StampMin.X, station.Origin.Y + cell.Y - station.StampMin.Y, station.Origin.Z + cell.Z - station.StampMin.Z);

    /// <summary>Interior-world cell → build cell (the inverse of <see cref="StationCellToWorld"/>).</summary>
    private static Vector3i WorldToStationCell(BoardableStation station, Vector3i world)
        => new(world.X - station.Origin.X + station.StampMin.X, world.Y - station.Origin.Y + station.StampMin.Y, world.Z - station.Origin.Z + station.StampMin.Z);

    /// <summary>The interior-world position of a block as the station sees it (#1773): the void world still
    /// carries a circumference, so every block WRITE canonicalises X into [0, circ) — a wall built at x = −5 is
    /// stored at x ≈ 5947. Boarders, doors and the air/gravity box live in the unwrapped space around the origin
    /// (#1558), so the cell grid must too, or a whole west wing lands far east of the build and the pocket fill
    /// reads x &lt; 0 as the void. Unwraps X to the lap nearest the origin; Z's latitude domain is already centred
    /// on 0 and needs nothing.</summary>
    private Vector3i StationLocalWorld(BoardableStation station, Vector3i world)
    {
        int circ = _world.Circumference;
        if (circ <= 0)
        {
            return world;
        }

        return new Vector3i(station.Origin.X + WorldConstants.WrapDeltaX(world.X - station.Origin.X, circ), world.Y, world.Z);
    }

    /// <summary>Moves every cell whose interior-world position sits a lap east of the origin back to the
    /// unwrapped spot it was built at (#1773): saves written between the unwrapped boarder (#1558) and this fix
    /// hold a west wing as phantom cells at x ≈ 5947+. Returns how many cells moved.</summary>
    private int NormaliseStationCells(BoardableStation station, SpaceStructure src)
    {
        List<Vector3i>? phantom = null;
        foreach (var cell in src.Cells.Keys)
        {
            var world = StationCellToWorld(station, cell);
            if (StationLocalWorld(station, world) != world)
            {
                (phantom ??= new List<Vector3i>()).Add(cell);
            }
        }

        if (phantom == null)
        {
            return 0;
        }

        foreach (var cell in phantom)
        {
            var block = src.Get(cell);
            var (tint, glow) = src.Mods.TryGetValue(cell, out var m) ? m : (0, 0);
            int shape = src.Shapes.TryGetValue(cell, out var sh) ? sh : 0;
            src.Set(cell, BlockId.Air);
            src.Set(WorldToStationCell(station, StationLocalWorld(station, StationCellToWorld(station, cell))), block, tint, glow, shape);
        }

        return phantom.Count;
    }

    /// <summary>A block changed inside a player station's interior world (#1481): mirror it into the station's
    /// cell grid and persist, so the edit survives the next server start (the re-stamp finds the cell already
    /// matching — or gone — and leaves it alone) and the hull seen from a spacewalk shows the rebuilt wall. Doors
    /// built inside are door entities, not blocks, and persist with the world on their own. No-op outside
    /// player-station worlds. Called after the world write, for player edits only — station stamps, fluids and
    /// fires never go through here — blocks the SERVER grows (a sapling's tree, regrown flora) take the batched
    /// <see cref="MirrorStationCellDeferred"/> route instead (#1857).</summary>
    private void WriteBackStationCell(Vector3i world, BlockId block, int tint = 0, int glow = 0, int shape = 0)
    {
        if (MirrorStationCell(world, block, tint, glow, shape) is { } stationId)
        {
            PublishStationCells(stationId);
        }
    }

    /// <summary>Player stations whose cell grid changed through <see cref="MirrorStationCellDeferred"/> and still
    /// owe their pilots outside a design refresh + a persisted row (#1857).</summary>
    private readonly HashSet<string> _stationCellsDirty = new();

    /// <summary>A block the server grew inside a player station (#1857): the grid takes it like a player edit, but
    /// the row write + the design broadcast wait for <see cref="FlushMirroredStationCells"/> — a tree is forty-odd
    /// cells, and each one re-sending the whole design (and re-serialising every cell to the row) is the cost this
    /// avoids. No-op outside player-station worlds.</summary>
    private void MirrorStationCellDeferred(Vector3i world, BlockId block)
    {
        if (MirrorStationCell(world, block) is { } stationId)
        {
            _stationCellsDirty.Add(stationId);
        }
    }

    /// <summary>Persists + re-broadcasts every station <see cref="MirrorStationCellDeferred"/> touched since the
    /// last flush — once per station, however many cells changed (#1857).</summary>
    private void FlushMirroredStationCells()
    {
        if (_stationCellsDirty.Count == 0)
        {
            return;
        }

        foreach (var stationId in _stationCellsDirty)
        {
            PublishStationCells(stationId);
        }

        _stationCellsDirty.Clear();
    }

    /// <summary>The grid half of the write-back: mirrors one cell of the ACTIVE world into its player station's
    /// cell grid and refreshes the bounds. Returns the station id when the grid changed, null when the world is
    /// no materialised player station or the grid already said so.</summary>
    private string? MirrorStationCell(Vector3i world, BlockId block, int tint = 0, int glow = 0, int shape = 0)
    {
        if (!IsPlayerStationWorld(_world.LocationId) && !IsGeneratedDerelictWorld(_world.LocationId) // #2634: a derelict's hull follows too
            && !IsDerivedStationWorld(_world.LocationId)) // #3612: and a derived station's
        {
            return null;
        }

        string stationId = _world.LocationId.Substring("station:".Length);
        if (!_stationsById.TryGetValue(stationId, out var station) || !station.Materialised
            || !_playerStationCells.TryGetValue(stationId, out var s))
        {
            return null;
        }

        var cell = WorldToStationCell(station, StationLocalWorld(station, world)); // #1773: the edit arrives canonical
        bool sameMods = s.Mods.TryGetValue(cell, out var mods) ? mods == (tint, glow) : tint == 0 && glow == 0;
        bool sameShape = (s.Shapes.TryGetValue(cell, out var sh) ? sh : 0) == shape;
        if (block.IsAir ? !s.Cells.ContainsKey(cell) : s.Get(cell).Value == block.Value && sameMods && sameShape)
        {
            return null; // nothing the grid doesn't already say
        }

        var boxBefore = CellBox(s);
        s.Set(cell, block, tint, glow, shape); // #1493: dye + form ride along, so the hull seen from a spacewalk matches
        var (min, max) = CellBox(s);
        NotePendingStationCell(stationId, cell, (min, max) != boxBefore); // #3612: the pilots get this cell, not the design
        RefreshStationBounds(station, min, max);
        return stationId;
    }

    /// <summary>The publish half of the write-back: persists the station's build and tells the pilots floating beside the
    /// hull right now, so they see the rebuilt wall (or the grown tree) too. #3612: the changed cells one by one
    /// (<see cref="PublishStationStructureChanges"/>) — the whole design only when the cell box moved; a derived station
    /// writes its delta, never its cell list.</summary>
    private void PublishStationCells(string stationId)
    {
        if (!_playerStationCells.TryGetValue(stationId, out var s))
        {
            return;
        }

        if (!PersistIfDerelict(s) && _stationHostBody.TryGetValue(stationId, out var hostLoc))
        {
            PersistStation(hostLoc, s);
        }

        // The instance is found by the structure it holds, not by key: a never-landed ship's instance is keyed by
        // the planet-type placeholder (#1493). #2634: a derelict floats in every orbit of its system — all of them.
        PublishStationStructureChanges(s);
    }

    /// <summary>Test seam (#1480): the body id a player station orbits (empty when unknown).</summary>
    public string StationHostBodyForTest(string stationId)
        => _stationHostBody.TryGetValue(stationId, out var host) ? host : string.Empty;

    /// <summary>Test seam (#1481): a player station's persisted cell grid.</summary>
    public IReadOnlyDictionary<Vector3i, BlockId> StationCellsForTest(string stationId)
        => _playerStationCells.TryGetValue(stationId, out var s) ? s.Cells : new Dictionary<Vector3i, BlockId>();

    /// <summary>Scans a player station's own placed cells for the manual placeable blocks and wires them as
    /// interaction points in the stamped void world: a <c>station_vendor</c> / <c>mission_board</c> becomes a
    /// station marker (so <see cref="SpawnStationNpcs"/> staffs it and <see cref="NearSpaceStationVendor"/> /
    /// <see cref="NearSpaceStationMissionBoard"/> fire for boarders), and a <c>station_container</c> becomes a
    /// lootable/stash-able container reusing the existing crate code paths. The blocks themselves persist via
    /// the station's cells, so these interaction points are re-derived on every board (nothing auto-spawns).</summary>
    private void RegisterPlayerStationPlaceables(BoardableStation station, SpaceStructure src)
    {
        var vendor = _content.GetBlock("station_vendor")?.NumericId ?? BlockId.Air;
        var board = _content.GetBlock("mission_board")?.NumericId ?? BlockId.Air;
        var container = _content.GetBlock("station_container")?.NumericId ?? BlockId.Air;

        bool hasBoard = false;
        foreach (var kv in src.Cells)
        {
            var w = StationCellToWorld(station, kv.Key);
            var center = new Vector3f(w.X + 0.5f, w.Y + 0.5f, w.Z + 0.5f);

            if (!vendor.IsAir && kv.Value.Value == vendor.Value)
            {
                station.Markers.Add(("vendor", center));
            }
            else if (!board.IsAir && kv.Value.Value == board.Value)
            {
                station.Markers.Add(("mission_board", center));
                hasBoard = true;
            }
            else if (!container.IsAir && kv.Value.Value == container.Value)
            {
                RegisterStationContainer(station, w);
            }
            else if (_content.BlockById(kv.Value) is { } def && NpcProfessions.ByPostBlock(def.Key) is { } profession)
            {
                station.Markers.Add((profession.Marker, center)); // a profession post (2026-09): staffed like the trading post
            }
        }

        // Seed the mission board's first window so it offers jobs even before any player opens the list; the
        // per-player window then slides it (item 13). Mirrors the procedural-station stamp.
        if (hasBoard)
        {
            StockBoard(StationBoardPrefix(station.Id) + MixedRollsInfix, station.Id, _stationMissionIds, StationGiverName(station.Id)); // #2688
        }
    }

    /// <summary>Registers an EVA-built station container cell as an (empty) lootable/stash-able crate in the
    /// station world, reusing the existing container code paths. Persisted like a placed crate (#1562): the
    /// runtime-only entity of before disappeared with the void world on the first leave and only a server
    /// restart brought it back. Deduplicated by position, because a container placed from inside goes through
    /// <see cref="PlaceCrate"/> with its own id and the cell grid then re-derives the same spot on the next
    /// first stamp.</summary>
    private void RegisterStationContainer(BoardableStation station, Vector3i pos)
    {
        if (_containers.Any(c => c.Position == pos && c.Kind == "crate"))
        {
            return;
        }

        AddContainer(new StoredContainer
        {
            Id = "scontainer_" + station.Id + "_" + pos.X + "_" + pos.Y + "_" + pos.Z,
            Planet = _world.LocationId,
            Kind = "crate",
            Position = pos,
            Items = new List<Shared.State.ItemStack>(),
        });
    }

    /// <summary>The owner (or an admin) renames a commissioned station they built — via the Map detail "Rename"
    /// button or pressing E at the station core. Updates the runtime structure, the boardable registry, the star-map
    /// body, any live space contact, and the persisted row, then refreshes every player's star map.</summary>
    private void HandleSetStationName(PlayerSession session, SetStationNameIntent intent)
    {
        if (!_playerStationCells.TryGetValue(intent.StationId, out var s))
        {
            Reject(session, "station", "@srv.station.rename_own");
            return;
        }

        if (!session.State.IsAdmin && s.OwnerId != session.State.PlayerId)
        {
            Reject(session, "station", "@srv.station.rename_owner");
            return;
        }

        if (ScreenPlayerName(session, SanitizeStationName(intent.Name), "station") is not { } name)
        {
            return; // refused by the content screen (#1221) — the player has been told
        }

        if (string.IsNullOrEmpty(name))
        {
            name = (string.IsNullOrWhiteSpace(s.OwnerId) ? "Player" : s.OwnerId) + "'s Station";
        }

        s.Name = name;
        if (_stationsById.TryGetValue(s.Id, out var reg))
        {
            reg.Name = name;
        }

        if (_galaxy?.FindBody(s.Id) is { } body)
        {
            body.Name = name; // the star-map entry
        }

        foreach (var inst in _spaceInstances.Values)
        {
            var contact = inst.Entities.FirstOrDefault(e => e.Id == s.Id);
            if (contact is not null)
            {
                contact.Name = name; // the live space-flight dock contact
            }
        }

        if (_stationHostBody.TryGetValue(s.Id, out var loc))
        {
            // The full row, stamp anchor included (#1481): a row of its own here dropped the anchor, so after a restart
            // the renamed station was stamped afresh at a new minimum — its interior edits and door records (#2607)
            // then sat beside the build instead of in it.
            PersistStation(loc, s);
        }

        BroadcastStarMap(); // the renamed station updates for everyone (the star map is shared)
        Send(session, new ServerMessage { Text = "@srv.station.renamed:" + name });
    }

    /// <summary>Host bodies (planet/moon/asteroid) where the given player has a commissioned station orbiting —
    /// the travel screen badges these "you have a station here".</summary>
    private string[] MyStationBodyIds(string ownerId)
        => _playerStationCells.Values
            .Where(s => s.OwnerId == ownerId && s.Boardable && _stationHostBody.ContainsKey(s.Id))
            .Select(s => _stationHostBody[s.Id])
            .Where(loc => !string.IsNullOrEmpty(loc))
            .Distinct()
            .ToArray();

    /// <summary>The owning player's name for a station body (the player id is the display name), or empty for a
    /// procedural/NPC station.</summary>
    private string StationOwnerName(string stationId)
        => _playerStationCells.TryGetValue(stationId, out var s) ? s.OwnerId : string.Empty;

    /// <summary>Trims a player-typed station name to a single short line (drops newlines, clamps length).</summary>
    private static string SanitizeStationName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var trimmed = StripControlChars(raw);
        return trimmed.Length > BaseNameMaxLength ? trimmed.Substring(0, BaseNameMaxLength) : trimmed;
    }

    // ---------------- Test hooks ----------------

    public void SetStationNameForTest(PlayerSession session, string stationId, string name)
        => HandleSetStationName(session, new SetStationNameIntent { StationId = stationId, Name = name });

    public void DeployStationCoreForTest(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is { } s)
        {
            Serve(s);
            DeployStationCore(playerId);
        }
    }

    /// <summary>Test/inspection: the id of the station the player owns in their instance, or null.</summary>
    public string? OwnedStationIdForTest(string playerId)
    {
        if (_playerInstance.TryGetValue(playerId, out var iid) && _spaceInstances.TryGetValue(iid, out var inst))
        {
            foreach (var st in inst.Structures.Values)
            {
                if (st.Kind == "station" && st.OwnerId == playerId)
                {
                    return st.Id;
                }
            }
        }

        return null;
    }

    /// <summary>Test/inspection: every station structure the player owns in their instance (#1478).</summary>
    public List<string> OwnedStationIdsForTest(string playerId)
    {
        var ids = new List<string>();
        if (_playerInstance.TryGetValue(playerId, out var iid) && _spaceInstances.TryGetValue(iid, out var inst))
        {
            foreach (var st in inst.Structures.Values)
            {
                if (st.Kind == "station" && st.OwnerId == playerId)
                {
                    ids.Add(st.Id);
                }
            }
        }

        return ids;
    }

    /// <summary>Test/inspection: whether a station id is commissioned (boardable + registered).</summary>
    public bool StationIsBoardableForTest(string id)
        => _stationsById.ContainsKey(id) && _playerStationCells.TryGetValue(id, out var s) && s.Boardable;
}
