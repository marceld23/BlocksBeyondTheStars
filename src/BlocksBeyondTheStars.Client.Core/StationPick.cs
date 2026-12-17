// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Which ship station the player means: the one in the crosshair (<see cref="Looked"/>) or the one stood beside
    /// (<see cref="Nearest"/>). A station's position (<see cref="NetShipStation"/>) is the FLOOR centre of its cell —
    /// (x + 0.5, y, z + 0.5) — and its marker block fills that cell.
    /// <para>
    /// Stations may stand on top of one another (#4434: the Guardian drone's medbay, cockpit and cargo form one column on its
    /// front wall). Measured to the floor centres alone, a hit on the upper half of a block in such a column lies nearer
    /// the station ABOVE it, so the crosshair first asks which cell the ray hit: the station whose block was hit wins, and
    /// only a hit beside every station block falls back to the nearest station. A ship whose stations all stand on the
    /// cabin floor picks exactly as before — a hit on a station's block was always nearest to that station.
    /// </para>
    /// Unity-free so the headless suite pins it; the client only casts the ray.
    /// </summary>
    public static class StationPick
    {
        /// <summary>How close a hit beside every station block must be to a station's floor centre to pick it — on (or
        /// right next to) a station tile.</summary>
        public const float LookRadius = 1.6f;

        /// <summary>How far behind the hit surface the hit cell is read, so a hit exactly on a face lands in the block that
        /// face belongs to.</summary>
        private const float Behind = 0.01f;

        /// <summary>The cell a station's marker block fills.</summary>
        public static (int X, int Y, int Z) CellOf(NetShipStation s)
            => ((int)Math.Floor(s.X), (int)Math.Floor(s.Y + Behind), (int)Math.Floor(s.Z));

        /// <summary>The cell a ray hit: a little behind the hit point, against the surface normal.</summary>
        public static (int X, int Y, int Z) HitCell(float px, float py, float pz, float nx, float ny, float nz)
            => ((int)Math.Floor(px - (nx * Behind)), (int)Math.Floor(py - (ny * Behind)), (int)Math.Floor(pz - (nz * Behind)));

        /// <summary>The station whose cell is (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>), the short way
        /// round the seams of a world of <paramref name="circumference"/> (0 or less: no wrapping), or null.</summary>
        public static NetShipStation? At(IReadOnlyList<NetShipStation>? stations, int x, int y, int z, int circumference)
        {
            if (stations == null)
            {
                return null;
            }

            foreach (var s in stations)
            {
                if (s != null && SameCell(CellOf(s), (x, y, z), circumference))
                {
                    return s;
                }
            }

            return null;
        }

        /// <summary>The station in the crosshair: the one whose block the ray hit at (<paramref name="px"/>,
        /// <paramref name="py"/>, <paramref name="pz"/>) on a surface with the normal (<paramref name="nx"/>,
        /// <paramref name="ny"/>, <paramref name="nz"/>); else the station nearest the hit point within
        /// <see cref="LookRadius"/>; else null.</summary>
        public static NetShipStation? Looked(IReadOnlyList<NetShipStation>? stations, float px, float py, float pz,
            float nx, float ny, float nz, int circumference)
        {
            var (cx, cy, cz) = HitCell(px, py, pz, nx, ny, nz);
            return At(stations, cx, cy, cz, circumference) ?? Nearest(stations, px, py, pz, LookRadius, circumference);
        }

        /// <summary>The station whose floor centre is nearest to (<paramref name="x"/>, <paramref name="y"/>,
        /// <paramref name="z"/>) and closer than <paramref name="range"/>, both ground axes the short way round the seams;
        /// between equals the first in the list. Null when none is in range.</summary>
        public static NetShipStation? Nearest(IReadOnlyList<NetShipStation>? stations, float x, float y, float z, float range,
            int circumference)
        {
            if (stations == null)
            {
                return null;
            }

            NetShipStation? best = null;
            float bestSq = range * range;
            foreach (var s in stations)
            {
                if (s == null)
                {
                    continue;
                }

                float dx = circumference > 0 ? (float)WorldConstants.WrapDeltaX(s.X - (double)x, circumference) : s.X - x;
                float dz = circumference > 0 ? (float)WorldConstants.WrapDeltaZ(s.Z - (double)z, circumference) : s.Z - z;
                float dy = s.Y - y;
                float d = (dx * dx) + (dy * dy) + (dz * dz);
                if (d < bestSq)
                {
                    bestSq = d;
                    best = s;
                }
            }

            return best;
        }

        private static bool SameCell((int X, int Y, int Z) a, (int X, int Y, int Z) b, int circumference)
            => circumference > 0
                ? WorldConstants.SameCell(a.X, a.Y, a.Z, b.X, b.Y, b.Z, circumference)
                : a == b;
    }
}
