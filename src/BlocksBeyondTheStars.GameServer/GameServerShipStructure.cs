// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The ship as a physical, enterable place (ship-as-object). The landed ship is a placed voxel structure
/// OBJECT — the same per-player <see cref="SpaceStructure"/> the flight view renders (design + persisted
/// player edits) — anchored on the player's landing pad. Nothing is stamped into the world block grid
/// anymore: the client renders + collides the structure mesh, gameplay anchors (stations, heal-tank,
/// doors, aboard checks) are derived from the structure cells + the world anchor, and pad terrain is
/// levelled by worldgen (<c>FlattenLandingPads</c>) instead of per-landing terrain mutation.
///
/// Whether a player is "aboard" is derived authoritatively from standing inside the structure bounds,
/// which gates cargo crafting, module building and oxygen regeneration as before.
/// </summary>
public sealed partial class GameServer
{
    internal const float ShipStationReach = 3f;
    private const int PadGroundProtectDepth = 9; // pad ground under a parked ship is not mineable

    /// <summary>The landed-ship record of the player currently being served (the ship cursor). Each player
    /// has their own parked ship in their world; per-player ops (place, heal-tank, stations) use this one.</summary>
    private LandedShip CurLanded => _worlds.Active.LandedFor(_current?.State.PlayerId ?? string.Empty);

    private Vector3f _healTank => CurLanded.HealTank;
    private bool _shipPlaced => CurLanded.Placed;

    /// <summary>The medbay heal-tank position inside the ship (respawn point), if a ship is placed.</summary>
    public Vector3f HealTank => _healTank;
    public bool HasShip => _shipPlaced;

    /// <summary>Parks the served player's ship as a placed structure object on their landing pad. Replaces
    /// the old block-grid stamp: builds the structure from the active design + persisted edits, anchors it
    /// ON the (worldgen-levelled) pad surface, derives the gameplay anchors, and announces it to everyone
    /// on the world. Idempotent — re-placing (ship switch, reload) just replaces the record + re-broadcasts.</summary>
    private void PlaceLandedShip()
    {
        if (_current is null)
        {
            return;
        }

        string playerId = _current.State.PlayerId;
        var rec = CurLanded;

        var pad = PlayerPad(_current);

        var s = BuildShipStructure(playerId);
        if (s.Cells.Count == 0)
        {
            rec.Placed = false;
            _log.Info("Ship not placed: the structure is empty ('iron_wall' block missing from content?).");
            return;
        }

        // #1678: the stamp is authoritative about overlap, not just the pad bookkeeping. A pad reservation is
        // derived state (live sessions + the in-memory landed-trader map) and any desync used to put two hulls
        // on one origin — a player walled into someone else's ship with no way out. Re-home to a pad whose
        // FOOTPRINT is actually clear before writing anything.
        pad = ClearFootprintPadFor(_current, pad, s.Width, s.Length);

        rec.Structure = s;

        // Pre-object saves carry the old stamped hull as world block edits — on the generated median, where the
        // stamp always sat. Clean that up BEFORE reading the raised surface (#1367): the residue is exactly the
        // kind of "built over the pad" block PadSurfaceY honours, and reading it first lifted a months-old save's
        // ship onto its own ghost hull for one session.
        rec.Origin = new Vector3i(pad.CenterX - s.Width / 2, PadGroundY(pad.CenterX, pad.CenterZ) + 1, pad.CenterZ - s.Length / 2);
        if (!pad.BasePad)
        {
            CleanLegacyStampResidueOnce(rec, pad); // #3069: never on a base pad — it would wipe what the player built there
        }

        int y0 = HullSurfaceY(pad.CenterX, pad.CenterZ, s.Width, s.Length); // median, raised only over what was built UNDER the hull (#1318, #3286)
        // The structure sits ON the levelled pad surface (origin.y = first cell layer above the ground).
        rec.Origin = new Vector3i(pad.CenterX - s.Width / 2, y0 + 1, pad.CenterZ - s.Length / 2);
        DeriveLandedAnchors(rec);

        rec.Placed = true;
        _log.Info($"Ship parked at ({rec.Origin.X}, {rec.Origin.Y}, {rec.Origin.Z}) — {s.Cells.Count} cells, {rec.Stations.Count} stations.");

        EvictWildlifeFromShips(); // a creature the ship just parked on/over is pushed back out, not sealed in

        BroadcastToWorld(LandedShipMessage(playerId, rec, removed: false));
        RegisterDoors(); // pick up the ship's doors (+ keep settlement/other-ship doors in sync)
        LoadCrystalShipNet(playerId, rec); // #2268: the ship's Crystal Net wakes up with it
        LoadShipPosters(playerId, rec, prune: true); // #4142: its posters too — the world hears the list right after the ship

        // The player's half-built ship (if their keel lies on this world) re-places alongside the parked
        // ship — join, landing, respawn and ship switch all route through here (#948).
        EnsureConstructionSite(_current);
    }

