// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client.FarTerrain
{
    public sealed partial class FarTerrainSource
    {
        /// <summary>
        /// #4911: the height a body at <paramref name="feetY"/> stands at on the natural land of a column — the top of the ground,
        /// of ice, or swimming height under the surface of a sea or a crater lake; a shape that hangs over the land (a sky island,
        /// an arch, a crown) where the feet are on or above it. The column may lie outside the world's own range: it is wrapped
        /// here on both ground axes.
        /// </summary>
        public float StandHeight(int worldX, int worldZ, float feetY)
        {
            int x = WorldConstants.WrapX(worldX, Circumference), z = WorldConstants.WrapZ(worldZ, Circumference);
            int ground = _generator.SurfaceHeight(Planet, x, z);
            var land = GroundSample(x, z, ground, detail: false);
            float stand = Swum(land.Surface) ? System.Math.Max(ground + 1, land.Top - SwimRules.FloatDepth) : land.Top; // wading, or swimming
            if (!_bands)
            {
                return stand;
            }

            System.Span<WorldGenerator.ColumnBand> bands = stackalloc WorldGenerator.ColumnBand[WorldGenerator.MaxColumnBands];
            int count = _generator.GetExtraBands(Planet, x, z, bands);
            for (int i = 0; i < count; i++)
            {
                if (bands[i].Kind == WorldGenerator.BandKind.Waterfall)
                {
                    continue;
                }

                var surface = BandSample(bands[i], x, z, detail: false);
                float top = Swum(surface.Surface) ? surface.Top - SwimRules.FloatDepth : surface.Top;
                if (top > stand && top <= feetY + StandInGround.SurfaceMargin)
                {
                    stand = top;
                }
            }

            return stand;
        }

        private static bool Swum(FarSurface surface) => surface == FarSurface.Water || surface == FarSurface.Gas;
    }
}
