// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How high the marks round a cell are (selection frame, cracks, the picture a regrowing plant rises as): one block, or the
    /// whole bundle of a growth form that is drawn above its cell (<see cref="GrowthForms"/>). One hit takes all of it, so the frame
    /// shows all of it. A lower bundle keeps the cell's frame, as every small plant does.
    /// </summary>
    public static class GrowthOutline
    {
        /// <summary>The height in blocks of the frame round a cell given in scene coordinates.</summary>
        public static float HeightAt(GameBootstrap game, int x, int y, int z)
        {
            if (game?.World == null)
            {
                return 1f;
            }

            string key = game.Content?.BlockById(game.World.GetBlock(x, y, z))?.Key;
            if (key == null || !GrowthForms.IsGrowthForm(key))
            {
                return 1f;
            }

            // The height belongs to the canonical cell; the scene runs on past the world's seam.
            int circumference = game.Circumference;
            return Mathf.Max(1f, GrowthForms.Height(key, WorldConstants.WrapX(x, circumference), y, WorldConstants.WrapZ(z, circumference)));
        }

        /// <summary>The middle of that frame above the cell's lower face: a hanging bundle reaches down out of its cell, every
        /// other one up.</summary>
        public static float MiddleAt(GameBootstrap game, int x, int y, int z, float height)
        {
            string key = height > 1f ? game?.Content?.BlockById(game.World.GetBlock(x, y, z))?.Key : null;
            return key != null && PlantForms.Hangs(key) ? 1f - (height * 0.5f) : height * 0.5f;
        }

        /// <summary>The upright stretch of a crossed picture <paramref name="drawn"/> blocks high that stands in for the plant of a
        /// canonical cell: 1 for every plant but a growth form, whose picture ends where its body does.</summary>
        public static float PictureStretch(string key, Vector3Int cell, float drawn)
            => key != null && GrowthForms.IsGrowthForm(key)
                ? GrowthForms.Height(key, cell.x, cell.y, cell.z) * PlantForms.GrowthPictureRoom / drawn
                : 1f;
    }
}