    /// <summary>
    /// The height a parked hull stands at (#3286): the pad's generated median, raised over whatever the player
    /// built since (#1318) — but read only in the columns UNDER the hull's own footprint. The touchdown height
    /// (<see cref="PadSurfaceY"/>) samples the pad centre and its corners at ±4, which lie OUTSIDE the 5×7
    /// starter box: one step of a staircase built beside the ship lifted it on the next join, and it hung five
    /// cells in the air. Every footprint column counts (the pad is levelled 17×17, wider than any hull), so a
    /// block under the hull still lifts it and it never parks inside a paved yard.
    /// </summary>
    private int HullSurfaceY(int cx, int cz, int width, int length)
    {
        if (BasePadGroundAt(cx, cz) is int baseGround)
        {
            return baseGround; // #3069: the ship stands on the pad block — the square above it is kept clear
        }

        int median = PadGroundY(cx, cz);
        int top = median;
        int x0 = cx - width / 2;
        int z0 = cz - length / 2;
        for (int dx = 0; dx < width; dx++)
        {
            for (int dz = 0; dz < length; dz++)
            {
                top = System.Math.Max(top, BuiltColumnTop(x0 + dx, z0 + dz, median));
            }
        }

        return top;
    }

    /// <summary>Pre-resolves a landed structure's gameplay anchors (stations, doors, heal-tank) from its
    /// structure-local cells + the world origin — shared by pad parking, the construction site and the
    /// commissioning hand-over (which parks the new ship at the build spot instead of a pad, #948).</summary>
    private static void DeriveLandedAnchors(LandedShip rec)
    {
        var s = rec.Structure;
        rec.Stations.Clear();
        foreach (var (type, cell) in s.StationCells)
        {
            rec.Stations.Add((type, new Vector3f(
                rec.Origin.X + cell.X + 0.5f, rec.Origin.Y + cell.Y, rec.Origin.Z + cell.Z + 0.5f)));
        }

        rec.Doors.Clear();
        foreach (var cell in s.DoorCells)
        {
            // No recorded kind (authored ships) → energy door, the sealing auto-door every authored ship
            // uses (item 35). Self-built ships record the placed door block's kind per cell (#1021).
            rec.Doors.Add((
                s.DoorKinds.TryGetValue(cell, out var kind) ? kind : "energy",
                new Vector3f(rec.Origin.X + cell.X + 0.5f, rec.Origin.Y + cell.Y, rec.Origin.Z + cell.Z + 0.5f)));
        }

        rec.HealTank = ResolveHealTank(s, rec.Origin);
    }

    /// <summary>The heal-tank / respawn spot of a parked ship. A layout ship's medbay marks the tank; the
    /// player is put on the walkway cell BESIDE it (floor under the feet, two free cells above) rather than
    /// on top of the block: the room's ceiling lamp hangs exactly over every station cell (#779), so a
    /// player stood on the medbay had their head inside that lamp on every layout ship — "still in the
    /// wall in the hauler" after the #1247 reseat (#1259). Falls back to the top of the medbay when it has
    /// the headroom, then to the cabin centre (the code-box starter has no medbay cell at all).</summary>
    private static Vector3f ResolveHealTank(SpaceStructure s, Vector3i origin)
    {
        if (s.MedbayCell is { } mb)
        {
            if (HealTankFeetCell(s) is { } feet)
            {
                return new Vector3f(origin.X + feet.X + 0.5f, origin.Y + feet.Y, origin.Z + feet.Z + 0.5f);
            }

            var top = new Vector3i(mb.X, mb.Y + 1, mb.Z);
            if (StandingRoom(s, top))
            {
                return new Vector3f(origin.X + top.X + 0.5f, origin.Y + top.Y, origin.Z + top.Z + 0.5f);
            }
        }

        return new Vector3f(origin.X + s.Width / 2 + 0.5f, origin.Y + 1f, origin.Z + s.Length / 2 + 0.5f);
    }

