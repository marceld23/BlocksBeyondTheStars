// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the two shots of a small laser leave a ship whose pilot sees the own hull (#4785): the front face of the foremost
    /// block at either wing tip, in hull cells with the bow toward +Z. No Unity, tested headless.
    /// </summary>
    public static class WingMuzzles
    {
        /// <summary>The two places; false for a hull without blocks.</summary>
        public static bool TryFind(IReadOnlyDictionary<Vector3i, BlockId> cells, out Vector3 left, out Vector3 right)
        {
            left = right = default;
            Vector3i? low = null, high = null;
            foreach (var kv in cells)
            {
                if (kv.Value.IsAir)
                {
                    continue;
                }

                var c = kv.Key;
                if (low is not { } l || Before(c.X, c, l.X, l))
                {
                    low = c;
                }

                if (high is not { } h || Before(-c.X, c, -h.X, h))
                {
                    high = c;
                }
            }

            if (low is not { } port || high is not { } starboard)
            {
                return false;
            }

            left = Front(port);
            right = Front(starboard);
            return true;
        }

        /// <summary>Farther out first, then farther ahead, then the lower one, so that both sides choose the same block.</summary>
        private static bool Before(int outA, Vector3i a, int outB, Vector3i b)
            => outA != outB ? outA < outB : a.Z != b.Z ? a.Z > b.Z : a.Y < b.Y;

        private static Vector3 Front(Vector3i c) => new Vector3(c.X + 0.5f, c.Y + 0.5f, c.Z + 1f);
    }
}
