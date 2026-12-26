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
    /// <summary>
    /// #4707 / #4708: the water the mesher draws around what stands in it. A dense bed of water plants, a stair, a fence or a lamp
    /// in a pond must not leave a box in the water: one closed surface over the whole pond, and no water wall between two cells
    /// that are both under water. What stands dry keeps the closing face of the water beside it.
    /// </summary>
    public sealed class ChunkMesherWetCellEditModeTests
    {
        private const int Y = 8;      // the pond's surface level
        private const int Lo = 3;     // the pond runs from Lo to Hi in x and z, a stone bank around it
        private const int Hi = 12;
        private const int Cells = (Hi - Lo + 1) * (Hi - Lo + 1);
        private const float Eps = 1e-4f;

        private sealed class Scene
        {
            public readonly ChunkData Chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            private readonly GameContent _content;

            /// <summary>A pond <paramref name="depth"/> cells deep in a block of stone.</summary>
            public Scene(GameContent content, int depth = 1)
            {
                _content = content;
                for (int x = Lo - 1; x <= Hi + 1; x++)
                {
                    for (int z = Lo - 1; z <= Hi + 1; z++)
                    {
                        bool bank = x < Lo || x > Hi || z < Lo || z > Hi;
                        for (int y = Y - depth; y <= Y; y++)
                        {
                            Set(x, y, z, bank || y == Y - depth ? "stone" : "water");
                        }
                    }
                }
            }

            public Scene Set(int x, int y, int z, string key, BlockShape shape = 0)
            {
                var def = key == "air" ? null : _content.GetBlock(key);
                Assert.That(key == "air" || def != null, Is.True, $"Block '{key}' missing from content.");
                Chunk.Set(x, y, z, def?.NumericId ?? BlockId.Air);
                Chunk.SetShape(x, y, z, shape == 0 ? 0 : ShapeCode.Pack(shape, 0));
                return this;
            }

            private static bool Inside(int x, int y, int z)
                => x >= 0 && y >= 0 && z >= 0 && x < WorldConstants.ChunkSize && y < WorldConstants.ChunkSize && z < WorldConstants.ChunkSize;

            public BlockId Block(int x, int y, int z) => Inside(x, y, z) ? Chunk.Get(x, y, z) : BlockId.Air;

            public int Shape(int x, int y, int z) => Inside(x, y, z) ? Chunk.GetShape(x, y, z) : 0;
        }

        /// <summary>The water faces of a meshed scene, sorted by where they look.</summary>
        private sealed class WaterFaces
        {
            public readonly List<Vector3[]> Top = new List<Vector3[]>();
            public readonly List<Vector3[]> Bottom = new List<Vector3[]>();
            public readonly List<Vector3[]> Side = new List<Vector3[]>();

            public WaterFaces(GameContent content, BlockTextureAtlas atlas, Scene scene)
            {
                var data = ChunkMesher.BuildGeometry(scene.Chunk, content, scene.Block, atlas, worldShape: scene.Shape);
                try
                {
                    for (int t = 0; t < data.TransparentTris.Count; t += 6) // two triangles per face, its corners in a row
                    {
                        int first = data.TransparentTris[t];
                        var q = new[] { data.Verts[first], data.Verts[first + 1], data.Verts[first + 2], data.Verts[first + 3] };
                        var n = Vector3.Cross(q[1] - q[0], q[2] - q[0]).normalized;
                        (Mathf.Abs(n.y) < 0.5f ? Side : n.y > 0f ? Top : Bottom).Add(q);
                    }
                }
                finally
                {
                    data.Release();
                }
            }

            /// <summary>One quad per pond cell, all at the pond's height, and nothing else.</summary>
            public void AssertOneClosedSurface(string what)
            {
                Assert.That(Side.Count, Is.Zero, $"{what}: no vertical water face inside the pond");
                Assert.That(Bottom.Count, Is.Zero, $"{what}: no water floor");
                var seen = new HashSet<(int, int)>();
                foreach (var q in Top)
                {
                    foreach (var v in q)
                    {
                        Assert.That(v.y, Is.EqualTo(Y + 1f - ChunkMesher.WaterSurfaceInset).Within(Eps), $"{what}: the surface is one plane");
                    }

                    seen.Add((Mathf.FloorToInt((q[0].x + q[2].x) * 0.5f), Mathf.FloorToInt((q[0].z + q[2].z) * 0.5f)));
                }

                Assert.That(Top.Count, Is.EqualTo(Cells), $"{what}: one surface quad per cell of the pond");
                Assert.That(seen.Count, Is.EqualTo(Cells), $"{what}: every cell of the pond is covered");
            }
        }

        private static void WithAtlas(System.Action<GameContent, BlockTextureAtlas> body)
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            var content = ContentLoader.LoadFromDirectory(dataDir);
            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            try
            {
                body(content, atlas);
            }
            finally
            {
                Object.DestroyImmediate(atlas.NormalTexture);
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [TestCase("flora_coral")]
        [TestCase("flora_fingercoral")]
        [TestCase("flora_seagrass")]
        [TestCase("flora_lily")]
        [TestCase("flora_kelp")]
        public void ADenseBed_LiesUnderOneClosedSurface(string plant)
        {
            WithAtlas((content, atlas) =>
            {
                new WaterFaces(content, atlas, new Scene(content)).AssertOneClosedSurface("the empty pond");
                var scene = new Scene(content);
                for (int x = 6; x <= 8; x++)
                {
                    for (int z = 6; z <= 8; z++)
                    {
                        scene.Set(x, Y, z, plant);
                    }
                }

                new WaterFaces(content, atlas, scene).AssertOneClosedSurface($"3 x 3 {plant}");
            });
        }

        [TestCase("stone", BlockShape.Stairs)]
        [TestCase("stone", BlockShape.Slab)]
        [TestCase("stone", BlockShape.Fence)]
        [TestCase("ladder", BlockShape.Panel)]
        [TestCase("table_lamp", (BlockShape)0)]
        public void AFormInThePond_StandsInItsWater(string key, BlockShape shape)
        {
            WithAtlas((content, atlas) =>
            {
                new WaterFaces(content, atlas, new Scene(content).Set(7, Y, 7, key, shape)).AssertOneClosedSurface($"{key} {shape} at the surface");
                new WaterFaces(content, atlas, new Scene(content, depth: 3).Set(7, Y - 1, 7, key, shape)).AssertOneClosedSurface($"{key} {shape} under water");
            });
        }

        [Test]
        public void AFenceStandingOutOfThePond_HasNoRaisedLidAroundItsFoot()
        {
            WithAtlas((content, atlas) =>
            {
                var scene = new Scene(content).Set(7, Y, 7, "stone", BlockShape.Fence).Set(7, Y + 1, 7, "stone", BlockShape.Fence);
                new WaterFaces(content, atlas, scene).AssertOneClosedSurface("a fence out of the pond");
            });
        }

        /// <summary>A jetty: slabs one cell above the pond. The surface under it is the pond's own, plain water and the cells of
        /// posts and plants alike, so no step stands open around them.</summary>
        [TestCase("water", (BlockShape)0)]
        [TestCase("stone", BlockShape.Fence)]
        [TestCase("flora_coral", (BlockShape)0)]
        [TestCase("flora_kelp", (BlockShape)0)]
        [TestCase("flora_lily", (BlockShape)0)]
        public void UnderAJetty_TheSurfaceStaysOnePlane(string key, BlockShape shape)
        {
            WithAtlas((content, atlas) =>
            {
                var scene = new Scene(content).Set(7, Y, 7, key, shape);
                for (int x = 5; x <= 9; x++)
                {
                    for (int z = 5; z <= 9; z++)
                    {
                        scene.Set(x, Y + 1, z, "stone", BlockShape.Slab);
                    }
                }

                new WaterFaces(content, atlas, scene).AssertOneClosedSurface($"{key} {shape} under a jetty");
            });
        }

        [Test]
        public void AStairInTheBank_StaysDry_AndTheWaterBesideItKeepsItsWall()
        {
            WithAtlas((content, atlas) =>
            {
                var faces = new WaterFaces(content, atlas, new Scene(content).Set(Hi + 1, Y, 7, "stone", BlockShape.Stairs));
                Assert.That(faces.Side.Count, Is.EqualTo(1), "the one water cell beside the stair closes toward it");
                Assert.That(faces.Side[0][0].x, Is.EqualTo(Hi + 1f).Within(Eps));
                Assert.That(faces.Top.Count, Is.EqualTo(Cells), "no water in the stair's cell");
            });
        }

        /// <summary>The water in a stair's cell that looks into the open stands back a hair from the cell's side: the stair's own
        /// outer face lies exactly there, and two faces in one plane flicker.</summary>
        [Test]
        public void TheWaterOfAForm_NeverLiesInThePlaneOfTheForm()
        {
            WithAtlas((content, atlas) =>
            {
                var scene = new Scene(content).Set(Hi, Y, 7, "stone", BlockShape.Stairs).Set(Hi + 1, Y, 7, "air");
                var faces = new WaterFaces(content, atlas, scene);
                Assert.That(faces.Side.Count, Is.EqualTo(1));
                foreach (var v in faces.Side[0])
                {
                    Assert.That(v.x, Is.LessThan(Hi + 1f - 0.001f));
                    Assert.That(v.x, Is.GreaterThan(Hi + 1f - 0.01f));
                }
            });
        }
    }
}
