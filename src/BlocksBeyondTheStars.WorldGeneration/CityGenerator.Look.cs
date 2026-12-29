// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of a composed city (<see cref="StructureLook"/>): every house and tower is a building of its own, also those of an
/// authored district; the wall is one more, and the gardens, stalls and lamps between the houses of a district stay plain.</summary>
public static partial class CityGenerator
{
    /// <summary>From this row on a column belongs to a house: below stand fences, benches, lamps and counters.</summary>
    private const int HouseRow = 4;

    /// <summary>What is smaller is a post, a crane or a tree.</summary>
    private const int SmallestHouse = 4;

    /// <summary>A building from code, <paramref name="fp"/> blocks square.</summary>
    private static LookRegion LookOf(int x, int z, int fp, int height, long seed)
    {
        long own = unchecked((long)StableHashing.Mixed($"look:house:{x}:{z}", seed));
        return new LookRegion(x, 0, z, x + fp - 1, height - 1, z + fp - 1, LookProfiles.CityHouse(own), own);
    }

    /// <summary>The streets a rail line may ride through this city, from one edge of its box to the other: its wagons pass close to the
    /// houses, so nothing the look adds, no canopy over a door, may hang into them.</summary>
    internal static IEnumerable<OpenZone> RailStreets(CityLayoutSpec spec)
    {
        foreach (var hall in MetroRailHalls.Candidates(spec, through: false))
        {
            var (a, b) = (hall.ExitStreet, hall.EntryStreet);
            yield return new OpenZone(Math.Min(a.X0, b.X0), Math.Min(a.Z0, b.Z0), Math.Max(a.X1, b.X1), Math.Max(a.Z1, b.Z1));
        }
    }

    internal static void LayLook(VoxelGrid grid, List<LookRegion> looks, IReadOnlyList<(StructureTemplate Module, int X, int Z)> districts,
        IReadOnlyList<SettlementMarker> markers, LookGround ground, IReadOnlyList<OpenZone> openZones, long seed, GameContent content)
    {
        foreach (var zone in openZones)
        {
            grid.KeepBox(zone.MinX, 1, zone.MinZ, zone.MaxX, grid.H - 1, zone.MaxZ); // another stamper's ground
        }

        var taken = new List<LookRegion>(looks);
        foreach (var (module, x, z) in districts)
        {
            looks.AddRange(HousesOf(grid, module, x, z, seed, content));
            taken.Add(LookRegion.Reserved(x, z, Math.Max(module.Width, module.Length)));
        }

        looks.Add(LookRegion.Rest(grid.W, grid.H, grid.L, taken, LookProfiles.CityWall, seed));
        StructureLook.Plan(grid, markers, content, looks, ground, LookProfiles.Whole(Tier)).Lay(grid);
    }

    /// <summary>The houses of an authored district as it stands at a place of the city, one region each.</summary>
    private static List<LookRegion> HousesOf(VoxelGrid grid, StructureTemplate module, int x, int z, long seed, GameContent content)
    {
        var regions = new List<LookRegion>();
        var mask = LookMask.For(module, 0, content);
        if (mask?.Off == true)
        {
            return regions;
        }

        var boxes = Houses(grid, x, z, x + module.Width - 1, z + module.Length - 1, LookBlocks.For(content));
        for (int n = 0; n < boxes.Count; n++)
        {
            var (x0, z0, x1, z1) = boxes[n];
            long own = unchecked((long)StableHashing.Mixed($"look:house:{x0}:{z0}", seed));
            var profile = LookProfiles.DistrictHouse(n, boxes.Count, own);
            regions.Add(new LookRegion(x0, 0, z0, x1, grid.H - 1, z1, LookProfiles.Of(mask, profile), own,
                new LookMask().Merge(mask, x - x0, 0, z - z0, module.Width, module.Height, module.Length)));
        }

        return regions;
    }

    /// <summary>The boxes round the houses of a rectangle: what hangs together from <see cref="HouseRow"/> on. Boxes that overlap are one
    /// house.</summary>
    private static List<(int X0, int Z0, int X1, int Z1)> Houses(VoxelGrid grid, int x0, int z0, int x1, int z1, LookBlocks blocks)
    {
        var walls = new HashSet<(int X, int Z)>();
        for (int x = Math.Max(0, x0); x <= Math.Min(grid.W - 1, x1); x++)
            for (int y = HouseRow; y < grid.H; y++)
            {
                var line = new ReadOnlySpan<ushort>(grid.Blocks, grid.Index(x, y, 0), Math.Min(grid.L, z1 + 1));
                for (int z = LookField.NextBlock(line, Math.Max(0, z0)); z < line.Length; z = LookField.NextBlock(line, z + 1))
                {
                    if (blocks.Is(line[z], LookBlocks.Full | LookBlocks.Glass) && !blocks.Is(line[z], LookBlocks.Log))
                    {
                        walls.Add((x, z));
                    }
                }
            }

        var boxes = new List<(int X0, int Z0, int X1, int Z1)>();
        for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
            {
                if (walls.Contains((x, z)))
                {
                    Join(boxes, Take(walls, x, z));
                }
            }

        return boxes.FindAll(b => b.X1 - b.X0 + 1 >= SmallestHouse && b.Z1 - b.Z0 + 1 >= SmallestHouse);
    }

    /// <summary>Takes the columns that hang together with one out of the set and returns the box round them.</summary>
    private static (int X0, int Z0, int X1, int Z1) Take(HashSet<(int X, int Z)> walls, int x, int z)
    {
        var box = (X0: x, Z0: z, X1: x, Z1: z);
        var open = new Stack<(int X, int Z)>();
        walls.Remove((x, z));
        open.Push((x, z));
        while (open.Count > 0)
        {
            var (cx, cz) = open.Pop();
            box = (Math.Min(box.X0, cx), Math.Min(box.Z0, cz), Math.Max(box.X1, cx), Math.Max(box.Z1, cz));
            foreach (var next in new[] { (cx + 1, cz), (cx - 1, cz), (cx, cz + 1), (cx, cz - 1) })
            {
                if (walls.Remove(next))
                {
                    open.Push(next);
                }
            }
        }

        return box;
    }

    private static void Join(List<(int X0, int Z0, int X1, int Z1)> boxes, (int X0, int Z0, int X1, int Z1) box)
    {
        for (int n = 0; n < boxes.Count; n++)
        {
            var b = boxes[n];
            if (b.X0 <= box.X1 && b.X1 >= box.X0 && b.Z0 <= box.Z1 && b.Z1 >= box.Z0)
            {
                box = (Math.Min(b.X0, box.X0), Math.Min(b.Z0, box.Z0), Math.Max(b.X1, box.X1), Math.Max(b.Z1, box.Z1));
                boxes.RemoveAt(n);
                n = -1; // the wider box may reach another one
            }
        }

        boxes.Add(box);
    }
}
