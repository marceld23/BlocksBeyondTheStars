// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a leaf cell of a giant conifer is drawn as.</summary>
    public enum GiantLeafForm
    {
        /// <summary>The leaf cube: a cell inside the crown, one a player placed, or one of another tree.</summary>
        Cube,

        /// <summary>A bough that points away from the trunk.</summary>
        Bough,

        /// <summary>The tip of the tree.</summary>
        Spire,
    }

    /// <summary>One giant trunk, or the piece of it above or below a gap, as <see cref="GiantTrunkFinder"/> reads it.</summary>
    public readonly struct GiantTrunk
    {
        /// <summary><see cref="FullLayer"/> of a trunk whose leaves show no such layer.</summary>
        public const int NoLayer = int.MinValue;

        /// <summary>A conifer's leaves have closed around the trunk this many metres below its top; above, it stands bare.</summary>
        public const int BareRows = 8;

        public GiantTrunk(int x, int z, int lo, int hi, int foot, int low, int top, bool tip, int fullLayer)
        {
            X = x;
            Z = z;
            Lo = lo;
            Hi = hi;
            Foot = foot;
            Low = low;
            Top = top;
            Tip = tip;
            FullLayer = fullLayer;
        }

        /// <summary>The tree's axis; the trunk's logs run from Lo to Hi around it on both sides.</summary>
        public int X { get; }

        public int Z { get; }

        public int Lo { get; }

        public int Hi { get; }

        /// <summary>The lowest layer whose leaves belong to the trunk: its lowest log, or the ground it stood on before it was cut.</summary>
        public int Foot { get; }

        /// <summary>The lowest and the highest layer with a log.</summary>
        public int Low { get; }

        public int Top { get; }

        /// <summary>The leaf cells of a conifer's tip stand on the trunk.</summary>
        public bool Tip { get; }

        /// <summary>A layer whose leaves close around the trunk while the two below it do not.</summary>
        public int FullLayer { get; }

        public bool Conifer => Tip || FullLayer != NoLayer;

        /// <summary>Whether a layer is one of the full ones, every third.</summary>
        public bool Full(int y) => Phase(y) == Phase(FullLayer != NoLayer ? FullLayer : Top);

        /// <summary>Whether a leaf cell of this layer can belong to the trunk.</summary>
        public bool Covers(int y) => y >= Foot && y <= Top + 2;

        /// <summary>Whether boughs may stand in this layer around the bare end of the trunk.</summary>
        public bool CapRow(int y) => Tip && y >= Top - BareRows && y <= Top + 2;

        /// <summary>Whether the crown surely reached a cell this far from the axis when it grew: it widens by at least 0.26 cells a layer,
        /// whatever the tree's size, and is hollow between two full layers.</summary>
        public bool CrownGrew(int dx, int dz, int y)
        {
            int below = Top - y;
            double d = Math.Sqrt((dx * dx) + (dz * dz));
            return FullLayer != NoLayer && below >= 0 && d <= 1.4 + (0.26 * below) && (Full(y) || d >= (0.32 * below) - 0.6);
        }

        /// <summary>Whether two readings draw the same crown.</summary>
        public bool SameCrown(in GiantTrunk other)
            => X == other.X && Z == other.Z && Lo == other.Lo && Hi == other.Hi && Foot == other.Foot && Top == other.Top
               && Tip == other.Tip && Conifer == other.Conifer && Full(0) == other.Full(0) && Full(1) == other.Full(1)
               && (FullLayer == NoLayer) == (other.FullLayer == NoLayer);

        private static int Phase(int y) => ((y % 3) + 3) % 3;
    }
}
