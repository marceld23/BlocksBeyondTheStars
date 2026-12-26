// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Terrain generation 62 — the blossom vines under the crowns, partial of <see cref="WorldGenerator"/>. Hung like the fruit
/// (WorldGenerator.FruitTreesGen14.cs): a second recorder keeps the tree's whole cell sequence, so a tree across a chunk's edge
/// picks the same cells from both sides, and only air under a leaf that was really written gets a strand. Unlike the fruit they are
/// hung after every other pass that grows something, so not one leaf of any crown differs from generation 61.
/// </summary>
public sealed partial class WorldGenerator
{
    private const long BlossomTreeSalt = 0x62_6E0B09;

    /// <summary>How far over the tree's own ground a strand hangs at least: the longest reaches most of the way into the cell below
    /// its own, and over the small plants.</summary>
    private const int BlossomFoot = 3;

    /// <summary>A recorder for the blossom vines of the tree about to be built, or null when it bears none: an older world, a type
    /// without them, another kind, or a tree whose roll says no. In a thick wood (<paramref name="inWood"/>) the crowns grow into
    /// each other and most places turn out to be taken, so the tree tries twice as many.</summary>
    private FruitRecorder? BlossomVinesFor(PlanetType planet, long seed, TreeKind kind, int wx, int wz, BlockId foliage, bool inWood,
        System.Action<int, int, int, BlockId, bool> inner)
    {
        if (kind is not (TreeKind.Blossom or TreeKind.Willow or TreeKind.Jungle or TreeKind.Umbrella)
            || GrowthPlanFor(planet) is not { BlossomShare: > 0.0 } plan || StableHashing.Unit(BlossomTreeHash(seed, wx, wz)) >= plan.BlossomShare)
        {
            return null;
        }

        var row = plan.Rows[plan.Blossom];
        int tries = inWood ? 2 : 1;
        return new FruitRecorder(inner, foliage, plan.Ids[plan.Blossom], 0, row.Min * tries, row.Max * tries);
    }

    private ulong BlossomTreeHash(long seed, int wx, int wz)
        => StableHashing.Mix64(FruitRules.TreeHash(seed + BlossomTreeSalt, WorldConstants.WrapX(wx, _circumference), Wz(wz)));

    /// <summary>Hangs the strands of the trees that reach into this chunk; a cell that holds a fruit or another tree's leaf is
    /// taken.</summary>
    private void HangBlossomVines(ChunkData chunk, FillContext k, List<(FruitRecorder Tree, int X, int Z)>? trees)
    {
        if (trees is null)
        {
            return;
        }

        foreach (var (tree, x, z) in trees)
        {
            HangBlossomVines(tree, k.Planet, chunk, k.Origin, k.Seed, x, z);
        }
    }

    private void HangBlossomVines(FruitRecorder rec, PlanetType planet, ChunkData chunk, Vector3i origin, long seed, int wx, int wz)
    {
        const int cs = WorldConstants.ChunkSize;
        bool Here((int X, int Y, int Z) leaf)
        {
            int ly = leaf.Y - 1 - origin.Y;
            return leaf.X >= origin.X && leaf.X < origin.X + cs && ly >= 0 && ly < cs && leaf.Z >= origin.Z && leaf.Z < origin.Z + cs;
        }

        if (!rec.Leaves.Exists(Here))
        {
            return; // the crown hangs over other chunks
        }

        // Only leaves high enough over the ground and with two cells of the tree's own air below them, or a low crown would lose most
        // of its strands.
        var high = rec.Leaves.FindAll(leaf => !rec.Cells.Contains((leaf.X, leaf.Y - 1, leaf.Z)) && !rec.Cells.Contains((leaf.X, leaf.Y - 2, leaf.Z))
            && leaf.Y - 1 >= SurfaceHeight(planet, leaf.X, leaf.Z) + BlossomFoot);
        ulong hash = StableHashing.Mix64(BlossomTreeHash(seed, wx, wz));
        foreach (var (x, y, z) in FruitRules.PickFruitCells(high, rec.Cells, hash, rec.MinFruit, rec.MaxFruit))
        {
            int lx = x - origin.X, ly = y - origin.Y, lz = z - origin.Z;
            if (!Here((x, y + 1, z)))
            {
                continue; // a neighbour chunk hangs that one
            }

            if (ly + 1 >= cs || !chunk.Get(lx, ly, lz).IsAir || chunk.Get(lx, ly + 1, lz) != rec.Foliage)
            {
                continue; // another tree has grown into it or has the leaf's place; a leaf in the chunk above cannot be looked at
            }

            chunk.Set(lx, ly, lz, rec.Fruit);
        }
    }
}
