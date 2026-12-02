// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where a poster of a chosen size goes around the face the player aimed at (#4140). The player points at ONE face; a
    /// 3 × 2 poster needs five more, and asking them to aim at the bottom-left corner would be a puzzle. So the client
    /// tries the anchors whose poster covers the aimed face — first with the aimed face in the bottom row, horizontally
    /// centred (the picture grows up the wall from where they point), then the other offsets by distance from that — and
    /// takes the first whose wall and front are free. The server checks the chosen anchor again; this only saves a
    /// round trip that would end in "no room".
    /// </summary>
    public static class PosterPlacement
    {
        /// <summary>The anchor of a <paramref name="w"/> × <paramref name="h"/> poster on <paramref name="face"/> that
        /// covers <paramref name="aimedBacking"/>, every backing cell passing <paramref name="isBackingOk"/> (a solid full
        /// block) and every front cell <paramref name="isFrontOpen"/> (open air); null when none fits, the face is no
        /// wall or the size is no poster size.</summary>
        public static Vector3i? Fit(Vector3i aimedBacking, int face, int w, int h,
            Func<Vector3i, bool> isBackingOk, Func<Vector3i, bool> isFrontOpen)
        {
            if (isBackingOk == null || isFrontOpen == null || !PosterFormat.IsWallFace(face) || !PosterFormat.IsValidSize(w, h))
            {
                return null;
            }

            foreach (var (i, j) in Offsets(w, h))
            {
                var anchor = PosterGeometry.AnchorFor(aimedBacking, face, i, j);
                if (Fits(anchor, face, w, h, isBackingOk, isFrontOpen))
                {
                    return anchor;
                }
            }

            return null;
        }

        /// <summary>The picture cells the aimed face may take, in the order they are tried: the preferred one first —
        /// bottom row, the middle column (for an even width the left one of the middle pair) — then the rest by squared
        /// distance from it, lower rows and then left columns first among equals.</summary>
        public static IReadOnlyList<(int I, int J)> Offsets(int w, int h)
        {
            int preferred = (w - 1) / 2;
            var cells = new List<(int I, int J)>(w * h);
            for (int j = 0; j < h; j++)
            {
                for (int i = 0; i < w; i++)
                {
                    cells.Add((i, j));
                }
            }

            cells.Sort((a, b) =>
            {
                int da = Square(a.I - preferred) + Square(a.J);
                int db = Square(b.I - preferred) + Square(b.J);
                if (da != db)
                {
                    return da.CompareTo(db);
                }

                return a.J != b.J ? a.J.CompareTo(b.J) : a.I.CompareTo(b.I);
            });
            return cells;
        }

        /// <summary>Whether every backing cell of the poster passes the wall check and every front cell the open check.</summary>
        public static bool Fits(Vector3i anchor, int face, int w, int h, Func<Vector3i, bool> isBackingOk, Func<Vector3i, bool> isFrontOpen)
        {
            for (int j = 0; j < h; j++)
            {
                for (int i = 0; i < w; i++)
                {
                    if (!isBackingOk(PosterGeometry.Backing(anchor, face, i, j)) || !isFrontOpen(PosterGeometry.Front(anchor, face, i, j)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static int Square(int v) => v * v;
    }
}
