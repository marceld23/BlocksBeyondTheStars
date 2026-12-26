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
    /// Every face carried one skylight value, that of the cell it looks into. Under a palm open and covered columns alternate, and
    /// the ground stood there in light and dark squares. On Medium and High a corner takes the mean of the open cells that meet
    /// there. A stone floor under loose blocks high above it is meshed here.
    /// </summary>
    public sealed class ChunkMesherCornerSkylightEditModeTests
    {
        private const int FloorY = 4, WallX = 8;

        /// <summary>The chunk lies where every cell of a flat stone floor takes one of the older terrain forms.</summary>
        private static readonly ChunkCoord Coord = new ChunkCoord(0, 0, 2);

        [Test]
        public void ADappledFloor_LightsAsOneSurface_OnMediumAndHigh_AndStaysAsItWasOnLow()
        {
            Mesh(false, QualityPreset.Medium, (floor, plain) =>
            {
                CollectionAssert.AreEqual(plain.Verts, floor.Verts, "no vertex more, none moved");
                Assert.That(WidestGap(floor), Is.LessThan(1e-4f), "neighbouring faces must agree on the skylight at a shared corner");
                Assert.That(WidestGap(plain), Is.GreaterThan(0.3f), "with one value per face they do not");
            });
            Mesh(false, QualityPreset.Low, (floor, plain) =>
            {
                Assert.That(WidestGap(floor), Is.GreaterThan(0.3f), "Low keeps one value per face");
                CollectionAssert.AreEqual(plain.SkyUv, floor.SkyUv, "Low keeps its skylight");
            });
        }

        [Test]
        public void ADappledFloorOfTerrainForms_TakesTheSkylightOfPlainCubes()
        {
            Mesh(true, QualityPreset.Medium, (formed, cubes) =>
            {
                var corners = new Dictionary<(int X, int Z), float>();
                for (int i = 0; i < cubes.Verts.Count; i++)
                {
                    if (OnFloor(cubes, i) && OnGrid(cubes.Verts[i]))
                    {
                        corners[Key(cubes.Verts[i])] = cubes.SkyUv[i].x;
                    }
                }

                int inside = 0;
                for (int i = 0; i < formed.Verts.Count; i++)
                {
                    var v = formed.Verts[i];
                    if (!OnFloor(formed, i) || Mathf.Abs(v.x - WallX - 0.5f) < 1.6f)
                    {
                        continue; // not the floor inside its rim, or at the wall, where the two sides of a corner differ
                    }

                    int x0 = Mathf.Min(Mathf.FloorToInt(v.x), WorldConstants.ChunkSize - 3);
                    int z0 = Mathf.Min(Mathf.FloorToInt(v.z), WorldConstants.ChunkSize - 3);
                    float near = Mathf.Lerp(corners[(x0, z0)], corners[(x0 + 1, z0)], v.x - x0);
                    float far = Mathf.Lerp(corners[(x0, z0 + 1)], corners[(x0 + 1, z0 + 1)], v.x - x0);
                    Assert.That(formed.SkyUv[i].x, Is.EqualTo(Mathf.Lerp(near, far, v.z - z0)).Within(1e-4f), $"formed floor at {v}");
                    inside += OnGrid(v) ? 0 : 1;
                }

                Assert.That(inside, Is.GreaterThan(50), "the floor must be drawn as terrain forms, with vertices inside its cells");
            });
        }

        /// <summary>The strip along a block's edge kept one value per block, so an edge under a loose crown was a line of light and dark
        /// dashes between faces that run smoothly.</summary>
        [Test]
        public void TheStripsOfAnEdge_TakeTheSkylightOfTheFacesBesideThem()
        {
            Mesh(false, QualityPreset.Medium, (floor, _) =>
            {
                var faces = new Dictionary<(int X, int Z), float>();
                Assert.That(AlongTheWallsEdges(floor, false, (key, sky) =>
                    faces[key] = Mathf.Max(sky, faces.TryGetValue(key, out float other) ? other : 0f)), Is.GreaterThan(20), "the wall's faces");
                Assert.That(AlongTheWallsEdges(floor, true, (key, sky) =>
                    Assert.That(sky, Is.EqualTo(faces[key]).Within(1e-4f), $"strip at {key}")), Is.GreaterThan(20), "the wall's strips");
                Assert.That(faces.Values, Has.Some.LessThan(0.95f), "the blocks above must shade the edge");
            });
        }

        /// <summary>Every vertex at the two upper edges of the wall, away from the chunk's border: those of its slanted strips or those
        /// of the faces the strips lie between.</summary>
        private static int AlongTheWallsEdges(ChunkMeshData data, bool strips, System.Action<(int X, int Z), float> each)
        {
            int found = 0;
            for (int i = 0; i < data.Verts.Count; i++)
            {
                Vector3 v = data.Verts[i], n = data.Normals[i];
                bool slanted = n.y > 0.5f && Mathf.Abs(n.x) > 0.5f, straight = n.y > 0.99f || Mathf.Abs(n.x) > 0.99f;
                if (v.y > FloorY + 1.8f && v.y < FloorY + 2.01f && v.x > WallX - 0.1f && v.x < WallX + 1.1f && v.z > 1.5f
                    && v.z < WorldConstants.ChunkSize - 1.5f && (strips ? slanted : straight))
                {
                    each(Key(v), data.SkyUv[i].x);
                    found++;
                }
            }

            return found;
        }

        /// <summary>Meshes the floor under loose blocks twice. <paramref name="forms"/>: once as terrain forms and once as cubes, both
        /// with the soft light; else twice as cubes, with the soft light and without it.</summary>
        private static void Mesh(bool forms, QualityPreset preset, System.Action<ChunkMeshData, ChunkMeshData> check)
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            var content = ContentLoader.LoadFromDirectory(dataDir);
            var chunk = DappledFloor(content);
            var origin = WorldConstants.ChunkOrigin(Coord);
            int n = WorldConstants.ChunkSize;
            BlockId World(int x, int y, int z)
            {
                int lx = x - origin.X, ly = y - origin.Y, lz = z - origin.Z;
                return lx >= 0 && ly >= 0 && lz >= 0 && lx < n && ly < n && lz < n ? chunk.Get(lx, ly, lz) : BlockId.Air;
            }

            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            ChunkMeshData first = null, second = null;
            bool off = GameLook.BrightGlowsOff, bevelOff = LookProbe.BevelOff;
            try
            {
                LookProbe.BevelOff = forms; // only the older forms break up flat ground
                using (new ChunkMesherTierGoldenEditModeTests.TierScope(preset, true))
                {
                    GameLook.BrightGlowsOff = false;
                    first = ChunkMesher.BuildGeometry(chunk, content, World, atlas, null, null, null, terrainForms: forms);
                    GameLook.BrightGlowsOff = !forms;
                    second = ChunkMesher.BuildGeometry(chunk, content, World, atlas, null, null, null);
                }

                check(first, second);
            }
            finally
            {
                GameLook.BrightGlowsOff = off;
                LookProbe.BevelOff = bevelOff;
                first?.Release();
                second?.Release();
                Object.DestroyImmediate(atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        /// <summary>A stone floor with a wall across it, and single blocks high above it over every second column.</summary>
        private static ChunkData DappledFloor(GameContent content)
        {
            var stone = content.GetBlock("stone");
            var wall = content.GetBlock("iron_wall");
            Assert.IsNotNull(stone, "Block 'stone' missing from content.");
            Assert.IsNotNull(wall, "Block 'iron_wall' missing from content.");
            var chunk = new ChunkData(Coord);
            for (int x = 0; x < WorldConstants.ChunkSize; x++)
            {
                for (int z = 0; z < WorldConstants.ChunkSize; z++)
                {
                    chunk.Set(x, FloorY - 1, z, stone.NumericId);
                    chunk.Set(x, FloorY, z, stone.NumericId);
                    if ((x + z) % 2 == 0)
                    {
                        chunk.Set(x, FloorY + 5, z, stone.NumericId);
                    }

                    if (x == WallX)
                    {
                        chunk.Set(x, FloorY + 1, z, wall.NumericId);
                    }
                }
            }

            return chunk;
        }

        /// <summary>The widest difference between the skylight values of the faces that meet at one corner of the floor, on one side of
        /// the wall.</summary>
        private static float WidestGap(ChunkMeshData data)
        {
            var first = new Dictionary<(int X, int Z), float>();
            float widest = 0f;
            for (int i = 0; i < data.Verts.Count; i++)
            {
                if (!OnFloor(data, i) || !OnGrid(data.Verts[i]) || data.Verts[i].x > WallX - 0.5f)
                {
                    continue;
                }

                if (first.TryGetValue(Key(data.Verts[i]), out float sky))
                {
                    widest = Mathf.Max(widest, Mathf.Abs(data.SkyUv[i].x - sky));
                }
                else
                {
                    first[Key(data.Verts[i])] = data.SkyUv[i].x;
                }
            }

            Assert.That(first.Count, Is.GreaterThan(20), "the floor must be meshed");
            return widest;
        }

        private static (int X, int Z) Key(Vector3 v) => (Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.z));

        private static bool OnGrid(Vector3 v)
            => Mathf.Abs(v.x - Mathf.Round(v.x)) < 1e-4f && Mathf.Abs(v.z - Mathf.Round(v.z)) < 1e-4f;

        /// <summary>A vertex of an upward face of the floor (down in the joints of its forms too), inside its rim.</summary>
        private static bool OnFloor(ChunkMeshData data, int i)
        {
            var v = data.Verts[i];
            return data.Normals[i].y > 0.99f && v.y > FloorY + 0.8f && v.y < FloorY + 1.01f
                && v.x >= 2f && v.x <= WorldConstants.ChunkSize - 2f && v.z >= 2f && v.z <= WorldConstants.ChunkSize - 2f;
        }
    }
}
