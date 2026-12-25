// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the eyes of a head sit on its front when there may be up to eight of them: a pair looks out left and right, a
    /// single one from the middle, three and more stand in two rows — the big ones below, smaller ones above — and every one
    /// stays whole on the face. (One row across the head let the outer eyes of a four-eyed animal hang beside its skull.)
    /// Unity-free; places are given on the face, right and up, in the caller's scale.
    /// </summary>
    public static class HeadEyes
    {
        /// <summary>One eye: its middle and its diameter.</summary>
        public readonly struct Spot
        {
            public Spot(float x, float y, float size)
            {
                X = x;
                Y = y;
                Size = size;
            }

            public float X { get; }

            public float Y { get; }

            public float Size { get; }
        }

        /// <summary>Places <paramref name="count"/> eyes on a face that is <paramref name="halfWidth"/> wide to each side at
        /// the lower row and <paramref name="halfWidthAbove"/> at the upper one. <paramref name="y"/> is the lower row's
        /// height, <paramref name="size"/> the diameter an animal with two eyes gets, <paramref name="apart"/> how far out
        /// the pair sits (0 the middle … 1 at the edge).</summary>
        public static IReadOnlyList<Spot> On(int count, float halfWidth, float halfWidthAbove, float y, float size, float apart = 1f)
        {
            count = Math.Min(8, Math.Max(0, count));
            var spots = new List<Spot>(count);
            if (count == 1)
            {
                spots.Add(new Spot(0f, y, size * 1.2f));
                return spots;
            }

            int below = count <= 3 ? Math.Min(2, count) : (count + 1) / 2;
            float big = below <= 2 ? size : Math.Min(size * 0.85f, halfWidth * 2f / (below + 0.4f));
            Row(spots, below, halfWidth, y, big, below <= 2 ? apart : 1f);
            int above = count - below;
            if (above > 0)
            {
                float small = Math.Min(size * 0.66f, halfWidthAbove * 2f / (above + 0.6f));
                Row(spots, above, halfWidthAbove, y + (big * 0.5f) + (small * 0.62f), small, above <= 2 ? 0.72f : 1f);
            }

            return spots;
        }

        private static void Row(List<Spot> spots, int count, float halfWidth, float y, float size, float apart)
        {
            float reach = Math.Max(0f, halfWidth - (size * 0.56f)) * apart; // 0.56: the lid is a little wider than the eye
            for (int i = 0; i < count; i++)
            {
                float x = count == 1 ? 0f : -reach + (2f * reach * i / (count - 1));
                spots.Add(new Spot(x, y, size));
            }
        }
    }
}
