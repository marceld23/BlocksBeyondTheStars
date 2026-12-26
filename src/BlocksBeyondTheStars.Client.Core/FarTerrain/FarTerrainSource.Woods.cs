// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client.FarTerrain
{
    /// <summary>Where the world's trees are, for the trees on the horizon: the generator's own woods and stands, and which ground of
    /// which biome they root in.</summary>
    public sealed partial class FarTerrainSource
    {
        /// <summary>The generator's tree line (°C): colder ground carries no tree. Snow lies from 0 °C down, so between the two trees
        /// stand in the snow.</summary>
        private const double TreeLineC = -4.0;

        /// <summary>The trees of one biome: the ground they root in, how many against the planet's density, and whether its theme grows
        /// palms or dead snags, the only trees of a beach.</summary>
        private readonly struct BiomeWood
        {
            public BiomeWood(ushort ground, double trees, bool beach)
            {
                Ground = ground;
                Trees = trees;
                Beach = beach;
            }

            public readonly ushort Ground;
            public readonly double Trees;
            public readonly bool Beach;
        }

        private BiomeWood[]? _biomeWoods; // per entry of the planet's biome list, asked first with the first tree

        /// <summary>How often <see cref="TreeFactor"/> was asked (diagnostics: a far view without trees must not pay for it).</summary>
        public int TreeFactorsAsked { get; private set; }

        /// <summary>The factor on the tree chance of a column (<see cref="WorldGenerator.TreeFactorFor"/>): high in a wood, near zero on
        /// open land. <paramref name="woodsOnly"/> asks for the mean round the column, for cells too large to show one stand.</summary>
        public double TreeFactor(int worldX, int worldZ, bool woodsOnly)
        {
            TreeFactorsAsked++;
            return _generator.TreeFactorFor(Planet, worldX, worldZ, woodsOnly);
        }

        /// <summary>How well trees grow at a sampled column, against the planet's own tree density: what its biome and that one's
        /// flora theme make of it, 0 where no tree roots. The biome's ground counts, not what the sample shows: a wood in the snow
        /// is a wood, and the coarse level shows the planet's main ground everywhere.</summary>
        public double TreeGrowth(int worldX, int worldZ, in FarSample sample, HashSet<ushort> treeGround)
        {
            ushort sand = BlockIdOf("sand");
            bool land = sample.Surface == FarSurface.Ground && (treeGround.Contains(sample.Block) || sample.Block == sand
                || sample.Block == BlockIdOf("snow") || sample.Block == BlockIdOf(Planet.SurfaceBlock));
            if (!land)
            {
                return 0.0; // water, a frozen sea, a rock that rests on the column
            }

            var wood = WoodOf(worldX, worldZ);
            bool roots = wood.Trees > 0.0 && (treeGround.Contains(wood.Ground) || wood.Ground == sand);
            return roots && _generator.AirTemperatureAt(Planet, sample.Top - 1) >= TreeLineC ? wood.Trees : 0.0;
        }

        /// <summary>Whether a tree may be drawn at this very column. The sample of a cell is its corner, and the tree stands anywhere in
        /// the cell: in a pond, on a beach, on a bare deck. Asked only for the cells that won a tree. The coarse level
        /// (<paramref name="detail"/> off) looks for the sea and the decks alone; brooks and beaches would cost it six times as much.</summary>
        public bool RootsAt(int worldX, int worldZ, HashSet<ushort> treeGround, bool detail)
        {
            var at = Sample(worldX, worldZ, detail);
            if (TreeGrowth(worldX, worldZ, at, treeGround) <= 0.0 || OnBareDeck(worldX, worldZ, at.Top))
            {
                return false;
            }

            return !detail || (_generator.SurfaceGen1WaterDepth(Planet, worldX, worldZ) == 0
                && (WoodOf(worldX, worldZ).Beach || !_generator.IsBeachColumn(Planet, worldX, worldZ)));
        }

        /// <summary>Whether the column's top is a band no tree grows on: a rock cap, an ice floe, a mat. Pillar crowns and islands bear
        /// trees.</summary>
        private bool OnBareDeck(int worldX, int worldZ, int top)
        {
            if (!_bands || _generator.SurfaceHeight(Planet, worldX, worldZ) + 1 == top)
            {
                return false;
            }

            System.Span<WorldGenerator.ColumnBand> bands = stackalloc WorldGenerator.ColumnBand[WorldGenerator.MaxColumnBands];
            int n = _generator.GetExtraBands(Planet, worldX, worldZ, bands);
            for (int i = 0; i < n; i++)
            {
                if (bands[i].Top + 1 == top)
                {
                    return bands[i].Kind is not (WorldGenerator.BandKind.Crown or WorldGenerator.BandKind.Island);
                }
            }

            return false;
        }

        private BiomeWood WoodOf(int worldX, int worldZ)
        {
            var biomes = _biomeWoods ??= BiomeWoods();
            return biomes[biomes.Length == 1 ? 0 : _generator.BiomePoolIndexAt(Planet, worldX, worldZ)];
        }

        private BiomeWood[] BiomeWoods()
        {
            if (Planet.Biomes.Count == 0)
            {
                return new[] { WoodOn(Planet.SurfaceBlock, null, 1.0) };
            }

            var biomes = new BiomeWood[Planet.Biomes.Count];
            for (int i = 0; i < biomes.Length; i++)
            {
                var b = Planet.Biomes[i];
                biomes[i] = WoodOn(b.SurfaceBlock, b.FloraTheme, b.TreeDensityMul);
            }

            return biomes;
        }

        private BiomeWood WoodOn(string ground, string? themeKey, double density)
        {
            int generation = _generator.TerrainGeneration;
            var theme = FloraThemes.Resolve(string.IsNullOrWhiteSpace(themeKey) ? Planet.FloraTheme : themeKey);
            double trees = density * theme.TreeMulFor(generation) * (ground == "sand" ? theme.SandShareFor(generation) : 1.0);
            bool beach = System.Array.IndexOf(theme.Trees, TreeKind.Palm) >= 0 || System.Array.IndexOf(theme.Trees, TreeKind.Dead) >= 0;
            return new BiomeWood(BlockIdOf(ground), trees, beach);
        }
    }
}
