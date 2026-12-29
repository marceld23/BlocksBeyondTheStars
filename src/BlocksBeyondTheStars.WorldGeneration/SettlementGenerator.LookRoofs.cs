// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>What the look must know of a house before it plans its roof: chimneys, eaves over a door or behind an awning, somebody who
/// stands up there.</summary>
public static partial class SettlementGenerator
{
    /// <summary>A roof begins at least this many rows over a house's ground.</summary>
    private const int LowestRoof = 4;

    /// <summary>
    /// Prepares the mask of one house and says whether the ring round marker <paramref name="m"/> must stay clear. A chimney gets a head
    /// and somebody on the roof a flat place to stand; neither keeps the steps round it, or half a roof would stay in steps. A room's marker only names the room: nothing stands there.
    /// </summary>
    private static bool KeepsRing(LookRegion house, LookMask mask, VoxelGrid grid, SettlementMarker m)
    {
        var p = m.LocalPos;
        if (m.Type == RoomMarker)
        {
            return false;
        }

        if (m.Type == SettlementPlanBaker.ChimneyMarker)
        {
            TopChimney(house, mask, grid, p);
            return false;
        }

        if (RoomFurnisher.IsDoorMarker(m.Type) || m.Type == "entrance")
        {
            FlatEaveOverDoor(house, mask, grid, p);
            return true;
        }

        if (m.Type != "npc" || p.Y < house.Y0 + LowestRoof || Roofed(grid, p))
        {
            return true;
        }

        Cover(house, mask, p.X, p.Y - 1, p.Z, 3);
        return false;
    }

    private static bool Roofed(VoxelGrid grid, Vector3i p)
    {
        for (int y = p.Y + 1; y < grid.H; y++)
        {
            if (grid.Solid(p.X, y, p.Z))
            {
                return true;
            }
        }

        return false;
    }

    private static void Cover(LookRegion house, LookMask mask, int x, int y, int z, int rows)
        => mask.Cover(x - house.X0, y - house.Y0, z - house.Z0, x - house.X0, y + rows - 1 - house.Y0, z - house.Z0);

    private static bool Cube(VoxelGrid grid, int x, int y, int z) => grid.Solid(x, y, z) && grid.ShapeAt(x, y, z) == 0;

    // ---------------------------------------------------------------- chimneys

    /// <summary>The cells smoke rises through stay free, the chimney gets a head: a plate on each side of its top that stands free, and
    /// the roof it stands in goes on beside it.</summary>
    private static void TopChimney(LookRegion house, LookMask mask, VoxelGrid grid, Vector3i smoke)
    {
        const int Rows = 5; // its top block, which must not end in a point, and the smoke over it
        int top = smoke.Y - 1;
        Cover(house, mask, smoke.X, top, smoke.Z, Rows);
        if (!Cube(grid, smoke.X, top, smoke.Z))
        {
            return;
        }

        for (int side = 2; side < 6; side++)
        {
            var d = HullEdgeForms.Sides[side];
            if (grid.In(smoke.X + d.X, top, smoke.Z + d.Z) && !grid.Solid(smoke.X + d.X, top, smoke.Z + d.Z))
            {
                AddPart(house, mask, grid, new Vector3i(smoke.X + d.X, top, smoke.Z + d.Z), new Vector3i(smoke.X, top, smoke.Z),
                    ShapeCode.Pack(BlockShape.Panel, 0, side));
            }

            for (int y = top - 1; y >= house.Y0 + LowestRoof && Cube(grid, smoke.X, y, smoke.Z); y--)
            {
                SlopeBeside(house, mask, grid, new Vector3i(smoke.X + d.X, y, smoke.Z + d.Z), side);
            }
        }
    }

    /// <summary>The filled step of a roof is cut short by a chimney that stands in it: the piece beside the chimney is too short for the
    /// rules, so it is laid here. The step must go on behind the chimney.</summary>
    private static void SlopeBeside(LookRegion house, LookMask mask, VoxelGrid grid, Vector3i spot, int along)
    {
        bool Free(Vector3i p) => grid.In(p.X, p.Y, p.Z) && !grid.Solid(p.X, p.Y, p.Z);
        bool Step(Vector3i p) => Cube(grid, p.X, p.Y, p.Z) && !grid.Solid(p.X, p.Y + 1, p.Z);
        var beside = HullEdgeForms.Sides[along];
        for (int low = 2; low < 6; low++)
        {
            var d = HullEdgeForms.Sides[low];
            var riser = new Vector3i(spot.X - d.X, spot.Y, spot.Z - d.Z);
            var before = new Vector3i(spot.X + d.X, spot.Y, spot.Z + d.Z);
            if (low / 2 != along / 2 && Free(spot) && Free(before) && Cube(grid, spot.X, spot.Y - 1, spot.Z) && Cube(grid, before.X, before.Y - 1, before.Z)
                && Step(riser) && Step(new Vector3i(riser.X - beside.X, riser.Y, riser.Z - beside.Z)) && Step(new Vector3i(riser.X - (2 * beside.X), riser.Y, riser.Z - (2 * beside.Z))))
            {
                AddPart(house, mask, grid, spot, riser, HullEdgeForms.Slope(HullEdgeForms.Sides[0], d));
            }
        }
    }

