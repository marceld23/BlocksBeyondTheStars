// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Terrain generation 62 — the tree stands, partial of <see cref="WorldGenerator"/>: where the trees stand between the great woods.
/// The woods, the crowns and the kinds stay. A wood's fringe held a tree every five to seven blocks, on almost a third of the land,
/// so nobody saw far. From 62 on the same number of trees gathers:
/// <list type="bullet">
/// <item>on the fringe in some of the stands that hold the plants and boulders (WorldGenerator.LandGroupsGen62.cs),</item>
/// <item>on the open land in one small group per <see cref="LoneGroupCell"/> blocks, with hardly a tree between them,</item>
/// <item>and the woods have clearings; long stretches of a pond's shore stay free (<see cref="OpenShoreAt"/>).</item>
/// </list>
/// A jungle stays closed: there only the fringe gathers a little. Below <see cref="WorldDescription.GrowthFormsGeneration"/> the
/// old rule holds bit for bit. Everything here is a function of the seed and the canonical column, asked only for the columns whose
/// roll could plant a tree in the thickest wood.
/// </summary>
public sealed partial class WorldGenerator
{
    /// <summary>The factor on the tree chance in the thick of a wood. No column ever gets more, so no place is denser than on an
    /// older world, and one look at a column's roll drops most columns before any mask is read.</summary>
    internal const double WoodTreeFactor = 9.0;

    /// <summary>The factors of an older world on the fringe of a wood and on the open land.</summary>
    private const double FringeTreeFactor = 2.0, OpenTreeFactor = 0.15;

    /// <summary>The forest mask above which a column lies in a wood, and above which it lies on a wood's fringe.</summary>
    private const double WoodMask = 0.62, WoodFringeMask = 0.52;

    /// <summary>The factors between the stands of the fringe and between the groups of the open land: a single tree here and there.
    /// Single trees hide the view far more than the same number in a group.</summary>
    private const double BareFringeFactor = 0.04, BareOpenFactor = 0.03;

    /// <summary>A type with this tree density is a jungle: its open land stays as it was, its fringe keeps some undergrowth of trees.</summary>
    private const double JungleTreeDensity = 0.04, JungleFringeFactor = 0.3;

    /// <summary>The noise value above which a stand of the fringe holds trees: about a quarter of the fringe, which keeps the trees
    /// per hectare (measured). The threshold is on the noise itself, so the edges of the plants' stands may move without it.</summary>
    private const double TreeStandEdge = 0.65;

    /// <summary>A broad noise over the stands lets some of them merge into a larger one and leaves others without trees; that opens
    /// longer views than an even spread of small stands.</summary>
    private const double TreeStandSpread = 30.0;

    /// <summary>The cell of the groups on open land, in blocks: small enough that hardly any place is without a tree in 32 blocks.</summary>
    private const double LoneGroupCell = 46.0;

    /// <summary>The factor on an open stretch of shore, whatever stands behind it: a tree now and then frames the water.</summary>
    private const double OpenShoreFactor = 0.15;

    /// <summary>The open shore in the pond mask, times the world's terrain scale: about 13 blocks (measured).</summary>
    private const double OpenShoreBand = 1.3;

    /// <summary>The least tree density in the ring of an oasis (#1647).</summary>
    private const double OasisPalmDensity = 0.08;

    /// <summary>The mean factors in a wood, on its fringe and on the open land from generation 62 on, clearings and shores included
    /// (measured): what a cell of the far picture shows that is larger than a stand.</summary>
    private const double WoodMean = 8.0, FringeMean = 2.2, OpenMean = 0.26;

    private const long TreeClearingSalt = 0x7C1EA1, TreeGroupSalt = 0x7C1EA2, TreeEdgeSalt = 0x7C1EA3, TreeSpreadSalt = 0x7C1EA4;

    /// <summary>Patches on a jittered grid, one per cell at most: the clearings of the woods and the groups of the open land.</summary>
    private sealed class TreePatches
    {
        /// <summary>A middle keeps this share of its cell from the cell's edge.</summary>
        public const double Margin = 0.2;

        /// <summary>The edge wanders by up to this share of the radius either way, so no patch is a disc.</summary>
        public const double WanderMax = 0.4;

        public long Salt;

        /// <summary>The cell's edge in blocks, the chance that it holds a patch, and the patch's radius.</summary>
        public double Cell, Chance, MinRadius, RadiusSpan;

        /// <summary>The middles a cell rolls; the one deepest in a stand is taken.</summary>
        public int Middles;

        public double Reach => (MinRadius + RadiusSpan) * (1.0 + WanderMax);
    }

    private static readonly TreePatches WoodClearings =
        new() { Salt = TreeClearingSalt, Cell = 40.0, Chance = 0.45, MinRadius = 6.0, RadiusSpan = 5.0, Middles = 1 };

