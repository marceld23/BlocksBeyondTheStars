// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The boxes of a crown body near the eye, on the crowns' 12.5 cm grid. A stiff one (<see cref="CrownBodies.HasCore"/>) is one
    /// closed cube in the middle of the cell with small cubes around it that reach out to the cell's border, a loose one small
    /// cubes only. The small cubes sit on a lattice of 3 × 3 × 3 places and never overlap: each has a colour of its own, and two
    /// that shared a plane would fight for it. (The leaf clusters may overlap, all their cubes wear one colour.)
    /// </summary>
    public static class CrownBodyBoxes
    {
        /// <summary>The edge of the closed cube in the middle, in metres.</summary>
        public const float CoreSize = 0.75f;

        /// <summary>How many different outer cells a stiff kind has (× 4 quarter turns).</summary>
        public const int Variants = 3;

        /// <summary>The same for a loose kind.</summary>
        public const int LooseVariants = 4;

        /// <summary>The class of the core, the cap's plate and a loose body's middle cube: the crowns' twig, their darkest tone.</summary>
        public const int CorePart = 6;

        private const int LooseRolls = 12; // the four rolls from here on are about equally dense

        private const float CapFloor = 0.01f; // above the gills, which the chunk mesh keeps drawing at the cell's floor

        public readonly struct Box
        {
            public Box(Vector3 min, Vector3 max, int part, bool core)
            {
                Min = min;
                Max = max;
                Part = part;
                Core = core;
            }

            public Vector3 Min { get; }

            public Vector3 Max { get; }

            /// <summary>The tone class, 0..5 for a small cube, <see cref="CorePart"/> for the core.</summary>
            public int Part { get; }

            /// <summary>Wears the block's picture field by field; a small cube takes one colour.</summary>
            public bool Core { get; }
        }

        /// <summary>The filling of a stiff cell nothing can look into: one closed cube.</summary>
        public static IReadOnlyList<Box> Inner { get; } = new[] { new Box(Vector3.Zero, Vector3.One, CorePart, true) };

        /// <summary>The filling of a loose cell in the middle of others: a few small cubes.</summary>
        public static IReadOnlyList<Box> LooseInner { get; } = Loose(LooseRolls, (35, 20, 15));

        /// <summary>The boxes of an outer cell.</summary>
        public static IReadOnlyList<Box> Outer(CrownBodyKind kind, int variant)
        {
            if (!CrownBodies.HasCore(kind))
            {
                return Loose(variant + LooseRolls, (75, 50, 40));
            }

            float gap = (1f - CoreSize) * 0.5f;
            var boxes = new List<Box> { new Box(new Vector3(gap), new Vector3(1f - gap), CorePart, true) };
            float floor = 0f;
            if (kind == CrownBodyKind.Cap)
            {
                // The gills are one face, seen from below only. The plate is their back: nobody looks down through a cap.
                floor = CapFloor;
                boxes.Add(new Box(new Vector3(0.005f, 0.02f, 0.005f), new Vector3(0.995f, 0.05f, 0.995f), CorePart, true));
            }

            AddSmall(boxes, variant, (62, 40, 30), floor, true);
            return boxes;
        }

        private static List<Box> Loose(int rolls, (int Corner, int Edge, int Side) odds)
        {
            var boxes = new List<Box> { new Box(new Vector3(0.375f), new Vector3(0.625f), CorePart, false) };
            AddSmall(boxes, rolls, odds, 0f, false);
            return boxes;
        }

        /// <summary>Small cubes on the lattice, each standing by its odds (percent). <paramref name="closed"/>: at least one stands in
        /// every upright row around the core, wide enough at the corners to meet its neighbours, so nothing is seen straight down
        /// through the cell.</summary>
        private static void AddSmall(List<Box> boxes, int rolls, (int Corner, int Edge, int Side) odds, float floor, bool closed)
        {
            for (int place = 0; place < 27; place++)
            {
                int a = place % 3, b = place / 3 % 3, c = place / 9;
                int middles = (a == 1 ? 1 : 0) + (b == 1 ? 1 : 0) + (c == 1 ? 1 : 0);
                uint row = Roll(rolls, 54 + a + (3 * c));
                bool kept = closed && !(a == 1 && c == 1) && b == (int)(a != 1 && c != 1 ? row % 2u * 2u : row % 3u);
                int chance = middles == 0 ? odds.Corner : middles == 1 ? odds.Edge : odds.Side;
                if (middles == 3 || (!kept && Roll(rolls, place) % 100u >= chance))
                {
                    continue;
                }

                int size = middles == 0 && (kept || Roll(rolls, place + 27) % 10u < 6u) ? 3 : 2;
                var min = new Vector3(Low(a, size), System.Math.Max(Low(b, size), floor), Low(c, size));
                boxes.Add(new Box(min, new Vector3(High(a, size), High(b, size), High(c, size)), boxes.Count % 6, false));
            }
        }

        private static float Low(int place, int size) => (place == 0 ? 0 : place == 1 ? 3 : 8 - size) / 8f;

        private static float High(int place, int size) => (place == 0 ? size : place == 1 ? 5 : 8) / 8f;

        private static uint Roll(int variant, int n)
        {
            uint h = unchecked(((uint)variant * 2654435761u) + ((uint)n * 1597334677u) + 3812015801u);
            h ^= h >> 15;
            h = unchecked(h * 2246822519u);
            h ^= h >> 13;
            h = unchecked(h * 3266489917u);
            return h ^ (h >> 16);
        }
    }
}
