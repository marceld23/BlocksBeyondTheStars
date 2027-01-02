// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Aquaris
{
    /// <summary>
    /// Many stones in one mesh (#4924): boxes with cut edges, each with its own place, size and turn, collected into plain arrays the
    /// client uploads once. A group of stones that moves as one body is one draw, however many stones it has, and nothing is rewritten
    /// while it moves. A stone is 96 vertices and 44 triangles with cut edges, 24 and 12 without (<c>cut</c> 0: Low, Potato, browser).
    /// </summary>
    public sealed class StoneMesh
    {
        private static readonly Vector3[] Axes = { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ };

        private readonly List<Vector3> _positions = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();

        public IReadOnlyList<Vector3> Positions => _positions;

        public IReadOnlyList<Vector3> Normals => _normals;

        public IReadOnlyList<Vector2> Uvs => _uvs;

        /// <summary>Three indices per triangle, wound as Unity draws them: (b − a) × (c − a) points outward.</summary>
        public IReadOnlyList<int> Triangles => _triangles;

        /// <summary>Adds a stone that shows one piece of the glyph tile per face (<see cref="GlyphStoneTile.Window"/>).</summary>
        /// <param name="cut">How much of the thinnest side each edge loses (0 = a plain box, 0.3 at most).</param>
        /// <param name="pick">Which signs it shows; neighbours should differ.</param>
        public void AddStone(Vector3 centre, Vector3 size, Quaternion turn, float cut, int pick)
        {
            float c = Math.Min(0.3f, Math.Max(0f, cut)) * Math.Min(size.X, Math.Min(size.Y, size.Z));
            var windows = new StoneWindow[6];
            for (int face = 0; face < 6; face++)
            {
                var (u, v) = Sides(face / 2);
                windows[face] = GlyphStoneTile.Window(Along(size, u), Along(size, v), (pick * 5) + (face * 3));
            }

            Add(centre, size, turn, new Vector3(c), (face, p) =>
            {
                var (u, v) = Sides(face / 2);
                var at = windows[face].At(Share(p, size, u), Share(p, size, v));
                return new Vector2(at.U, at.V);
            });
        }

        /// <summary>Adds a box whose texture is laid on from the front (+z) over all its faces: the eye.</summary>
        /// <param name="cut">What the edges lose along x, y and z, in metres.</param>
        public void AddFromFront(Vector3 centre, Vector3 size, Vector3 cut)
            => Add(centre, size, Quaternion.Identity, cut, (_, p) => new Vector2((Share(p, size, 0) * 0.5f) + 0.5f, (Share(p, size, 1) * 0.5f) + 0.5f));

        private void Add(Vector3 centre, Vector3 size, Quaternion turn, Vector3 cut, Func<int, Vector3, Vector2> uvOf)
        {
            var half = size * 0.5f;
            var inner = half - cut;
            bool edges = cut.X > 0f && cut.Y > 0f && cut.Z > 0f;
            void Face(Vector3 normal, int uvFace, params Vector3[] ring) => AddFace(centre, turn, uvOf, normal, uvFace, ring);

            for (int axis = 0; axis < 3; axis++)
            {
                var (u, v) = Sides(axis);
                Vector3 n = Axes[axis], iu = Axes[u] * Along(inner, u), iv = Axes[v] * Along(inner, v);
                for (int side = 0; side < 2; side++)
                {
                    float s = side == 0 ? 1f : -1f;
                    var middle = n * (s * Along(half, axis));
                    Face(n * s, (axis * 2) + side, middle - iu - iv, middle + iu - iv, middle + iu + iv, middle - iu + iv);
                }

                if (!edges)
                {
                    continue;
                }

                // The four edges that run along this axis: a flat strip between the two faces beside it.
                var run = n * Along(inner, axis);
                for (int k = 0; k < 4; k++)
                {
                    float su = (k & 1) == 0 ? 1f : -1f, sv = (k & 2) == 0 ? 1f : -1f;
                    var onU = (Axes[u] * (su * Along(half, u))) + (Axes[v] * (sv * Along(inner, v)));
                    var onV = (Axes[u] * (su * Along(inner, u))) + (Axes[v] * (sv * Along(half, v)));
                    var normal = (Axes[u] * (su * Along(cut, v))) + (Axes[v] * (sv * Along(cut, u)));
                    Face(normal, (u * 2) + (su > 0f ? 0 : 1), onU - run, onU + run, onV + run, onV - run);
                }
            }

            for (int k = 0; edges && k < 8; k++)
            {
                var s = new Vector3((k & 1) == 0 ? 1f : -1f, (k & 2) == 0 ? 1f : -1f, (k & 4) == 0 ? 1f : -1f);
                var normal = new Vector3(s.X * cut.Y * cut.Z, s.Y * cut.X * cut.Z, s.Z * cut.X * cut.Y);
                Face(normal, s.X > 0f ? 0 : 1, new Vector3(half.X, inner.Y, inner.Z) * s, new Vector3(inner.X, half.Y, inner.Z) * s,
                    new Vector3(inner.X, inner.Y, half.Z) * s);
            }
        }

        /// <summary>One flat face: its corners in order round it (either way), from the stone's own middle.</summary>
        private void AddFace(Vector3 centre, Quaternion turn, Func<int, Vector3, Vector2> uvOf, Vector3 normal, int uvFace, Vector3[] ring)
        {
            int first = _positions.Count;
            var n = Vector3.Normalize(Vector3.Transform(normal, turn));
            foreach (var p in ring)
            {
                _positions.Add(centre + Vector3.Transform(p, turn));
                _normals.Add(n);
                _uvs.Add(uvOf(uvFace, p));
            }

            bool outward = Vector3.Dot(Vector3.Cross(ring[1] - ring[0], ring[2] - ring[0]), normal) > 0f;
            for (int i = 2; i < ring.Length; i++)
            {
                _triangles.Add(first);
                _triangles.Add(first + (outward ? i - 1 : i));
                _triangles.Add(first + (outward ? i : i - 1));
            }
        }

        /// <summary>The two axes that span the faces across <paramref name="axis"/>: u sideways, v up where there is an up.</summary>
        private static (int U, int V) Sides(int axis) => axis == 0 ? (2, 1) : axis == 1 ? (0, 2) : (0, 1);

        private static float Along(Vector3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

        private static float Share(Vector3 p, Vector3 size, int axis) => Along(p, axis) / (Along(size, axis) * 0.5f);
    }
}
