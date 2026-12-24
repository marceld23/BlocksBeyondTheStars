// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The piece a terrain form broke out of a cell's top edge (#4615): a box in the cell's micro cells (8 per block edge)
    /// that reaches the top and one open side. The ground details read it, so grass grows on the ground that is left and on
    /// the lower step instead of leaving the whole cell bald. The default value means an intact top.
    /// </summary>
    public readonly struct TopNotch
    {
        private const int G = TerrainForms.G;

        public TopNotch(int side, int x0, int z0, int x1, int z1, int floor)
        {
            Side = side;
            X0 = x0;
            Z0 = z0;
            X1 = x1;
            Z1 = z1;
            Floor = floor;
        }

        /// <summary>The open side the notch lies at (mesher order: 2 = +X, 3 = −X, 4 = +Z, 5 = −Z); 0 = no notch.</summary>
        public int Side { get; }

        /// <summary>The notch's box from above, in micro cells: [X0, X1) × [Z0, Z1).</summary>
        public int X0 { get; }

        public int Z0 { get; }

        public int X1 { get; }

        public int Z1 { get; }

        /// <summary>The height of the lower step in micro cells (the notch is empty from here to the top).</summary>
        public int Floor { get; }

        public bool Any => Side != 0;

        /// <summary>Whether the notch lies at an X side (else at a Z side).</summary>
        public bool AlongX => Side == 2 || Side == 3;

        /// <summary>How far the notch reaches into the cell from its side, in micro cells.</summary>
        public int Depth => !Any ? 0 : AlongX ? X1 - X0 : Z1 - Z0;

        /// <summary>How far the lower step lies under the cell's top, in blocks.</summary>
        public float Drop => Any ? (G - Floor) / (float)G : 0f;

        /// <summary>The share of the cell left behind the notch, measured away from its side (1 = the whole cell).</summary>
        public float IntactShare => (G - Depth) / (float)G;

        /// <summary>The middle of the ground behind the notch, from the cell's middle, in blocks.</summary>
        public float MiddleX => Side == 2 ? -Depth / (2f * G) : Side == 3 ? Depth / (2f * G) : 0f;

        public float MiddleZ => Side == 4 ? -Depth / (2f * G) : Side == 5 ? Depth / (2f * G) : 0f;

        /// <summary>The notch in one number, for the mesh's list of grass tops (0 = none).</summary>
        public int Pack() => Side | (X0 << 3) | (Z0 << 7) | (X1 << 11) | (Z1 << 15) | (Floor << 19);

        public static TopNotch Unpack(int code) => code == 0
            ? default
            : new TopNotch(code & 7, (code >> 3) & 15, (code >> 7) & 15, (code >> 11) & 15, (code >> 15) & 15, (code >> 19) & 15);

        /// <summary>The notch's box as the grass carpet's shader reads it (GrassShellCommon.hlsl, BbtsShellNotch): 0 = intact,
        /// positive = strands grow outside the box, negative = only inside it (the carpet of the lower step).</summary>
        public float ShaderCode(bool lowerStep)
        {
            if (!Any)
            {
                return 0f;
            }

            int code = 1 + X0 + (9 * (Z0 + (9 * (X1 + (9 * Z1)))));
            return lowerStep ? -code : code;
        }

        /// <summary>Whether a point of the top (from the cell's middle, in blocks) lies over the notch or closer to it than
        /// <paramref name="margin"/>.</summary>
        public bool Covers(float x, float z, float margin)
        {
            float mx = (x + 0.5f) * G, mz = (z + 0.5f) * G, m = margin * G;
            return Any && mx > X0 - m && mx < X1 + m && mz > Z0 - m && mz < Z1 + m;
        }

        /// <summary>Where something that would stand over the notch stands instead: mirrored to the other half of the cell,
        /// which every notch leaves intact.</summary>
        public (float X, float Z) KeepClear(float x, float z, float margin)
        {
            if (!Covers(x, z, margin))
            {
                return (x, z);
            }

            return AlongX ? (-x, z) : (x, -z);
        }

        /// <summary>One straight piece of a top edge that grass can hang over.</summary>
        public readonly struct EdgePiece
        {
            public EdgePiece(int from, int to, int inset)
            {
                From = from;
                To = to;
                Inset = inset;
            }

            /// <summary>Start and end along the edge (world X or Z), in micro cells.</summary>
            public int From { get; }

            public int To { get; }

            /// <summary>How far the piece lies behind the cell's border, in micro cells (the notch's inner edge).</summary>
            public int Inset { get; }

            public int Length => To - From;

            /// <summary>The middle of the piece along the edge, from the cell's middle, in blocks.</summary>
            public float Middle => ((From + To) / (2f * G)) - 0.5f;
        }

        /// <summary>The pieces of the top edge at an open side (0 = +X, 1 = −X, 2 = +Z, 3 = −Z, the grass edges' order): the
        /// whole edge where the notch does not touch it, else what is left beside the notch and — at the notch's own side —
        /// its inner edge.</summary>
        public void EdgePieces(int edge, List<EdgePiece> pieces)
        {
            pieces.Clear();
            bool touches = Any && edge switch { 0 => X1 == G, 1 => X0 == 0, 2 => Z1 == G, _ => Z0 == 0 };
            if (!touches)
            {
                pieces.Add(new EdgePiece(0, G, 0));
                return;
            }

            int from = edge < 2 ? Z0 : X0, to = edge < 2 ? Z1 : X1;
            if (from > 0)
            {
                pieces.Add(new EdgePiece(0, from, 0));
            }

            if (edge == Side - 2)
            {
                pieces.Add(new EdgePiece(from, to, Depth));
            }

            if (to < G)
            {
                pieces.Add(new EdgePiece(to, G, 0));
            }
        }
    }
}
