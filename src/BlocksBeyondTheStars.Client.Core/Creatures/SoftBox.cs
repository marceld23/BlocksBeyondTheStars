// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The mesh of a box part with soft ends (<see cref="PartSoft"/>): the tiled cube, each face cut into rows where the part
    /// bends, and every row moved by the part's taper. The sharp twin of the rounded box, which takes its rows from the same
    /// <see cref="Rows"/>. Unity-free.
    /// </summary>
    public static class SoftBox
    {
        private const float Apart = 0.012f; // two rows closer than this are one

        /// <summary>Where the rows of a face lie along one of its edges, as shares of the edge (0..1): the ones given
        /// (<paramref name="own"/>, ascending) and those the bend needs.</summary>
        /// <param name="own">The rows the face has anyway, its two ends among them.</param>
        /// <param name="soft">The part's soft ends.</param>
        /// <param name="axis">The part axis the edge runs along (0 = X, 1 = Y, 2 = Z).</param>
        /// <param name="up">True when the edge runs to the axis' plus side.</param>
        public static float[] Rows(float[] own, PartSoft soft, int axis, bool up)
        {
            var at = new List<float>();
            soft.LinesOn(axis, at);
            if (at.Count == 0)
            {
                return own;
            }

            var rows = new List<float>(own);
            foreach (float line in at)
            {
                float share = up ? line + 0.5f : 0.5f - line;
                if (!rows.Exists(r => Math.Abs(r - share) < Apart))
                {
                    rows.Add(share);
                }
            }

            rows.Sort();
            return rows.ToArray();
        }

        /// <summary>The sharp box with its bends. <paramref name="cube"/> is the plain tiled cube: its corners give the faces and
        /// their texture coordinates, and the hide is read straight under each point, as in <see cref="TiledCube.Tapered"/>.</summary>
        public static TiledCube.Data Build(TiledCube.Data cube, PartTaper taper)
        {
            var pos = new List<float>();
            var nrm = new List<float>();
            var uv = new List<float>();
            var tri = new List<int>();
            var ends = new[] { 0f, 1f };
            for (int face = 0; face < 6; face++)
            {
                int v = face * 4;
                Vector3 p00 = At(cube.Positions, v), edgeU = At(cube.Positions, v + 1) - p00, edgeV = At(cube.Positions, v + 2) - p00, normal = At(cube.Normals, v);
                Vector2 uv00 = On(cube.Uvs, v), uvU = On(cube.Uvs, v + 1) - uv00, uvV = On(cube.Uvs, v + 2) - uv00;
                float[] us = Rows(ends, taper.Soft, AxisOf(edgeU, out bool upU), upU), vs = Rows(ends, taper.Soft, AxisOf(edgeV, out bool upV), upV);
                int first = pos.Count / 3;
                foreach (float b in vs)
                {
                    foreach (float a in us)
                    {
                        Vector3 p = p00 + (edgeU * a) + (edgeV * b), n = normal;
                        taper.Warp(ref p.X, ref p.Y, ref p.Z, ref n.X, ref n.Y, ref n.Z);
                        var at = uv00 + (uvU * Vector3.Dot(p - p00, edgeU)) + (uvV * Vector3.Dot(p - p00, edgeV));
                        pos.AddRange(new[] { p.X, p.Y, p.Z });
                        nrm.AddRange(new[] { n.X, n.Y, n.Z });
                        uv.AddRange(new[] { at.X, at.Y });
                    }
                }

                bool uvIsN = Vector3.Dot(Vector3.Cross(edgeU, edgeV), normal) > 0f;
                for (int j = 0; j + 1 < vs.Length; j++)
                {
                    for (int i = 0; i + 1 < us.Length; i++)
                    {
                        int a = first + (j * us.Length) + i, b = a + 1, c = a + us.Length, d = c + 1;
                        tri.AddRange(uvIsN ? new[] { a, b, d, a, d, c } : new[] { a, c, d, a, d, b });
                    }
                }
            }

            return new TiledCube.Data(pos.ToArray(), nrm.ToArray(), uv.ToArray(), tri.ToArray());
        }

        /// <summary>The part axis an edge of the unit cube runs along, and whether it runs to that axis' plus side.</summary>
        public static int AxisOf(Vector3 edge, out bool up)
        {
            float x = Math.Abs(edge.X), y = Math.Abs(edge.Y), z = Math.Abs(edge.Z);
            int axis = x > y && x > z ? 0 : y > z ? 1 : 2;
            up = (axis == 0 ? edge.X : axis == 1 ? edge.Y : edge.Z) > 0f;
            return axis;
        }

        /// <summary>The points a part with soft ends is measured by: a bent part is lowest where its bend begins, not at its
        /// corners.</summary>
        public static Vector3[] Corners(PartTaper taper)
        {
            var ends = new[] { 0f, 1f };
            float[] ys = Rows(ends, taper.Soft, 1, true), zs = Rows(ends, taper.Soft, 2, true);
            var corners = new List<Vector3>();
            foreach (float y in ys)
            {
                foreach (float z in zs)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var at = new Vector3(side * 0.5f, y - 0.5f, z - 0.5f);
                        taper.Warp(ref at.X, ref at.Y, ref at.Z);
                        corners.Add(at);
                    }
                }
            }

            return corners.ToArray();
        }

        private static Vector3 At(float[] from, int v) => new Vector3(from[v * 3], from[(v * 3) + 1], from[(v * 3) + 2]);

        private static Vector2 On(float[] from, int v) => new Vector2(from[v * 2], from[(v * 2) + 1]);
    }
}