    private static readonly TreePatches LoneGroups =
        new() { Salt = TreeGroupSalt, Cell = LoneGroupCell, Chance = 1.0, MinRadius = 3.0, RadiusSpan = 2.5, Middles = 4 };

    /// <summary>Lets a world of generation 62 keep the trees of 61, to tell their part of a change. Tests and tools only.</summary>
    internal bool ClassicTreesForTest { get; set; }

    /// <summary>The factor on the tree chance of a column for what draws trees of its own, such as the far picture: 9 / 2 / 0.15 by
    /// the forest mask on older worlds, the stands from generation 62 on. With <paramref name="woodsOnly"/> the answer is the mean
    /// over the land round the column, from the forest mask alone: for cells too large to show one stand.</summary>
    public double TreeFactorFor(PlanetType planet, int worldX, int worldZ, bool woodsOnly = false)
    {
        long seed = PlanetSeed(planet);
        double forest = ForestMaskAt(planet, seed, worldX, worldZ);
        if (!woodsOnly || !LandStandsActive)
        {
            return TreeFactorAt(planet, seed, worldX, worldZ, forest);
        }

        return forest > WoodMask ? WoodMean : forest > WoodFringeMask ? FringeMean : IsJungle(planet) ? OpenTreeFactor : OpenMean;
    }

    private static bool IsJungle(PlanetType planet) => planet.TreeDensity >= JungleTreeDensity;

    /// <summary>The factor on the tree chance of a column whose forest mask is <paramref name="forest"/>, on every generation. An
    /// answer up to <paramref name="needed"/>, the factor at which the column's roll plants a tree, may be too low: the shore is
    /// not looked for when it could not change the outcome.</summary>
    private double TreeFactorAt(PlanetType planet, long seed, int worldX, int worldZ, double forest, double needed = 0.0)
    {
        if (!LandStandsActive || ClassicTreesForTest)
        {
            return forest > WoodMask ? WoodTreeFactor : forest > WoodFringeMask ? FringeTreeFactor : OpenTreeFactor;
        }

        int x = WorldConstants.WrapX(worldX, _circumference), z = Wz(worldZ);
        var land = LandStandsFor(seed, planet);
        bool jungle = IsJungle(planet);
        double factor;
        if (forest > WoodMask)
        {
            factor = InTreePatch(land, WoodClearings, x, z) ? 0.0 : WoodTreeFactor;
        }
        else if (forest > WoodFringeMask)
        {
            double spread = FbmT(seed + TreeSpreadSalt, x, z, TreeStandSpread, octaves: 1) - 0.5;
            factor = StandNoise(land, x, z) + spread > TreeStandEdge ? WoodTreeFactor : jungle ? JungleFringeFactor : BareFringeFactor;
        }
        else if (jungle)
        {
            factor = OpenTreeFactor;
        }
        else
        {
            factor = InTreePatch(land, LoneGroups, x, z) ? WoodTreeFactor : BareOpenFactor;
        }

        bool shoreCounts = factor > needed || OpenShoreFactor > needed;
        return shoreCounts && factor != OpenShoreFactor && OpenShoreAt(planet, seed, x, z) ? OpenShoreFactor : factor;
    }

    /// <summary>The noise behind <see cref="LandStandAt(long, double, double)"/>, whose thick is cut off at one there.</summary>
    private double StandNoise(LandStandWorld land, double x, double z) => FbmT(land.Seed + LandStandSalt, x, z, land.Scale, octaves: 1);

    /// <summary>Whether a canonical column lies on an open stretch of a pond's shore. Outside the pond mask the mask itself says how
    /// near the water is. Inside it a third of the ground is too steep for water, and the water has to be looked for: many banks are
    /// steep, but most of that ground is far from any pond. Rivers and the sea keep their trees.</summary>
    private bool OpenShoreAt(PlanetType planet, long seed, int x, int z)
    {
        if (!HasUplandPonds(planet, out _, out double threshold))
        {
            return false;
        }

        double below = threshold - PondMaskAt(planet, seed, x, z);
        return below < OpenShoreBand / planet.TerrainScale && CoastMaskAt(planet, seed, x, z)
            && (below >= -0.1 * PondBand || PondNear(planet, x, z)); // the first step into the mask is dry on flat ground too
    }

