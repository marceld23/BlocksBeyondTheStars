// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the legs of the school club's horses go (#4123, #4124) and how the gait reads each one. A horse stands on a front
    /// pair and a hind pair; the Fünfbeinpferd carries a fifth leg alone under the middle of its belly.
    /// <para>The two pairs keep the quadruped numbering (front = row 0, hind = row 1, of two rows): the trot and the bound in
    /// <see cref="BlocksBeyondTheStars.Shared.Definitions.CreatureGait.PhaseOffset"/> pair legs by the PARITY of their row, so a
    /// hind pair numbered row 2 of 3 would trot in step with the front pair of its own side (a pace) and bound together with
    /// the front pair. The single centre leg is row 1 of THREE rows, side 0: the walk puts it between the hind and the front
    /// foot of the left side, the trot with the right-front/left-hind diagonal, the bound with the hind pair — and the foot
    /// planner, which pitches the body from its front row (row 0) and its rear row (row = rows − 1), counts it as neither.</para>
    /// Unity-free, so the layout and its phases are tested headless (<c>HorseLegLayoutTests</c>).
    /// </summary>
    public static class HorseLegLayout
    {
        /// <summary>One leg: its gait identity (<see cref="Row"/>, <see cref="Side"/>, <see cref="Rows"/>), the way its knee
        /// folds, and where its hip sits — <see cref="X"/> −1 left, 0 the middle, +1 right (times the hip half-width), and
        /// <see cref="Z"/> the place along the body: 0 the front hips, 1 the hind hips.</summary>
        public readonly struct Slot
        {
            public Slot(int row, int side, int rows, int kneeSign, float x, float z)
            {
                Row = row;
                Side = side;
                Rows = rows;
                KneeSign = kneeSign;
                X = x;
                Z = z;
            }

            public int Row { get; }

            public int Side { get; }

            public int Rows { get; }

            /// <summary>+1 folds the shin back (a fore leg), −1 forward (a hind leg) — <c>LegRig.KneeSign</c>.</summary>
            public int KneeSign { get; }

            public float X { get; }

            public float Z { get; }
        }

        /// <summary>The legs of a horse with <paramref name="legs"/> legs: five builds the two pairs and the centre leg, any
        /// other count the two pairs (a horse is never drawn on fewer than four).</summary>
        public static IReadOnlyList<Slot> For(int legs)
        {
            var slots = new List<Slot>(5)
            {
                new Slot(0, 0, 2, 1, -1f, 0f),
                new Slot(0, 1, 2, 1, 1f, 0f),
                new Slot(1, 0, 2, -1, -1f, 1f),
                new Slot(1, 1, 2, -1, 1f, 1f),
            };
            if (legs == 5)
            {
                slots.Add(new Slot(1, 0, 3, -1, 0f, 0.5f));
            }

            return slots;
        }
    }
}
