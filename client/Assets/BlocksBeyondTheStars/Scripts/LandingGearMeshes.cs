// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The shapes the struts, ramps and ladders of parked ships are put together from (#4796). Each is made once and shared by
    /// every ship; <see cref="Release"/> frees them.</summary>
    internal sealed class LandingGearMeshes
    {
        private const int PistonSides = 14;
        private const float RailWidth = 0.09f, RailHeight = 0.12f;
        private const float LadderHalf = 0.36f, LadderThick = 0.07f, WallGap = 0.06f;

        private readonly Dictionary<(string Shape, int A, int B, bool Rails), Mesh> _made = new Dictionary<(string Shape, int A, int B, bool Rails), Mesh>();

        /// <summary>A square column from y 0 down to −1, half a side 1.</summary>
        public Mesh Box => Get(("box", 0, 0, false), b => b.Box(new Vector3(-1f, -1f, -1f), new Vector3(1f, 0f, 1f)));

        /// <summary>A round column from y 0 down to −1, radius 1.</summary>
        public Mesh Piston => Get(("piston", 0, 0, false), b => b.Column(PistonSides));

        /// <summary>A ramp from its upper edge along +z; y 0 is the walking surface. <paramref name="steps"/> = the blocks it goes down.
        /// Its lower end is cut so that it lies flat on the ground.</summary>
        public Mesh Ramp(int width, int steps, bool rails) => Get(("ramp", width, steps, rails), b =>
        {
            float half = width * 0.5f, length = steps * Mathf.Sqrt(2f);
            b.Plate(half, LandingGearPose.PlateThickness, length, LandingGearPose.RampEnd(length, LandingGearPose.PlateThickness));
            if (rails)
            {
                b.Box(new Vector3(-half, 0f, 0f), new Vector3(-half + RailWidth, RailHeight, length));
                b.Box(new Vector3(half - RailWidth, 0f, 0f), new Vector3(half, RailHeight, length));
            }
        });

        /// <summary>A ladder of <paramref name="cells"/> blocks from y 0 down, two rungs a block. +z is the climber's side; it stands at
        /// the hull's side of its column.</summary>
        public Mesh Ladder(int cells) => Get(("ladder", cells, 0, false), b =>
        {
            float back = -0.5f + WallGap, front = back + LadderThick;
            b.Box(new Vector3(-LadderHalf, -cells, back), new Vector3(-LadderHalf + LadderThick, 0f, front));
            b.Box(new Vector3(LadderHalf - LadderThick, -cells, back), new Vector3(LadderHalf, 0f, front));
            for (int i = 0; i < cells * 2; i++)
            {
                float y = -0.25f - i * 0.5f;
                b.Box(new Vector3(-LadderHalf + LadderThick, y - 0.035f, back), new Vector3(LadderHalf - LadderThick, y + 0.035f, front));
            }
        });

        public void Release()
        {
            foreach (var mesh in _made.Values)
            {
                Object.Destroy(mesh);
            }

            _made.Clear();
        }

        private Mesh Get((string Shape, int A, int B, bool Rails) key, System.Action<Builder> build)
        {
            if (!_made.TryGetValue(key, out var mesh) || mesh == null)
            {
                var builder = new Builder();
                build(builder);
                mesh = builder.ToMesh("LandingGear " + key.Shape);
                _made[key] = mesh;
            }

            return mesh;
        }

        private sealed class Builder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>(); // one tile a block
            private readonly List<int> _triangles = new List<int>();

            public void Box(Vector3 min, Vector3 max)
            {
                Vector3 size = max - min, x = new Vector3(size.x, 0f, 0f), y = new Vector3(0f, size.y, 0f), z = new Vector3(0f, 0f, size.z);
                Quad(min, z, y, Vector3.left);
                Quad(min + x, z, y, Vector3.right);
                Quad(min, x, z, Vector3.down);
                Quad(min + y, x, z, Vector3.up);
                Quad(min, x, y, Vector3.back);
                Quad(min + z, x, y, Vector3.forward);
            }

            /// <summary>A plate from y 0 down, 2 × <paramref name="half"/> wide and <paramref name="length"/> long at the top,
            /// <paramref name="under"/> long at its underside.</summary>
            public void Plate(float half, float thickness, float length, float under)
            {
                Vector3 corner = new Vector3(-half, -thickness, 0f), across = new Vector3(half * 2f, 0f, 0f);
                Quad(new Vector3(-half, 0f, 0f), across, new Vector3(0f, 0f, length), Vector3.up);
                Quad(corner, across, new Vector3(0f, 0f, under), Vector3.down);
                Quad(corner, across, new Vector3(0f, thickness, 0f), Vector3.back);
                Quad(new Vector3(-half, -thickness, under), across, new Vector3(0f, thickness, length - under),
                    new Vector3(0f, under - length, thickness).normalized);
                foreach (var side in new[] { Vector3.left, Vector3.right })
                {
                    int first = _vertices.Count;
                    float x = side.x * half;
                    Add(new Vector3(x, 0f, 0f), side, new Vector2(0f, thickness));
                    Add(new Vector3(x, 0f, length), side, new Vector2(length, thickness));
                    Add(new Vector3(x, -thickness, under), side, new Vector2(under, 0f));
                    Add(new Vector3(x, -thickness, 0f), side, Vector2.zero);
                    Triangle(first, first + 1, first + 2);
                    Triangle(first, first + 2, first + 3);
                }
            }

            /// <summary>A round column with a lid on either end.</summary>
            public void Column(int sides)
            {
                for (int i = 0; i < sides; i++)
                {
                    Vector3 a = Rim(i, sides), b = Rim(i + 1, sides);
                    int first = _vertices.Count;
                    Add(a, a, new Vector2(0f, 0f));
                    Add(b, b, new Vector2(1f, 0f));
                    Add(b + Vector3.down, b, new Vector2(1f, 1f));
                    Add(a + Vector3.down, a, new Vector2(0f, 1f));
                    Triangle(first, first + 1, first + 2);
                    Triangle(first, first + 2, first + 3);
                    Lid(Vector3.zero, a, b, Vector3.up);
                    Lid(Vector3.down, a, b, Vector3.down);
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_triangles, 0);
                mesh.UploadMeshData(true);
                return mesh;
            }

            private static Vector3 Rim(int i, int sides)
            {
                float turn = i % sides * Mathf.PI * 2f / sides;
                return new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            }

            private void Lid(Vector3 middle, Vector3 a, Vector3 b, Vector3 normal)
            {
                int first = _vertices.Count;
                Add(middle, normal, Vector2.zero);
                Add(middle + a, normal, new Vector2(a.x, a.z));
                Add(middle + b, normal, new Vector2(b.x, b.z));
                Triangle(first, first + 1, first + 2);
            }

            private void Quad(Vector3 corner, Vector3 u, Vector3 v, Vector3 normal)
            {
                int first = _vertices.Count;
                Add(corner, normal, Vector2.zero);
                Add(corner + u, normal, new Vector2(u.magnitude, 0f));
                Add(corner + u + v, normal, new Vector2(u.magnitude, v.magnitude));
                Add(corner + v, normal, new Vector2(0f, v.magnitude));
                Triangle(first, first + 1, first + 2);
                Triangle(first, first + 2, first + 3);
            }

            private void Add(Vector3 at, Vector3 normal, Vector2 uv)
            {
                _vertices.Add(at);
                _normals.Add(normal);
                _uvs.Add(uv);
            }

            /// <summary>Turns the triangle so that its front looks along its normal.</summary>
            private void Triangle(int a, int b, int c)
            {
                bool front = Vector3.Dot(Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]), _normals[a]) > 0f;
                _triangles.Add(a);
                _triangles.Add(front ? b : c);
                _triangles.Add(front ? c : b);
            }
        }
    }
}
