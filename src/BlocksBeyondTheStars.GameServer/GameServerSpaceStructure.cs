// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// A small voxel structure floating in a space instance (item 20, "build in space"). Stage 1 (S1) seeds the
/// first one from the player's own ship design (the ship-editor voxel cells), so the flight view can render
/// the ship as a real 1:1 voxel mesh instead of the hand-built cube model. Later stages add player-built
/// stations and voxel asteroids.
///
/// It is its own tiny block grid — no world generation, no longitude wrap — held sparsely (only non-air
/// cells), plus a position in the flight scene. S1 only renders it (the player's own ship rides the live ship
/// pose, so its <see cref="Position"/> is informational); free-space block edits + collision arrive in S2.
/// </summary>
public sealed partial class SpaceStructure
{
    public string Id { get; set; } = string.Empty;
    public string Kind { get; set; } = "ship"; // ship | station | asteroid
    public string OwnerId { get; set; } = string.Empty;

    /// <summary>Display name (player-built stations) — shown on the star map + as the dock contact.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>True once a player station has been commissioned (has an airlock + min size) — it is then a
    /// boardable body on the star map + persisted (item 20 S4).</summary>
    public bool Boardable { get; set; }

    /// <summary>Position in the flight scene. For the owner's own ship the live ship pose overrides this.</summary>
    public Vector3f Position { get; set; }

    /// <summary>Design bounding-box size in blocks (used to centre the mesh on the ship pivot).</summary>
    public int Width { get; set; }
    public int Height { get; set; }
    public int Length { get; set; }

    /// <summary>The sparse block grid — only non-air cells are stored.</summary>
    public Dictionary<Vector3i, BlockId> Cells { get; } = new();

    /// <summary>Per-cell dye/glow colour (0xRRGGBB each; 0 = none) for cells that carry one. Authored ship
    /// designs (the ship editor) populate these; plain hulls leave them empty.</summary>
    public Dictionary<Vector3i, (int Tint, int Glow)> Mods { get; } = new();

    /// <summary>Per-cell packed shape + orientation (<c>ShapeCode.Pack</c>; 0 = cube) for shaped cells.</summary>
    public Dictionary<Vector3i, int> Shapes { get; } = new();

    /// <summary>The design-derived cells (hull/glass/lights/engines/station markers) snapshotted BEFORE the
    /// player's persisted edits apply. On-foot edits (landed ship + ship interior) may never mine these —
    /// the hull is not damageable and modules are not removable; only player-added blocks come out again.
    /// (The space EVA keeps its existing hull-mining rules for repairs.)</summary>
    public HashSet<Vector3i> Baseline { get; } = new();

    /// <summary>Interior station markers (medbay/cockpit/workshop/…) in structure-local cells.</summary>
    public List<(string Type, Vector3i Cell)> StationCells { get; } = new();

    /// <summary>Doorway base cells (sci-fi slide doors fill these openings) in structure-local coords.</summary>
    public List<Vector3i> DoorCells { get; } = new();

    /// <summary>Door kind per doorway cell ("slide"/"hinge"/"wood"/"energy"). Authored ships leave this
    /// empty — their doors all register as energy doors (item 35). A self-built ship records the kind of
    /// the door block the player actually placed, so a wooden/hinge door stays hand-operated (#1021).</summary>
    public Dictionary<Vector3i, string> DoorKinds { get; } = new();

    /// <summary>#2119: doorway cells the OWNER put a door into (not the design's own doors) → the wall axis the door
    /// was hung along (true = the leaf runs along X). Such a door is one block wide, can be picked up again, and is
    /// persisted as the door block in the cell's structure edit (the axis in the edit's shape field).</summary>
    public Dictionary<Vector3i, bool> PlacedDoorAxes { get; } = new();

    /// <summary>#2121: design cells the owner deliberately took out (a hull cell mined on a spacewalk to make room
    /// for an extension) — the ship's new design, not damage, so the repair never walls them up again.</summary>
    public HashSet<Vector3i> OwnerRemoved { get; } = new();

    /// <summary>Bumped on every cell or doorway change — the key of the cached extents + sealed air (#2120).</summary>
    public int Revision { get; set; }

    /// <summary>#2120: the cached sealed-air cells (structure-local) and the cell extents, valid for <see cref="AirRevision"/>.</summary>
    public HashSet<Vector3i>? SealedAir { get; set; }
    public Vector3i ExtentMin { get; set; }
    public Vector3i ExtentMax { get; set; }
    public int AirRevision { get; set; } = -1;

    /// <summary>The medbay heal-tank cell (respawn point), if the design carries one.</summary>
    public Vector3i? MedbayCell { get; set; }

    /// <summary>#1917: a generated station's hangar mouth — its centre in cell units (cell (x,y,z) spans x..x+1) and
    /// the horizontal direction pointing out of it. Only set on a station hull.</summary>
    public bool HasDock { get; set; }
    public float DockX { get; set; }
    public float DockY { get; set; }
    public float DockZ { get; set; }
    public int DockOutX { get; set; }
    public int DockOutZ { get; set; }

    public void Set(Vector3i pos, BlockId block)
    {
        SetCell(pos, block);
        AfterSet(pos); // #3612: the cached box, the shell and the derived delta follow
    }

    /// <summary>Sets a block together with its per-cell dye/glow + shape (authored ship cells).</summary>
    public void Set(Vector3i pos, BlockId block, int tint, int glow, int shape)
    {
        SetCell(pos, block);
        if (!block.IsAir)
        {
            if (tint != 0 || glow != 0)
            {
                Mods[pos] = (tint, glow);
            }
            else
            {
                Mods.Remove(pos);
            }

            if (shape != 0)
            {
                Shapes[pos] = shape;
            }
            else
            {
                Shapes.Remove(pos);
            }
        }

        AfterSet(pos);
    }

    /// <summary>The cell write itself (the block only — a plain block over a dyed cell keeps its dye, as it always did).</summary>
    private void SetCell(Vector3i pos, BlockId block)
    {
        Revision++;
        if (block.IsAir)
        {
            if (Cells.Remove(pos))
            {
                UntrackBox(pos);
            }

            Mods.Remove(pos);
            Shapes.Remove(pos);
        }
        else if (Cells.TryAdd(pos, block))
        {
            TrackBox(pos);
        }
        else
        {
            Cells[pos] = block;
        }
    }

    public BlockId Get(Vector3i pos) => Cells.TryGetValue(pos, out var b) ? b : BlockId.Air;
}

public sealed partial class GameServer
{
    /// <summary>#2162: the block a ship layout's <c>engine</c> element and the box ship's rear nozzles stamp as — the
    /// client's exhaust plumes are placed on it (they all sat on the rear door while engines stamped as carbon).</summary>
    internal const string EngineNozzleBlock = ShipCellBlocks.EngineNozzleBlock;

    /// <summary>S5: how close the suit must be to a static structure (asteroid/station) to mine/build on it —
    /// a coarse anti-grief range so you can't edit a body across the flight zone.</summary>
    private const float StructureEditRange = 40f;

    /// <summary>#685: per-cell EVA mining progress on voxel structures (asteroid ore), keyed by structure id +
    /// structure-local cell — the structure-space analogue of <c>_miningProgress</c>. An entry clears when its
    /// cell breaks or its structure is removed; a changed block id restarts from zero (same guard as the world
    /// path, B52).</summary>
    private readonly Dictionary<(string Id, Vector3i Cell), (ushort Block, float Progress)> _structureMiningProgress = new();

    /// <summary>Builds the served player's ship as a voxel <see cref="SpaceStructure"/> from its editor design
    /// (item 20, S1). Mirrors the block mapping the ground stamp uses (<see cref="StampShipLayout"/>) but writes
    /// into a standalone sparse grid instead of the planet world. Hatch/door cells render as holes. Ships with
    /// no designed layout fall back to a hollow hull box derived from the design's interior dimensions.</summary>
    private SpaceStructure BuildShipStructure(string ownerId)
        => _ship.IsCustom
            ? BuildCustomShipStructure("ship:" + ownerId, ownerId, _ship, commissioned: true, applyEdits: true)
            : _content.GetShip(_ship.ShipType) is { } design ? BuildShipStructureFrom("ship:" + ownerId, ownerId, design, persistEdits: true)
                : BuildUnresolvedShipStructure(ownerId); // #3520: a removed user ship (GameServerUserShips.cs)

    /// <summary>Builds a peaceful NPC trader's ship as a voxel structure straight from a ship-type key — no
    /// player owner, no persisted edits. Reuses the exact player-ship voxel pipeline so a trader renders 1:1
    /// as the real in-game ship of that type; new ship types in <c>data/ships.json</c> are picked up
    /// automatically (the NPC selection enumerates <see cref="GameContent.Ships"/>).</summary>
    private SpaceStructure BuildNpcShipStructure(string structureId, string shipTypeKey)
        => BuildShipStructureFrom(structureId, string.Empty,
            _content.GetShip(shipTypeKey) ?? _content.GetShip("starter"), persistEdits: false);

    // #427: layout ids already warned about (one line per layout+id, not one per cell per rebuild).
    private readonly HashSet<string> _warnedLayoutIds = new(StringComparer.Ordinal);

