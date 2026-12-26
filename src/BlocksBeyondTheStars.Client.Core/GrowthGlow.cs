// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The soft glow of the growth forms (<see cref="GrowthForms"/>): in the dark the crystal group, the tips of the finger coral
    /// and the blossoms of the blossom vine shine a little by themselves. It is a look and no light: nothing around them gets
    /// brighter, and by day nothing of it shows.
    /// <para>
    /// How much is the world's <see cref="GlowLevel"/>, the rule every glowing plant follows: four worlds in ten have none, three
    /// have one glowing species, and the crystal is the one here. The level is worked out from the seed like the world's other
    /// colours, by the generator's own function, so it needs no word from the server.
    /// </para>
    /// </summary>
    public static class GrowthGlow
    {
        /// <summary>The block shaders know the soft glow by its strength (FloraAccent.hlsl, BBTS_SOFT_GLOW): it stays below this, and
        /// every other glowing plant above.</summary>
        public const float Limit = 0.25f;

        /// <summary>Under this only a part of the form shines, the tips or the blossoms (BBTS_SOFT_GLOW_PART). The cutout code cannot
        /// say it: a coral has the crystal's, as the wind moves neither.</summary>
        public const float PartLimit = 0.08f;

        /// <summary>What the strength of such a part is divided by to lie there; the shaders multiply it back.</summary>
        public const float PartScale = 4f;

        /// <summary>The glow level of the world a client stands on; <see cref="GlowLevel.None"/> where there is no planet.</summary>
        public static GlowLevel LevelOf(PlanetType? planet, long worldSeed, string? bodyId, int terrainGeneration)
            => planet == null
                ? GlowLevel.None
                : GlowRules.LevelFor(planet, WorldGenerator.RosterSeedFor(worldSeed, bodyId), terrainGeneration);

        /// <summary>What a block's faces carry as emission on a world of this level; 0 for every block without the soft glow. All
        /// three forms shine equally strongly: the coral's tips and the vine's blossoms are only written in the lower range.</summary>
        public static float StrengthOf(string? blockKey, GlowLevel level)
        {
            bool crystal = blockKey == GrowthForms.PrismClusterKey;
            if (!crystal && blockKey is not (GrowthForms.FingerCoralKey or GrowthForms.BlossomVineKey))
            {
                return 0f;
            }

            float strength = level switch
            {
                GlowLevel.Luminous => 0.2f,
                GlowLevel.Normal => 0.14f,
                GlowLevel.Low when crystal => 0.09f,
                _ => 0f,
            };
            return crystal ? strength : strength / PartScale;
        }
    }
}
