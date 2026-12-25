// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the eyes and the horns sit on a box head: always ON it. The old rows spread wider the more eyes there were, so
    /// the outer two of four hung in the air beside the head, and the horns were placed by the length of the LEGS, so a
    /// long-legged animal's horns floated over its skull. Positions are measured from the middle of the head, in the unit the
    /// head's own sizes are given in. Unity-free.
    /// </summary>
    public static class CreatureHeadSpots
    {
        /// <summary>From this many eyes on one friendly pair is big and the others are small ones above it.</summary>
        public const int CrowdedFrom = 3;

        private const float Edge = 0.02f; // kept free at the edge of the face, as a share of its width

        /// <summary>One eye on the face: right, up, and its size.</summary>
        public readonly struct Eye
        {
            public readonly float X, Y, Size;

            public Eye(float x, float y, float size)
            {
                X = x;
                Y = y;
                Size = size;
            }
        }

        /// <summary>One horn on the crown.</summary>
        public readonly struct Horn
        {
            /// <summary>Right and forward from the middle of the head, as shares of its width and depth.</summary>
            public readonly float X, Z;

            /// <summary>How far it leans outwards (degrees, + to the right) and how long it is against the longest.</summary>
            public readonly float LeanDeg, Share;

            public Horn(float x, float z, float leanDeg, float share)
            {
                X = x;
                Z = z;
                LeanDeg = leanDeg;
                Share = share;
            }
        }

        /// <summary>The eyes of a face <paramref name="width"/> wide and <paramref name="height"/> tall with eyes of
        /// <paramref name="size"/>: one in the middle, a pair, or the pair with small ones in a row above it.
        /// <paramref name="floor"/> is the top of the snout: eyes never sink behind it, they get smaller instead.</summary>
        public static Eye[] EyesFor(int count, float width, float height, float size, float floor = float.MinValue)
        {
            if (count <= 0)
            {
                return Array.Empty<Eye>();
            }

            float half = width * 0.5f, free = width * Edge;
            float forehead = (height * (0.5f - Edge)) - Math.Max(floor, -height * 0.3f);
            if (count == 1)
            {
                size = Math.Min(size * 1.3f, Math.Min(width - (4f * free), forehead));
                return new[] { new Eye(0f, Above(height * 0.12f, floor, size), size) };
            }

            size = Math.Min(size, Math.Min(half - (2f * free), count < CrowdedFrom ? forehead : forehead * 0.68f));
            float x = Math.Max((size * 0.5f) + (free * 0.5f), Math.Min(width * 0.28f, half - (size * 0.5f) - free));
            float y = Above(height * (count < CrowdedFrom ? 0.12f : 0.07f), floor, size);
            var eyes = new Eye[count];
            eyes[0] = new Eye(-x, y, size);
            eyes[1] = new Eye(x, y, size);

            int small = count - 2;
            if (small == 0)
            {
                return eyes;
            }

            float room = width - (4f * free);
            float little = Math.Min(size * 0.5f, room / small * 0.86f);
            float over = Math.Min((height * 0.5f) - (little * 0.5f) - (height * Edge), y + ((size + little) * 0.5f) + (height * 0.01f));
            float step = Math.Min(room / small, little * 1.5f);
            for (int i = 0; i < small; i++)
            {
                eyes[2 + i] = new Eye((i - ((small - 1) * 0.5f)) * step, over, little);
            }

            return eyes;
        }

        private static float Above(float y, float floor, float size) => Math.Max(y, floor + (size * 0.5f));

        /// <summary>The horns of a head: one in the middle over the brow, a pair, a pair with one before it, or two pairs. A pair
        /// stands where ears on the crown would; <see cref="CreatureFaceKit"/> gives such a head its ears at the sides.</summary>
        public static Horn[] HornsFor(int count) => count switch
        {
            <= 0 => Array.Empty<Horn>(),
            1 => new[] { new Horn(0f, 0.18f, 0f, 1f) },
            2 => new[] { new Horn(-0.24f, 0f, -16f, 1f), new Horn(0.24f, 0f, 16f, 1f) },
            3 => new[] { new Horn(-0.25f, -0.06f, -18f, 0.9f), new Horn(0f, 0.22f, 0f, 0.7f), new Horn(0.25f, -0.06f, 18f, 0.9f) },
            _ => new[]
            {
                new Horn(-0.26f, -0.14f, -20f, 1f), new Horn(0.26f, -0.14f, 20f, 1f), new Horn(-0.15f, 0.2f, -8f, 0.6f), new Horn(0.15f, 0.2f, 8f, 0.6f),
            },
        };

        /// <summary>The height of the middle of a straight horn of <paramref name="length"/> on a head
        /// <paramref name="headHeight"/> tall: it stands on the skull, a tenth of it inside.</summary>
        public static float HornMiddle(float headHeight, float length) => (headHeight * 0.5f) + (length * 0.4f);
    }
}
