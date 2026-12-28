// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How one figure lies in a bed (#4733). A grown-up figure is a little longer than a bed: laid out in full size, its head
    /// went through the headboard into the wall. In bed it is therefore moved a little toward the foot and drawn a little
    /// smaller — a child, already small, only as far as it needs. Drawing only: the server's place in the bed
    /// (<see cref="BlocksBeyondTheStars.Shared.World.BedPlace"/>) knows nothing of it. Distances are blocks from the place's
    /// middle toward the head, for a two-cell bed, a one-cell bed and a bunk alike. Unity-free, so the headless tests pin it.
    /// </summary>
    public sealed class BedFigure
    {
        /// <summary>The crown ends here at the latest: the front of a two-cell bed's headboard, and the edge of a one-cell bed's
        /// cell (its place lies <c>BedPlace.ShortBedShift</c> behind the middle of the cell).</summary>
        public const float CrownLimit = 0.9f;

        /// <summary>The soles end here at the latest: inside the footboard of a two-cell bed.</summary>
        public const float SoleLimit = -0.96f;

        /// <summary>Where the soles of a figure that fits lie, for each unit of its size: half a body behind the middle.</summary>
        public const float SolesBehind = 0.9f;

        /// <summary>The figure's root over the floor of the bed's cells: its back on the mattress.</summary>
        public const float Lift = 0.62f;

        private float _standing; // the size on its feet while the figure is drawn at its size in bed; 0 = it is not

        /// <summary>The figure is lying: in a bed, or beaten on the ground.</summary>
        public bool Lying { get; private set; }

        /// <summary>The size a figure of <paramref name="size"/> is drawn with in a bed, and where its soles go.
        /// <paramref name="top"/> is the top of its head at size 1 (<see cref="ChildFigure.Top"/>).</summary>
        public static (float Size, float Soles) Fit(float size, float top)
        {
            float drawn = Math.Min(size, (CrownLimit - SoleLimit) / top);
            float over = Math.Max(0f, ((top - SolesBehind) * drawn) - CrownLimit);
            return (drawn, (-SolesBehind * drawn) - over);
        }

        /// <summary>The figure lies in a bed this frame, drawn with <paramref name="size"/> so far. Its size on its feet is kept
        /// on the first call; later calls give the same answer.</summary>
        public (float Size, float Soles) InBed(float size, float top)
        {
            if (_standing <= 0f)
            {
                _standing = size;
            }

            return Fit(_standing, top);
        }

        /// <summary>Lies down or gets up. Returns the size to draw the figure with again when it gets up out of a bed, else null
        /// (nothing was changed).</summary>
        public float? Lie(bool lying)
        {
            Lying = lying;
            if (lying || _standing <= 0f)
            {
                return null;
            }

            float back = _standing;
            _standing = 0f;
            return back;
        }
    }
}