    /// <summary>The stepped roof of a house from code stands over an empty attic and ends in one block over the hole of its last ring:
    /// that block becomes the point of the roof.</summary>
    private static void PointTheRoof(LookRegion house, LookMask mask, VoxelGrid grid)
    {
        for (int y = System.Math.Min(house.Y1, grid.H - 1); y > house.Y0 + LowestRoof; y--)
        {
            var row = new List<Vector3i>();
            for (int x = house.X0; x <= house.X1; x++)
                for (int z = house.Z0; z <= house.Z1; z++)
                {
                    if (grid.Solid(x, y, z))
                    {
                        row.Add(new Vector3i(x, y, z));
                    }
                }

            if (row.Count == 0)
            {
                continue;
            }

            var top = row[0];
            ushort block = grid.Get(top.X, y, top.Z);
            if (row.Count == 1 && Cube(grid, top.X, y, top.Z) && !grid.Solid(top.X, y - 1, top.Z) && grid.Get(top.X + 1, y - 1, top.Z) == block)
            {
                int tint = grid.Mods.TryGetValue(grid.Index(top.X, y, top.Z), out var mods) ? mods.Tint : 0;
                mask.Cells.Add(new LookMask.HandCell(top.X - house.X0, y - house.Y0, top.Z - house.Z0, block, ShapeCode.Pack(BlockShape.Pyramid, 0), block, tint));
            }

            return;
        }
    }

    /// <summary>A part in a free cell, of the block and the dye it leans on.</summary>
    private static void AddPart(LookRegion house, LookMask mask, VoxelGrid grid, Vector3i at, Vector3i from, int shape)
    {
        int tint = grid.Mods.TryGetValue(grid.Index(from.X, from.Y, from.Z), out var mods) ? mods.Tint : 0;
        mask.Cells.Add(new LookMask.HandCell(at.X - house.X0, at.Y - house.Y0, at.Z - house.Z0, 0, shape, grid.Get(from.X, from.Y, from.Z), tint));
    }

    // ---------------------------------------------------------------- eaves

    /// <summary>A block over a doorway is never cut. Where it is the eave itself, the whole eave on that side stays a flat beam, instead
    /// of a slope that breaks off beside the door.</summary>
    private static void FlatEaveOverDoor(LookRegion house, LookMask mask, VoxelGrid grid, Vector3i door)
    {
        int y = door.Y;
        while (y < grid.H - 1 && !grid.Solid(door.X, y, door.Z))
        {
            y++;
        }

        for (int side = 2; side < 6 && y >= house.Y0 + LowestRoof - 1; side++)
        {
            var d = HullEdgeForms.Sides[side];
            if (Eave(grid, door.X, y, door.Z, d) && !grid.Solid(door.X + d.X, y, door.Z + d.Z))
            {
                FlatEave(house, mask, grid, new Vector3i(door.X, y, door.Z), side);
            }
        }
    }

    /// <summary>The same behind an awning that hangs at the eave: awning, beam, roof, without a bulge over the awning.
    /// An awning may hang one column out of the lot.</summary>
    private static void FlatEavesBehindAwnings(LookRegion house, LookMask mask, VoxelGrid grid)
    {
        var slabs = new List<Vector3i>();
        for (int x = System.Math.Max(0, house.X0 - 1); x <= System.Math.Min(grid.W - 1, house.X1 + 1); x++)
            for (int y = System.Math.Max(0, house.Y0 + LowestRoof - 1); y <= System.Math.Min(grid.H - 1, house.Y1); y++)
                for (int z = System.Math.Max(0, house.Z0 - 1); z <= System.Math.Min(grid.L - 1, house.Z1 + 1); z++)
                {
                    if (grid.Solid(x, y, z) && ShapeCode.ShapeOf(grid.ShapeAt(x, y, z)) == (int)BlockShape.Slab && !grid.Solid(x, y - 1, z))
                    {
                        slabs.Add(new Vector3i(x, y, z));
                    }
                }

        foreach (var slab in slabs)
        {
            for (int side = 2; side < 6; side++)
            {
                var d = HullEdgeForms.Sides[side];
                if (Eave(grid, slab.X - d.X, slab.Y, slab.Z - d.Z, d))
                {
                    FlatEave(house, mask, grid, new Vector3i(slab.X - d.X, slab.Y, slab.Z - d.Z), side);
                }
            }
        }
    }

    /// <summary>Whether a block is the outermost course of a roof toward <paramref name="low"/>: nothing on it, no cube before it, the
    /// roof behind it.</summary>
    private static bool Eave(VoxelGrid grid, int x, int y, int z, Vector3i low)
        => Cube(grid, x, y, z) && !grid.Solid(x, y + 1, z) && !Cube(grid, x + low.X, y, z + low.Z) && Cube(grid, x - low.X, y, z - low.Z);

    private static void FlatEave(LookRegion house, LookMask mask, VoxelGrid grid, Vector3i from, int side)
    {
        var d = HullEdgeForms.Sides[side];
        var along = new Vector3i(d.Z, 0, d.X);
        for (int way = -1; way <= 1; way += 2)
        {
            for (var at = from; house.Contains(at.X, at.Y, at.Z) && Cube(grid, at.X, at.Y, at.Z) && !grid.Solid(at.X, at.Y + 1, at.Z)
                && !Cube(grid, at.X + d.X, at.Y, at.Z + d.Z); at = new Vector3i(at.X + (way * along.X), at.Y, at.Z + (way * along.Z)))
            {
                // Where the next course begins right behind the beam, that course is cut; a fill would lean on the awning.
                Cover(house, mask, at.X, at.Y, at.Z, Cube(grid, at.X - d.X, at.Y + 1, at.Z - d.Z) ? 2 : 1);
            }
        }
    }
}
