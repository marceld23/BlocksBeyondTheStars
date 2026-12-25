// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The axis a plate (<see cref="PlateForm"/>) is thin along.</summary>
    public enum PlateAxis
    {
        /// <summary>Thin from side to side: a back fin, a crest.</summary>
        X = 0,

        /// <summary>Thin from top to bottom: a wing, a side fin.</summary>
        Y = 1,

        /// <summary>Thin from front to back: an ear, a tail fan.</summary>
        Z = 2,
    }

    /// <summary>
    /// A creature's flat part cut to an outline (<see cref="PartOutline"/>): two flat faces and a rim whose edges bend
    /// like those of the rounded box (or are sharp when the radius is 0). It fills the same unit cube as
    /// <see cref="TiledCube"/> and takes its texture coordinates: both faces read the hide exactly where the box's faces
    /// would, once per <see cref="TiledCube.TileMetres"/>, with the same placement and the same pinned rows; the rim goes
    /// on from the front face as if the hide were folded over the edge, so it shows no smear.
    /// Unity-free, like the box it is made from.
    /// </summary>
    public static class PlateForm
    {
        /// <summary>Which axes the outline's first and second number run along, per <see cref="PlateAxis"/>.</summary>
        public static void Plane(PlateAxis thin, out int first, out int second)
        {
            first = thin == PlateAxis.Z ? 0 : 2;
            second = thin == PlateAxis.Y ? 0 : 1;
        }

        /// <summary>The outline of the same part on the other side of the body (X mirrored; a plate that is thin along X
        /// has no other side).</summary>
        public static PartOutline OtherSide(PartOutline outline, PlateAxis thin)
            => thin == PlateAxis.X ? outline : outline.Mirrored(first: thin == PlateAxis.Z);

        /// <summary>
        /// Builds the plate in the unit cube's space. <paramref name="size"/> are the part's sides (metres, or any one
        /// scale — only the proportions count), <paramref name="radius"/> the edge's radius in the same scale (0 = sharp),
        /// <paramref name="cube"/> the tiled cube of that size (its two faces across the thin axis give the texture
        /// coordinates), <paramref name="foldRim"/> false for a pinned hide, whose rows may not run on over the edge, and
        /// <paramref name="taper"/> an optional taper on top (a fin that is thick at the root and thin at the tip).
        /// </summary>
        public static TiledCube.Data Build(PartOutline outline, PlateAxis thin, Vector3 size, float radius, TiledCube.Data cube,
            bool foldRim = true, PartTaper taper = default)
        {
            var plate = new Builder(outline, thin, size, radius, cube, foldRim, taper);
            plate.AddFace(front: true);
            plate.AddFace(front: false);
            for (int edge = 0; edge < outline.Count; edge++)
            {
                plate.AddRim(edge);
            }

            return plate.ToData();
        }

        private sealed class Builder
        {
            private const float HalfBend = 0.70710678f; // cos and sin of 45°

            private readonly PartOutline _outline;
            private readonly int _thin, _p, _q;
            private readonly float[] _size;
            private readonly float _radius;
            private readonly bool _foldRim;
            private readonly PartTaper _taper;
            private readonly Vector2[] _normals; // of every edge, outwards, in metres
            private readonly Vector2[] _inwards; // per corner: the step that moves both its edges one metre in
            private readonly FaceMap _front, _back;
            private readonly int[] _cut; // the outline's triangles
            private readonly List<Vector3> _plain = new List<Vector3>(); // every vertex and normal before the taper
            private readonly List<Vector3> _plainNormals = new List<Vector3>();
            private readonly List<float> _positions = new List<float>();
            private readonly List<float> _vertexNormals = new List<float>();
            private readonly List<float> _uvs = new List<float>();
            private readonly List<int> _triangles = new List<int>();

            public Builder(PartOutline outline, PlateAxis thin, Vector3 size, float radius, TiledCube.Data cube, bool foldRim, PartTaper taper)
            {
                _outline = outline;
                _thin = (int)thin;
                Plane(thin, out _p, out _q);
                _size = new[] { Side(size.X), Side(size.Y), Side(size.Z) };
                _foldRim = foldRim;
                _taper = taper;
                _front = new FaceMap(cube, _thin * 2);
                _back = new FaceMap(cube, (_thin * 2) + 1);
                _normals = new Vector2[outline.Count];
                _inwards = new Vector2[outline.Count];
                float shortest = float.MaxValue;
                for (int i = 0; i < outline.Count; i++)
                {
                    var along = Metres(i + 1) - Metres(i);
                    float length = Math.Max(along.Length(), 1e-6f);
                    shortest = Math.Min(shortest, length);
                    _normals[i] = new Vector2(along.Y, -along.X) / length; // counter-clockwise: outside is on the right
                }

                for (int i = 0; i < outline.Count; i++)
                {
                    var before = _normals[(i + outline.Count - 1) % outline.Count];
                    var after = _normals[i];
                    // A very sharp corner would move far in: the step is held at about three metres per metre.
                    _inwards[i] = -(before + after) / Math.Max(0.2f, 1f + Vector2.Dot(before, after));
                }

                _radius = Math.Max(0f, Math.Min(radius, Math.Min(_size[_thin] * 0.45f, shortest * 0.3f)));
                _cut = PartOutline.Triangulate(Bent());
            }

            /// <summary>The outline as the taper leaves it in its own plane: what its faces must be cut into triangles by
            /// (a strong taper may turn a straight run of corners into a notch).</summary>
            private float[] Bent()
            {
                var corners = new float[_outline.Count * 2];
                for (int i = 0; i < _outline.Count; i++)
                {
                    var at = new float[3];
                    at[_p] = _outline.P(i);
                    at[_q] = _outline.Q(i);
                    _taper.Warp(ref at[0], ref at[1], ref at[2]);
                    corners[i * 2] = at[_p];
                    corners[(i * 2) + 1] = at[_q];
                }

                return corners;
            }

            /// <summary>One of the two flat faces: the outline moved in by the radius.</summary>
            public void AddFace(bool front)
            {
                int first = _positions.Count / 3;
                for (int i = 0; i < _outline.Count; i++)
                {
                    AddVertex(i, _radius, front ? 0f : _size[_thin], new Vector2(0f, 0f), front ? 1f : -1f, front ? _front : _back, 0f, i);
                }

                // The cut runs counter-clockwise in the outline's plane; seen along X that plane is a left-handed one.
                bool asCut = front == (_thin != (int)PlateAxis.X);
                for (int t = 0; t < _cut.Length; t += 3)
                {
                    _triangles.Add(first + _cut[t]);
                    _triangles.Add(first + _cut[t + (asCut ? 1 : 2)]);
                    _triangles.Add(first + _cut[t + (asCut ? 2 : 1)]);
                }
            }

            /// <summary>The rim along one edge: from the front face round the bend, across, and round to the back face.</summary>
            public void AddRim(int edge)
            {
                float depth = _size[_thin];
                if (_radius <= 0f)
                {
                    int sharp = AddRow(edge, 0f, 0f, 0f);
                    AddRow(edge, 0f, depth, 0f);
                    AddStrip(sharp, 1);
                    return;
                }

                float mid = _radius * (1f - HalfBend);
                int first = AddRow(edge, _radius, 0f, 1f);
                AddRow(edge, mid, mid, HalfBend);
                AddRow(edge, 0f, _radius, 0f);
                AddRow(edge, 0f, depth - _radius, 0f);
                AddRow(edge, mid, depth - mid, -HalfBend);
                AddRow(edge, _radius, depth, -1f);
                AddStrip(first, 5);
            }

            public TiledCube.Data ToData()
                => new TiledCube.Data(_positions.ToArray(), _vertexNormals.ToArray(), _uvs.ToArray(), _triangles.ToArray());

            /// <summary>Two vertices across the rim at one depth; <paramref name="facing"/> is how far the normal still
            /// looks along the thin axis (1 the front face, 0 straight out, −1 the back face).</summary>
            private int AddRow(int edge, float inset, float depth, float facing)
            {
                int first = _positions.Count / 3;
                float outwards = (float)Math.Sqrt(Math.Max(0f, 1f - (facing * facing)));
                AddVertex(edge, inset, depth, _normals[edge] * outwards, facing, _front, depth, edge);
                AddVertex(edge + 1, inset, depth, _normals[edge] * outwards, facing, _front, depth, edge);
                return first;
            }

            private void AddStrip(int first, int rows)
            {
                for (int row = 0; row < rows; row++)
                {
                    int a = first + (row * 2);
                    AddTriangle(a, a + 1, a + 3);
                    AddTriangle(a, a + 3, a + 2);
                }
            }

            /// <summary>One vertex: corner <paramref name="corner"/> moved in by <paramref name="inset"/>, at
            /// <paramref name="depth"/> below the front face.</summary>
            private void AddVertex(int corner, float inset, float depth, Vector2 outwards, float facing, FaceMap map, float folded, int edge)
            {
                var flat = Metres(corner) + (_inwards[corner % _outline.Count] * inset);
                var at = new float[3];
                at[_p] = flat.X / _size[_p];
                at[_q] = flat.Y / _size[_q];
                at[_thin] = 0.5f - (depth / _size[_thin]);

                // A mesh stores the normal of the unscaled cube: the transform's scale divides it again.
                var normal = new float[3];
                normal[_p] = outwards.X * _size[_p];
                normal[_q] = outwards.Y * _size[_q];
                normal[_thin] = facing * _size[_thin];
                float length = (float)Math.Sqrt((normal[0] * normal[0]) + (normal[1] * normal[1]) + (normal[2] * normal[2]));
                for (int k = 0; k < 3; k++)
                {
                    normal[k] /= Math.Max(length, 1e-9f);
                }

                _plain.Add(new Vector3(at[0], at[1], at[2]));
                _plainNormals.Add(new Vector3(normal[0], normal[1], normal[2]));
                _taper.Warp(ref at[0], ref at[1], ref at[2], ref normal[0], ref normal[1], ref normal[2]);
                var read = new Vector3(at[0], at[1], at[2]);
                if (_foldRim && folded > 0f)
                {
                    // The hide goes on over the edge: read where the face would be, had it not been cut here.
                    var over = new float[3];
                    over[_p] = _normals[edge].X * folded / _size[_p];
                    over[_q] = _normals[edge].Y * folded / _size[_q];
                    read += new Vector3(over[0], over[1], over[2]);
                }

                var uv = map.Uv(read);
                _positions.AddRange(at);
                _vertexNormals.AddRange(normal);
                _uvs.Add(uv.X);
                _uvs.Add(uv.Y);
            }

            /// <summary>Adds a triangle of the rim wound the way <see cref="TiledCube.Data.Triangles"/> promises, whatever order the
            /// corners come in; one without an area is left out. Decided on the plate before the taper, which never turns a
            /// triangle over.</summary>
            private void AddTriangle(int a, int b, int c)
            {
                var across = Vector3.Cross(_plain[b] - _plain[a], _plain[c] - _plain[a]);
                if (across.LengthSquared() < 1e-14f)
                {
                    return;
                }

                bool outwards = Vector3.Dot(across, _plainNormals[a] + _plainNormals[b] + _plainNormals[c]) > 0f;
                _triangles.Add(a);
                _triangles.Add(outwards ? b : c);
                _triangles.Add(outwards ? c : b);
            }

            private Vector2 Metres(int corner) => new Vector2(_outline.P(corner) * _size[_p], _outline.Q(corner) * _size[_q]);

            private static float Side(float metres) => Math.Max(Math.Abs(metres), 1e-5f);
        }

        /// <summary>How one face of the tiled cube reads the hide: the texture coordinate of any point, taken straight
        /// down onto the face.</summary>
        private sealed class FaceMap
        {
            private readonly Vector3 _corner, _alongU, _alongV;
            private readonly Vector2 _uv, _uvU, _uvV;

            public FaceMap(TiledCube.Data cube, int face)
            {
                int v = face * 4;
                _corner = Position(cube, v);
                _alongU = Position(cube, v + 1) - _corner;
                _alongV = Position(cube, v + 2) - _corner;
                _uv = Texture(cube, v);
                _uvU = Texture(cube, v + 1) - _uv;
                _uvV = Texture(cube, v + 2) - _uv;
            }

            public Vector2 Uv(Vector3 at) => _uv + (_uvU * Vector3.Dot(at - _corner, _alongU)) + (_uvV * Vector3.Dot(at - _corner, _alongV));

            private static Vector3 Position(TiledCube.Data d, int v) => new Vector3(d.Positions[v * 3], d.Positions[(v * 3) + 1], d.Positions[(v * 3) + 2]);

            private static Vector2 Texture(TiledCube.Data d, int v) => new Vector2(d.Uvs[v * 2], d.Uvs[(v * 2) + 1]);
        }
    }
}
