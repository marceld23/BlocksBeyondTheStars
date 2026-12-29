// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// #2881 — a torch-lit concrete plaza showed its light as a grid of block-sized tiles: every opaque face carried ONE
    /// coloured block-light value for all four corners, so two neighbouring floor faces disagreed along the edge they
    /// share. A torch-lit stone floor is meshed here and every vertex position of its top surface must carry a single
    /// block-light value, whichever face the vertex belongs to — and the light must still fall off across one face.
    /// </summary>
    public sealed class ChunkMesherCornerBlockLightEditModeTests
    {
        private const int FloorY = 4;

        private static GameContent LoadContentOrIgnore()
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            return ContentLoader.LoadFromDirectory(dataDir);
        }

        [Test]
        public void ATorchLitFloor_LightsAsOneSurface_NotBlockByBlock()
        {
            var content = LoadContentOrIgnore();
            var stone = content.GetBlock("stone");
            Assert.IsNotNull(stone, "Block 'stone' missing from content.");

            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            for (int x = 1; x < WorldConstants.ChunkSize - 1; x++)
            {
                for (int z = 1; z < WorldConstants.ChunkSize - 1; z++)
                {
                    chunk.Set(x, FloorY, z, stone.NumericId);
                }
            }

            BlockId World(int x, int y, int z) =>
                x >= 0 && y >= 0 && z >= 0 &&
                x < WorldConstants.ChunkSize && y < WorldConstants.ChunkSize && z < WorldConstants.ChunkSize
                    ? chunk.Get(x, y, z)
                    : BlockId.Air;

            var lights = new List<(Vector3i Pos, int Rgb)> { (new Vector3i(7, FloorY + 3, 6), 0xFFB060) }; // a warm torch

            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            var data = ChunkMesher.BuildGeometry(chunk, content, World, atlas, null, null, lights);
            try
            {
                // Every vertex of the floor's top surface away from its rim (the rim is bevelled; inside it every corner
                // sits on the block grid), grouped by position.
                var byCorner = new Dictionary<(int X, int Z), List<Vector3>>();
                var counted = new HashSet<int>();
                float brightest = 0f, widestOnOneFace = 0f;
                var tris = data.OpaqueTris;
                for (int t = 0; t + 2 < tris.Count; t += 3)
                {
                    if (!InnerTop(data, tris[t]) || !InnerTop(data, tris[t + 1]) || !InnerTop(data, tris[t + 2]))
                    {
                        continue;
                    }

                    float faceMin = float.MaxValue, faceMax = float.MinValue;
                    for (int k = 0; k < 3; k++)
                    {
                        int i = tris[t + k];
                        var light = data.BlockLight[i];
                        float level = Mathf.Max(light.x, Mathf.Max(light.y, light.z));
                        faceMin = Mathf.Min(faceMin, level);
                        faceMax = Mathf.Max(faceMax, level);
                        brightest = Mathf.Max(brightest, level);
                        if (!counted.Add(i))
                        {
                            continue; // the quad's two triangles share this vertex
                        }

                        var v = data.Verts[i];
                        var key = (Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.z));
                        if (!byCorner.TryGetValue(key, out var list))
                        {
                            byCorner[key] = list = new List<Vector3>();
                        }

                        list.Add(light);
                    }

                    widestOnOneFace = Mathf.Max(widestOnOneFace, faceMax - faceMin);
                }

                Assert.That(byCorner.Count, Is.GreaterThan(50), "the floor's top surface must be meshed");
                Assert.That(brightest, Is.GreaterThan(0.1f), "the torch must light the floor");
                Assert.That(widestOnOneFace, Is.GreaterThan(0.01f), "the light must fall off across a face, not step between faces");

                int shared = 0;
                foreach (var pair in byCorner)
                {
                    if (pair.Value.Count < 2)
                    {
                        continue;
                    }

                    shared++;
                    foreach (var light in pair.Value)
                    {
                        Assert.That((light - pair.Value[0]).magnitude, Is.LessThan(1e-4f),
                            $"corner {pair.Key}: neighbouring faces disagree on the block light ({pair.Value[0]} vs {light})");
                    }
                }

                Assert.That(shared, Is.GreaterThan(50), "inner corners are shared by up to four faces");
            }
            finally
            {
                data.Release();
                Object.DestroyImmediate(atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        /// <summary>
        /// Natural ground drawn as terrain forms had one light value per cell side, so on it a lamp's pool ended in squares.
        /// The same lit stone floor is meshed as plain cubes and as forms: every vertex of the formed floor, on its surface and
        /// down in its joints, must carry what the cubes' corner values give at its place — so it agrees with a cube beside it
        /// and with the next cell — and no light may come through the wall that stands on it. Only the older forms
        /// (<see cref="LookProbe.BevelOff"/>) break up flat ground; the terrain steps leave it whole and take their light through
        /// the same device-cell streams.
        /// </summary>
        [Test]
        public void ATorchLitFloorOfTerrainForms_TakesTheCornerLightOfPlainCubes()
        {
            const int WallX = 8;
            var content = LoadContentOrIgnore();
            var stone = content.GetBlock("stone");
            var wall = content.GetBlock("iron_wall");
            Assert.IsNotNull(stone, "Block 'stone' missing from content.");
            Assert.IsNotNull(wall, "Block 'iron_wall' missing from content.");

            // With the tier tests' salt this chunk lies in a rough region of flagstones: every cell of a flat stone floor is formed.
            var coord = new ChunkCoord(0, 0, 2);
            var origin = WorldConstants.ChunkOrigin(coord);
            var chunk = new ChunkData(coord);
            int n = WorldConstants.ChunkSize;
            for (int x = 0; x < n; x++)
            {
                for (int z = 0; z < n; z++)
                {
                    chunk.Set(x, FloorY - 1, z, stone.NumericId);
                    chunk.Set(x, FloorY, z, stone.NumericId);
                    for (int y = FloorY + 1; x == WallX && y < n; y++)
                    {
                        chunk.Set(x, y, z, wall.NumericId);
                    }
                }
            }

            BlockId World(int x, int y, int z)
            {
                int lx = x - origin.X, ly = y - origin.Y, lz = z - origin.Z;
                return lx >= 0 && ly >= 0 && lz >= 0 && lx < n && ly < n && lz < n ? chunk.Get(lx, ly, lz) : BlockId.Air;
            }

            // Nine steps to the wall's ends and top: the torch's light is spent before it gets round them.
            var lights = new List<(Vector3i Pos, int Rgb)> { (new Vector3i(origin.X + 5, origin.Y + FloorY + 3, origin.Z + 8), 0xFFB060) };

            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            ChunkMeshData cubes = null, formed = null;
            bool bevelOff = LookProbe.BevelOff;
            try
            {
                LookProbe.BevelOff = true;
                using (new ChunkMesherTierGoldenEditModeTests.TierScope(QualityPreset.Medium, true))
                {
                    cubes = ChunkMesher.BuildGeometry(chunk, content, World, atlas, null, null, lights);
                    formed = ChunkMesher.BuildGeometry(chunk, content, World, atlas, null, null, lights, terrainForms: true);
                }

                var corners = new Dictionary<(int X, int Z), Vector3>();
                for (int i = 0; i < cubes.Verts.Count; i++)
                {
                    if (InnerTop(cubes, i))
                    {
                        corners[(Mathf.RoundToInt(cubes.Verts[i].x), Mathf.RoundToInt(cubes.Verts[i].z))] = cubes.BlockLight[i];
                    }
                }

                int litInsideACell = 0;
                for (int i = 0; i < formed.Verts.Count; i++)
                {
                    var v = formed.Verts[i];
                    if (formed.Normals[i].y < 0.99f || v.y < FloorY + 0.8f || v.y > FloorY + 1.01f
                        || v.x < 2f || v.x > n - 2f || v.z < 2f || v.z > n - 2f)
                    {
                        continue; // not the floor inside its rim
                    }

                    var light = formed.BlockLight[i];
                    var expected = Between(corners, v.x, v.z);
                    Assert.That((light - expected).magnitude, Is.LessThan(1e-4f), $"formed floor at {v}: {light}, the plain cubes give {expected}");
                    if (v.x > WallX + 0.5f)
                    {
                        Assert.That(light.magnitude, Is.LessThan(1e-6f), $"light behind the wall at {v}: {light}");
                    }

                    bool onGrid = Mathf.Abs(v.x - Mathf.Round(v.x)) < 1e-4f && Mathf.Abs(v.z - Mathf.Round(v.z)) < 1e-4f;
                    litInsideACell += !onGrid && light.magnitude > 0.05f ? 1 : 0;
                }

                Assert.That(litInsideACell, Is.GreaterThan(50), "the lit floor must be drawn as terrain forms, with vertices inside its cells");
            }
            finally
            {
                LookProbe.BevelOff = bevelOff;
                cubes?.Release();
                formed?.Release();
                Object.DestroyImmediate(atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        /// <summary>
        /// The light agreed along the edges of two blocks, but the direction it comes from was one per face, and the shader makes
        /// its brightness from both: the light of a window stood on the wall as squares. On Medium and High the direction agrees
        /// at the corners as well. The light itself stays what it was, and on Low a face keeps its one direction.
        /// </summary>
        [Test]
        public void TheLampsDirection_RunsOnFromBlockToBlock_AndTheLightStaysAsItWas()
        {
            var content = LoadContentOrIgnore();
            var chunk = Floor(content, 0);
            var lights = new List<(Vector3i Pos, int Rgb)> { (new Vector3i(7, FloorY + 3, 6), 0xFFB060) };
            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            ChunkMeshData smooth = null, plain = null, low = null;
            bool off = GameLook.BrightGlowsOff;
            try
            {
                using (new ChunkMesherTierGoldenEditModeTests.TierScope(QualityPreset.Medium, true))
                {
                    GameLook.BrightGlowsOff = false;
                    smooth = Build(chunk, content, atlas, lights);
                    GameLook.BrightGlowsOff = true;
                    plain = Build(chunk, content, atlas, lights);
                }

                GameLook.BrightGlowsOff = false;
                using (new ChunkMesherTierGoldenEditModeTests.TierScope(QualityPreset.Low, true))
                {
                    low = Build(chunk, content, atlas, lights);
                }

                CollectionAssert.AreEqual(plain.Verts, smooth.Verts, "no vertex more, none moved");
                CollectionAssert.AreEqual(plain.BlockLight, smooth.BlockLight, "the light itself is not touched");
                Assert.That(WidestGap(smooth), Is.LessThan(1e-4f), "neighbouring faces must agree on the direction at a shared corner");
                Assert.That(WidestGap(plain), Is.GreaterThan(0.1f), "with one direction per face they do not");
                Assert.That(WidestGap(low), Is.GreaterThan(0.1f), "Low keeps the one direction per face");
            }
            finally
            {
                GameLook.BrightGlowsOff = off;
                smooth?.Release();
                plain?.Release();
                low?.Release();
                Object.DestroyImmediate(atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        /// <summary>
        /// A slab read one cell for all its vertices, so an awning under a lit window changed its colour from block to block. On
        /// Medium and High every vertex takes the light between the corners a plain cube has at that place; a slab with a block on
        /// top takes the lamp's light on the side that looks at it, and stays darker behind.
        /// </summary>
        [Test]
        public void ALitFloorOfSlabs_TakesTheCornerLightOfPlainCubes()
        {
            var content = LoadContentOrIgnore();
            int slab = ShapeCode.Pack(BlockShape.Slab, 0);
            var lights = new List<(Vector3i Pos, int Rgb)> { (new Vector3i(7, FloorY + 3, 6), 0xFFB060) };
            var covered = new ChunkData(new ChunkCoord(0, 0, 0));
            covered.Set(8, FloorY, 8, content.GetBlock("stone").NumericId);
            covered.SetShape(8, FloorY, 8, slab);
            covered.Set(8, FloorY + 1, 8, content.GetBlock("stone").NumericId);
            var beside = new List<(Vector3i Pos, int Rgb)> { (new Vector3i(10, FloorY + 1, 8), 0xFFB060) };

            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            ChunkMeshData cubes = null, slabs = null, under = null;
            bool off = GameLook.BrightGlowsOff;
            try
            {
                GameLook.BrightGlowsOff = false;
                using (new ChunkMesherTierGoldenEditModeTests.TierScope(QualityPreset.Medium, true))
                {
                    cubes = Build(Floor(content, 0), content, atlas, lights);
                    slabs = Build(Floor(content, slab), content, atlas, lights);
                    under = Build(covered, content, atlas, beside);
                }

                var corners = new Dictionary<(int X, int Z), Vector3>();
                for (int i = 0; i < cubes.Verts.Count; i++)
                {
                    if (InnerTop(cubes, i))
                    {
                        corners[(Mathf.RoundToInt(cubes.Verts[i].x), Mathf.RoundToInt(cubes.Verts[i].z))] = cubes.BlockLight[i];
                    }
                }

                int lit = 0;
                for (int i = 0; i < slabs.Verts.Count; i++)
                {
                    var v = slabs.Verts[i];
                    if (v.x < 2f || v.x > WorldConstants.ChunkSize - 2f || v.z < 2f || v.z > WorldConstants.ChunkSize - 2f)
                    {
                        continue; // the rim
                    }

                    var expected = Between(corners, v.x, v.z);
                    Assert.That((slabs.BlockLight[i] - expected).magnitude, Is.LessThan(1e-3f),
                        $"slab floor at {v}: {slabs.BlockLight[i]}, the plain cubes give {expected}");
                    lit += expected.magnitude > 0.05f ? 1 : 0;
                }

                Assert.That(lit, Is.GreaterThan(50), "the lamp must light the slab floor");

                int below = 0;
                float toward = 0f, away = 0f;
                for (int i = 0; i < under.Verts.Count; i++)
                {
                    if (under.Verts[i].y < FloorY + 0.9f)
                    {
                        below++;
                        float light = under.BlockLight[i].magnitude, side = under.Normals[i].x;
                        toward = side > 0.9f ? Mathf.Max(toward, light) : toward;
                        away = side < -0.9f ? Mathf.Max(away, light) : away;
                    }
                }

                Assert.That(below, Is.GreaterThan(0), "the covered slab must be meshed");
                Assert.That(toward, Is.GreaterThan(0.05f), "the lamp beside the covered slab must light the side that looks at it (#4808)");
                Assert.That(away, Is.LessThan(toward), "the block on the slab keeps the far side darker");
            }
            finally
            {
                GameLook.BrightGlowsOff = off;
                cubes?.Release();
                slabs?.Release();
                under?.Release();
                Object.DestroyImmediate(atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        /// <summary>A stone floor one block thick, with <paramref name="shape"/> on every cell (0 = plain cubes).</summary>
        private static ChunkData Floor(GameContent content, int shape)
        {
            var stone = content.GetBlock("stone");
            Assert.IsNotNull(stone, "Block 'stone' missing from content.");
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            for (int x = 1; x < WorldConstants.ChunkSize - 1; x++)
            {
                for (int z = 1; z < WorldConstants.ChunkSize - 1; z++)
                {
                    chunk.Set(x, FloorY, z, stone.NumericId);
                    if (shape != 0)
                    {
                        chunk.SetShape(x, FloorY, z, shape);
                    }
                }
            }

            return chunk;
        }

        /// <summary>Meshes one chunk that stands alone in the air.</summary>
        private static ChunkMeshData Build(ChunkData chunk, GameContent content, BlockTextureAtlas atlas, List<(Vector3i Pos, int Rgb)> lights)
        {
            bool Inside(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0
                && x < WorldConstants.ChunkSize && y < WorldConstants.ChunkSize && z < WorldConstants.ChunkSize;
            return ChunkMesher.BuildGeometry(chunk, content, (x, y, z) => Inside(x, y, z) ? chunk.Get(x, y, z) : BlockId.Air, atlas, null, null,
                lights, (x, y, z) => Inside(x, y, z) ? chunk.GetShape(x, y, z) : 0);
        }

        /// <summary>The widest difference between the light directions that the faces meeting at one corner of the lit floor carry.</summary>
        private static float WidestGap(ChunkMeshData data)
        {
            var first = new Dictionary<(int X, int Z), Vector3>();
            float widest = 0f;
            for (int i = 0; i < data.Verts.Count; i++)
            {
                if (!InnerTop(data, i) || data.BlockLight[i].magnitude < 0.05f)
                {
                    continue; // not the floor inside its rim, or no light there to come from anywhere
                }

                var key = (Mathf.RoundToInt(data.Verts[i].x), Mathf.RoundToInt(data.Verts[i].z));
                if (first.TryGetValue(key, out var dir))
                {
                    widest = Mathf.Max(widest, (data.BlockLightDir[i] - dir).magnitude);
                }
                else
                {
                    first[key] = data.BlockLightDir[i];
                }
            }

            Assert.That(first.Count, Is.GreaterThan(20), "the lamp must light the floor");
            return widest;
        }

        /// <summary>The value between the four corners of the floor cell around (x, z).</summary>
        private static Vector3 Between(Dictionary<(int X, int Z), Vector3> corners, float x, float z)
        {
            int x0 = Mathf.Min(Mathf.FloorToInt(x), WorldConstants.ChunkSize - 3);
            int z0 = Mathf.Min(Mathf.FloorToInt(z), WorldConstants.ChunkSize - 3);
            var near = Vector3.Lerp(corners[(x0, z0)], corners[(x0 + 1, z0)], x - x0);
            var far = Vector3.Lerp(corners[(x0, z0 + 1)], corners[(x0 + 1, z0 + 1)], x - x0);
            return Vector3.Lerp(near, far, z - z0);
        }

        /// <summary>A vertex of the floor's upward top surface, inside its rim and on the block grid.</summary>
        private static bool InnerTop(ChunkMeshData data, int i)
        {
            var v = data.Verts[i];
            return Mathf.Abs(v.y - (FloorY + 1)) < 1e-4f && data.Normals[i].y > 0.99f
                   && v.x >= 2f && v.x <= WorldConstants.ChunkSize - 2f && v.z >= 2f && v.z <= WorldConstants.ChunkSize - 2f
                   && Mathf.Abs(v.x - Mathf.Round(v.x)) < 1e-4f && Mathf.Abs(v.z - Mathf.Round(v.z)) < 1e-4f;
        }
    }
}
