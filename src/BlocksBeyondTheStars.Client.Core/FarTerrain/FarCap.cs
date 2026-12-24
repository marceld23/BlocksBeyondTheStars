// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;

namespace BlocksBeyondTheStars.Client.FarTerrain
{
    /// <summary>The stem of a rock cap or a pillar crown: a narrow box of rock around the column (<see cref="X"/>,
    /// <see cref="Z"/>) from the land at its foot up to the cap's underside. <see cref="HalfX"/> 0 = no stem.</summary>
    public readonly struct FarStem
    {
        public readonly int X;
        public readonly int Z;

        /// <summary>Blocks from the centre to the wall along each axis (two stems that touch make one wide one).</summary>
        public readonly int HalfX;
        public readonly int HalfZ;

        /// <summary>World Y of the lower and the upper face.</summary>
        public readonly int Foot;
        public readonly int Top;

        public FarStem(int x, int z, int halfX, int halfZ, int foot, int top)
        {
            X = x;
            Z = z;
            HalfX = halfX;
            HalfZ = halfZ;
            Foot = foot;
            Top = top;
        }

        /// <summary>Blocks between a column and the stem's wall along the farther axis (negative inside).</summary>
        public int Gap(int x, int z) => Math.Max(Math.Abs(x - X) - HalfX, Math.Abs(z - Z) - HalfZ);

        /// <summary>Whether a column stands on the stem, its worn outer ring included.</summary>
        public bool Holds(int x, int z) => HalfX > 0 && Gap(x, z) <= 2;
    }

    /// <summary>
    /// A rock cap (a mushroom rock, a hoodoo, a sea stack), a pillar's crown or a rock arch with the stems it stands on. A far cell reads
    /// one column, and one that meets only the overhang made a slab a whole cell wide with nothing under it. The cap's true
    /// extent is known here, so a cap smaller than its cell is drawn at its own size (<see cref="Own"/>).
    /// </summary>
    public readonly struct FarCap
    {
        public readonly FarFloat Body;

        /// <summary>The cap's outermost columns, in the frame of the sampled columns.</summary>
        public readonly int West;
        public readonly int East;
        public readonly int South;
        public readonly int North;

        /// <summary>The stems (a crown can stand on two).</summary>
        public readonly FarStem First;
        public readonly FarStem Second;

        /// <summary>The ground (top block Y) of the land around the stem, or <see cref="OnCrown"/>.</summary>
        public readonly int Land;

        /// <summary>The <see cref="Land"/> of a second storey: its stem stands on the crown below, not on the ground.</summary>
        public const int OnCrown = int.MaxValue;

        public bool OnGround => Land != OnCrown;

        /// <summary>The cap is drawn as one body of its true size, not as a slab per cell.</summary>
        public readonly bool Own;

        /// <summary>The bar of a rock arch: it runs from the first stem to the second, with open air under it.</summary>
        public readonly bool Bar;

        /// <summary>A point the patch owns met it (a border point's caps belong to the neighbour patch).</summary>
        public readonly bool Drawn;

        public FarCap(FarFloat body, (int West, int East, int South, int North) extent, FarStem first, FarStem second, int land, bool own, bool bar, bool drawn)
        {
            Body = body;
            (West, East, South, North) = extent;
            First = first;
            Second = second;
            Land = land;
            Own = own;
            Bar = bar;
            Drawn = drawn;
        }

        /// <summary>Whether the cap over a column, with its upper face at <paramref name="top"/>, is this one.</summary>
        public bool Covers(int x, int z, int top) => Math.Abs(top - Body.Top) <= (Bar ? 3 : 0) && x >= West && x <= East && z >= South && z <= North;

        /// <summary>Whether the cap lies over a column: inside its extent, a bar only near the line between its legs.</summary>
        public bool IsOver(int x, int z)
        {
            if (x < West || x > East || z < South || z > North)
            {
                return false;
            }

            float dx = Second.X - First.X, dz = Second.Z - First.Z;
            return !Bar || Math.Abs(((x - First.X) * dz) - ((z - First.Z) * dx)) <= 5f * Math.Sqrt((dx * dx) + (dz * dz));
        }

        public FarCap AsDrawn() => new FarCap(Body, (West, East, South, North), First, Second, Land, Own, Bar, true);
    }
}