    /// <summary>Whether a pond has water within about six blocks: asked at eight places, for the few trees inside the pond mask.</summary>
    private bool PondNear(PlanetType planet, int x, int z)
    {
        for (int d = 0; d < BeachDirX.Length; d++)
        {
            int reach = d < 4 ? 6 : 4; // the four sides, then the corners
            if (SurfacePondDepth(planet, WorldConstants.WrapX(x + (BeachDirX[d] * reach), _circumference), Wz(z + (BeachDirZ[d] * reach))) > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a canonical column lies in a patch. A patch reaches only a little way out of its cell, so most columns ask
    /// their own cell alone.</summary>
    private bool InTreePatch(LandStandWorld land, TreePatches p, int x, int z)
    {
        int lat = LatPeriod, row = z + (lat / 2); // counted from the seam, as the cells are
        int cellsX = System.Math.Max(1, (int)(_circumference / p.Cell)), cellsZ = System.Math.Max(1, (int)(lat / p.Cell));
        double width = (double)_circumference / cellsX, height = (double)lat / cellsZ;
        double fx = x / width, fz = row / height;
        int cx = (int)fx, cz = (int)fz;
        double nearX = (p.Reach / width) - TreePatches.Margin, nearZ = (p.Reach / height) - TreePatches.Margin;
        int lastX = cx + 1 - fx <= nearX ? 1 : 0, lastZ = cz + 1 - fz <= nearZ ? 1 : 0;
        double edge = 0.0;
        for (int i = fx - cx <= nearX ? -1 : 0; i <= lastX; i++)
        {
            for (int j = fz - cz <= nearZ ? -1 : 0; j <= lastZ; j++)
            {
                double q = TreePatchQ(land, p, (cx + i + cellsX) % cellsX, (cz + j + cellsZ) % cellsZ, width, height, x, row);
                if (q > (1.0 + TreePatches.WanderMax) * (1.0 + TreePatches.WanderMax))
                {
                    continue; // out of reach, whatever the edge does
                }

                edge = edge > 0.0 ? edge : TreePatchEdge(land.Seed, x, z);
                if (q <= edge * edge)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The factor on the radius of a patch at a column: its edge wanders in and out over a few blocks.</summary>
    private double TreePatchEdge(long seed, int x, int z)
    {
        double wander = (FbmT(seed + TreeEdgeSalt, x, z, 7.0, octaves: 1) - 0.5) * 1.6;
        return 1.0 + System.Math.Clamp(wander, -TreePatches.WanderMax, TreePatches.WanderMax);
    }

    /// <summary>The squared distance of a column to the middle of a cell's patch in radii, or <see cref="double.MaxValue"/> when
    /// the cell holds none, the column is out of its reach, or another of the rolled middles lies nearer: a group that has one close by
    /// ends in a straight side there, which <c>OpenMean</c> was measured with. So the stands are asked only when a middle is near.</summary>
    private double TreePatchQ(LandStandWorld land, TreePatches p, int gi, int gj, double width, double height, int x, int row)
    {
        ulong cell = Noise.Hash(land.Seed + p.Salt, gi, 0, gj);
        if ((cell & 0xFFF) / 4096.0 >= p.Chance)
        {
            return double.MaxValue;
        }

        double radius = p.MinRadius + (p.RadiusSpan * ((cell >> 12) & 0xFFFF) / 65536.0);
        double nearest = double.MaxValue;
        int near = 0;
        for (int k = 0; k < p.Middles; k++)
        {
            TreePatchMiddle(land.Seed, p, gi, gj, k, width, height, out double mx, out double mz);
            double dx = WorldConstants.WrapDeltaX(mx - x, _circumference), dz = WorldConstants.WrapDeltaZ(mz - row, _circumference);
            double d2 = (dx * dx) + (dz * dz);
            (nearest, near) = d2 < nearest ? (d2, k) : (nearest, near);
        }

        return nearest > p.Reach * p.Reach || (p.Middles > 1 && near != DeepestMiddle(land, p, gi, gj, width, height))
            ? double.MaxValue : nearest / (radius * radius);
    }

    /// <summary>The rolled middle of a cell that lies deepest in a stand: the group's.</summary>
    private int DeepestMiddle(LandStandWorld land, TreePatches p, int gi, int gj, double width, double height)
    {
        double deepest = -1.0;
        int best = 0;
        for (int k = 0; k < p.Middles; k++)
        {
            TreePatchMiddle(land.Seed, p, gi, gj, k, width, height, out double mx, out double mz);
            double stand = StandNoise(land, mx, mz - (LatPeriod / 2));
            (deepest, best) = stand > deepest ? (stand, k) : (deepest, best);
        }

        return best;
    }

    /// <summary>One rolled middle of a cell; <paramref name="mz"/> counts from the latitude seam.</summary>
    private static void TreePatchMiddle(long seed, TreePatches p, int gi, int gj, int k, double width, double height, out double mx, out double mz)
    {
        const double inner = (1.0 - (2.0 * TreePatches.Margin)) / 0x1000000;
        ulong h = Noise.Hash(seed + p.Salt, gi, 1 + k, gj);
        mx = (gi + TreePatches.Margin + (inner * (h & 0xFFFFFF))) * width;
        mz = (gj + TreePatches.Margin + (inner * ((h >> 24) & 0xFFFFFF))) * height;
    }
}