    private SpaceStructure BuildShipStructureFrom(string structureId, string ownerId, ShipDefinition? design, bool persistEdits)
    {
        var s = new SpaceStructure { Id = structureId, Kind = "ship", OwnerId = ownerId };

        // #3521: the blocks and the per-cell mapping are shared with the wreck built from the same layout (ShipCellBlocks).
        // #2162: engines are the real nozzle block (dark housing, glowing throat ring), not plain dark hull — the client
        // finds its exhaust plumes by it, and with carbon there it found none and parked every plume on the rear door.
        var palette = ShipCellPalette.From(_content);
        var wall = palette.Wall;
        var glass = palette.Glass;
        var glassClear = palette.GlassClear; // the cockpit's front screen (#1283)
        var nozzle = palette.Nozzle;
        var lightR = palette.LightRed;
        var lightG = palette.LightGreen;
        if (wall.IsAir)
        {
            return s; // no hull block in content → an empty structure (client keeps the cube model)
        }

        var layout = _content.GetShipLayout(design?.Layout);
        if (layout != null && layout.Cells.Count > 0)
        {
            s.Width = layout.Width;
            s.Height = layout.Height;
            s.Length = layout.Length;
            foreach (var cell in layout.Cells)
            {
                var p = new Vector3i(cell.X, cell.Y, cell.Z);
                var mapped = ShipCellBlocks.Map(cell, palette, _content);
                switch (mapped.Role)
                {
                    case ShipCellRole.Station:
                        // Station tiles: an interior interaction marker block + the gameplay anchor (ship-as-object:
                        // the structure IS the walkable ship everywhere now, so the stations live in it).
                        s.Set(p, mapped.Block);
                        s.StationCells.Add((cell.Id, p));
                        if (cell.Id == "medbay")
                        {
                            s.MedbayCell = p;
                        }

                        continue;
                    case ShipCellRole.Opening:
                        continue; // an open entry renders as a hole
                    case ShipCellRole.Door:
                        s.DoorCells.Add(p); // a server-authoritative slide door fills this opening
                        continue;
                }

                if (!mapped.CarriesModifiers)
                {
                    s.Set(p, mapped.Block); // glass, the lights, the engine nozzle
                    continue;
                }

                // Any block key (iron_wall, carbon cargo, …) renders as that block; unknown ids fall back to hull.
                // Authored dye/glow/shape ride along (the ship editor can tint + shape + orient any block).
                // #427: content validation rejects unknown ids at load, so this fallback should never fire —
                // if it does (a layout that bypassed the loader), say so once instead of stamping hull silently.
                if (mapped.UnknownId && _warnedLayoutIds.Add($"{layout.Key}:{cell.Id}"))
                {
                    _log.Warn($"Ship layout '{layout.Key}' cell ({cell.X},{cell.Y},{cell.Z}) has unknown block id '{cell.Id}' — stamping hull instead.");
                }

                s.Set(p, mapped.Block, mapped.Tint, mapped.Glow, mapped.Shape);
            }

            // Guarantee a flush, solid floor across the footprint (fills layout gaps) so the player never
            // falls out of the walkable interior — mirrors the old stamped-ship floor guarantee. Only
            // columns the hull actually encloses (a floor or roof cell) get filled: a non-rectangular plan
            // (the hammerhead's T-shape) must not grow floating floor tiles in the notches of its bounding
            // rect, and an exterior attachment (a nav light on a flank) must not grow one under itself.
            var footprint = ShipCellBlocks.FloorFootprint(layout);
            for (int fx = 0; fx < layout.Width; fx++)
                for (int fz = 0; fz < layout.Length; fz++)
                {
                    var fp = new Vector3i(fx, 0, fz);
                    if (footprint.Contains((fx, fz)) && s.Get(fp).IsAir)
                    {
                        s.Set(fp, wall);
                    }
                }

            StampQuartersBeds(s);
            FinishShipStructure(s, design, persistEdits, layout.RoomAccents);
            return s;
        }

        // No designed layout → a simple hollow hull box from the design's interior dims (matches StampShip's
        // box: a shell with a 3-wide rear hatch hole and a front window band).
        int halfX = System.Math.Max(2, (design?.InteriorWidth ?? 5) / 2);
        int halfZ = System.Math.Max(2, (design?.InteriorLength ?? 7) / 2);
        int height = System.Math.Max(3, design?.Height ?? 4);
        s.Width = halfX * 2 + 1;
        s.Height = height + 1;
        s.Length = halfZ * 2 + 1;
        for (int x = 0; x <= halfX * 2; x++)
            for (int y = 0; y <= height; y++)
                for (int z = 0; z <= halfZ * 2; z++)
                {
                    bool shell = x == 0 || x == halfX * 2 || y == 0 || y == height || z == 0 || z == halfZ * 2;
                    if (!shell)
                    {
                        continue; // hollow interior
                    }

                    // Rear hatch opening (a slide door fills it, see DoorCells below). THREE tall like every
                    // settlement doorway: the player capsule is 1.88 m and the grounded step-up sweep
                    // (stepOffset 0.6) needs that much headroom on top — a 2-tall hatch jammed the walk-out
                    // against the lintel until the player jumped (#211). Very low hulls keep a 2-tall hatch
                    // rather than cutting into the roof rim.
                    int doorTop = System.Math.Min(3, height - 1);
                    bool door = z == 0 && (x == halfX - 1 || x == halfX || x == halfX + 1) && y >= 1 && y <= doorTop;
                    if (door)
                    {
                        continue;
                    }

                    // Window panes at eye height: a band along the front (+Z) and both side walls (matching the
                    // old stamped box ship), so the cabin has proper windows to see out of.
                    bool frontWin = z == halfZ * 2 && y == 2 && x > 0 && x < halfX * 2;
                    bool sideWin = (x == 0 || x == halfX * 2) && y == 2 && z > 0 && z < halfZ * 2;
                    // The front band is the cockpit screen: clear glass so you can see out (#1283); side
                    // windows keep the frosted look (the ART_BIBLE "no clear holes in walls" rule).
                    s.Set(new Vector3i(x, y, z), frontWin ? glassClear : sideWin ? glass : wall);
                }

        // The rear hatch gets a real door (server-authoritative slide door at the opening's centre column).
        s.DoorCells.Add(new Vector3i(halfX, 1, 0));

        // Interior dressing (ported from the old stamped box ship): emissive ceiling panels down the roof
        // centre + cyan wall light strips above the window band, so the cabin reads as a lit sci-fi interior.
        var ceilingLight = _content.GetBlock("data_cache")?.NumericId ?? glass;
        for (int zc = 1; zc <= halfZ * 2 - 1; zc += 2)
        {
            s.Set(new Vector3i(halfX, height, zc), ceilingLight);
        }

        var stripCyan = _content.GetBlock("strip_light_cyan")?.NumericId ?? BlockId.Air;
        if (!stripCyan.IsAir && height >= 4)
        {
            for (int zc = 1; zc <= halfZ * 2 - 1; zc += 2)
            {
                s.Set(new Vector3i(0, 3, zc), stripCyan);
                s.Set(new Vector3i(halfX * 2, 3, zc), stripCyan);
            }
        }

        // Interior station markers on the floor (same placement as the old stamped box ship: corners + walls,
        // kept inside the shell). NOTE: the box ship's heal-tank/respawn stays at the CABIN CENTRE (MedbayCell
        // unset → the placement falls back to the centre), matching the old stamp's spawn point.
        void BoxStation(string type, int x, int z, string? blockKey = null)
        {
            var cell = new Vector3i(x, 1, z);
            s.Set(cell, _content.GetBlock(blockKey ?? StationBlockKey(type))?.NumericId ?? wall);
            s.StationCells.Add((type, cell));
        }

        // Keep the two rows just inside the hatch (z=1,2) free of station blocks: stations stamp as solid,
        // knee-high marker blocks, and medbay/quarters in the rear corners (z=1) flanked the 3-wide doorway,
        // leaving a single 1-wide lane the 0.86-wide player capsule snagged on unless dead-centred (#211).
        int rearRow = System.Math.Min(halfZ + 1, halfZ * 2 - 2); // deeper in the cabin, clear of the cockpit/console row
        BoxStation("medbay", 1, rearRow);
        BoxStation("cockpit", halfX, halfZ * 2 - 1);
        BoxStation("workshop", halfX * 2 - 1, halfZ);
        BoxStation("cargo", 1, halfZ);
        // The box cabin's quarters corner is hemmed in by the hull, the console and the workshop, so there is no
        // cell for the two-cell bed's foot half (#1941). It gets the one-cell wall bunk instead (#1942) — which
        // is what a cramped starter cabin should have had all along, rather than a bed tile on a cube.
        BoxStation("quarters", halfX * 2 - 1, rearRow, CrewBunkBlock);
        // No "lab" marker any more (#1074): research happens at the cockpit; the lab was an invisible
        // iron_wall cell that no authored layout or editor palette ever had.
        BoxStation("console", halfX * 2 - 1, halfZ * 2 - 1);

        // Exterior silhouette so the box reads as a SHIP from outside (bug fix): side wings, rear engine
        // nozzles, nav lights at the wingtips, and a raised glass cockpit canopy toward the front. (Cells may
        // be negative / beyond the hull box — the structure grid + client mesher handle that.)
        int wingY = System.Math.Max(1, height / 2);
        int cx = halfX;
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            for (int w = 1; w <= 2; w++) // span outward from each side wall
            {
                for (int zc = halfZ - 1; zc <= halfZ + 1; zc++) // a short chord around the middle
                {
                    int wx = sgn < 0 ? -w : halfX * 2 + w;
                    s.Set(new Vector3i(wx, wingY, zc), wall);
                }
            }

            // Rear engine nozzles, just behind the rear wall at the TRUE corners (x=0 / x=2·halfX).
            // They must stay clear of the 3-wide rear hatch gap (x = halfX-1 .. halfX+1): at halfX∓1 they sat
            // inside the doorway on a 5-wide hull, pinching the exit to a single centre lane the player had to
            // hit exactly or jump (#181, #211). The real nozzle block (#2162), so the plumes sit on them.
            s.Set(new Vector3i(sgn < 0 ? 0 : halfX * 2, 1, -1), nozzle);

            // Wingtip nav lights: red to port (-X), green to starboard (+X).
            s.Set(new Vector3i(sgn < 0 ? -2 : halfX * 2 + 2, wingY, halfZ), sgn < 0 ? lightR : lightG);
        }

        // Raised glass cockpit canopy on top toward the front.
        s.Set(new Vector3i(cx, height + 1, halfZ * 2 - 1), glassClear);
        s.Set(new Vector3i(cx, height + 1, halfZ * 2 - 2), glassClear);