    /// <summary>The walkway cell beside the medbay a respawning player is put on, or null when the design has
    /// no medbay or no free side. Split out of <see cref="ResolveHealTank"/> so the ship builder can keep that
    /// cell free of furniture (#1941: the bed's foot half must not land on the respawn spot).</summary>
    internal static Vector3i? HealTankFeetCell(SpaceStructure s)
    {
        if (s.MedbayCell is not { } mb)
        {
            return null;
        }

        foreach (var d in HealTankSides)
        {
            var feet = new Vector3i(mb.X + d.X, mb.Y, mb.Z + d.Z);
            if (StandingRoom(s, feet) && !s.Get(new Vector3i(feet.X, feet.Y - 1, feet.Z)).IsAir)
            {
                return feet;
            }
        }

        return null;
    }

    private static readonly Vector3i[] HealTankSides =
    {
        new(1, 0, 0), new(-1, 0, 0), new(0, 0, 1), new(0, 0, -1),
    };

    /// <summary>Feet + head cell free — the player capsule is under two blocks tall.</summary>
    private static bool StandingRoom(SpaceStructure s, Vector3i feet)
        => s.Get(feet).IsAir && s.Get(new Vector3i(feet.X, feet.Y + 1, feet.Z)).IsAir;

    /// <summary>Test/inspection: the world cell of a player's parked ship's structure-local origin.</summary>
    public Vector3i ShipOriginOf(string playerId) => _worlds.Active.LandedFor(playerId).Origin;

    /// <summary>Removes a player's parked ship from the active world (launch into space / logout) and tells
    /// everyone on the world to despawn the object. No terrain to restore — the world was never touched.</summary>
    private void RemoveLandedShip(PlayerSession session)
    {
        var rec = _worlds.Active.LandedFor(session.State.PlayerId);
        if (!rec.Placed)
        {
            return;
        }

        rec.Placed = false;
        DropCrystalShipNet(session.State.PlayerId); // #2268: in flight the ship's net rests
        DropShipPosters(session.State.PlayerId); // #4142: its posters fly with it (the rows stay under its store id)
        BroadcastToWorld(new LandedShipState
        {
            PlayerId = session.State.PlayerId,
            StructureId = "ship:" + session.State.PlayerId,
            Removed = true,
        });
        RegisterDoors(); // drop the ship's doors from the registry
    }

    /// <summary>Sends every ship parked on the active world to one session (join / world-enter snapshot).</summary>
    private void SendLandedShips(PlayerSession session)
    {
        foreach (var (ownerId, rec) in _worlds.Active.LandedShips)
        {
            if (rec.Placed)
            {
                Send(session, LandedShipMessage(ownerId, rec, removed: false));
                QueueShipPosters(session, ownerId); // #4142: the ship's posters right after the ship
            }
        }
    }

    private LandedShipState LandedShipMessage(string ownerId, LandedShip rec, bool removed)
    {
        var s = rec.Structure;
        var msg = new LandedShipState
        {
            PlayerId = ownerId,
            StructureId = s.Id,
            Removed = removed,
            OriginX = rec.Origin.X,
            OriginY = rec.Origin.Y,
            OriginZ = rec.Origin.Z,
            // A landed NPC trader has no session; resolve its hull tint from the trader registry instead.
            // A construction site ("build:<pid>") shows the owner's hull colour like their parked ship.
            Hull = ownerId.StartsWith("npc:", System.StringComparison.Ordinal)
                ? NpcLandedHull(ownerId)
                : FindSessionByPlayerId(IsConstructionKey(ownerId) ? ownerId.Substring("build:".Length) : ownerId)?.HullColor ?? 0,
            Width = s.Width,
            Height = s.Height,
            Length = s.Length,
        };

        if (!removed)
        {
            int n = s.Cells.Count;
            msg.X = new int[n]; msg.Y = new int[n]; msg.Z = new int[n]; msg.Block = new ushort[n];
            // Modifier arrays only when the design carries dye/glow/shape (authored ships) — plain hulls stay compact.
            bool anyMods = s.Mods.Count > 0 || s.Shapes.Count > 0;
            if (anyMods) { msg.Tint = new int[n]; msg.Glow = new int[n]; msg.Shape = new int[n]; }
            int i = 0;
            foreach (var (cell, block) in s.Cells)
            {
                msg.X[i] = cell.X; msg.Y[i] = cell.Y; msg.Z[i] = cell.Z; msg.Block[i] = block.Value;
                if (anyMods)
                {
                    if (s.Mods.TryGetValue(cell, out var m)) { msg.Tint[i] = m.Tint; msg.Glow[i] = m.Glow; }
                    if (s.Shapes.TryGetValue(cell, out var sh)) { msg.Shape[i] = sh; }
                }

                i++;
            }
        }

        return msg;
    }

