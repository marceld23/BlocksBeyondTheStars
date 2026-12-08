// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The corners of a block's six faces as the chunk mesher lays them out (#4298), and the cells a corner's ambient
    /// occlusion and smoothed block light look at. Faces in the mesher's order (+Y, −Y, +X, −X, +Z, −Z), each face's four
    /// corners in its quad order. A corner probes the layer just outside the face: the two cells beside the corner along the
    /// face's own axes (<see cref="CornerProbe.E1X"/>… and <see cref="CornerProbe.E2X"/>…) and the diagonal cell between them
    /// (their sum). Unity-free, so the headless tests check the table.
    /// </summary>
    public static class FaceCorners
    {
        /// <summary>The faces' outward normals in the mesher's order.</summary>
        private static readonly int[] Normal =
        {
            0, 1, 0, 0, -1, 0, 1, 0, 0, -1, 0, 0, 0, 0, 1, 0, 0, -1,
        };

        /// <summary>Each face's corners (x, y, z ∈ {0, 1}) in its quad order — the mesher's FaceQuad.</summary>
        private static readonly byte[] Corner =
        {
            0, 1, 0, 0, 1, 1, 1, 1, 1, 1, 1, 0, // +Y
            0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 0, 1, // −Y
            1, 0, 0, 1, 1, 0, 1, 1, 1, 1, 0, 1, // +X
            0, 0, 1, 0, 1, 1, 0, 1, 0, 0, 0, 0, // −X
            1, 0, 1, 1, 1, 1, 0, 1, 1, 0, 0, 1, // +Z
            0, 0, 0, 0, 1, 0, 1, 1, 0, 1, 0, 0, // −Z
        };

        private static readonly CornerProbe[] Probes = BuildProbes();

        /// <summary>The offsets a face corner probes, from the cell in front of the face.</summary>
        public readonly struct CornerProbe
        {
            public readonly int E1X, E1Y, E1Z, E2X, E2Y, E2Z;

            public CornerProbe(int e1x, int e1y, int e1z, int e2x, int e2y, int e2z)
            {
                E1X = e1x;
                E1Y = e1y;
                E1Z = e1z;
                E2X = e2x;
                E2Y = e2y;
                E2Z = e2z;
            }
        }

        /// <summary>The probe of corner <paramref name="corner"/> (0..3, quad order) of face <paramref name="face"/> (0..5).</summary>
        public static ref readonly CornerProbe Probe(int face, int corner) => ref Probes[(face * 4) + corner];

        /// <summary>Corner <paramref name="corner"/> of face <paramref name="face"/>: its x, y and z (each 0 or 1).</summary>
        public static (int X, int Y, int Z) CornerOf(int face, int corner)
        {
            int i = ((face * 4) + corner) * 3;
            return (Corner[i], Corner[i + 1], Corner[i + 2]);
        }

        /// <summary>The outward normal of face <paramref name="face"/>.</summary>
        public static (int X, int Y, int Z) NormalOf(int face) => (Normal[face * 3], Normal[(face * 3) + 1], Normal[(face * 3) + 2]);

        /// <summary>The classic voxel rule: how open a corner is (0 = fully occluded … 3 = open) from its two side cells
        /// and the diagonal cell — two touching side cells close the corner whatever the diagonal holds.</summary>
        public static int OpenLevel(bool side1, bool side2, bool diagonal)
            => side1 && side2 ? 0 : 3 - (side1 ? 1 : 0) - (side2 ? 1 : 0) - (diagonal ? 1 : 0);

        // The in-plane axes of a face (its normal's axis gives no offset): X faces probe along Y then Z, Y faces along
        // X then Z, Z faces along X then Y; the sign follows the corner's own coordinate on that axis.
        private static CornerProbe[] BuildProbes()
        {
            var probes = new CornerProbe[24];
            for (int f = 0; f < 6; f++)
            {
                int axis = Normal[f * 3] != 0 ? 0 : Normal[(f * 3) + 1] != 0 ? 1 : 2;
                for (int i = 0; i < 4; i++)
                {
                    var (x, y, z) = CornerOf(f, i);
                    int sx = x > 0 ? 1 : -1, sy = y > 0 ? 1 : -1, sz = z > 0 ? 1 : -1;
                    probes[(f * 4) + i] = axis == 0 ? new CornerProbe(0, sy, 0, 0, 0, sz)
                        : axis == 1 ? new CornerProbe(sx, 0, 0, 0, 0, sz)
                        : new CornerProbe(sx, 0, 0, 0, sy, 0);
                }
            }

            return probes;
        }
    }
}
