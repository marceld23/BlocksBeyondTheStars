// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the aim march does at a cell (<see cref="SignAim.FirstCell"/>).</summary>
    public enum SignAimStep
    {
        /// <summary>Nothing here — go on to the next cell.</summary>
        Pass,

        /// <summary>The cell holds what is looked for — stop and return it.</summary>
        Hit,

        /// <summary>Something solid — the ray ends here without a hit.</summary>
        Stop,
    }

    /// <summary>
    /// Which sign the crosshair rests on (#4249). A sign has no collider and stands in an air cell, so the block aim (which
    /// stops at the first solid cell) finds a hung sign through the wall behind it but walks straight through a standing one
    /// and lands on the ground beyond. This march visits the cells along the aim ray, nearest first (Amanatides &amp; Woo, the
    /// player's own block aim), and lets the caller say for each one whether a sign takes it or something solid ends the ray.
    /// A whole cell is the target — generous on purpose, for a thumb on a tablet and a pad's stick. Unity-free and tested
    /// headless.
    /// </summary>
    public static class SignAim
    {
        /// <summary>Most cells one march visits (a reach of a few blocks crosses far fewer).</summary>
        private const int MaxCells = 64;

        /// <summary>Marches from (<paramref name="ox"/>, <paramref name="oy"/>, <paramref name="oz"/>) along the direction
        /// (<paramref name="dx"/>, <paramref name="dy"/>, <paramref name="dz"/>) for at most <paramref name="maxDistance"/>
        /// and returns the first cell <paramref name="visit"/> calls a <see cref="SignAimStep.Hit"/>; false when the ray ends
        /// (a <see cref="SignAimStep.Stop"/>, the distance or the cell budget) first. The origin's own cell is visited too.</summary>
        public static bool FirstCell(float ox, float oy, float oz, float dx, float dy, float dz, float maxDistance,
            Func<Vector3i, SignAimStep> visit, out Vector3i cell)
        {
            cell = default;
            if (visit == null || (dx == 0f && dy == 0f && dz == 0f))
            {
                return false;
            }

            int x = (int)Math.Floor(ox), y = (int)Math.Floor(oy), z = (int)Math.Floor(oz);
            int sx = dx >= 0f ? 1 : -1, sy = dy >= 0f ? 1 : -1, sz = dz >= 0f ? 1 : -1;
            float invX = Inverse(dx), invY = Inverse(dy), invZ = Inverse(dz);
            float tMaxX = FirstBoundary(ox, x, dx, invX);
            float tMaxY = FirstBoundary(oy, y, dy, invY);
            float tMaxZ = FirstBoundary(oz, z, dz, invZ);

            float t = 0f;
            for (int i = 0; i < MaxCells && t <= maxDistance; i++)
            {
                var here = new Vector3i(x, y, z);
                switch (visit(here))
                {
                    case SignAimStep.Hit:
                        cell = here;
                        return true;
                    case SignAimStep.Stop:
                        return false;
                }

                if (tMaxX <= tMaxY && tMaxX <= tMaxZ)
                {
                    x += sx;
                    t = tMaxX;
                    tMaxX += invX;
                }
                else if (tMaxY <= tMaxZ)
                {
                    y += sy;
                    t = tMaxY;
                    tMaxY += invY;
                }
                else
                {
                    z += sz;
                    t = tMaxZ;
                    tMaxZ += invZ;
                }
            }

            return false;
        }

        private static float Inverse(float d) => Math.Abs(d) > 1e-6f ? 1f / Math.Abs(d) : float.PositiveInfinity;

        /// <summary>The ray distance to the first cell boundary on one axis.</summary>
        private static float FirstBoundary(float o, int cell, float d, float inv)
            => float.IsInfinity(inv) ? float.PositiveInfinity : (d > 0f ? cell + 1 - o : o - cell) * inv;
    }
}