    /// <summary>One-shot migration per pad (#870): pre-object saves persisted the STAMPED hull as world
    /// block edits — delete any edits inside the parked ship's volume (incl. the old silhouette margin and
    /// foundation) and regenerate the affected chunks, so the old block hull doesn't stand inside the new
    /// object. The cleanup box also covers legally buildable ground (the margin ring beyond the pad
    /// reservation, and 8 blocks below it), and it used to run on EVERY placement — join, respawn, landing,
    /// ship switch — deleting the player's own builds beside their pad on each rejoin. Hence the persisted
    /// once-per-pad gate: a save that was already cleaned here never loses edits to this box again.</summary>
    private void CleanLegacyStampResidueOnce(LandedShip rec, LandingPad pad)
    {
        if (_meta.CreatedWithShipObjects)
        {
            return; // born after ship-as-object — this save never persisted a stamped hull anywhere
        }

        string key = $"{_world.LocationId}|shipresidue:{pad.CenterX}:{pad.CenterZ}";
        if (_meta.ShipResidueCleaned.Contains(key))
        {
            return;
        }

        _meta.ShipResidueCleaned.Add(key); // persisted by the next SaveAll (checkpoint/autosave/shutdown)

        var s = rec.Structure;
        var min = new Vector3i(rec.Origin.X - 4, rec.Origin.Y - 8, rec.Origin.Z - 4);
        var max = new Vector3i(rec.Origin.X + s.Width + 4, rec.Origin.Y + s.Height + 3, rec.Origin.Z + s.Length + 4);
        _repo.DeleteBlockEdits(_world.LocationId, min, max);
        _world.ForgetChunksIn(min, max);

        // Re-stream the affected chunks to everyone on this world so stale hull blocks vanish client-side.
        // Iterate in CHUNK coordinates: the old world-coordinate stride skipped chunks on the max faces
        // (only the single max corner was patched in), leaving clients with stale ghost blocks there.
        var minChunk = WorldConstants.WorldToChunk(min);
        var maxChunk = WorldConstants.WorldToChunk(max);
        var seen = new HashSet<ChunkCoord>();
        for (int cx = minChunk.X; cx <= maxChunk.X; cx++)
            for (int cy = minChunk.Y; cy <= maxChunk.Y; cy++)
                for (int cz = minChunk.Z; cz <= maxChunk.Z; cz++)
                {
                    seen.Add(WorldConstants.CanonicalChunk(new ChunkCoord(cx, cy, cz), _world.Circumference));
                }

        foreach (var session in JoinedInActiveWorld())
        {
            foreach (var coord in seen)
            {
                session.Streaming.SentChunks.Remove(coord);
            }
        }
    }

    /// <summary>The block a station cell stamps as (#1009) — the themed machine block whose WORLD function matches the
    /// station's. Station cells sit in the structure baseline (never minable), so the blocks' hardness/drops/flammability
    /// never apply. #3521: the mapping lives in <see cref="ShipCellBlocks.StationBlockKey"/>, shared with the wrecks built
    /// from a ship layout.</summary>
    private static string StationBlockKey(string station) => ShipCellBlocks.StationBlockKey(station);

    /// <summary>True when the player has stepped out of the ship — through the hatch, off the edge, or off the
    /// floor into the surrounding void. Used to turn "walk out the door in the in-space ship interior" into an EVA
    /// instead of a fall. #2120: "the ship" is its real cells, so walking through the hatch into an extension the
    /// owner built behind it stays inside (it used to eject into a spacewalk at the design box's edge).</summary>
    private bool SteppedOutOfShipHull(Vector3f pos)
    {
        var rec = CurLanded;
        if (!rec.Placed)
        {
            return false;
        }

        return !WithinShipExtents(rec, pos, 0.4f);
    }

    /// <summary>Sends the interactive ship stations of the active world. #2606: always a list — an EMPTY one where no
    /// ship is parked (a space station, a body the ship is not on). The client keeps the last list it was sent and
    /// draws the ship's room decor from it (the cockpit's hologram map, the medbay tank, the console terminals), so
    /// sending nothing left the previous ship's decor floating at its old coordinates inside a station.</summary>
    private void SendShipStations(PlayerSession session)
    {
        // The parked ship's stations plus the construction site's helm ("shipyard" — the commission prompt,
        // #948). Either may exist without the other: a fresh keel exists before any ship station change.
        var construction = ConstructionFor(session.State.PlayerId);
        var stations = _shipPlaced ? _stations.AsEnumerable() : Enumerable.Empty<(string Type, Vector3f Pos)>();
        if (construction is not null)
        {
            stations = stations.Concat(construction.Stations);
        }

        Send(session, new ShipStations
        {
            Stations = stations.Select(s => new NetShipStation
            {
                Type = s.Type,
                X = s.Pos.X,
                Y = s.Pos.Y,
                Z = s.Pos.Z,
            }).ToArray(),
        });
    }

