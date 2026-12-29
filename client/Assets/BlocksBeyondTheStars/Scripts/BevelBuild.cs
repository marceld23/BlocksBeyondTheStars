// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A unit box with flat 45 degree bevels (#4777), for a part whose transform scales it to its size: six flat faces, a flat strip
    /// along every edge and a triangle at every corner, each with one hard normal. 96 vertices and 44 triangles, where the rounded box
    /// it replaces on the figures had 216 and 300, and it reads as cut, like everything else in a world of blocks.
    /// <para>Pictures are always read at the SHARP box: a strip shows the outermost <c>width</c> of the face it belongs to. On a painted part
    /// a strip is split down its middle, each half to the side it leans on, so no dot of a painting goes over the edge. A face without a
    /// mapping (a painted part's top and bottom) leaves its strips to the sides.</para>
    /// Faces are numbered +x, -x, +y, -y, +z, -z = 0 to 5.
    /// </summary>
    internal sealed class BevelBuild
    {
        private readonly List<Vector3> _verts = new List<Vector3>(128);
        private readonly List<Vector3> _normals = new List<Vector3>(128);
        private readonly List<Vector2> _uvs = new List<Vector2>(128);
        private readonly List<int> _tris = new List<int>(256);
        private readonly Vector3 _size;
        private readonly Func<Vector3, Vector2>[] _uvOf;

        /// <summary>Half the flat middle of a face along each axis, in unit coordinates.</summary>
        public readonly Vector3 Inner;

        /// <summary>A box of <paramref name="size"/> metres with bevels that take <paramref name="width"/> metres off each face.
        /// <paramref name="uvOf"/>: per face the picture's coordinate of a point of the unit box, null for a face without one.</summary>
        public BevelBuild(Vector3 size, float width, Func<Vector3, Vector2>[] uvOf)
        {
            _size = size;
            _uvOf = uvOf;
            Inner = new Vector3(0.5f - (width / size.x), 0.5f - (width / size.y), 0.5f - (width / size.z));
        }

        /// <summary>The flat middles of the faces that have a mapping.</summary>
        public void Faces()
        {
            for (int face = 0; face < 6; face++)
            {
                if (_uvOf[face] == null)
                {
                    continue;
                }

                int k = face / 2, i = (k + 1) % 3, j = (k + 2) % 3;
                Vector3 At(float si, float sj)
                {
                    var p = Vector3.zero;
                    p[k] = Side(face) * 0.5f;
                    p[i] = si * Inner[i];
                    p[j] = sj * Inner[j];
                    return p;
                }

                Quad(At(-1f, -1f), At(1f, -1f), At(1f, 1f), At(-1f, 1f), Out(face), _uvOf[face]);
            }
        }

        /// <summary>The twelve strips. <paramref name="split"/>: each half belongs to its own side.</summary>
        public void Edges(bool split)
        {
            for (int along = 0; along < 3; along++)
            {
                // The front and back own their strips first, then the sides: what is looked at most keeps its whole picture.
                int first = along == 2 ? 0 : 2, second = 3 - along - first;
                foreach (int a in new[] { first * 2, (first * 2) + 1 })
                {
                    foreach (int b in new[] { second * 2, (second * 2) + 1 })
                    {
                        Edge(a, b, along, split);
                    }
                }
            }
        }

        /// <summary>The eight corners, one flat triangle each.</summary>
        public void Corners()
        {
            for (int corner = 0; corner < 8; corner++)
            {
                var s = new Vector3((corner & 1) == 0 ? 1f : -1f, (corner & 2) == 0 ? 1f : -1f, (corner & 4) == 0 ? 1f : -1f);
                var uvOf = _uvOf[Face(2, s.z)] ?? _uvOf[Face(0, s.x)] ?? _uvOf[Face(1, s.y)];
                var p = Vector3.Scale(s, Inner);
                Vector3 x = p, y = p, z = p;
                x.x = s.x * 0.5f;
                y.y = s.y * 0.5f;
                z.z = s.z * 0.5f;
                Triangle(x, y, z, s, uvOf(x), uvOf(y), uvOf(z));
            }
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Vector2 uvA, Vector2 uvB, Vector2 uvC)
        {
            int at = _verts.Count;
            Add(a, normal, uvA);
            Add(b, normal, uvB);
            Add(c, normal, uvC);
            Turn(at, at + 1, at + 2, normal);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_verts);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Vector3 Out(int face)
        {
            var n = Vector3.zero;
            n[face / 2] = Side(face);
            return n;
        }

        private void Edge(int a, int b, int along, bool split)
        {
            Vector3 onA = Vector3.zero, onB = Vector3.zero;
            int ka = a / 2, kb = b / 2;
            onA[ka] = Side(a) * 0.5f;
            onA[kb] = Side(b) * Inner[kb];
            onB[ka] = Side(a) * Inner[ka];
            onB[kb] = Side(b) * 0.5f;
            var run = Vector3.zero;
            run[along] = Inner[along];
            var normal = Out(a) + Out(b);
            var ofA = _uvOf[a];
            var ofB = _uvOf[b];
            if (split && ofA != null && ofB != null)
            {
                var middle = (onA + onB) * 0.5f;
                Strip(onA, middle, onB, run, normal, ofA);
                Strip(onB, middle, onA, run, normal, ofB);
            }
            else if (ofA != null)
            {
                Strip(onA, onB, onB, run, normal, ofA);
            }
            else
            {
                Strip(onB, onA, onA, run, normal, ofB);
            }
        }

        /// <summary>A strip from the rim of the face it belongs to out to <paramref name="end"/>, where it shows the face's own border,
        /// read at <paramref name="border"/>.</summary>
        private void Strip(Vector3 rim, Vector3 end, Vector3 border, Vector3 run, Vector3 normal, Func<Vector3, Vector2> uvOf)
        {
            int at = _verts.Count;
            Add(rim - run, normal, uvOf(rim - run));
            Add(rim + run, normal, uvOf(rim + run));
            Add(end + run, normal, uvOf(border + run));
            Add(end - run, normal, uvOf(border - run));
            Turn(at, at + 1, at + 2, normal);
            Turn(at, at + 2, at + 3, normal);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Func<Vector3, Vector2> uvOf)
        {
            int at = _verts.Count;
            Add(a, normal, uvOf(a));
            Add(b, normal, uvOf(b));
            Add(c, normal, uvOf(c));
            Add(d, normal, uvOf(d));
            Turn(at, at + 1, at + 2, normal);
            Turn(at, at + 2, at + 3, normal);
        }

        private void Add(Vector3 unit, Vector3 normal, Vector2 uv)
        {
            _verts.Add(unit);
            _normals.Add(Vector3.Scale(normal, _size).normalized); // the part's scale turns it back
            _uvs.Add(uv);
        }

        /// <summary>One triangle, wound so that it is seen from outside: Unity's front face is the one whose (b - a) x (c - a) points at
        /// the viewer.</summary>
        private void Turn(int a, int b, int c, Vector3 normal)
        {
            bool front = Vector3.Dot(Vector3.Cross(_verts[b] - _verts[a], _verts[c] - _verts[a]), normal) > 0f;
            _tris.Add(a);
            _tris.Add(front ? b : c);
            _tris.Add(front ? c : b);
        }

        private static float Side(int face) => (face & 1) == 0 ? 1f : -1f;

        private static int Face(int axis, float side) => (axis * 2) + (side < 0f ? 1 : 0);
    }
}
