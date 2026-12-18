// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// The WRECK SIGNS of terrain generation 56 (<see cref="WorldDescription.WreckSignsGeneration"/>, docs/developer/WORLD_GENERATION.md
/// §73.1): what tells a ship wreck has lain there for a long time.
/// <list type="bullet">
/// <item><b>Failing lamps</b> (#4444) — about every sixth lamp the ruin kills (<see cref="FailingLampShare"/>) becomes its
/// failing twin (<see cref="Shared.Definitions.FailingLamps"/>): the giant wrecks on a planet and in space and the small ship
/// wrecks. A ruin option (<see cref="RuinOptions.FailingLampShare"/>), so the pass draws it on a lane of its own.</item>
/// <item><b>Alien slime</b> (#4445) — about every second human giant wreck and every alien one carries patches of
/// <see cref="SlimeBlock"/> on its floors, beside a wall (<see cref="LaySlime"/>), after the ruin pass and after its markers
/// settled. The slime is a flat walk-over sheet (<see cref="BlockShape.Sheet"/>), so it never closes a walkway.</item>
/// </list>
/// Callers gate both on the world's generation (<see cref="Applies"/>): a wreck of an older world comes out bit-identical — a
/// giant wreck's pinned design would not survive a changed ruin. Pure and deterministic.
/// </summary>
public static class WreckSigns
{
    /// <summary>The share of the dying lamps that fail instead (#4444).</summary>
    public const double FailingLampShare = 1.0 / 6.0;

    /// <summary>The block of the slime patches (#4445).</summary>
    public const string SlimeBlock = "alien_slime";

    /// <summary>The chance a human giant wreck carries slime at all; an alien one always does.</summary>
    public const double HumanSlimeChance = 0.5;

    /// <summary>How many cells of slime a human wreck aims for: <see cref="HumanSlimeMin"/> plus up to
    /// <see cref="HumanSlimeSpread"/> more (a few dozen).</summary>
    public const int HumanSlimeMin = 28, HumanSlimeSpread = 20;

    /// <summary>How many cells of slime the alien ship aims for (clearly more): <see cref="AlienSlimeMin"/> plus up to
    /// <see cref="AlienSlimeSpread"/> more.</summary>
    public const int AlienSlimeMin = 110, AlienSlimeSpread = 50;

    /// <summary>A patch is 3 to 3 + <see cref="PatchSpread"/> − 1 cells; at most <see cref="MaxPatches"/> are tried.</summary>
    private const int PatchMin = 3, PatchSpread = 6, MaxPatches = 200;

    /// <summary>Block keys a patch never lies on (by part of the key): doors and hatches, ladders and stairs, beds, containers,
    /// consoles and lamps — and slime itself.</summary>
    private static readonly string[] NoFloorParts =
    {
        "door", "hatch", "ladder", "stair", "bed", "crate", "chest", "console", "light", "lamp", "slime",
    };

    /// <summary>The four sides a patch grows to and a wall is looked for on, in a fixed order.</summary>
    private static readonly (int Dx, int Dz)[] Sides = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    /// <summary>Whether a world of <paramref name="terrainGeneration"/> shows the wreck signs.</summary>
    public static bool Applies(int terrainGeneration) => terrainGeneration >= WorldDescription.WreckSignsGeneration;

    /// <summary>The ruin options' failing-lamp share for a wreck: <see cref="FailingLampShare"/> with the signs, else 0.</summary>
    public static double FailingShareFor(bool signs) => signs ? FailingLampShare : 0.0;

    /// <summary>
    /// Lays the slime patches of a giant wreck in place (see the class summary) and returns how many cells it laid (0 when the
    /// wreck's roll says none or the content has no slime). A patch cell is a free cell (and the one above it free) inside the
    /// hull — a block somewhere above it in its column — above the ground row (never in a buried cavity), on a plain solid floor
    /// cube that is no door, hatch, ladder, stair, bed, container, console or lamp, with a block beside it at the same height
    /// (a wall or a corner), never a kept cell and never within a cell of an <paramref name="avoid"/> cell (the markers: chests,
    /// sounds, entrances, doorways, the bridge — a cell, its neighbours and the rows from one below to two above).
    /// </summary>
    internal static int LaySlime(VoxelGrid grid, GameContent content, long seed, bool alien, int groundRow,
        IEnumerable<Vector3i> avoid)
    {
        ushort slime = content.GetBlock(SlimeBlock)?.NumericId.Value ?? 0;
        if (slime == 0 || (!alien && StableHashing.Unit(StableHashing.Mixed("slime:roll", seed)) >= HumanSlimeChance))
        {
            return 0;
        }

        var spots = SlimeSpots(grid, content, groundRow, Blocked(grid, avoid));
        if (spots.Count == 0)
        {
            return 0;
        }

        int target = alien
            ? AlienSlimeMin + StableHashing.Index("slime:amount", seed, AlienSlimeSpread + 1)
            : HumanSlimeMin + StableHashing.Index("slime:amount", seed, HumanSlimeSpread + 1);
        int shape = ShapeCode.Pack(BlockShape.Sheet, 0, ShapeCode.UpPlusY);
        var open = new BitArray(grid.Blocks.Length);
        foreach (int i in spots)
        {
            open[i] = true;
        }

        int laid = 0;
        for (int k = 0; k < MaxPatches && laid < target; k++)
        {
            ulong mix = StableHashing.Mix64(unchecked((ulong)seed) ^ (0xD1B54A32D192ED03UL * (ulong)(k + 1)));
            int start = spots[StableHashing.Index(mix, spots.Count)];
            int size = PatchMin + StableHashing.Index(StableHashing.Mix64(mix), PatchSpread);
            laid += GrowPatch(grid, open, start, Math.Min(size, target - laid), slime, shape);
        }

        return laid;
    }