    private List<(string Type, Vector3f Pos)> _stations => CurLanded.Stations;

    /// <summary>Test/diagnostic: the world position of a ship station, or null if absent.</summary>
    public Vector3f? StationPosition(string type)
    {
        foreach (var s in _stations)
        {
            if (s.Type == type)
            {
                return s.Pos;
            }
        }

        return null;
    }

    /// <summary>Handles using a ship station the player is standing next to (server-authoritative).</summary>
    public void UseStation(string playerId, string station)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null)
        {
            return;
        }

        var p = session.State;

        // #2723: a guest in a docked friend's ship looks only — the helm, the workshop, the hold, the bed and the medbay
        // there are the host's. Said plainly, instead of the "no such station here" the guest's own (absent) ship gives.
        if (IsVisitingShip(playerId))
        {
            Reject(session, "station", "@srv.visit.look_only");
            return;
        }

        // The construction site's helm: commission the self-built ship (#950). Runs before the aboard
        // check — an un-commissioned frame is intentionally never "aboard" (no free life support).
        if (station == "shipyard")
        {
            TryCommissionShip(session);
            return;
        }

        var pos = StationPosition(station);
        if (pos is null)
        {
            Reject(session, "station", "@srv.station.none");
            return;
        }

        if (!p.AboardShip || WrapDistSq(p.Position, pos.Value) > ShipStationReach * ShipStationReach)
        {
            Reject(session, "station", "@srv.station.too_far");
            return;
        }

        switch (station)
        {
            case "medbay":
                if (!_ship.HasModule("medbay"))
                {
                    Send(session, new ServerMessage { Text = "@srv.station.no_medbay" });
                    return;
                }

                p.Health = 100f;
                p.Oxygen = MaxOxygen(p);         // full is the worn tank's full — a flat 100 used to empty a big tank
                p.SuitEnergy = MaxSuitEnergy(p); // #2297: and the worn battery's
                SendPlayerState(session);
                Send(session, new ServerMessage { Text = "@srv.station.healed" });
                break;

            case "quarters":
                p.RespawnPoint = pos.Value;
                Send(session, new ServerMessage { Text = "@srv.station.quarters_set" });
                break;

            case "workshop":
                Send(session, new ServerMessage { Text = "@srv.station.workshop" });
                break;

            case "cargo":
                Send(session, new ServerMessage { Text = "@srv.station.cargo" });
                break;

            case "cockpit":
                // The cockpit is also the ship-repair console: push the current repair readout so the client
                // can offer "Repair ship" (hull + any EVA-carved hull cells). Material-only, own ship.
                SendShipRepairStatus(session);

                // Inside the ship while it floats in space, the cockpit is the helm: take it to fly again
                // (no take-off — you never landed). On a surface it's the star map / travel console.
                if (InShipInterior(session.State.PlayerId))
                {
                    ExitShipToFlight(session.State.PlayerId);
                }
                else
                {
                    Send(session, new ServerMessage { Text = "@srv.station.cockpit" });
                    SendStarMap(session);
                }

                break;

            case "console":
                // The command console (issue #463; used to be a silent no-op): the ship-status counterpart of the
                // cockpit WITHOUT the helm arm — no launch, just the repair readout. The client opens the Ship tab.
                SendShipRepairStatus(session);
                Send(session, new ServerMessage { Text = "@srv.station.console" });
                break;

            default:
                // Never let an unknown station id fail silently again (that's how the console no-op shipped):
                // log it and tell the player something instead of swallowing the press.
                _log.Info($"UseStation: unhandled station id '{station}' (player '{p.Name}').");
                Send(session, new ServerMessage { Text = "@srv.station.nothing:" + station });
                break;
        }
    }

    private void HandleUseStation(PlayerSession session, UseStationIntent intent)
        => UseStation(session.State.PlayerId, intent.Station);

    /// <summary>True if the world cell is protected because a parked ship rests on it: the pad ground
    /// directly under any ship's footprint cannot be mined out (the object must keep its foundation).
    /// The hull itself is no longer world blocks, so this guards only the ground — and, since #1710, only
    /// the ground the world put there. See <see cref="IsShipBlock"/>'s body for why.</summary>
    private bool IsShipBlock(Vector3i p)
    {
        foreach (var rec in _worlds.Active.LandedShips.Values)
        {
            if (!rec.Placed)
            {
                continue;
            }

            var s = rec.Structure;
            int dx = WorldConstants.WrapDeltaX(p.X - rec.Origin.X, _world.Circumference);
            if (dx >= -1 && dx <= s.Width
                && p.Z >= rec.Origin.Z - 1 && p.Z <= rec.Origin.Z + s.Length
                && p.Y < rec.Origin.Y && p.Y >= rec.Origin.Y - PadGroundProtectDepth)
            {
                // #1710: this box is the whole footprint, one cell wider on each side, nine blocks deep — and
                // it used to protect everything inside it regardless of what the cell was. A builder on her own
                // server could not remove two wooden doors she had placed beside her ship, and was told "Die
                // Schiffshülle kann nicht abgebaut werden" about a door on a planet. The foundation this guard
                // exists to keep is the ground the WORLD put there; a block the player carried in and placed is
                // hers to take out again. An owned edit on a cell that still holds a block is exactly that
                // (a mined cell would be air and would never reach here).
                return !_repo.HasPlayerBlockEdits(_world.LocationId, p, p);
            }
        }

        return false;
    }

    /// <summary>Test/diagnostic accessor: whether a world cell is protected ship structure/foundation.</summary>
    public bool IsProtectedShipBlock(int x, int y, int z) => IsShipBlock(new Vector3i(x, y, z));

    /// <summary>The ship anchor (floor-centre at pad-ground height) block, or default if no ship is placed.</summary>
    public Vector3i ShipAnchorBlock => AnchorOf(CurLanded);

    /// <summary>A specific player's ship anchor in the active world (test/inspection) — each player has
    /// their own ship at their own landing pad.</summary>
    public Vector3i ShipAnchorOf(string playerId) => AnchorOf(_worlds.Active.LandedFor(playerId));

    internal static Vector3i AnchorOf(LandedShip rec) => rec.Placed
        ? new Vector3i(rec.Origin.X + rec.Structure.Width / 2, rec.Origin.Y - 1, rec.Origin.Z + rec.Structure.Length / 2)
        : default;

    /// <summary>Test/diagnostic: a player's parked-ship origin and structure size (W,H,L) in the active world.</summary>
    public (Vector3i Origin, Vector3i Size) LandedShipBoundsForTest(string playerId)
    {
        var rec = _worlds.Active.LandedFor(playerId);
        return (rec.Origin, new Vector3i(rec.Structure.Width, rec.Structure.Height, rec.Structure.Length));
    }

    /// <summary>Test/diagnostic: the owner keys of every hull currently PLACED on the active world — a player
    /// id, a construction-site key, or "npc:&lt;id&gt;" for a landed trader (#1678).</summary>
    public IReadOnlyList<string> PlacedHullOwnersForTest()
        => _worlds.Active.LandedShips.Where(kv => kv.Value.Placed).Select(kv => kv.Key).ToList();

    /// <summary>Test/diagnostic: whether a block cell lies inside a ship interior (cell-centre probe).</summary>
    public bool ShipInteriorContainsCellForTest(int x, int y, int z)
        => ShipInteriorContains(new Vector3f(x + 0.5f, y + 0.5f, z + 0.5f));

    /// <summary>True if the position is within ANY player's parked-ship bounds in this world (so no one
    /// builds world blocks inside a ship, no flora/creatures spawn there, and standing inside any ship
    /// counts as "aboard"). <paramref name="exceptKey"/> leaves one parked ship out — #3221: a parked ship that grows
    /// is not in its own way.</summary>
    private bool ShipInteriorContains(Vector3f p, string? exceptKey = null) => HullAt(p, exceptKey) is not null;

    /// <summary>The placed hull whose interior holds the position (the same rule as <see cref="ShipInteriorContains"/>),
    /// or null — #4343: the hull whose stove is the player's cooking place.</summary>
    private LandedShip? HullAt(Vector3f p, string? exceptKey = null)
    {
        foreach (var (key, rec) in _worlds.Active.LandedShips)
        {
            // A construction site is deliberately NOT a ship interior: standing in the open frame must not
            // count as "aboard" (free life support before the hull is airtight, #950). World-block placement
            // inside the site is guarded separately (ConstructionContains). #4152: a mini event's object (a crate, a pod) is
            // no ship either — standing in it never counts as aboard (no ship air, no cargo).
            if (!rec.Placed || IsConstructionKey(key) || key == exceptKey || IsIncidentObjectKey(key))
            {
                continue;
            }

            // #2120: the design box always holds air; an extension the owner built only where it is sealed.
            if (LandedBoundsContain(rec, p) || (!IsNpcShipKey(key) && WithinShipExtents(rec, p, 0f) && InSealedShipAir(rec, p)))
            {
                return rec;
            }
        }

        return null;
    }

    /// <summary>A landed NPC trader's hull ("npc:&lt;id&gt;") — never grown by anyone, its box is all there is.</summary>
    private static bool IsNpcShipKey(string key) => key.StartsWith("npc:", System.StringComparison.Ordinal);

    /// <summary>
    /// The ground footprint a hull of this size occupies when stamped centred on a pad — the same
    /// <c>Center − size / 2</c> rule <see cref="PlaceLandedShip"/> and the landed-trader stamp both use.
    /// </summary>
    private static (int X, int Z) FootprintOriginFor(LandingPad pad, int width, int length)
        => (pad.CenterX - width / 2, pad.CenterZ - length / 2);

    /// <summary>
    /// True if a hull of this size stamped at this ground origin would overlap a hull already placed on this
    /// world by anyone other than <paramref name="exceptOwnerId"/> (#1678). Footprint only — two hulls on one
    /// pad always share the pad's surface height, and "same ground" is the condition that walls a player in.
    /// Wrap-aware on both seams: landing pad 0 sits at the world origin on every world, so a ship parked there
    /// has a NEGATIVE, unwrapped origin and a raw subtraction would miss the overlap entirely.
    /// Construction sites are skipped for the same reason they are not ship interiors: an open keel frame is
    /// meant to be walked into.
    /// </summary>
    private bool LandedFootprintTaken(int originX, int originZ, int width, int length, string exceptOwnerId)
    {
        int circ = _world.Circumference;
        foreach (var (key, other) in _worlds.Active.LandedShips)
        {
            if (!other.Placed || IsConstructionKey(key) || key == exceptOwnerId)
            {
                continue;
            }

            var o = other.Structure;
            int dx = WorldConstants.WrapDeltaX(other.Origin.X - originX, circ);
            int dz = WorldConstants.WrapDeltaZ(other.Origin.Z - originZ, circ);
            if (dx < width && -dx < o.Width && dz < length && -dz < o.Length)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The pad this player's hull may actually be stamped on (#1678): their claimed one when its footprint is
    /// clear, else the first pad whose footprint is clear (preferred order — dry ground before an islet before
    /// the seabed, #1621), which is then claimed. A world on which every pad is blocked keeps the original pad
    /// and logs it: an arrival must still be placed somewhere, and overlapping is better than not existing.
    /// </summary>
    private LandingPad ClearFootprintPadFor(PlayerSession session, LandingPad pad, int width, int length)
    {
        string ownerId = session.State.PlayerId;
        var (ox, oz) = FootprintOriginFor(pad, width, length);
        if (!LandedFootprintTaken(ox, oz, width, length, ownerId))
        {
            return pad;
        }

        foreach (var candidate in PadsByPreference(_world.LocationId, _landingPads, ownerId))
        {
            var (cx, cz) = FootprintOriginFor(candidate, width, length);
            if (LandedFootprintTaken(cx, cz, width, length, ownerId))
            {
                continue;
            }

            _log.Warn($"Pad {pad.Index} on '{_world.LocationId}' already carries another hull — parking '{session.State.Name}' on pad {candidate.Index} instead.");
            session.AssignedPadIndex = candidate.Index;
            session.AssignedBasePad = null; // #3069: re-homed off a base pad onto a communal one
            return candidate;
        }

        _log.Warn($"Every pad on '{_world.LocationId}' carries a hull — parking '{session.State.Name}' on pad {pad.Index} regardless.");
        return pad;
    }

    /// <summary>Whether a position lies within ONE parked ship's bounds (the hull box plus one cell of headroom).</summary>
    private bool LandedBoundsContain(LandedShip rec, Vector3f p)
    {
        var s = rec.Structure;
        double dx = WorldConstants.WrapDeltaX(p.X - rec.Origin.X, _world.Circumference); // longitude wraps
        return dx >= 0 && dx <= s.Width
            && p.Y >= rec.Origin.Y && p.Y <= rec.Origin.Y + s.Height + 1
            && p.Z >= rec.Origin.Z && p.Z <= rec.Origin.Z + s.Length;
    }

    /// <summary>
    /// True if a position is inside (or right against) a parked ship, so creatures and settlement
    /// NPCs can be kept from walking into the player's ship. Uses a small margin around the bounds;
    /// positions above the hull (flying creatures) are allowed to pass over.
    /// <paramref name="bodyRadius"/> widens the horizontal margin by an entity's own footprint (#1320):
    /// the server tracks a single point, so a titan whose centre sat 0.6 blocks outside the hull passed
    /// the plain test while its 2–3-block body filled the cabin.
    /// </summary>
    private bool EntityBlockedByShip(Vector3f p, float bodyRadius = 0f)
    {
        const float vm = 0.5f;
        float m = vm + bodyRadius;
        foreach (var rec in _worlds.Active.LandedShips.Values)
        {
            if (!rec.Placed)
            {
                continue;
            }

            var s = rec.Structure;
            double dx = WorldConstants.WrapDeltaX(p.X - rec.Origin.X, _world.Circumference);
            if (dx >= -m && dx <= s.Width + m
                && p.Y >= rec.Origin.Y - 1 - vm && p.Y <= rec.Origin.Y + s.Height + vm
                && p.Z >= rec.Origin.Z - m && p.Z <= rec.Origin.Z + s.Length + m)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// If the position sits inside (or against) a parked ship's hull bounds — the same volume
    /// <see cref="EntityBlockedByShip"/> guards — returns a point just beyond the NEAREST horizontal hull face
    /// (keeping the original height). Lets an entity that got enclosed — e.g. the ship was parked or grown
    /// over a wandering creature — be pushed back out of the cabin instead of staying stuck inside. Returns
    /// false (and leaves <paramref name="outside"/> = <paramref name="p"/>) when the position is clear of
    /// every parked ship. <paramref name="bodyRadius"/> is the same footprint widening as in
    /// <see cref="EntityBlockedByShip"/> (#1320), so a large body is pushed until it is clear of the hull.
    /// </summary>
    private bool TryPushOutsideShip(Vector3f p, out Vector3f outside, float bodyRadius = 0f)
    {
        const float vm = 0.5f;
        const float clear = 0.05f; // step a hair past the margin so the result is unambiguously outside
        float m = vm + bodyRadius;
        foreach (var rec in _worlds.Active.LandedShips.Values)
        {
            if (!rec.Placed)
            {
                continue;
            }

            var s = rec.Structure;
            double dx = WorldConstants.WrapDeltaX(p.X - rec.Origin.X, _world.Circumference);
            double dz = p.Z - rec.Origin.Z;
            if (dx < -m || dx > s.Width + m
                || p.Y < rec.Origin.Y - 1 - vm || p.Y > rec.Origin.Y + s.Height + vm
                || dz < -m || dz > s.Length + m)
            {
                continue; // not inside this ship
            }

            // Exit via the closest of the four horizontal faces (distance to step to clear each one).
            double toMinX = dx + m + clear;              // step toward -X
            double toMaxX = (s.Width + m + clear) - dx;  // step toward +X
            double toMinZ = dz + m + clear;              // step toward -Z
            double toMaxZ = (s.Length + m + clear) - dz; // step toward +Z
            double best = System.Math.Min(System.Math.Min(toMinX, toMaxX), System.Math.Min(toMinZ, toMaxZ));

            float ox = p.X, oz = p.Z;
            if (best == toMinX)
            {
                ox = (float)(p.X - toMinX);
            }
            else if (best == toMaxX)
            {
                ox = (float)(p.X + toMaxX);
            }
            else if (best == toMinZ)
            {
                oz = (float)(p.Z - toMinZ);
            }
            else
            {
                oz = (float)(p.Z + toMaxZ);
            }

            outside = new Vector3f(ox, p.Y, oz);
            return true;
        }

        outside = p;
        return false;
    }

    /// <summary>Tells the client where the ship stands so it can show a compass/minimap to it.</summary>
    private void SendShipPlacement(PlayerSession session)
    {
        if (_shipPlaced)
        {
            var a = AnchorOf(CurLanded);
            Send(session, new ShipPlacement { X = a.X + 0.5f, Y = a.Y, Z = a.Z + 0.5f });
        }
    }

    /// <summary>Derives the player's aboard state from their position; resends inventory/state on change.</summary>
    private void UpdateAboard(PlayerSession session)
    {
        // #2723: a guest in a docked friend's ship has no ship of their own in this world — the friend's hull decides,
        // exactly as for a visitor in a parked ship on a planet ("inside a parked hull").
        var visited = VisitedShipOf(session.State.PlayerId);
        if (!_shipPlaced && visited is null)
        {
            return; // no physical ship → keep the default aboard semantics (e.g. tests, ship disabled)
        }

        bool aboard = ShipInteriorContains(session.State.Position);
        if (aboard != session.State.AboardShip)
        {
            session.State.AboardShip = aboard;
            SendInventory(session);   // cargo is only included while aboard
            SendPlayerState(session);

            // #2120: stepping into an extension of your own ship that is not sealed — say why the air is gone.
            if (!aboard && InShipInterior(session.State.PlayerId) && WithinShipExtents(visited ?? CurLanded, session.State.Position, 0f))
            {
                Send(session, new ServerMessage { Text = "@srv.ship.extension_unsealed" });
            }
        }
    }
}
