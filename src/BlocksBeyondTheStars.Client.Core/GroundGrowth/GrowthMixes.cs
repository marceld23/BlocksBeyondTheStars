// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using static BlocksBeyondTheStars.Client.GrowthKind;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What grows together (<see cref="GroundGrowthRules.KindAt"/>): eight entries per ground and place, the first four
    /// lead a group (the big ones), all eight fill it and the last four stand at its rim. Few kinds per mix on purpose: each kind
    /// is a few draw calls, and a group of three or four kinds reads as one thing while a mix of everything reads as
    /// confetti. On pale ground (sand, snow, bare rock) tufts lead: stones in the ground's own colour are not seen there.</summary>
    internal static class GrowthMixes
    {
        public const int Free = 0, Foot = 1, Tree = 2, Shore = 3;

        public static readonly GrowthKind[] AtLava = { Ember, Ember, Stone, Ember, Chips, Chips, Ember, Chips };
        public static readonly GrowthKind[] AtCrystal = { Shard, Shard, Shard, Shard, Shard, Shard, Chips, Shard };
        public static readonly GrowthKind[] AtGlow = { GlowDot, GlowDot, GlowDot, GlowDot, GlowDot, Moss, Moss, GlowDot };
        public static readonly GrowthKind[] OnCrystal = { Shard, Shard, Chips, Shard, Chips, Shard, Shard, Chips };
        public static readonly GrowthKind[] OnIce = { Needle, Needle, Stone, Needle, Needle, Chips, Lump, Needle };
        public static readonly GrowthKind[] OnSnow = { TuftTall, Stone, TuftTall, Lump, TuftLow, Stone, TuftLow, Chips };
        public static readonly GrowthKind[] SnowAtTree = { Twig, TuftTall, Lump, Twig, TuftLow, Twig, Lump, TuftLow };

        // Rows: the grounds from Grass on. Columns: free ground and edges, the foot of a rock, a tree, a shore.
        private static readonly GrowthKind[][][] Mixes =
        {
            new[] // Grass
            {
                new[] { TuftTall, TuftTall, TuftTall, TuftTall, TuftLow, TuftLow, TuftTall, TuftLow },
                new[] { Stone, TuftTall, TuftTall, Stone, TuftLow, Chips, TuftTall, TuftLow },
                new[] { TuftTall, Mushroom, Moss, TuftTall, Moss, Mushroom, Moss, TuftLow },
                new[] { Reed, Reed, Reed, Reed, TuftLow, TuftLow, Reed, Stone },
            },
            new[] // Earth: the wet, dark grounds
            {
                new[] { TuftTall, TuftTall, Twig, TuftTall, TuftLow, TuftLow, Twig, TuftLow },
                new[] { Stone, TuftTall, Stone, Stone, Chips, TuftLow, Chips, TuftLow },
                new[] { Mushroom, Moss, TuftTall, Mushroom, Moss, Twig, Moss, Mushroom },
                new[] { Reed, Reed, Reed, Reed, TuftLow, Stone, Reed, TuftLow },
            },
            new[] // Sand
            {
                new[] { TuftTall, Succulent, TuftTall, TuftTall, TuftLow, TuftLow, Succulent, Twig },
                new[] { Stone, TuftTall, Stone, Succulent, Chips, TuftLow, TuftLow, Chips },
                new[] { TuftTall, Twig, TuftTall, Twig, Twig, TuftLow, Twig, TuftLow },
                new[] { Reed, Shell, Stone, Reed, Shell, Shell, TuftLow, Shell },
            },
            new[] // Salt
            {
                new[] { Stone, Stone, Succulent, Stone, Chips, Chips, Succulent, Chips },
                new[] { Stone, Stone, Stone, Succulent, Chips, Chips, Chips, Chips },
                new[] { Twig, Stone, Twig, Twig, Twig, Chips, Twig, Chips },
                new[] { Stone, Stone, Shell, Stone, Shell, Chips, Shell, Chips },
            },
            new[] // Ash
            {
                new[] { TuftTall, Twig, Stone, TuftTall, Twig, TuftLow, Chips, Twig },
                new[] { Stone, Stone, TuftTall, Stone, Chips, Chips, Twig, Chips },
                new[] { Twig, Twig, TuftTall, Twig, Twig, TuftLow, Twig, Twig },
                new[] { Stone, Stone, Stone, Stone, Chips, Chips, Chips, Stone },
            },
            new[] // Rock
            {
                new[] { Stone, TuftTall, Stone, Succulent, Chips, TuftLow, Moss, Chips },
                new[] { Stone, Stone, TuftTall, Stone, Chips, Chips, TuftLow, Chips },
                new[] { Moss, Stone, TuftTall, Mushroom, Moss, Chips, TuftLow, Mushroom },
                new[] { Stone, Stone, Reed, Stone, Chips, Moss, Chips, Chips },
            },
            new[] // Barren
            {
                new[] { Stone, Stone, Stone, Stone, Chips, Chips, Chips, Chips },
                new[] { Stone, Stone, Stone, Stone, Chips, Chips, Chips, Stone },
                new[] { Stone, Stone, Stone, Stone, Chips, Chips, Chips, Chips },
                new[] { Stone, Stone, Stone, Stone, Chips, Chips, Chips, Chips },
            },
        };

        public static GrowthKind[] Of(GrowthGround ground, int spot) => Mixes[(int)ground - (int)GrowthGround.Grass][spot];
    }
}
