// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client
{
    public static partial class ChunkMesher
    {
        /// <summary>The soft glow of this world's growth forms (<see cref="GrowthGlow"/>) by block id; null on a world without
        /// glowing plants. A block's own emission is the same on every world, so this one stands beside it. Replaced as a
        /// whole: the mesher reads it on its workers.</summary>
        private static volatile float[] _growthGlow;

        /// <summary>Sets how much the growth forms shine on the world the next chunks are built for (main thread, with the world's
        /// colours).</summary>
        public static void UseGrowthGlow(GameContent content, GlowLevel level)
        {
            float[] glow = null;
            foreach (string key in GrowthForms.Keys)
            {
                float strength = GrowthGlow.StrengthOf(key, level);
                if (strength > 0f && content?.GetBlock(key) is { } form)
                {
                    int id = form.NumericId.Value;
                    if (glow == null || glow.Length <= id)
                    {
                        System.Array.Resize(ref glow, id + 1);
                    }

                    glow[id] = strength;
                }
            }

            _growthGlow = glow;
        }

        /// <summary>What a plant's faces carry as emission: the block's own (<paramref name="emission"/>), or the soft glow a growth
        /// form has on this world. The body, the far picture and the plain tile all read this one number, and nothing that spreads
        /// light does. <paramref name="onPlanet"/> = the chunk wears a world's colours; a ship's cells have no world to ask.</summary>
        public static float WithGrowthGlow(BlockId id, bool onPlanet, float emission)
        {
            float[] glow = _growthGlow;
            return glow != null && onPlanet && id.Value < glow.Length && glow[id.Value] > 0f ? glow[id.Value] : emission;
        }
    }
}
