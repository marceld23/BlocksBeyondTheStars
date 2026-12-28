// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The tufts of the middle distance (<see cref="CrownTufts"/>): a few small cubes, as large as those of a near crown
    /// cluster, that stick out of one leaf face so that a far crown has no straight edges. Built on the TOP face of the cell's
    /// 0..1 box; the instance turns them to the face they stand on. They stop a little short of the face's border and lie a
    /// little off the grid, or two tufts in an inner corner of the crown would share a plane and flicker.
    /// </summary>
    internal static partial class BlockShapeGeometry
    {
        public const int CrownTuftVariants = 2;

        private const float TuftFoot = 0.03f; // how deep the cubes stand in the leaf face: no gap where the wind moves both

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, List<Face>> _crownTuftCache = new();

        /// <summary>The boxes of one tuft (read-only, cached), six faces each.</summary>
        public static List<Face> CrownTuft(int variant) => _crownTuftCache.GetOrAdd(variant, BuildCrownTuft);

        private static List<Face> BuildCrownTuft(int variant)
        {
            var faces = new List<Face>();
            if (variant == 0)
            {
                TuftBox(faces, 0.02f, 0.14f, 0.36f, 0.24f, 1);
                TuftBox(faces, 0.52f, 0.53f, 0.37f, 0.13f, 3);
                TuftBox(faces, 0.60f, 0.10f, 0.26f, 0.19f, 0);
            }
            else
            {
                TuftBox(faces, 0.27f, 0.49f, 0.38f, 0.14f, 2);
                TuftBox(faces, 0.03f, 0.03f, 0.26f, 0.20f, 4);
                TuftBox(faces, 0.61f, 0.11f, 0.37f, 0.25f, 0);
            }

            return faces;
        }

        /// <summary>One cube of a tuft: its corner and its edge on the face, how far it sticks out, and its class (0..5: tone and shade).</summary>
        private static void TuftBox(List<Face> f, float x, float z, float edge, float height, int cls)
            => Box(f, x, 1f - TuftFoot, z, x + edge, 1f + height, z + edge, (ShapePart)cls);
    }
}
