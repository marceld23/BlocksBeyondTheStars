// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Terrain generation 53 (#4272, the hives and gems): wild hives — a single full hive (<c>beehive_full</c>) standing on
/// living ground where trees grow near or where the world's plant life flowers. The row sits at the END of the prop table
/// (so every older row keeps every column it ever won) and its gate is closed below generation 53, on a world without
/// life, on a cratered or airless body and on a world without solid ground. The roll is the table's stateless per-column
/// hash; the site rules below only ever turn a rolled column down, so the hive is a pure function of (seed, column).
/// Kept in its own file (#1740: <c>WorldGenerator.ChunkFill.cs</c> sits at its size limit). (partial of
/// <see cref="WorldGenerator"/>)
/// </summary>
public sealed partial class WorldGenerator
{
    /// <summary>The block a wild hive is made of — a full hive, the honey inside.</summary>
    internal const string WildHiveBlock = "beehive_full";

    /// <summary>The forest mask above which a column counts as "trees stand near" — the woods' fringe band of
    /// <see cref="StampTrees"/> (0.52 = fringe, 0.62 = the wood itself).</summary>
    private const double WildHiveForestMask = 0.52;

    /// <summary>The flora density at which every rolled column of living ground may carry a hive; a sparser world keeps
    /// only that share of them (a rocky world at 0.03 keeps 30 %), so hives follow how lush a world is.</summary>
    private const double WildHiveLushFlora = 0.10;

    /// <summary>The wild-hive row's gate: generation 53, solid ground, not a cratered body, and a living world (air, plant
    /// life and animals — <see cref="PlanetType.HasLife"/>, which also rules out every airless body).</summary>
    private static bool PropWildHives(WonderProfile w, PlanetType p)
        => w.Generation >= WorldDescription.HivesAndGemsGeneration && PropSolidGround(w, p) && !p.Cratered && p.HasLife;

    /// <summary>Test seam: switches the wild-hive row's stamp off on this generator, so a test can compare a world with
    /// and without its hives (the roll and every other row stay as they are).</summary>
    internal bool WildHivesOffForTest { get; set; }

    /// <summary>Test seam: whether the site rules accept a column (ignoring the roll and the lushness share), and whether
    /// the world's roster flowers.</summary>
    internal (bool Site, bool Flowers) WildHiveSiteForTest(PlanetType planet, int wx, int wz)
        => (WildHiveSiteOk(planet, wx, SurfaceHeight(planet, wx, wz), wz, 0), WorldGrowsFlowers(planet));

    /// <summary>One full hive on the ground — only where <see cref="WildHiveSiteOk"/> accepts the column. The cell is air,
    /// or a small wild plant of the flora pass (<see cref="IsWildSmallPlant"/>), which the hive takes the place of; anything
    /// else (a trunk, a crown, a prop, a stem of a giant plant) keeps its cell and the column stays without a hive.</summary>
    private static void StampWildHive(PropStamp s)
    {
        if (s.Generator.WildHivesOffForTest || !s.Generator.WildHiveSiteOk(s.Planet, s.Wx, s.Sy, s.Wz, s.ShapeHash))
        {
            return;
        }

        int y = s.Sy + 1;
        if (s.Chunk is { } chunk)
        {
            var origin = WorldConstants.ChunkOrigin(chunk.Coord);
            int lx = s.Wx - origin.X, ly = y - origin.Y, lz = s.Wz - origin.Z, cs = WorldConstants.ChunkSize;
            if (lx >= 0 && lx < cs && ly >= 0 && ly < cs && lz >= 0 && lz < cs && s.Generator.IsWildSmallPlant(chunk.Get(lx, ly, lz)))
            {
                chunk.Set(lx, ly, lz, s.Material); // the plant's cell becomes the hive — the plant was one cell, nothing floats
                return;
            }
        }

        s.Set(s.Wx, y, s.Wz, s.Material); // air only
    }

