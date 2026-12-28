// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// One flat rectangle on the outside of a block hull (#4739): several block faces of one look that lie side by side, merged —
    /// a big plate costs two triangles instead of two per block. In cells: <see cref="Axis"/> (0 = x, 1 = y, 2 = z) is the way it
    /// looks, <see cref="Positive"/> whether toward +, <see cref="Plane"/> where it lies on that axis; U and V are the next two
    /// axes in the order x → y → z → x.
    /// </summary>
    public readonly struct HullFace
    {
        public HullFace(int axis, bool positive, int plane, int u, int v, int uSize, int vSize, int look)
        {
            Axis = axis;
            Positive = positive;
            Plane = plane;
            U = u;
            V = v;
            USize = uSize;
            VSize = vSize;
            Look = look;
        }

        public int Axis { get; }

        public bool Positive { get; }

        public int Plane { get; }

        public int U { get; }

        public int V { get; }

        public int USize { get; }

        public int VSize { get; }

        /// <summary>The number the caller gave these faces (its colour); never 0.</summary>
        public int Look { get; }

        /// <summary>What a block face looks like: 0 = no face there. The cell and the way out of it.</summary>
        public delegate int LookOf(int x, int y, int z, int nx, int ny, int nz);

        /// <summary>Corner 0 … 3, in an order that winds outward (Unity's clockwise front), <paramref name="lift"/> cells in front
        /// of the blocks.</summary>
        public (float X, float Y, float Z) Corner(int index, float lift = 0f)
        {
            bool second = index == 1 || index == 2, third = index >= 2;
            float u = U + ((Positive ? second : third) ? USize : 0);
            float v = V + ((Positive ? third : second) ? VSize : 0);
            float p = Plane + (Positive ? lift : -lift);
            return Axis == 0 ? (p, u, v) : Axis == 1 ? (v, p, u) : (u, v, p);
        }

        /// <summary>Merges the faces of a box of <paramref name="w"/> × <paramref name="h"/> × <paramref name="l"/> cells: slice by
        /// slice the widest run, then as many equal rows as follow it.</summary>
        public static List<HullFace> Merge(int w, int h, int l, LookOf look)
        {
            var size = new[] { w, h, l };
            var faces = new List<HullFace>();
            for (int axis = 0; axis < 3; axis++)
            {
                int us = size[(axis + 1) % 3], vs = size[(axis + 2) % 3];
                var mask = new int[us * vs];
                for (int side = 0; side < 2; side++)
                {
                    int n = side == 0 ? 1 : -1;
                    for (int slice = 0; slice < size[axis]; slice++)
                    {
                        for (int i = 0; i < mask.Length; i++)
                        {
                            int u = i % us, v = i / us;
                            mask[i] = axis == 0 ? look(slice, u, v, n, 0, 0) : axis == 1 ? look(v, slice, u, 0, n, 0) : look(u, v, slice, 0, 0, n);
                        }

                        MergeSlice(mask, us, vs, axis, n > 0, n > 0 ? slice + 1 : slice, faces);
                    }
                }
            }

            return faces;
        }

        private static void MergeSlice(int[] mask, int us, int vs, int axis, bool positive, int plane, List<HullFace> faces)
        {
            for (int i = 0; i < mask.Length; i++)
            {
                int look = mask[i];
                if (look == 0)
                {
                    continue;
                }

                int u = i % us, v = i / us, wide = 1, high = 1;
                while (u + wide < us && mask[i + wide] == look)
                {
                    wide++;
                }

                while (v + high < vs && RowIs(mask, i + (high * us), wide, look))
                {
                    high++;
                }

                for (int row = 0; row < high; row++)
                {
                    Array.Clear(mask, i + (row * us), wide);
                }

                faces.Add(new HullFace(axis, positive, plane, u, v, wide, high, look));
            }
        }

        private static bool RowIs(int[] mask, int start, int count, int look)
        {
            for (int i = 0; i < count; i++)
            {
                if (mask[start + i] != look)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