    /// <summary>Grows one patch from <paramref name="start"/> over the open spots of its floor (a breadth-first walk over the
    /// four sides, in a fixed order) until it holds <paramref name="size"/> cells. Returns how many it laid.</summary>
    private static int GrowPatch(VoxelGrid grid, BitArray open, int start, int size, ushort slime, int shape)
    {
        if (!open[start])
        {
            return 0;
        }

        var queue = new Queue<int>();
        queue.Enqueue(start);
        open[start] = false;
        int laid = 0, layer = grid.H * grid.L;
        while (queue.Count > 0 && laid < size)
        {
            int i = queue.Dequeue();
            int x = i / layer, y = (i % layer) / grid.L, z = i % grid.L;
            grid.Set(x, y, z, slime, shape: shape);
            laid++;
            foreach (var (dx, dz) in Sides)
            {
                int nx = x + dx, nz = z + dz;
                if (grid.In(nx, y, nz) && open[grid.Index(nx, y, nz)])
                {
                    int n = grid.Index(nx, y, nz);
                    open[n] = false;
                    queue.Enqueue(n);
                }
            }
        }

        return laid;
    }

    /// <summary>Every cell a patch may cover (see <see cref="LaySlime"/>), in cell order — one pass over the grid.</summary>
    private static List<int> SlimeSpots(VoxelGrid grid, GameContent content, int groundRow, BitArray blocked)
    {
        var top = new int[grid.W * grid.L]; // per column: the highest row holding a block, -1 for none
        for (int x = 0; x < grid.W; x++)
        {
            for (int z = 0; z < grid.L; z++)
            {
                int y = grid.H - 1;
                while (y >= 0 && grid.Blocks[grid.Index(x, y, z)] == 0)
                {
                    y--;
                }

                top[(x * grid.L) + z] = y;
            }
        }

        var floorOk = new Dictionary<ushort, bool>();
        var spots = new List<int>();
        int layer = grid.H * grid.L;
        for (int i = 0; i < grid.Blocks.Length; i++)
        {
            int x = i / layer, y = (i % layer) / grid.L, z = i % grid.L;
            if (y > Math.Max(0, groundRow) && top[(x * grid.L) + z] > y + 1 && Spot(grid, content, floorOk, blocked, x, y, z))
            {
                spots.Add(i);
            }
        }

        return spots;
    }

    private static bool Spot(VoxelGrid grid, GameContent content, Dictionary<ushort, bool> floorOk, BitArray blocked,
        int x, int y, int z)
    {
        int i = grid.Index(x, y, z);
        if (grid.Blocks[i] != 0 || blocked[i] || grid.Keep[i] || grid.Cavity[i] || grid.Solid(x, y + 1, z))
        {
            return false;
        }

        ushort below = grid.Blocks[grid.Index(x, y - 1, z)];
        if (below == 0 || grid.ShapeAt(x, y - 1, z) != 0 || !PlainFloor(content, floorOk, below))
        {
            return false;
        }

        foreach (var (dx, dz) in Sides)
        {
            if (grid.Solid(x + dx, y, z + dz))
            {
                return true; // a wall or a corner beside it
            }
        }

        return false;
    }

    /// <summary>Whether a block is a plain floor a patch may lie on (cached per id).</summary>
    private static bool PlainFloor(GameContent content, Dictionary<ushort, bool> cache, ushort id)
    {
        if (!cache.TryGetValue(id, out bool ok))
        {
            var def = content.BlockById(new Shared.Primitives.BlockId(id));
            ok = def is { Solid: true, Liquid: false } && (def.Category == "building" || def.Category == "terrain") && !def.Usable;
            if (ok)
            {
                foreach (string part in NoFloorParts)
                {
                    ok &= def!.Key.IndexOf(part, StringComparison.Ordinal) < 0;
                }
            }

            cache[id] = ok;
        }

        return ok;
    }

    /// <summary>The cells kept free of slime round every <paramref name="avoid"/> cell: the cell's column and its eight
    /// neighbours, from one row below to two rows above.</summary>
    private static BitArray Blocked(VoxelGrid grid, IEnumerable<Vector3i> avoid)
    {
        var blocked = new BitArray(grid.Blocks.Length);
        foreach (var p in avoid)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dy = -1; dy <= 2; dy++)
                    {
                        if (grid.In(p.X + dx, p.Y + dy, p.Z + dz))
                        {
                            blocked[grid.Index(p.X + dx, p.Y + dy, p.Z + dz)] = true;
                        }
                    }
                }
            }
        }

        return blocked;
    }
}