        FinishShipStructure(s, design, persistEdits);
        return s;
    }

    /// <summary>
    /// Turns each quarters marker into the real TWO-CELL bed (#1941). Station cells stamp as plain cubes, so the
    /// cabin's bed was the bed tile painted on all six faces ever since the two-cell bed arrived (#1846) — a
    /// player report called it "the old bed block". The marker cell becomes the head half and keeps its station
    /// anchor; the foot half goes on a free floor cell beside it that is not a station, not the medbay walkway a
    /// respawning player lands on, and not inside a doorway corridor. A cabin with no such cell (the starter
    /// box's quarters corner) keeps its single cell.
    /// </summary>
    private void StampQuartersBeds(SpaceStructure s)
    {
        var bed = _content.GetBlock(StationBlockKey("quarters"))?.NumericId ?? BlockId.Air;
        if (bed.IsAir)
        {
            return;
        }

        var stations = s.StationCells.Select(c => c.Cell).ToHashSet();
        var corridors = DoorwayCorridorCells(s);
        var healFeet = ShipArrival.BesideMedbay(s);

        foreach (var (type, head) in s.StationCells)
        {
            if (type != "quarters" || s.Get(head) != bed)
            {
                continue;
            }

            Vector3i? best = null;
            int bestWalls = -1;
            foreach (var (dx, dz) in BedFootSteps)
            {
                var foot = new Vector3i(head.X + dx, head.Y, head.Z + dz);
                if (!s.Get(foot).IsAir ||                                      // the cell must be free …
                    s.Get(new Vector3i(foot.X, foot.Y - 1, foot.Z)).IsAir ||   // … with a floor under it
                    stations.Contains(foot) || corridors.Contains(foot) ||
                    (healFeet.HasValue && healFeet.Value.Equals(foot)))
                {
                    continue;
                }

                // Prefer a spot along a wall or in a corner, so the bed never grows into the middle of the cabin.
                int walls = BedFootSteps.Count(step =>
                    !s.Get(new Vector3i(foot.X + step.X, foot.Y, foot.Z + step.Z)).IsAir);
                if (walls > bestWalls)
                {
                    bestWalls = walls;
                    best = foot;
                }
            }

            if (best is not { } footCell)
            {
                continue; // no room for the foot half — the cabin keeps its one-cell bed
            }

            int yaw = ShapeCode.YawToward(footCell.X - head.X, footCell.Z - head.Z);
            s.Set(head, bed, 0, 0, ShapeCode.Pack(BlockShape.BedHead, yaw));
            s.Set(footCell, bed, 0, 0, ShapeCode.Pack(BlockShape.BedFoot, yaw));
        }
    }

    private static readonly (int X, int Z)[] BedFootSteps = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    /// <summary>The cells at door height that must stay walkable: a doorway's air gap plus the approach rows on
    /// each side, mirroring the clearance rule the ship-layout tests enforce (#211). Only the door's own level is
    /// collected — that is where furniture would stand.</summary>
    private static HashSet<Vector3i> DoorwayCorridorCells(SpaceStructure s)
    {
        var cells = new HashSet<Vector3i>();
        foreach (var door in s.DoorCells)
        {
            bool xJamb = !s.Get(new Vector3i(door.X - 1, door.Y, door.Z)).IsAir
                         || !s.Get(new Vector3i(door.X + 1, door.Y, door.Z)).IsAir;
            bool zJamb = !s.Get(new Vector3i(door.X, door.Y, door.Z - 1)).IsAir
                         || !s.Get(new Vector3i(door.X, door.Y, door.Z + 1)).IsAir;
            bool axisX = door.Z == 0 || (xJamb && !zJamb) || (!(zJamb && !xJamb) && xJamb);
            int[] walk = door.Z == 0 ? new[] { -1, 0, 1, 2 } : new[] { -2, -1, 0, 1, 2 };

            bool SolidAtGap(int g) => !s.Get(axisX ? new Vector3i(g, door.Y, door.Z) : new Vector3i(door.X, door.Y, g)).IsAir;

            int centre = axisX ? door.X : door.Z;
            int lo = centre, hi = centre;
            for (int step = 1; step <= 3 && !SolidAtGap(centre - step); step++) { lo = centre - step; }
            for (int step = 1; step <= 3 && !SolidAtGap(centre + step); step++) { hi = centre + step; }

            for (int g = lo; g <= hi; g++)
            {
                foreach (int dw in walk)
                {
                    cells.Add(axisX ? new Vector3i(g, door.Y, door.Z + dw) : new Vector3i(door.X + dw, door.Y, g));
                }
            }
        }

        return cells;
    }

    /// <summary>Common ship-structure finish: paints the per-room floor accents, hangs the per-room ceiling
    /// lamps, lays the <paramref name="design"/>'s trim over the hull (#4762), snapshots the protected design baseline (hull + modules — never minable on foot), then (for a
    /// player's own ship) applies the player's persisted edits on top (added blocks; in-space EVA hull
    /// repairs/removals). NPC trader ships pass <paramref name="persistEdits"/> = false: they have no owner
    /// and no per-cell deltas to load. <paramref name="roomAccents"/> = false (#4433: a layout that authors its own deck,
    /// <see cref="ShipLayout.RoomAccents"/>) leaves the floor as the layout has it.</summary>
    private void FinishShipStructure(SpaceStructure s, ShipDefinition? design, bool persistEdits, bool roomAccents = true)
    {
        if (roomAccents)
        {
            PaintStructureAccents(s);
        }

        PlaceInteriorLights(s);
        LayShipTrim(s, design);
        s.SnapshotDesign();
        HullHatches.Adopt(s); // #4669: the design's own doors, before the owner's edits are laid over them
        if (persistEdits)
        {
            ApplyPersistedShipEdits(s);
        }
    }

    /// <summary>Room-identity pass (ship-as-object port of the stamped PaintStationAccents): a 3×3 accent
    /// pad in the floor layer under each station marker so the rooms read at a glance. Only recolours
    /// existing solid floor cells, never air — and never a station tile (#4433: a station stacked on another one has
    /// that station, not a floor, under it; it gets no pad).</summary>
    private void PaintStructureAccents(SpaceStructure s)
    {
        var stationCells = s.StationCells.Select(c => c.Cell).ToHashSet();
        foreach (var (type, cell) in s.StationCells)
        {
            if (stationCells.Contains(new Vector3i(cell.X, cell.Y - 1, cell.Z)))
            {
                continue; // stacked on another station
            }

            string? accentKey = type switch
            {
                "medbay" => "medbay_panel",
                "cockpit" or "console" => "lab_panel",
                "cargo" => "cargo_floor",
                "workshop" => "engine_panel",
                "quarters" => "metal_panel",
                _ => null,
            };

            if (accentKey == null || _content.GetBlock(accentKey) is not { } accent)
            {
                continue;
            }

            for (int x = cell.X - 1; x <= cell.X + 1; x++)
                for (int z = cell.Z - 1; z <= cell.Z + 1; z++)
                {
                    var p = new Vector3i(x, cell.Y - 1, z);
                    if (!s.Get(p).IsAir && !stationCells.Contains(p))
                    {
                        s.Set(p, accent.NumericId);
                    }
                }
        }
    }

    /// <summary>Interior lighting pass: hangs a ceiling lamp over every station marker, so each room of a
    /// multi-room ship carries its own light source. Before this, NO authored layout held a single interior
    /// light — every light cell in the layouts is an exterior nav light — and a room only looked lit where
    /// that nav-light glow happened to bleed in through a window (glass passes the mesher's propagated block
    /// light), which is why the Hammerhead's bridge was lit and its rear compartments were not (#776).
    /// Station cells are the ship's room anchors (the accent pass above keys off the same list), so this
    /// covers every authored layout, the code-box starter hull and any ship a player builds in the editor,
    /// without touching the hand-tuned layout JSON. Only ever fills AIR: hull, cargo and stations stay put.
    /// #2816: in the living rooms (<see cref="IsWarmRoom"/>) the same lamp is dyed <see cref="WarmLampTint"/> — a dye on a
    /// light source recolours both its face and its light (#1126) — so it reads as a warm-white lamp; the working rooms
    /// keep the cool white. (A hanging strip-light cube read as a brown block from below.) The pass is part of the
    /// rebuilt baseline, so an existing ship picks the warm lamps up on its next build too — and a lamp the owner mined
    /// or replaced stays as they left it (their edit is re-applied).</summary>
    private void PlaceInteriorLights(SpaceStructure s)
    {
        if (_content.GetBlock("light_white") is not { } lamp)
        {
            return;
        }

        const int MaxRoomHeight = 8; // bounds the ceiling scan on an open-topped or malformed hull

        foreach (var (type, cell) in s.StationCells)
        {
            // Scan up to this room's ceiling and hang the lamp in the air cell right below it. Scanning beats
            // using the structure height: it stays correct under a low wing, a raised canopy or a second deck.
            int y = cell.Y;
            while (y < cell.Y + MaxRoomHeight && s.Get(new Vector3i(cell.X, y + 1, cell.Z)).IsAir)
            {
                y++;
            }

            // Needs real headroom: the player capsule is 1.88 m, so a lamp at the station's own head height
            // would sit in the walkway. A room that low simply keeps the flat indoor fill instead.
            var lampCell = new Vector3i(cell.X, y, cell.Z);
            if (y <= cell.Y + 1 || !s.Get(lampCell).IsAir)
            {
                continue;
            }

            s.Set(lampCell, lamp.NumericId, IsWarmRoom(type) ? WarmLampTint : 0, 0, 0);
        }
    }

    /// <summary>#2816: the rooms a crew lives in — quarters, medbay, workshop, cargo — are lit warm; the cockpit and the
    /// console stay in the cool tech light of a working room (room identity, docs/developer/ART_BIBLE.md).</summary>
    internal static bool IsWarmRoom(string station) => station is "quarters" or "medbay" or "workshop" or "cargo";

    /// <summary>#2816: the warm-white dye of a living room's ceiling lamp — the palette's warm white swatch (#2826).</summary>
    internal const int WarmLampTint = 0xFFD8A8;

    /// <summary>Re-applies the player's persisted hull edits (item 20 S4 durable save) on top of the
    /// freshly rebuilt ship voxel baseline, so mined-out / built-on cells survive a server restart and
    /// re-entry into space — and, ship-as-object, carry into the landed ship + walkable interior too.
    /// Only player deltas are stored (mirrors the per-cell planet block-edit model), keeping it
    /// lightweight. An edit setting a cell to air is honoured via <see cref="SpaceStructure.Set"/>.</summary>
    private void ApplyPersistedShipEdits(SpaceStructure s)
    {
        var hatches = s.Hatches;
        s.Hatches = null; // #4669: measured once, when the hull is complete
        foreach (var edit in _repo.LoadStructureEdits(StructureEditStoreId(s)))
        {
            var pos = edit.WorldPosition;
            if (HullHatches.IsRecord(pos))
            {
                hatches?.LoadRecord(pos, edit.Shape, edit.Tint); // #4669: a hatch the owner took out or hung elsewhere
                continue;
            }

            // #2119: a door the owner built is a doorway, not a voxel — the cell stays air and a real door hangs in it.
            if (edit.Block != BlockId.AirValue && _content.BlockById(new BlockId(edit.Block)) is { } def && DoorBlocks.IsDoorBlock(def.Key))
            {
                s.Set(pos, BlockId.Air);
                AddPlacedShipDoor(s, pos, DoorBlocks.KindForBlock(def.Key), edit.Shape != PlacedDoorAxisZ);
                continue;
            }

            RemovePlacedShipDoor(s, pos); // a later edit on a door's cell (picked up, built over) ends the door
            if (edit.Block == BlockId.AirValue && edit.Shape == OwnerRemovedMark)
            {
                s.OwnerRemoved.Add(pos); // #2121: taken out on purpose, not by a hit
            }
            else
            {
                s.OwnerRemoved.Remove(pos);
            }

            // With the form (#1943) — and always AS STORED, so an edit on a cell the builder shaped (the foot
            // half of the cabin bed, #1941) replaces that form instead of inheriting it. The dye too (#4344): an edit
            // stored before it reads as undyed, exactly what it showed.
            bool air = edit.Block == BlockId.AirValue;
            if (s.Trim?.IsDesignRow(pos, new HullLook(edit.Block, edit.Tint, edit.Glow, edit.Shape)) == true)
            {
                continue; // #4762: a repaired cell of the plain or the trimmed design: the hull already has it as it looks today
            }

            s.Set(pos, new BlockId(edit.Block), air ? 0 : edit.Tint, air ? 0 : edit.Glow, air ? 0 : edit.Shape);
        }

        s.Hatches = hatches;
        hatches?.Sync();
        hatches?.TakeChanges(); // nobody has seen this ship yet
    }

    /// <summary>Persistence id of a ship structure's per-cell deltas. Historically all of a player's ships
    /// shared one delta set under the runtime structure id ("ship:&lt;pid&gt;") — switching ships re-applied
    /// the same edits onto a different design. Deltas are now scoped per SHIP: the fleet's "default" ship
    /// keeps the legacy id (old saves keep their edits), every other ship gets its own
    /// "ship:&lt;pid&gt;#&lt;shipId&gt;" row.</summary>
    private string StructureEditStoreId(SpaceStructure s)
    {
        if (s.Kind != "ship" || string.IsNullOrEmpty(s.OwnerId))
        {
            return s.Id;
        }

        string shipId = FindSessionByPlayerId(s.OwnerId)?.ActiveShipId ?? ShipId;
        return shipId == ShipId ? s.Id : s.Id + "#" + shipId;
    }

    /// <summary>#2219: a block that only works in a WORLD's block grid. The bio lab is found by scanning the chunk
    /// grid around the player, and everything the Crystal Net keeps a device row for gets its function from the
    /// world place handler or from the world it stands in: a device registers its net cell there, a radio beacon and
    /// a beam pad their named entry, a water spout and a thumper are started there, a sentry post fires only for the
    /// base that powers it, an energy gate holds back the animals of a world and a hydro tray is the bed a crop grows
    /// on. A ship is a structure OBJECT whose cells sit in no world grid, so aboard such a block stands there without
    /// a prompt, a menu or a function: it is decoration. A conduit and a lamp are not named here: a conduit does
    /// nothing by itself anywhere, and a lamp shines in a cabin as it does on the ground.</summary>
    private static bool NeedsWorldGrid(BlockDefinition def)
        => def.Key == BioItems.Lab
           || (CrystalNetRules.NeedsRow(CrystalNetRules.KindOf(def)) && !CrystalNetRules.IsPlainBlockPort(CrystalNetRules.KindOf(def)));

    /// <summary>Tells the builder that the block just built into a SHIP is only decoration there (#2219, see
    /// <see cref="NeedsWorldGrid"/>). Players furnish their ships with exactly these blocks, so a ship takes them
    /// like any other block — the cell is written and the item is used — and VEGA says once where the block does
    /// its job: once per player, not once per block kind. Every path that turns a placed item into a ship cell
    /// calls this once the block is accepted and paid for: the landed ship and its walkable interior, the spacewalk
    /// on the own hull, the keel's construction site and the commissioned self-built ship. A station is no ship: it
    /// becomes a world when it is boarded and has its own rule (<see cref="RefusedOnStationSpacewalk"/>). A crafting
    /// station's block (a forge, a workbench …) gets its own notice (<see cref="NoteShipStationBlock"/>, #2585);
    /// <paramref name="ship"/> is the ship the block went into when that is not the player's active one (the keel's
    /// construction site).</summary>
    private void NoteShipDecor(PlayerSession session, BlockDefinition def, ShipState? ship = null)
    {
        NoteShipStationBlock(session, def, ship ?? ShipOf(session));
        NoteShipPost(session, def); // #3087: a mission board works aboard, a trading post stays decoration

        if (!NeedsWorldGrid(def) || CrystalNetRules.WorksAboard(CrystalNetRules.KindOf(def)))
        {
            return; // #2268: a switch, a gate, a lamp … works aboard the own ship (once it is parked or walked)
        }

        // The once-flag of a VEGA hint, but sent as a system line (kind 3): a player who switched VEGA's hints off
        // still has to learn why the block does nothing — a muted hint would burn the flag unseen.
        // #2248: aboard, the lab is the ship's bio lab MODULE. With the module fitted the lab already works in the
        // cabin (at the workshop station), so there is nothing to explain; without it the line names the module instead
        // of only saying "decoration".
        bool lab = def.Key == BioItems.Lab;
        if (lab && ShipOf(session).HasModule(BioItems.LabModule))
        {
            return;
        }

        var p = session.State;
        if (p.Milestones.Add(ShipDecorMilestone))
        {
            _repo.SavePlayer(p);
            SendVegaLine(session, lab ? "vega.hint.ship_decor_bio_lab" : "vega.hint.ship_decor", 3);
        }
    }

    private const string ShipDecorMilestone = "vega:hint:ship_decor";

    /// <summary>
    /// #2585: a crafting station's BLOCK built into a ship — a forge, a workbench, a detoxifier, a matter forge, a
    /// decontaminator — is decoration there as well: aboard, crafting asks for the ship's MODULE only
    /// (<see cref="StationAvailable(PlayerState, ShipState, CraftingStation)"/>, #2248). A player who built a forge right
    /// beside the cabin's workbench to make titanium plates heard nothing, and the plates still would not come. So while
    /// <paramref name="ship"/> lacks the module that does the block's job, VEGA names that module — once per block kind
    /// (<c>vega:hint:ship_station:&lt;block&gt;</c>), not under the shared decoration flag, so a forge after a bio lab is
    /// still explained. A system line (kind 3), like the decoration notice: muted hints must not burn the flag unseen.
    /// With the module fitted the block is a harmless second station and nothing is said; the campfire and the algae
    /// tank have no module (the craft refusal says they work on a world). The build itself is never refused.
    /// </summary>
    private void NoteShipStationBlock(PlayerSession session, BlockDefinition def, ShipState ship)
    {
        if (StationModuleForBlock(def.Key) is not { } moduleKey || ship.HasModule(moduleKey))
        {
            return;
        }

        var p = session.State;
        if (p.Milestones.Add(ShipStationMilestonePrefix + def.Key))
        {
            _repo.SavePlayer(p);
            SendVegaLine(session, "vega.hint.ship_station_module", 3,
                LocalizedName(session.Locale, _content.GetShipModule(moduleKey)?.NameKey, moduleKey));
        }
    }

    private const string ShipStationMilestonePrefix = "vega:hint:ship_station:";

    /// <summary>#2219: a block the world place handler has to REGISTER before it does anything — a conduit and every
    /// Crystal Net device (their net cell), a radio beacon and a beam pad (their named entry), a water spout and a
    /// thumper (their start). A station's spacewalk build is stamped into the deck block by block when the station
    /// is boarded, without that handler, so such a block stood on the deck and did nothing: a conduit did not
    /// conduct (and a conduit laid beside it later did not pick it up), a switch had no menu, a beacon was no
    /// waypoint. A lamp, a sentry post, an energy gate and a hydro tray are read from the block grid wherever they
    /// stand, and a conduit laid beside them finds them as ports, so they are built on a spacewalk as before — and
    /// so is the bio lab, which the deck's grid scan finds.</summary>
    private static bool NeedsWorldPlaceHandler(BlockDefinition def)
        => CrystalNetRules.KindOf(def) is var kind && kind != CrystalDeviceKind.None && !CrystalNetRules.IsPlainBlockPort(kind); // #2261: a fire, a field, a bed work by themselves

    /// <summary>Refuses a block that would be dead on the deck when it is built onto a station from OUTSIDE (#2219,
    /// see <see cref="NeedsWorldPlaceHandler"/>), before anything is consumed, with a line that says to build it
    /// aboard — there the world place handler takes it, and tells the builder when a block (the caller, the clone
    /// tank) needs a planet under it.</summary>
    private bool RefusedOnStationSpacewalk(PlayerSession session, BlockDefinition def)
    {
        if (!NeedsWorldPlaceHandler(def))
        {
            return false;
        }

        Reject(session, "structure", "@srv.station.block_needs_deck");
        return true;
    }

    /// <summary>Places or mines one cell on a voxel structure during an EVA spacewalk (item 20 S2) — the
    /// free-space analogue of <see cref="HandlePlace"/>/<see cref="HandleMine"/>, scoped to the structure's own
    /// sparse grid. S2 only lets you edit your OWN ship (other ships + game stations are protected in S5), and
    /// trusts the client's voxel ray-march for aim/reach (server-side reach is S5 hardening). Edits live in the
    /// instance's structure (persisted across re-entry while you stay in space; durable save is S4).</summary>
    private void HandleStructureEdit(PlayerSession session, StructureEditIntent intent)
    {
        var p = session.State;
        if (!intent.Mine && CarriedContents.HasRecord(intent.ItemKey))
        {
            // #3098: a structure cell is no world crate — a packed transport crate built into a hull would lose what it
            // carries. It is unpacked where crates work: on the ground, in a base, aboard a station.
            Reject(session, "structure", "@srv.carried.unpack_in_world");
            return;
        }

        if (!_playerInstance.TryGetValue(p.PlayerId, out var iid) || !_spaceInstances.TryGetValue(iid, out var instance))
        {
            // Not in space → on foot: edit YOUR parked ship (landed world / walkable ship interior).
            HandleLandedShipEdit(session, intent);
            return;
        }

        if (!p.InEva)
        {
            Reject(session, "structure", "@srv.structure.eva_only");
            return;
        }

        if (!instance.Structures.TryGetValue(intent.StructureId, out var s))
        {
            Reject(session, "structure", "@srv.structure.none");
            return;
        }

        // S2/S3: you may mine your OWN ship or any asteroid; placing is only on your own ship. Other players'
        // ships + game stations stay protected (S5). A derelict wreck (#1664) and a debris fragment (#2353) are
        // ownerless salvage: hand-mine them like a rock.
        bool isAsteroid = s.Kind is "asteroid" or "wreck" or "debris";
        bool isOwn = s.OwnerId == p.PlayerId; // your own ship or your own station
        // Allies co-own each other's STATIONS (build/mine the floating structure), but never each other's ship —
        // the ship stays owner-only by design, so the alliance grant is scoped to station structures.
        bool isAlliedStation = !isOwn && s.Kind == "station" && AreAllied(s.OwnerId, p.PlayerId);
        // #2634: a derelict station is nobody's — mined (like salvage, by tool and hardness) and patched by anyone.
        bool isDerelict = s.Kind == "station" && IsGeneratedDerelictId(s.Id);
        if (!isAsteroid && !isOwn && !isAlliedStation && !isDerelict)
        {
            Reject(session, "structure", "@srv.structure.own_only");
            return;
        }

        // S5 hardening: a static structure (asteroid/station) has a real world position — require the suit to be
        // near it, so you can't mine/build across the whole zone. (The own ship rides the pilot, so skip it.)
        // #3612: measured to the edited cell where the flight view draws it — a giant hull is worked along its whole length, and
        // its far end is out of reach from its middle (a small structure keeps its centre measure, InStructureEditRange).
        if (s.Kind != "ship")
        {
            var suit = PilotPositionIn(instance, p.PlayerId); // #994: range from THIS pilot's suit/ship
            if (!InStructureEditRange(s, suit, new Vector3i(intent.X, intent.Y, intent.Z), StructureEditRange))
            {
                Reject(session, "structure", "@srv.structure.too_far");
                return;
            }
        }

        var pos = new Vector3i(intent.X, intent.Y, intent.Z);
        if (intent.Mine)
        {
            // Ship MODULES (station markers) are never removable — not even on an EVA hull pass.
            if (s.Kind == "ship" && s.StationCells.Any(sc => sc.Cell == pos))
            {
                Reject(session, "structure", "@srv.structure.module_fixed");
                return;
            }

            var existing = s.Get(pos);

            // #2119: a door the owner built into the ship comes out again on a spacewalk too.
            if (existing.IsAir && isOwn && s.Kind == "ship" && PlacedDoorCovering(s, pos) is { } shipDoor)
            {
                if (TakeShipDoor(session, s, shipDoor))
                {
                    ResendShipDesignToInstance(instance, s, p.PlayerId);
                }

                return;
            }

            // #2607: …and so does a door built into a station (the owner's or an ally's).
            if (existing.IsAir && s.Kind == "station" && PlacedDoorCovering(s, pos) is { } stationDoor)
            {
                TakeStationDoor(session, instance, s, stationDoor);
                return;
            }

            if (existing.IsAir)
            {
                Reject(session, "structure", SpacewalkDesignDoorRefusal(s, pos) ?? "@srv.structure.nothing"); // #4430, #4431
                return;
            }

            var def = _content.BlockById(existing);

            // #685: asteroid ore obeys the same rules as planet mining — tool gating + hardness accumulated
            // over several hits (a single click used to pop ANY block bare-handed, titanium included). Own-ship
            // and station editing stays instant by design: that is construction UX, not resource gathering.
            // #2634: a derelict's hull is salvage, not your construction — it is mined like the same block aboard.
            if (isAsteroid || isDerelict)
            {
                if (def is null || !def.Mineable)
                {
                    Reject(session, "structure", "@srv.mine.not_mineable");
                    return;
                }

                var tool = ActiveTool(p);
                if (!ToolCanMine(tool, def))
                {
                    NoteTierGate(session, def);
                    Reject(session, "structure", WrongToolReason(session, def));
                    return;
                }

                // Powered drills draw suit energy per swing on asteroid ore too (#796) — same rule as
                // planet mining. Own-ship and station editing below stays free: construction, not mining.
                if (tool.EnergyPerUse > 0f)
                {
                    if (p.SuitEnergy < tool.EnergyPerUse)
                    {
                        Reject(session, "structure", "@no_energy");
                        return;
                    }

                    p.SuitEnergy -= tool.EnergyPerUse;
                    SendPlayerState(session);
                }

                float hardness = System.Math.Max(0.2f, def.Hardness);
                float power = SwingMiningPower(tool); // #3725: the same rule as on a planet
                float prior = _structureMiningProgress.TryGetValue((s.Id, pos), out var prev) && prev.Block == existing.Value
                    ? prev.Progress
                    : 0f;
                float progress = prior + power;
                if (progress + 0.0001f < hardness)
                {
                    _structureMiningProgress[(s.Id, pos)] = (existing.Value, progress);
                    Send(session, new StructureMiningProgress
                    {
                        StructureId = s.Id,
                        X = pos.X,
                        Y = pos.Y,
                        Z = pos.Z,
                        Fraction = progress / hardness,
                    });
                    return;
                }
            }

            // #685 (mirrors #600): make sure the drops fit BEFORE clearing the cell — the cell used to be
            // cleared first, so a full inventory silently ate the ore. Refusing the break is the lossless
            // option; accumulated progress stays banked, so the block falls on the next hit once there is room.
            var pool = new MaterialPool(_content, p, _ship);
            var yield = def is null ? null : EvaHullCellYield(s, def, pos).ToList(); // #4344: read before the cell is cleared
            if (def is { Drops.Count: > 0 } && yield is not null && !pool.CanFit(yield)) // the shaped, dyed item needs its own slot
            {
                Reject(session, "structure", "@inventory_full");
                return;
            }

            _structureMiningProgress.Remove((s.Id, pos));
            var boxBefore = s.Kind == "station" ? CellBox(s) : default;
            s.Set(pos, BlockId.Air);

            // item 20 S4 durable save: a hull cell the owner mined out persists as a per-cell delta (only
            // player changes are stored), so the edit survives a server restart + re-entry into space.
            if (s.Kind == "ship")
            {
                // #2121: the owner took it out on purpose — the new design, never "damage" for the repair.
                _repo.SetStructureBlock(StructureEditStoreId(s), pos, BlockId.AirValue, OwnerRemovedMark);
                s.OwnerRemoved.Add(pos);
            }
            else if (s.Kind == "station")
            {
                // #2607: the interior loses the block now, and the persisted build too — a commissioned station's mined
                // cell was saved only with the next build, so a restart in between brought the block back.
                MirrorStationCellOutside(s, pos, BlockId.Air);
                if (s.Boardable && !PersistIfDerelict(s)) // #2634: a derelict keeps its own row (it has no host body)
                {
                    PersistStation(instance, s);
                }

                PublishDerelictHullToOtherOrbits(instance, s, pos, BlockId.AirValue);
            }

            PersistSpaceWreckCell(s, pos); // #4438: a claimable wreck keeps the cell out (no-op for every other structure)

            // Bank the mined block's drops (ore from asteroids; rebuild materials from a ship hull) — the
            // capacity was checked above, so nothing is lost here.
            if (def is { Drops.Count: > 0 } && yield is not null)
            {
                BankLoot(session, pool, yield);
                SendInventory(session);
            }

            BroadcastToInstance(instance, new StructureBlockChanged
            {
                StructureId = s.Id,
                X = pos.X,
                Y = pos.Y,
                Z = pos.Z,
                Block = BlockId.AirValue,
            });
            OnRockHandMined(instance, session, s, pos, def); // #4921

            GiveShipTrimWay(s, pos, instance); // #4762: the small part on this plate goes with it
            PublishShipHatches(s); // #4669
            if (s.Kind == "station")
            {
                ResendStationDesignIfBoxChanged(instance, s, boxBefore); // #2607: after the block change, so the chips still fly
                PublishLaidOpenCells(s); // #3612: a hole into a hidden hall shows the hall's walls to every orbit
            }

            // A fully mined-out asteroid is gone — remove its body + paired entity (the field respawns later).
            if (isAsteroid && s.Cells.Count == 0)
            {
                var gone = instance.Entities.FirstOrDefault(e => e.Id == s.Id);
                instance.Entities.RemoveAll(e => e.Id == s.Id);
                RemoveAsteroidStructure(instance, s.Id);
                if (gone is not null && gone.Kind is CombatEntityKind.Wreck or CombatEntityKind.Debris)
                {
                    // #2354: the pick pays what the laser pays — the wreck's salvage, a fragment's scrap (an asteroid
                    // already paid per block). The wreck is then gone for good.
                    if (gone.Kind == CombatEntityKind.Wreck)
                    {
                        CompleteWreckSalvage(gone.Id);
                        MarkSpaceWreckVisited(session, gone.Id);
                    }

                    PayEntityLoot(instance, gone, session);
                }

                BroadcastSpaceState(instance);
            }
            else if (isAsteroid && instance.Entities.FirstOrDefault(e => e.Id == s.Id) is { } ent)
            {
                FitHullToCells(ent, s);
                if (ent.Kind == CombatEntityKind.Wreck)
                {
                    NoteWreckHull(instance, ent); // #2354
                    if (s.WreckMask is not null)
                    {
                        RefreshSpaceWreckCards(instance, s, session); // #4438: one more cell to put back
                    }
                }
            }

            return;
        }

        if (s.WreckMask is not null)
        {
            RepairSpaceWreckCell(session, instance, s, pos, intent.ItemKey); // #4438: a claimable wreck takes back its own blocks
            return;
        }

        if (isAsteroid)
        {
            Reject(session, "structure", "@srv.structure.no_asteroid");
            return;
        }

        var item = _content.GetItem(intent.ItemKey);
        if (item is null || string.IsNullOrEmpty(item.PlacesBlock))
        {
            Reject(session, "structure", "@srv.place.not_placeable");
            return;
        }

        var blockDef = _content.GetBlock(item.PlacesBlock!);
        if (blockDef is null)
        {
            Reject(session, "structure", "@srv.place.unknown_block");
            return;
        }

        if (!IsFreeShipCell(s, pos))
        {
            Reject(session, "structure", "@srv.place.not_empty");
            return;
        }

        // #2148: no block goes into a doorway the owner hung a door in (#2119); the doorway of the ship's own hatch may be
        // walled up (#4669); #2607: a station's doorways stay open.
        if (s.Kind == "ship" && OwnShipDoorwayRefusal(session, s, pos, blockDef, shape: 0) is { } doorway) // built as a cube out here
        {
            Reject(session, "structure", doorway);
            return;
        }

        if (s.Kind == "station" && PlacedDoorCovering(s, pos) is not null)
        {
            Reject(session, "structure", "@srv.place.door_here");
            return;
        }

        // #2120: a ship grows up to the Ship Keel's 15 × 15 × 15, not further.
        if (s.Kind == "ship" && !ShipExtensionFits(s, pos))
        {
            Reject(session, "structure", "@srv.structure.ship_too_big");
            return;
        }

        // #2219: a station becomes a world when it is boarded, so it turns away what the world place handler has to
        // register (a conduit, a device, a beacon …) — that is built aboard, where it works. A ship's hull takes
        // every block: what only works in a world's grid is decoration there, and the builder is told so below.
        if (s.Kind == "station" && RefusedOnStationSpacewalk(session, blockDef))
        {
            return;
        }

        bool free = !Rules.CraftingCostsMaterialsFor(p.ModeOverride) || p.InstantBuild;
        var buildPool = new MaterialPool(_content, p, _ship);
        if (!free)
        {
            if (buildPool.Count(intent.ItemKey) < 1)
            {
                Reject(session, "structure", "@srv.place.no_block");
                return;
            }

            buildPool.Remove(new[] { new ItemAmount(intent.ItemKey, 1) });
            SendInventory(session);
        }

        if (s.Kind == "ship")
        {
            NoteShipDecor(session, blockDef); // #2219: a lab or a Crystal Net device on the hull is decoration
        }

        // #2119: a door built onto the ship on a spacewalk is a real door — a doorway with the door hung in it, drawn
        // closed by the flight view and registered the moment the ship is walked or parked.
        if (s.Kind == "ship" && DoorBlocks.IsDoorBlock(blockDef.Key))
        {
            float suitYaw = instance.PlayerPoses.TryGetValue(p.PlayerId, out var suitPose) ? suitPose.Yaw : 0f;
            float shipYaw = instance.ShipPoses.TryGetValue(p.PlayerId, out var shipPose) ? shipPose.Yaw : 0f;
            BuildShipDoor(s, pos, blockDef, suitYaw - shipYaw);
            ResendShipDesignToInstance(instance, s, p.PlayerId);
            return;
        }

        // #2607: …and so is one built onto a station (it used to become a solid door block). The station's grid is the
        // flight frame, so the suit's own heading turns it.
        if (s.Kind == "station" && DoorBlocks.IsDoorBlock(blockDef.Key))
        {
            float suitYaw = instance.PlayerPoses.TryGetValue(p.PlayerId, out var suitPose) ? suitPose.Yaw : 0f;
            RaiseGameEvent(session, GameEventKeys.BuildAny, blockDef.Key); // #4879: before the door may commission the station
            BuildStationDoor(session, instance, s, pos, blockDef, suitYaw);
            return;
        }

        var stationBoxBefore = s.Kind == "station" ? CellBox(s) : default;
        // #4344: a dyed block built onto the own hull on a spacewalk keeps its dye (the cell was air: nothing else to keep).
        var (evaTint, evaGlow) = s.Kind == "ship" ? HullDye(blockDef, intent.ItemKey) : (0, 0);
        s.Set(pos, blockDef.NumericId, evaTint, evaGlow, 0);
        if (s.Kind == "station")
        {
            MirrorStationCellOutside(s, pos, blockDef.NumericId); // #2607: the interior gets the block now, not at the next stamp
        }

        // item 20 S4 durable save: a hull cell the owner built persists as a per-cell delta (own ship only;
        // a station's whole build is persisted via PersistStation below).
        if (s.Kind == "ship")
        {
            _repo.SetStructureBlock(StructureEditStoreId(s), pos, blockDef.NumericId.Value, 0, evaTint, evaGlow);
            s.OwnerRemoved.Remove(pos);
        }

        BroadcastToInstance(instance, new StructureBlockChanged
        {
            StructureId = s.Id,
            X = pos.X,
            Y = pos.Y,
            Z = pos.Z,
            Block = blockDef.NumericId.Value,
            Tint = evaTint,
            Glow = evaGlow,
        });
        GiveShipTrimWay(s, pos, instance); // #4762
        PublishShipHatches(s); // #4669

        // item 20 S4: building a hull + airlock around a station core commissions it (boardable + on the map);
        // keep an already-commissioned station's persisted build up to date.
        if (s.Kind == "station")
        {
            RaiseGameEvent(session, GameEventKeys.BuildAny, blockDef.Key); // #4879: a station grows from outside too
            ResendStationDesignIfBoxChanged(instance, s, stationBoxBefore); // #2607
            PublishLaidOpenCells(s); // #3612: glass built into a shell lets the pilots see what lies behind it
            if (!s.Boardable)
            {
                TryCommissionStation(instance, s, session);
            }
            else if (!PersistIfDerelict(s)) // #2634: a derelict patched from outside keeps its own row
            {
                PersistStation(instance, s);
            }

            PublishDerelictHullToOtherOrbits(instance, s, pos, blockDef.NumericId.Value);
        }
    }

    /// <summary>#2634: a derelict floats in every orbit of its system, one shared hull — pilots in the OTHER orbit
    /// instances see a spacewalk edit too (the editor's own instance already got its <see cref="StructureBlockChanged"/>).
    /// No-op for every other structure.</summary>
    private void PublishDerelictHullToOtherOrbits(SpaceInstance editedIn, SpaceStructure s, Vector3i cell, ushort block)
    {
        if (!IsGeneratedDerelictId(s.Id))
        {
            return;
        }

        foreach (var other in _spaceInstances.Values)
        {
            if (!ReferenceEquals(other, editedIn) && other.Structures.ContainsKey(s.Id))
            {
                BroadcastToInstance(other, new StructureBlockChanged { StructureId = s.Id, X = cell.X, Y = cell.Y, Z = cell.Z, Block = block });
            }
        }
    }

    /// <summary>Whether a cell of the own parked ship, or of the own construction site, is near enough to edit: the normal
    /// reach with slack for the ray from the camera. #4928: taking a block out reaches as far as the held tool mines; a door (its
    /// cells are air in the structure) keeps the normal reach.</summary>
    private bool InShipEditReach(PlayerState p, Vector3f cellCentre, bool mine)
    {
        float reach = (mine ? MiningRules.MineReach(ActiveTool(p)) : MiningRules.NormalReach) + 2f;
        return WrapDistSq(p.Position, cellCentre) <= reach * reach;
    }

    /// <summary>On-foot ship editing (ship-as-object): place/mine cells of YOUR parked ship — on the landed
    /// world or in the walkable ship interior. The design baseline is protected (the hull cannot be damaged,
    /// modules cannot be removed), but the player may furnish free interior space and take those own blocks
    /// out again. Edits persist as the same per-cell structure deltas the space EVA uses, so they carry
    /// across landing, flight and the interior.</summary>
    private void HandleLandedShipEdit(PlayerSession session, StructureEditIntent intent)
    {
        var p = session.State;

        // The player's construction site (#948) has its own ruleset: no design baseline yet, the size cap
        // replaces the design box, and every change persists into the ship's cell blob.
        if (intent.StructureId == ConstructionStructureId(p.PlayerId))
        {
            if (ConstructionFor(p.PlayerId) is { } build)
            {
                HandleConstructionEdit(session, build, intent);
            }
            else
            {
                Reject(session, "structure", "@srv.structure.none_here");
            }

            return;
        }

        var rec = _worlds.Active.LandedFor(p.PlayerId);
        if (!rec.Placed || rec.Structure.Id != intent.StructureId)
        {
            Reject(session, "structure", "@srv.structure.none_here");
            return;
        }

        var s = rec.Structure;
        var pos = new Vector3i(intent.X, intent.Y, intent.Z);

        // Reach: the player must be near the edited cell (mirrors the world dig reach, with slack for the
        // camera-ray aim).
        var cellCentre = new Vector3f(
            rec.Origin.X + pos.X + 0.5f, rec.Origin.Y + pos.Y + 0.5f, rec.Origin.Z + pos.Z + 0.5f);
        if (!InShipEditReach(p, cellCentre, intent.Mine && !s.Get(pos).IsAir))
        {
            Reject(session, "structure", "@srv.structure.far");
            return;
        }

        if (intent.Mine)
        {
            // #2119: a door the owner built into the ship is picked up again (an authored ship's own doors stay).
            if (!_ship.IsCustom && s.Get(pos).IsAir && PlacedDoorCovering(s, pos) is { } shipDoor)
            {
                if (TakeShipDoor(session, s, shipDoor))
                {
                    RefreshParkedShipDoors(rec);
                }

                return;
            }

            // #4430: a door of a self-built ship is part of its design too — it comes out of the blob like a hull cell
            // (a door cell is air in the structure, so the baseline below never listed it and the door stayed for good).
            if (_ship.IsCustom && s.DoorCells.Contains(pos) && !s.PlacedDoorAxes.ContainsKey(pos))
            {
                HandleCustomShipMine(session, rec, pos);
                return;
            }

            if (s.Baseline.Contains(pos))
            {
                // A self-built ship stays the player's own design: mining a hull cell is a DESIGN change
                // that leaves the persisted blob (repair never rebuilds it), not damage (#948).
                if (_ship.IsCustom)
                {
                    // A cell that is already out of the live hull — taken out on a spacewalk, or shot away — gave what
                    // it had to give then: nothing to mine, although the design (the blob) still lists it.
                    if (s.Get(pos).IsAir)
                    {
                        Reject(session, "structure", "@srv.structure.nothing");
                        return;
                    }

                    HandleCustomShipMine(session, rec, pos);
                    return;
                }

                Reject(session, "structure", s.StationCells.Any(sc => sc.Cell == pos)
                    ? "@srv.structure.module_fixed"
                    : "@srv.structure.hull_protected");
                return;
            }

            var existing = s.Get(pos);
            if (existing.IsAir)
            {
                Reject(session, "structure", "@srv.structure.nothing");
                return;
            }

            // Both halves of a two-cell bed go at once (#1846/#1943), so no orphan half is left aboard.
            var minedLook = HullCellLook.Of(s, pos); // #4344: read before the cell is cleared — the drop keeps form and dye
            int minedShape = minedLook.Shape;
            if (FurnitureShapes.TryBedPartnerOffset(minedShape, out int pdx, out int pdz))
            {
                var partner = new Vector3i(pos.X + pdx, pos.Y, pos.Z + pdz);
                if (s.Get(partner) == existing && !s.Baseline.Contains(partner))
                {
                    SetStructureCell(s, partner, BlockId.Air, 0);
                    OnShipPosterCellChanged(session, rec, partner); // #4142
                }
            }

            SetStructureCell(s, pos, BlockId.Air, 0);
            OnCrystalShipCellRemoved(p.PlayerId, rec, pos); // #2268: it leaves the ship's net
            OnShipPosterCellChanged(session, rec, pos); // #4142: a poster on this wall comes back to its owner's hands

            if (_content.BlockById(existing) is { } def && def.Drops.Count > 0)
            {
                var pool = new MaterialPool(_content, p, _ship);
                BankLoot(session, pool, HullCellDrops(def, minedLook)); // cell already cleared — warn if the drop cannot be stored
                SendInventory(session);
            }

            return;
        }

        // Place: into free space attached to something (no floating junk) — inside the ship bounds, or (#2120) on an
        // authored ship anywhere the ship may grow: within 15 × 15 × 15 and into open air (never into the ground or
        // another building of the world it is parked on). A self-built ship keeps its own construction rules.
        if (!ShipCellBuildable(rec, pos))
        {
            Reject(session, "structure", !_ship.IsCustom && !ShipExtensionFits(s, pos)
                ? "@srv.structure.ship_too_big"
                : "@srv.structure.inside_only");
            return;
        }

        if (!IsFreeShipCell(s, pos))
        {
            Reject(session, "structure", "@srv.place.not_empty");
            return;
        }

        bool attached = ShipExtensionGeometry.AirSteps.Any(d => !IsFreeShipCell(s, pos + d)); // #4762: a small part holds nothing
        if (!attached)
        {
            Reject(session, "structure", "@srv.structure.no_anchor");
            return;
        }

        var item = _content.GetItem(intent.ItemKey);
        if (item is null || string.IsNullOrEmpty(item.PlacesBlock))
        {
            Reject(session, "structure", "@srv.place.not_placeable");
            return;
        }

        var blockDef = _content.GetBlock(item.PlacesBlock!);
        if (blockDef is null)
        {
            Reject(session, "structure", "@srv.place.unknown_block");
            return;
        }

        // Nothing goes into a doorway the owner hung a door in (#2148, #2119), and no second door into any doorway (#4426).
        // #4669: the doorway of the ship's own hatch may be walled up — the hatch follows what is left of it.
        if (OwnShipDoorwayRefusal(session, s, pos, blockDef, HullPlacementShape(s, intent, blockDef, pos, p.Yaw)) is { } doorway)
        {
            Reject(session, "structure", doorway);
            return;
        }

        // #2683: a torch can't hang from a cabin ceiling either (the lantern can) — refused before anything is consumed.
        if (PropShapes.IsLightMountKey(blockDef.Key) && StructureLightForm(s, blockDef.Key, pos, intent.UpFace) == PropShapes.LightRefused)
        {
            Reject(session, "structure", "@srv.place.torch_ceiling");
            return;
        }

        // A self-built ship keeps exactly one helm (the unambiguous commissioning/cockpit anchor, #950) —
        // checked before any material is consumed.
        if (_ship.IsCustom && blockDef.Key == ShipHelmBlock
            && ParseCustomCells(_ship.BuiltCells).Values.Any(b => IsBlockId(b, ShipHelmBlock)))
        {
            Reject(session, "structure", "@srv.ship.one_helm");
            return;
        }

        // #3221: a cell a parked ship grows by — a self-built one, or an authored one past its design box (#2120) — takes a
        // world cell, like the keel site's (#3198): held to the protections of hand placement. Its own box is its own:
        // furnishing inside it stays free.
        if (ParkedShipCellRefusal(session, rec, pos, selfBuilt: _ship.IsCustom) is { } refusal)
        {
            Reject(session, "structure", refusal);
            return;
        }

        bool free = !Rules.CraftingCostsMaterialsFor(p.ModeOverride) || p.InstantBuild;
        var buildPool = new MaterialPool(_content, p, _ship);
        if (!free)
        {
            if (buildPool.Count(intent.ItemKey) < 1)
            {
                Reject(session, "structure", "@srv.place.no_block");
                return;
            }

            buildPool.Remove(new[] { new ItemAmount(intent.ItemKey, 1) });
            SendInventory(session);
        }

        // #2219: a block that only works in a world's block grid is decoration in the cabin — built like any other
        // block (an authored ship and a commissioned self-built one alike), and the builder is told so once.
        NoteShipDecor(session, blockDef);

        // A self-built ship's on-foot placement is a DESIGN change: it goes into the persisted cell blob
        // (doors become door cells, engines change the derived stats), not into the damage-delta store.
        if (_ship.IsCustom)
        {
            var cells = ParseCustomCells(_ship.BuiltCells);
            cells[pos] = blockDef.NumericId;
            CommitCustomShipCells(session, _ship, rec, commissioned: true, cells, pos,
                DoorBlocks.IsDoorBlock(blockDef.Key) ? BlockId.AirValue : blockDef.NumericId.Value,
                intent.DeviceDir >= 0 ? intent.DeviceDir : intent.Yaw,
                CustomHullPlacementLook(s, intent, blockDef, pos, p.Yaw)); // #4344: form, facing and dye go into the blob
            RaiseGameEvent(session, GameEventKeys.ShipEdited, blockDef.Key); // #2480: the ship grows (the shipwright course)
            return;
        }

        // #2119: a door built into an authored ship is a real door — the doorway stays air, the door hangs in it
        // (it used to become a cube with the door picture on every face).
        if (DoorBlocks.IsDoorBlock(blockDef.Key))
        {
            BuildShipDoor(s, pos, blockDef, p.Yaw);
            RefreshParkedShipDoors(rec);
            OnShipPosterCellChanged(session, rec, pos); // #4142: a door hung in front of a poster takes it off
            RaiseGameEvent(session, GameEventKeys.ShipEdited, blockDef.Key); // #2480
            return;
        }

        // Furniture keeps its FORM aboard as well (#1943): a bed built into a cabin used to become a cube with
        // the bed picture on all six faces, because a ship edit stored the block id alone. A crafted form too (#4343),
        // and the dye (#4344).
        int shape = HullPlacementShape(s, intent, blockDef, pos, p.Yaw);
        var (tint, glow) = HullDye(blockDef, intent.ItemKey);

        Vector3i? bedFoot = null;
        if (blockDef.Key == BedBlock && FurnitureShapes.TryBedPartnerOffset(shape, out int fdx, out int fdz))
        {
            var foot = new Vector3i(pos.X + fdx, pos.Y, pos.Z + fdz);
            if (!ShipCellBuildable(rec, foot) || !IsFreeShipCell(s, foot) || PlacedDoorCovering(s, foot) is not null
                || DoorOpeningCells(s).Contains(foot) // #4669: a bed never lies in the hatch and pushes it aside
                || ParkedShipCellRefusal(session, rec, foot, selfBuilt: false) is not null) // #3221: the foot is a cell too
            {
                shape = PropShapes.BedSingleCell; // no room for the foot half in this cabin — keep the short bed
            }
            else
            {
                bedFoot = foot;
            }
        }

        SetStructureCell(s, pos, blockDef.NumericId, shape, tint, glow);
        OnShipPosterCellChanged(session, rec, pos); // #4142: a block built in front of a poster takes it off
        if (bedFoot is { } bedFootCell)
        {
            SetStructureCell(s, bedFootCell, blockDef.NumericId, FurnitureShapes.BedPartnerDescriptor(shape), tint, glow);
            OnShipPosterCellChanged(session, rec, bedFootCell);
        }

        OnCrystalShipCellPlaced(session, rec, pos, blockDef, intent.DeviceDir >= 0 ? intent.DeviceDir : intent.Yaw); // #2268
        RaiseGameEvent(session, GameEventKeys.ShipEdited, blockDef.Key); // #2480: the ship grows (the shipwright course)
    }

    /// <summary>Writes one cell of a ship/station structure as a player edit: the live grid, the durable delta
    /// and the broadcast to everyone in the world, all with the same block + form (#1943) + dye and glow (#4344).</summary>
    private void SetStructureCell(SpaceStructure s, Vector3i pos, BlockId block, int shape, int tint = 0, int glow = 0)
    {
        s.Set(pos, block, tint, glow, shape);
        if (!block.IsAir)
        {
            s.OwnerRemoved.Remove(pos); // #4426: built again from the cabin — part of the ship again, as on a spacewalk
        }

        _repo.SetStructureBlock(StructureEditStoreId(s), pos, block.Value, shape, tint, glow);
        BroadcastToWorld(new StructureBlockChanged
        {
            StructureId = s.Id,
            X = pos.X,
            Y = pos.Y,
            Z = pos.Z,
            Block = block.Value,
            Tint = tint,
            Glow = glow,
            Shape = shape,
        });
        GiveShipTrimWay(s, pos, instance: null); // #4762: the slope beside the new block stands back
        PublishShipHatches(s); // #4669: a wall beside or in the hatch changed
    }

    /// <summary>The packed form a prop takes when it is built INTO a ship (#1943) — the structure-grid twin of
    /// the world's <c>StampPropShape</c>, reading its walls instead of the planet's. Ladders hug a hull wall,
    /// the staircase may tip onto one, other furniture only turns; an old client that sends no orientation
    /// (both fields 0) is treated as "decide here", exactly like the world path's −1.</summary>
    private int StampStructurePropShape(SpaceStructure s, StructureEditIntent intent, string blockKey, Vector3i pos, float playerYaw)
    {
        var cycle = PropShapes.OrientationOf(blockKey);
        if (cycle == PropOrientation.None)
        {
            return 0;
        }

        if (cycle == PropOrientation.LightMount)
        {
            // #2683: a torch or lantern takes the hull face it was put against, as on a planet. An old client's 0 reads
            // as "standing", which draws exactly like the unstamped light — and a ship's furnishing never pops.
            return System.Math.Max(0, StructureLightForm(s, blockKey, pos, intent.UpFace));
        }

        bool chosenYaw = intent.Yaw >= 0 && intent.Yaw <= 3;
        int facing = chosenYaw ? intent.Yaw : ((int)System.MathF.Round(playerYaw / 90f)) & 3;
        bool Solid(int dx, int dy, int dz) => !s.Get(new Vector3i(pos.X + dx, pos.Y + dy, pos.Z + dz)).IsAir;

        if (cycle == PropOrientation.LadderMount)
        {
            int mount = ShapeCode.IsValidUpFace(intent.UpFace) && intent.UpFace != 0
                ? intent.UpFace
                : PropShapes.DeriveLadderMount(face => face switch
                {
                    2 => Solid(1, 0, 0),
                    3 => Solid(-1, 0, 0),
                    4 => Solid(0, 0, 1),
                    5 => Solid(0, 0, -1),
                    _ => false,
                }, ShapeCode.IsValidUpFace(intent.UpFace) ? intent.UpFace : -1);
            var (ladderShape, ladderUp) = PropShapes.LadderForm(mount);
            return ShapeCode.Pack(ladderShape, 0, ladderUp);
        }

        if (cycle == PropOrientation.Full)
        {
            int upFace = ShapeCode.IsValidUpFace(intent.UpFace) && intent.UpFace != 0
                ? intent.UpFace
                : Solid(0, -1, 0) ? ShapeCode.UpPlusY
                : Solid(1, 0, 0) ? 3
                : Solid(-1, 0, 0) ? 2
                : Solid(0, 0, 1) ? 5
                : Solid(0, 0, -1) ? 4
                : Solid(0, 1, 0) ? 1
                : ShapeCode.UpPlusY;
            return ShapeCode.Pack(PropShapes.DefaultPlaceShape(blockKey), facing, upFace);
        }

        // Furniture turns but never tips. A bed placed without an explicit turn puts its foot in the cell the
        // player faces — the same mirror the world path applies (#1846).
        if (blockKey == BedBlock && !chosenYaw)
        {
            facing = ShapeCode.YawFacingForward(facing);
        }

        if (blockKey == "trapdoor")
        {
            return PropShapes.TrapdoorClosed(ShapeCode.YawFacingForward(facing)); // #2264 / #2268: a hatch in a cabin floor too
        }

        return ShapeCode.Pack(PropShapes.DefaultPlaceShape(blockKey), facing, ShapeCode.UpPlusY);
    }

    /// <summary>#2683: <see cref="PropShapes.LightForm"/> over a ship's grid — the structure twin of the world's
    /// <c>LightFormAt</c>: a hull block that can hold a light takes the mount the client clicked.</summary>
    private int StructureLightForm(SpaceStructure s, string blockKey, Vector3i pos, int clickedFace)
        => PropShapes.LightForm(blockKey, clickedFace, face =>
        {
            var dir = ShapeCode.FaceDirection(face); // the up-face points AWAY from the support
            var id = s.Get(new Vector3i(pos.X - dir.X, pos.Y - dir.Y, pos.Z - dir.Z));
            return !id.IsAir && PropShapes.HoldsLight(_content.BlockById(id));
        });

    /// <summary>Test hook: run an EVA structure edit (item 20 S2).</summary>
    public void HandleStructureEditForTest(string playerId, StructureEditIntent intent)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            Serve(session);
            HandleStructureEdit(session, intent);
        }
    }

    /// <summary>Test/inspection: the block id at a cell of a player's ship structure in their space instance, or
    /// air if there is no such structure/cell (item 20 S2).</summary>
    public ushort StructureBlockForTest(string playerId, int x, int y, int z)
        => _playerInstance.TryGetValue(playerId, out var iid)
           && _spaceInstances.TryGetValue(iid, out var inst)
           && inst.Structures.TryGetValue("ship:" + playerId, out var s)
            ? s.Get(new Vector3i(x, y, z)).Value
            : BlockId.AirValue;

    /// <summary>Test/inspection: the block id at a cell of ANY structure (by id) across the space instances —
    /// for asserting asteroid family compositions (#687). Air if there is no such structure/cell.</summary>
    public ushort StructureCellForTest(string structureId, int x, int y, int z)
    {
        foreach (var inst in _spaceInstances.Values)
        {
            if (inst.Structures.TryGetValue(structureId, out var s))
            {
                return s.Get(new Vector3i(x, y, z)).Value;
            }
        }

        return BlockId.AirValue;
    }

    /// <summary>Test/inspection: the number of solid cells in a structure (by id) across any space instance — for
    /// asserting asteroid carving/mining (item 20 S3). 0 if no such structure.</summary>
    public int StructureBlockCountForTest(string structureId)
    {
        foreach (var inst in _spaceInstances.Values)
        {
            if (inst.Structures.TryGetValue(structureId, out var s))
            {
                return s.Cells.Count;
            }
        }

        return 0;
    }

    /// <summary>Test hook: build a player's ship voxel structure (item 20 S1) with the ship cursor pointed at them.</summary>
    public SpaceStructure BuildShipStructureForTest(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            Serve(session);
            return BuildShipStructure(playerId);
        }

        return new SpaceStructure();
    }

    /// <summary>Sends a structure's voxel grid + size to a client as a <see cref="SpaceShipDesign"/> (item 20, S1).
    /// <paramref name="kindOverride"/> = "ship_remote" sends ANOTHER player's ship design (the client caches it per
    /// pilot for the flight view + the landing/launch FX instead of treating it as the own ship). #3612: a design too big
    /// for one message goes in parts, a <see cref="SpaceStructure.ShellOnly"/> structure as its visible shell
    /// (<see cref="ShipDesignParts"/>, GameServerSpaceStructureDesign.cs).</summary>
    private void SendShipDesign(PlayerSession session, SpaceStructure s, string? kindOverride = null)
    {
        if (session.SupportsRocks && RockDesign(s) is { } rock)
        {
            Send(session, rock); // #4922: a recipe instead of its blocks
            return;
        }

        foreach (var part in ShipDesignParts(s, kindOverride))
        {
            Send(session, part);
        }
    }

    // ---------------- item 20 S3 + #687: voxel ore asteroids ----------------

    private const int AsteroidVoxelRadius = 2; // the classic rock: a ~5-block rough sphere of ore

    /// <summary>#687: the size roll (voxel sphere radius) — pebbles are common, big boulders rare.</summary>
    private static readonly (int Radius, int Weight)[] AsteroidSizes =
    {
        (1, 45),
        (2, 40),
        (3, 15),
    };

    /// <summary>Small deterministic xorshift (#687): the asteroid roll must be identical across restarts and
    /// platforms, so no <c>Random</c>, no <c>string.GetHashCode</c> (randomized per process) and no
    /// trig-derived floats (libm differs between Windows and Linux).</summary>
    private static uint NextAsteroidRand(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return state;
    }

    private static T PickWeighted<T>((T Value, int Weight)[] table, ref uint state)
    {
        int total = table.Sum(e => e.Weight);
        int roll = (int)(NextAsteroidRand(ref state) % (uint)total);
        foreach (var (value, weight) in table)
        {
            roll -= weight;
            if (roll < 0)
            {
                return value;
            }
        }

        return table[^1].Value;
    }

    /// <summary>Builds a small voxel ore body — a rough sphere of the family's minerals around its core — for
    /// an in-space asteroid (item 20 S3; families + sizes #687). The structure rides at
    /// <paramref name="worldPos"/>.</summary>
    private SpaceStructure MakeAsteroidStructure(string id, Vector3f worldPos, string family, int r)
    {
        var stone = _content.GetBlock("stone")?.NumericId ?? BlockId.Air;
        BlockId B(string key) => _content.GetBlock(key)?.NumericId ?? stone;

        // Per family: the core mineral + the shell mix, indexed by the same deterministic vein pattern for
        // every family ((x+y+z) parity). The "metallic" row is the classic pre-#687 rock, byte-identical.
        var (core, vein, even, odd) = family switch
        {
            "metallic" => (B("titanium_ore"), B("copper_ore"), stone, B("iron_ore")),
            "icy" => (stone, stone, B("ice"), B("ice")), // a rocky heart under hand-mineable water ice
            "carbonaceous" => (B("carbon"), stone, B("carbon"), B("carbon")),
            "crystalline" => (B("crystal"), B("crystal"), stone, stone),
            _ => (B("iron_ore"), B("iron_ore"), stone, stone), // stony: iron veins in plain rock
        };

        var s = new SpaceStructure { Id = id, Kind = "asteroid", OwnerId = string.Empty, Position = worldPos };
        int rSq = r * r;
        int coreSq = r <= 1 ? 0 : r == 2 ? 1 : 2; // the core grows a little with the rock
        for (int x = -r; x <= r; x++)
            for (int y = -r; y <= r; y++)
                for (int z = -r; z <= r; z++)
                {
                    int dSq = x * x + y * y + z * z;
                    if (dSq > rSq)
                    {
                        continue; // carve to a rough sphere
                    }

                    BlockId block;
                    if (dSq <= coreSq) { block = core; }
                    else if (((x + y + z) & 3) == 0) { block = vein; }
                    else if (((x + y + z) & 1) == 0) { block = even; }
                    else { block = odd; }

                    s.Set(new Vector3i(x, y, z), block);
                }

        s.Width = s.Height = s.Length = r * 2 + 1;
        return s;
    }

    /// <summary>Spawns one asteroid: a combat entity (for ship targeting/firing + respawn accounting) paired with
    /// a voxel ore structure of the same id (for rendering + EVA mining) — item 20 S3. The entity's hull tracks
    /// its block count so laser fire carves the rock down as it depletes. #687: the family/size roll is seeded
    /// from the world's saved seed + instance id + spawn <paramref name="ordinal"/>, so the same world always
    /// grows the same rocks (#719: the SAVED seed, not the launch config's — those differ on name-seeded worlds);
    /// ordinal 0 is pinned to the classic metallic r=2 rock so every field guarantees one titanium core
    /// (mirrors the start-planet ring pin).</summary>
    private void SpawnAsteroid(SpaceInstance instance, Vector3f pos, int ordinal, bool broadcast)
    {
        string family = "metallic";
        int radius = AsteroidVoxelRadius;
        if (ordinal > 0)
        {
            long h = WorldGenerator.StableHash(instance.Id);
            uint state = (uint)(h ^ (h >> 32) ^ (_meta.Seed * 397L) ^ (ordinal * 668265263L)) | 1u;
            family = PickWeighted(AsteroidRocks.Families, ref state);
            radius = PickWeighted(AsteroidSizes, ref state);
        }

        var entity = new CombatEntity
        {
            Id = NextEntityId(),
            Kind = CombatEntityKind.Asteroid,
            Hostile = false,
            AsteroidTier = 0, // voxel asteroids don't split — they carve + deplete
            Position = pos,
        };
        foreach (var drop in AsteroidRocks.Loot(family, radius))
        {
            entity.Loot.Add(drop);
        }

        var s = MakeAsteroidStructure(entity.Id, pos, family, radius);
        FitRock(entity, s, new RockBody(radius, s.Cells.Count)); // its hull: as many points as it has blocks (#4921: up to radius 3)
        instance.Entities.Add(entity);
        instance.Structures[s.Id] = s;

        if (broadcast)
        {
            foreach (var pid in instance.Players)
            {
                if (FindSessionByPlayerId(pid) is { } session)
                {
                    SendShipDesign(session, s);
                }
            }

            BroadcastSpaceState(instance);
        }
    }

    /// <summary>Carves a wreck's or a fragment's blocks to match its remaining hull fraction after a laser hit (item 20
    /// S3) — removes the outermost blocks first so it visibly shrinks, broadcasting each removal. A rock: <see cref="CarveRock"/>.</summary>
    private void CarveAsteroidToHull(SpaceInstance instance, CombatEntity asteroid, PlayerSession? session)
    {
        if (!instance.Structures.TryGetValue(asteroid.Id, out var s) || s.Cells.Count == 0)
        {
            return;
        }

        if (s.Rock is { } rock)
        {
            CarveRock(instance, session, asteroid, s, rock); // #4921: a rock gets a crater, and its hull is no block count
            return;
        }

        // Blocks remaining should track the hull fraction (HullMax == the original block count by construction).
        int target = asteroid.HullMax > 0f
            ? (int)System.Math.Round(asteroid.HullMax * System.Math.Max(0f, asteroid.Hull) / asteroid.HullMax)
            : 0;

        if (s.Cells.Count <= target)
        {
            return;
        }

        PeelOutermost(s, s.Cells.Count - target, c =>
        {
            BroadcastToInstance(instance, new StructureBlockChanged
            {
                StructureId = s.Id,
                X = c.X,
                Y = c.Y,
                Z = c.Z,
                Block = BlockId.AirValue,
            });
            PersistSpaceWreckCell(s, c); // #4438: a claimable wreck keeps what the laser took, cell by cell
        });

        if (s.WreckMask is not null && s.Cells.Count > 0)
        {
            RefreshSpaceWreckCards(instance, s, null); // #4438: the pilots at the wreck see what is missing now
        }
    }

    /// <summary>Removes <paramref name="remove"/> cells, outermost first (largest distance from the centre), for a clean
    /// shrink — the laser carve broadcasts each removal; the wreck rebuilt from the salvage ledger (#2354) peels in
    /// silence before anyone sees it.</summary>
    private static void PeelOutermost(SpaceStructure s, int remove, System.Action<Vector3i>? onRemoved)
    {
        if (remove <= 0 || s.Cells.Count == 0)
        {
            return;
        }

        var ordered = new List<Vector3i>(s.Cells.Keys);
        ordered.Sort((a, b) => (b.X * b.X + b.Y * b.Y + b.Z * b.Z).CompareTo(a.X * a.X + a.Y * a.Y + a.Z * a.Z));
        for (int i = 0; i < remove && i < ordered.Count; i++)
        {
            var c = ordered[i];
            s.Set(c, BlockId.Air);
            onRemoved?.Invoke(c);
        }
    }

    /// <summary>Removes a depleted/destroyed asteroid's voxel structure + tells clients to drop its mesh (item 20
    /// S3). The paired combat entity removal + loot are handled by the caller.</summary>
    private void RemoveAsteroidStructure(SpaceInstance instance, string id)
    {
        if (instance.Structures.Remove(id))
        {
            // #685: drop any banked mining progress with the rock, so a respawned structure that happens to
            // reuse the id never inherits half-mined cells.
            foreach (var key in _structureMiningProgress.Keys.Where(k => k.Id == id).ToList())
            {
                _structureMiningProgress.Remove(key);
            }

            BroadcastToInstance(instance, new SpaceEntityDestroyed { Id = id });
        }
    }
}
