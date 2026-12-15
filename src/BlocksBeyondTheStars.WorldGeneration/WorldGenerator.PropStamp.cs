// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>What a set-dressing prop shape stamps with (<see cref="PropStamp"/>, #1644) and where its cells may stand: on
/// their own column's ground, never hanging over a lower neighbour or a cave mouth (#4415). Partial of
/// <see cref="WorldGenerator"/>; the prop table and the shapes are in <c>WorldGenerator.Stamps.cs</c>.</summary>
public sealed partial class WorldGenerator
{
    /// <summary>Everything a prop shape needs to stamp itself (#1644): the column, the surface height, the
    /// per-column shape hash, the resolved blocks and the air-only cell setter.</summary>
    private readonly struct PropStamp
    {
        public PropStamp(WorldGenerator generator, PlanetType planet, int wx, int sy, int wz, int shapeHash,
            BlockId material, BlockId cache, System.Action<int, int, int, BlockId> set, BlockId secondary = default, ChunkData? chunk = null)
        {
            Chunk = chunk;
            Generator = generator;
            Planet = planet;
            Wx = wx;
            Sy = sy;
            Wz = wz;
            ShapeHash = shapeHash;
            Material = material;
            Cache = cache;
            Set = set;
            Secondary = secondary;
        }

        public readonly BlockId Secondary;                      // #1648: a row's second block (glass, pipe), Air if none
        public readonly ChunkData? Chunk;                       // #4272: the chunk being stamped (a wild hive may take a small plant's cell)

        public readonly WorldGenerator Generator;
        public readonly PlanetType Planet;
        public readonly int Wx, Sy, Wz;
        public readonly int ShapeHash;                          // per-column 0..996 (the former h1)
        public readonly BlockId Material;                       // the row's material, resolved for this world
        public readonly BlockId Cache;                          // data_cache (Air when the content lacks it)
        public readonly System.Action<int, int, int, BlockId> Set; // fills AIR cells only, never carves

        /// <summary>#4415: whether a cell at the prop's foot (one over <see cref="Sy"/>) in column (<paramref name="x"/>,
        /// <paramref name="z"/>) rests on that column's own ground — the ground there is not lower than the root's and no
        /// worm tunnel opened the cell under it (#4402). A shape that places a side cell at its root's height asks this:
        /// over a lower neighbour on a slope, or beside a cave mouth, the cell would hang in the air.</summary>
        public bool Foot(int x, int z)
            => Generator.SurfaceHeight(Planet, x, z) >= Sy && !Generator.TunnelOpensGround(Planet, x, z, Sy);

        /// <summary>Places <paramref name="block"/> at the prop's foot in column (<paramref name="x"/>, <paramref name="z"/>)
        /// where <see cref="Foot"/> holds — always in the root's own column, whose ground the stamp pass checked.</summary>
        public void SetFoot(int x, int z, BlockId block)
        {
            if ((x == Wx && z == Wz) || Foot(x, z))
            {
                Set(x, Sy + 1, z, block);
            }
        }
    }

    /// <summary>Tests: called for every cell the set-dressing props write (the row's name, the prop's root column, the cell).</summary>
    internal System.Action<string, int, int, Vector3i>? PropCellWrittenForTest { get; set; }

    /// <summary>#4415: whether a prop cell would stand in a column whose ground cell a worm tunnel opened (#4402) — over a
    /// cave mouth nothing carries it. Chunk-independent, so a prop straddling a chunk edge is cut the same from either side.</summary>
    private bool PropOverCaveMouth(PlanetType planet, int wx, int wy, int wz)
    {
        int ground = SurfaceHeight(planet, wx, wz);
        return wy > ground && TunnelOpensGround(planet, wx, wz, ground);
    }
}
