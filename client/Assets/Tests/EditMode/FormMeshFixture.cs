// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>What the tests of the building forms' sides share (#4808): the content with its block atlas, a small world of two
    /// chunks side by side along X, and rays that look for holes.</summary>
    public abstract class FormMeshFixture
    {
        private const float Eps = 1e-3f;

        private static GameContent s_content;
        private static BlockTextureAtlas s_atlas;

        protected static GameContent Content => s_content;

        protected static BlockTextureAtlas Atlas => s_atlas;

        [OneTimeSetUp]
        public void LoadContent()
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            s_content = ContentLoader.LoadFromDirectory(dataDir);
            LogAssert.ignoreFailingMessages = true; // the atlas destroys its working textures, which logs an error outside play mode
            s_atlas = new BlockTextureAtlas(s_content);
            LogAssert.ignoreFailingMessages = false;
        }

        [OneTimeTearDown]
        public void DropContent()
        {
            if (s_atlas != null)
            {
                Object.DestroyImmediate(s_atlas.NormalTexture);
                Object.DestroyImmediate(s_atlas.Texture);
            }

            s_atlas = null;
            s_content = null;
        }

        /// <summary>The one painted design the scenes know (#819).</summary>
        protected const int DesignId = 5;

        protected static int Form(BlockShape shape, int yaw = 0, int up = 0) => ShapeCode.Pack(shape, yaw, up);

        /// <summary>Two chunks side by side; everything else is not loaded and reads as air.</summary>
        protected sealed class Scene
        {
            private readonly ChunkData[] _chunks = { new ChunkData(new ChunkCoord(0, 0, 0)), new ChunkData(new ChunkCoord(1, 0, 0)) };

            /// <summary>Leaves the second chunk out, as while it is still on its way.</summary>
            public bool SecondMissing;

            public Scene Put(int x, int y, int z, string block, int form = 0, int dye = 0, int glow = 0)
            {
                var chunk = _chunks[x >> 4];
                chunk.Set(x & 15, y, z, Content.GetBlock(block).NumericId);
                chunk.SetShape(x & 15, y, z, form);
                if (dye != 0 || glow != 0)
                {
                    chunk.SetModifier(x & 15, y, z, dye, glow);
                }

                return this;
            }

            private ChunkData At(int x, int y, int z)
                => x < 0 || x > 31 || y < 0 || y > 15 || z < 0 || z > 15 || (SecondMissing && x > 15) ? null : _chunks[x >> 4];

            /// <summary><paramref name="terrainForms"/> = as a planet is streamed (the steps of the natural ground, inside a TierScope);
            /// <paramref name="paintTint"/> = as a ship is built.</summary>
            public ChunkMeshData Build(int chunk = 0, bool terrainForms = false, System.Func<BlockId, Color> paintTint = null)
                => ChunkMesher.BuildGeometry(_chunks[chunk], Content, (x, y, z) => At(x, y, z)?.Get(x & 15, y, z) ?? BlockId.Air, Atlas,
                    worldShape: (x, y, z) => At(x, y, z)?.GetShape(x & 15, y, z) ?? 0, paintTint: paintTint,
                    designUv: id => id == DesignId ? new Rect(0.25f, 0.5f, 0.125f, 0.125f) : (Rect?)null, terrainForms: terrainForms);
        }

        protected struct Triangle
        {
            public Vector3 A, B, C;

            public bool Lies(int axis, float plane)
                => Mathf.Abs(A[axis] - plane) < Eps && Mathf.Abs(B[axis] - plane) < Eps && Mathf.Abs(C[axis] - plane) < Eps;
        }

        protected static List<Triangle> Drawn(ChunkMeshData data, float shift = 0f) => Triangles(data.Verts, data.OpaqueTris, shift);

        protected static List<Triangle> Painted(ChunkMeshData data) => Triangles(data.Verts, data.PaintTris, 0f);

        protected static List<Triangle> Collider(ChunkMeshData data, float shift = 0f) => Triangles(data.ColliderVerts, data.ColliderTris, shift);

        private static List<Triangle> Triangles(List<Vector3> verts, List<int> tris, float shift)
        {
            var list = new List<Triangle>();
            var by = new Vector3(shift, 0f, 0f);
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                list.Add(new Triangle { A = verts[tris[i]] + by, B = verts[tris[i + 1]] + by, C = verts[tris[i + 2]] + by });
            }

            return list;
        }

        /// <summary>The area of the triangles in the plane that lie over one cell side (<paramref name="u"/>, <paramref name="v"/> = the
        /// cell in the other two axes, in their order).</summary>
        protected static float AreaInPlane(List<Triangle> mesh, int axis, float plane, int u, int v)
        {
            int first = axis == 0 ? 1 : 0, second = axis == 2 ? 1 : 2;
            float area = 0f;
            foreach (var t in mesh)
            {
                Vector3 middle = (t.A + t.B + t.C) / 3f;
                if (t.Lies(axis, plane) && Mathf.FloorToInt(middle[first]) == u && Mathf.FloorToInt(middle[second]) == v)
                {
                    area += Vector3.Cross(t.B - t.A, t.C - t.A).magnitude * 0.5f;
                }
            }

            return area;
        }

        /// <summary>1 = the ray first meets the front of a triangle, -1 = its back (it looks through a hole into a body), 0 = nothing.</summary>
        protected static int FirstSide(List<Triangle> mesh, Vector3 from, Vector3 way)
        {
            double best = double.MaxValue;
            int side = 0;
            foreach (var t in mesh)
            {
                if (!Meets(t, from, way, out double at, out int facing))
                {
                    continue;
                }

                // Two faces at the same place: one that looks at the eye closes it.
                if (at < best - 1e-5 || (at < best + 1e-5 && facing > side))
                {
                    best = System.Math.Min(best, at);
                    side = facing;
                }
            }

            return side;
        }

        private static bool Meets(Triangle t, Vector3 from, Vector3 way, out double at, out int facing)
        {
            at = 0;
            facing = 0;
            double ux = (double)t.B.x - t.A.x, uy = (double)t.B.y - t.A.y, uz = (double)t.B.z - t.A.z;
            double vx = (double)t.C.x - t.A.x, vy = (double)t.C.y - t.A.y, vz = (double)t.C.z - t.A.z;
            double px = (way.y * vz) - (way.z * vy), py = (way.z * vx) - (way.x * vz), pz = (way.x * vy) - (way.y * vx);
            double det = (ux * px) + (uy * py) + (uz * pz);
            if (System.Math.Abs(det) < 1e-12)
            {
                return false;
            }

            double sx = (double)from.x - t.A.x, sy = (double)from.y - t.A.y, sz = (double)from.z - t.A.z;
            double a = ((sx * px) + (sy * py) + (sz * pz)) / det;
            double qx = (sy * uz) - (sz * uy), qy = (sz * ux) - (sx * uz), qz = (sx * uy) - (sy * ux);
            double b = ((way.x * qx) + (way.y * qy) + (way.z * qz)) / det;
            at = ((vx * qx) + (vy * qy) + (vz * qz)) / det;
            facing = det > 0 ? 1 : -1;
            return a >= -1e-6 && b >= -1e-6 && a + b <= 1 + 1e-6;
        }

        private static readonly BlockShape[] Forms =
        {
            BlockShape.Slab, BlockShape.Panel, BlockShape.Ramp, BlockShape.LowRamp, BlockShape.CornerRamp, BlockShape.InnerCornerRamp, BlockShape.Stairs,
        };

        /// <summary>A heap of cubes and forms in every orientation, 6 × 6 × 6 cells from (x0, 5, 5).</summary>
        protected static Scene Heap(System.Random random, int x0, string metal = "iron_wall")
        {
            string[] blocks = { "stone", "wood_planks", "bricks", metal };
            var scene = new Scene();
            for (int x = x0; x < x0 + 6; x++)
            for (int y = 5; y < 11; y++)
            for (int z = 5; z < 11; z++)
            {
                int roll = random.Next(100);
                string block = blocks[random.Next(blocks.Length)];
                int form = Form(Forms[random.Next(Forms.Length)], random.Next(4), random.Next(6));
                if (roll < 70)
                {
                    scene.Put(x, y, z, block, roll < 30 ? 0 : form);
                }
                else if (roll < 74)
                {
                    scene.Put(x, y, z, "glass");
                }
            }

            return scene;
        }

        /// <summary>Natural stone in terraces, with slopes, slabs and panels on it and beside it, in the cells of a
        /// <see cref="Heap"/>.</summary>
        protected static Scene Ground(System.Random random, int x0)
        {
            var scene = new Scene();
            for (int x = 0; x < 6; x++)
            for (int z = 0; z < 6; z++)
            {
                int top = 1 + ((x / 2) + (z / 3) + random.Next(2));
                for (int y = 0; y < 6; y++)
                {
                    bool natural = y < top && random.Next(8) != 0;
                    if (natural || (y < top + 2 && random.Next(3) == 0))
                    {
                        int form = Form(Forms[random.Next(6)], random.Next(4), random.Next(6));
                        scene.Put(x0 + x, 5 + y, 5 + z, natural || random.Next(2) == 0 ? "stone" : "bricks", natural ? 0 : form);
                    }
                }
            }

            return scene;
        }

        /// <summary>How many of the rays at a heap (<see cref="Heap"/>) meet the back of a face first. Half of them aim close beside the
        /// seams between the cells, where a cut edge or a missing face would open a slit.</summary>
        protected static int RaysIntoABack(List<Triangle> mesh, System.Random random, int x0, int rays)
        {
            float Seam() => random.Next(0, 7) + (((random.Next(2) * 2) - 1) * (0.002f + (0.05f * (float)random.NextDouble())));
            float Any() => 6f * (float)random.NextDouble();
            int backs = 0;
            for (int i = 0; i < rays; i++)
            {
                var target = i % 2 == 0 ? new Vector3(Seam(), Seam(), Seam()) : new Vector3(Any(), Any(), Any());
                var way = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).normalized;
                backs += FirstSide(mesh, new Vector3(x0, 5f, 5f) + target - (20f * way), way) < 0 ? 1 : 0;
            }

            return backs;
        }
    }
}