    /// <summary>Whether a block is a small wild plant the flora pass plants on the surface: a catalog species that grows on
    /// the surface, not in water, not hanging, not a crop, not an authored plant (the Fifi plant's berries), not a tree
    /// fruit, not a rainbow cluster plant and not one of the solid cube forms (cactus, crystal, caps). Every such plant is
    /// exactly one cell — the flora pass writes one cell per column, and a <see cref="FloraHeight.Tall"/> plant is only a
    /// taller billboard in that one cell. Trees, giant flora and the Fifi plants are built from their own blocks, none of
    /// them a wild catalog species.</summary>
    private bool IsWildSmallPlant(BlockId block)
    {
        if (block.IsAir || _content.BlockById(block) is not { } def || FloraCatalog.Find(def.Key) is not { } sp)
        {
            return false;
        }

        return sp.OnSurface && !sp.Aquatic && !sp.Hanging && !sp.Cultivated && !sp.Authored && !sp.Fruit && !sp.Rainbow && !sp.Solid;
    }

    /// <summary>Whether a rolled column may carry a wild hive: a world lush enough (the column's shape hash keeps a
    /// <see cref="WildHiveLushFlora"/>-scaled share), dry living ground — the column's own painted ground block (its
    /// memoised profile, the block the column pass laid: grass, alien grass, dirt or mud, no water over it, no beach, no
    /// seep) at the height the prop pass stands on — below the tree line, and either trees standing near (the forest mask
    /// of a biome that grows trees) or a world whose plant life flowers. Pure function of the column.</summary>
    private bool WildHiveSiteOk(PlanetType planet, int wx, int sy, int wz, int shapeHash)
    {
        if (_crateredWorld)
        {
            return false; // an airless moon of a living type: nothing lives on it
        }

        double lush = System.Math.Min(1.0, planet.FloraDensity / WildHiveLushFlora);
        if (shapeHash >= lush * 997.0)
        {
            return false;
        }

        int cx = WorldConstants.WrapX(wx, _circumference);
        var k = ResolveFillContext(planet, new ChunkCoord(WorldConstants.WorldToChunk(cx), WorldConstants.WorldToChunk(sy), WorldConstants.WorldToChunk(wz)));
        System.Span<ColumnBand> bands = stackalloc ColumnBand[MaxColumnBands];
        System.Span<(int Lo, int Hi)> tunnels = stackalloc (int Lo, int Hi)[TunnelMaxSpans];
        var col = ColumnProfileFor(BuildColumnContext(k), cx, wz, bands, tunnels);
        if (col.SurfaceY != sy || col.SeabedY != sy || col.WaterTop > sy || col.BeachHere || col.OilPuddle
            || col.OilSeepLo != int.MaxValue || !IsLivingGround(col.SurfaceId) || TempAt(k.Calib, sy) < TreeLineC)
        {
            return false; // not the column's own dry ground (a hall floor, water, beach, tar), not living ground, too high
        }

        var biome = k.Biomes[col.BiomeIndex];
        bool treesNear = k.Trees && biome.TreeMul * biome.Theme.TreeMulFor(_terrainGeneration) > 0.0
            && ForestMaskAt(planet, k.Seed, wx, wz) > WildHiveForestMask;
        return treesNear || WorldGrowsFlowers(planet);
    }

    /// <summary>The ground a hive may stand on.</summary>
    private static readonly string[] WildHiveGrounds = { "grass", "alien_grass", "dirt", "mud" };

    /// <summary>Whether the surface block is one of <see cref="WildHiveGrounds"/>.</summary>
    private bool IsLivingGround(BlockId surface)
    {
        if (surface.IsAir)
        {
            return false;
        }

        foreach (var key in WildHiveGrounds)
        {
            if (_content.GetBlock(key) is { } ground && ground.NumericId == surface)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether this world's active surface flora holds a flowering species (<see cref="FloraTag.Floral"/>).</summary>
    private bool WorldGrowsFlowers(PlanetType planet)
    {
        ResolveFlora(planet); // already resolved for this chunk — a cached no-op
        foreach (var tags in _floraTagByBlock.Values)
        {
            if ((tags & FloraTag.Floral) != 0)
            {
                return true;
            }
        }

        return false;
    }
}
