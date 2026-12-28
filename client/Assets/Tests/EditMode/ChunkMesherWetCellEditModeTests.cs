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
    /// #4728: water that is open at the side is closed over its whole depth. Only its top layer carries the bright edge, the layers
    /// below are calm, and only what runs down free is marked as falling.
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

            /// <summary>The sides once more: the cell the water stands in, where the face looks, and its mark (TEXCOORD2.x).</summary>
            public readonly List<(Vector3Int Cell, Vector3Int Out, float Mark)> Marked = new List<(Vector3Int, Vector3Int, float)>();

            /// <summary>The calm sides once more, as they are drawn last.</summary>
            public readonly List<Vector3[]> Again = new List<Vector3[]>();

            /// <summary>The marks in the order the faces are drawn; NaN = no side.</summary>
            public readonly List<float> DrawOrder = new List<float>();

            public WaterFaces(GameContent content, BlockTextureAtlas atlas, Scene scene, System.Func<int, int, int, bool> loaded = null)
            {
                var data = ChunkMesher.BuildGeometry(scene.Chunk, content, scene.Block, atlas, worldShape: scene.Shape, worldLoaded: loaded);
                try
                {
                    for (int t = 0; t < data.TransparentTris.Count; t += 6) // two triangles per face, its corners in a row
                    {
                        int first = data.TransparentTris[t];
                        var q = new[] { data.Verts[first], data.Verts[first + 1], data.Verts[first + 2], data.Verts[first + 3] };
                        var n = Vector3.Cross(q[1] - q[0], q[2] - q[0]).normalized;
                        bool side = Mathf.Abs(n.y) < 0.5f;
                        if (side && data.LeafUv[first].x == ChunkMesher.LowerSideMarkUp)
                        {
                            DrawOrder.Add(data.LeafUv[first].x); // a calm side once more, for a view that goes up
                            Again.Add(q);
                            continue;
                        }

                        (side ? Side : n.y > 0f ? Top : Bottom).Add(q);
                        DrawOrder.Add(side ? data.LeafUv[first].x : float.NaN);
                        if (side)
                        {
                            Marked.Add((Vector3Int.FloorToInt(((q[0] + q[1] + q[2] + q[3]) * 0.25f) - (n * 0.5f)), Vector3Int.RoundToInt(n), data.LeafUv[first].x));
                        }
                    }
                }
                finally
                {
                    data.Release();
                }
            }

            /// <summary>The mark of the one side the water of a cell shows in a direction; null when it shows none.</summary>
            public float? Mark(int x, int y, int z, int ox, int oz)
            {
                float? found = null;
                foreach (var (cell, dir, mark) in Marked)
                {
                    if (cell == new Vector3Int(x, y, z) && dir == new Vector3Int(ox, 0, oz))
                    {
                        Assert.That(found, Is.Null, $"two water faces in one place at ({x}, {y}, {z})");
                        found = mark;
                    }
                }

                return found;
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

        private const float Edge = 0f;                              // the side of the top layer, with its bright edge
        private const float Calm = ChunkMesher.LowerSideMark;       // a layer below it
        private const float Falls = ChunkMesher.FallingWaterMode;   // running down

        /// <summary>Digs the bank at x = Hi + 1 away over a depth, from z = 5 to z = 9.</summary>
        private static Scene DugBank(Scene scene, int depth)
        {
            for (int y = Y - depth + 1; y <= Y; y++)
            {
                for (int z = 5; z <= 9; z++)
                {
                    scene.Set(Hi + 1, y, z, "air");
                }
            }

            return scene;
        }

        /// <summary>The issue's picture: a lake three deep, open at the side, plants in its middle layer or on top.</summary>
        [TestCase("water", Y - 1)]
        [TestCase("flora_seagrass", Y - 1)]
        [TestCase("flora_kelp", Y - 1)]
        [TestCase("flora_seagrass", Y - 2)]
        [TestCase("flora_lily", Y)]
        public void TheOpenSideOfALake_IsClosedOverItsWholeDepth(string plant, int level)
        {
            WithAtlas((content, atlas) =>
            {
                var scene = DugBank(new Scene(content, depth: 3), 3);
                for (int z = 5; z <= 9; z += 2)
                {
                    scene.Set(Hi, level, z, plant);
                }

                var faces = new WaterFaces(content, atlas, scene);
                for (int z = 5; z <= 9; z++)
                {
                    Assert.That(faces.Mark(Hi, Y, z, 1, 0), Is.EqualTo(Edge), $"the top layer at z {z}");
                    Assert.That(faces.Mark(Hi, Y - 1, z, 1, 0), Is.EqualTo(Calm), $"the middle layer at z {z}");
                    Assert.That(faces.Mark(Hi, Y - 2, z, 1, 0), Is.EqualTo(Calm), $"the lowest layer at z {z}");
                }

                Assert.That(faces.Side.Count, Is.EqualTo(15), "nothing but the open side");
                Assert.That(faces.Top.Count, Is.EqualTo(Cells));
            });
        }

        /// <summary>The see-through part writes no depth: what is drawn first lies behind all the rest. The calm sides are there twice,
        /// first for a view that goes down and last for one that goes up; the shader shows one of the two.</summary>
        [Test]
        public void TheLowerLayers_AreDrawnBeforeTheRestOfTheWater_AndOnceMoreAfterIt()
        {
            WithAtlas((content, atlas) =>
            {
                var faces = new WaterFaces(content, atlas, DugBank(new Scene(content, depth: 3), 3).Set(Hi, Y - 1, 7, "flora_kelp"));
                int last = faces.DrawOrder.Count - 10;
                Assert.That(faces.DrawOrder.GetRange(0, 10), Is.All.EqualTo(Calm));
                Assert.That(faces.DrawOrder.GetRange(10, last - 10), Has.None.EqualTo(Calm).And.None.EqualTo(ChunkMesher.LowerSideMarkUp));
                Assert.That(faces.DrawOrder.GetRange(last, 10), Is.All.EqualTo(ChunkMesher.LowerSideMarkUp));
                Assert.That(faces.Again, Is.EqualTo(faces.Side.FindAll(q => q[1].y < Y + 0.5f)), "the same faces in the same places");
            });
        }

        [Test]
        public void AHoleDugBesideALake_ShowsItsWaterAsACalmWall()
        {
            WithAtlas((content, atlas) =>
            {
                // One cell of the bank, three deep: a shaft beside the lake.
                var scene = new Scene(content, depth: 3).Set(Hi + 1, Y, 7, "air").Set(Hi + 1, Y - 1, 7, "air").Set(Hi + 1, Y - 2, 7, "air");
                var faces = new WaterFaces(content, atlas, scene);
                Assert.That(faces.Marked.ConvertAll(s => s.Mark), Is.EquivalentTo(new[] { Edge, Calm, Calm }));
            });
        }

        [Test]
        public void AnAirPocketAndADryRoomInALake_AreClosedAllAround()
        {
            WithAtlas((content, atlas) =>
            {
                var pocket = new WaterFaces(content, atlas, new Scene(content, depth: 5).Set(7, Y - 2, 7, "air"));
                Assert.That(pocket.Marked.ConvertAll(s => s.Mark), Is.EqualTo(new[] { Calm, Calm, Calm, Calm }));
                Assert.That(pocket.Bottom.Count, Is.EqualTo(1), "the water above the pocket");
                Assert.That(pocket.Top.Count, Is.EqualTo(Cells + 1), "the water below it, and the lake");

                var scene = new Scene(content, depth: 5);
                for (int x = 6; x <= 8; x++)
                {
                    for (int z = 6; z <= 8; z++)
                    {
                        scene.Set(x, Y - 1, z, "stone").Set(x, Y - 2, z, "air").Set(x, Y - 3, z, "air");
                    }
                }

                var room = new WaterFaces(content, atlas, scene); // a stone roof, no walls: a bell the water stands around
                Assert.That(room.Marked.Count, Is.EqualTo(24));
                Assert.That(room.Marked.ConvertAll(s => s.Mark), Is.All.EqualTo(Calm));
                Assert.That(room.DrawOrder.GetRange(0, 24), Is.All.EqualTo(Calm), "the lake's surface is drawn over the room");
            });
        }

        [Test]
        public void ADryFormDeepInTheBank_KeepsTheWallOfTheWaterBesideIt()
        {
            WithAtlas((content, atlas) =>
            {
                var scene = new Scene(content, depth: 3).Set(Hi + 1, Y - 1, 7, "stone", BlockShape.Stairs);
                var faces = new WaterFaces(content, atlas, scene);
                Assert.That(faces.Marked, Is.EqualTo(new[] { (new Vector3Int(Hi, Y - 1, 7), Vector3Int.right, Calm) }));
            });
        }

        /// <summary>A machine or a hatch takes no water in (#4708), and the lake shows no wall toward it while water stands around it.
        /// One in the bank closes the water beside it.</summary>
        [TestCase("workbench", (BlockShape)0)]
        [TestCase("fridge", (BlockShape)0)]
        [TestCase("trapdoor", BlockShape.Panel)]
        public void AMachineOnTheBed_StandsInNoBoxOfWater(string key, BlockShape shape)
        {
            WithAtlas((content, atlas) =>
            {
                var bed = new WaterFaces(content, atlas, new Scene(content, depth: 3).Set(7, Y - 2, 7, key, shape).Set(5, Y - 2, 7, "flora_kelp").Set(6, Y - 2, 7, "flora_kelp"));
                Assert.That(bed.Marked, Is.Empty);
                Assert.That(bed.Again, Is.Empty);
                var bank = new WaterFaces(content, atlas, new Scene(content, depth: 3).Set(Hi + 1, Y - 1, 7, key, shape));
                Assert.That(bank.Marked, Is.EqualTo(new[] { (new Vector3Int(Hi, Y - 1, 7), Vector3Int.right, Calm) }));
            });
        }

        /// <summary>A stone on the bed and the post of a jetty right behind the open side: the side stays calm in one piece.</summary>
        [Test]
        public void AStoneAndAPostBehindTheOpenSide_LeaveItCalm()
        {
            WithAtlas((content, atlas) =>
            {
                var scene = DugBank(new Scene(content, depth: 4), 4).Set(Hi - 1, Y - 3, 6, "stone");
                for (int y = Y - 3; y <= Y; y++)
                {
                    scene.Set(Hi - 1, y, 8, "stone");
                }

                var faces = new WaterFaces(content, atlas, scene);
                for (int z = 5; z <= 9; z++)
                {
                    for (int y = Y - 3; y < Y; y++)
                    {
                        Assert.That(faces.Mark(Hi, y, z, 1, 0), Is.EqualTo(Calm), $"y {y}, z {z}");
                    }
                }
            });
        }

        /// <summary>A curtain down a rock wall into the pond: every fed cell runs, the lip and the pond stay what they were.</summary>
        [Test]
        public void AWaterfall_RunsAsBefore_AndSoDoesThePlantInIt()
        {
            WithAtlas((content, atlas) =>
            {
                var scene = new Scene(content);
                for (int y = Y + 1; y <= Y + 5; y++)
                {
                    for (int x = 5; x <= 9; x++)
                    {
                        scene.Set(x, y, Lo + 1, "stone").Set(x, y, Lo + 2, "water");
                    }
                }

                scene.Set(7, Y + 3, Lo + 2, "flora_kelp");
                var faces = new WaterFaces(content, atlas, scene);
                for (int x = 5; x <= 9; x++)
                {
                    Assert.That(faces.Mark(x, Y + 5, Lo + 2, 0, 1), Is.EqualTo(Edge), "the lip");
                    for (int y = Y + 1; y <= Y + 4; y++)
                    {
                        Assert.That(faces.Mark(x, y, Lo + 2, 0, 1), Is.EqualTo(Falls), $"({x}, {y})");
                    }
                }

                Assert.That(faces.DrawOrder, Has.None.EqualTo(Calm));
            });
        }

        /// <summary>The lake reaches the edge of the chunk. A neighbour that is not there yet shows no side, one that has arrived
        /// with air in it shows them all.</summary>
        [Test]
        public void TheOpenSideAtAChunkBorder_WaitsForTheNeighbour()
        {
            WithAtlas((content, atlas) =>
            {
                var scene = new Scene(content, depth: 3);
                int end = WorldConstants.ChunkSize - 1;
                for (int y = Y - 2; y <= Y; y++)
                {
                    for (int x = Hi + 1; x <= end; x++)
                    {
                        scene.Set(x, y, 6, "stone").Set(x, y, 7, y == Y - 1 && x == end ? "flora_seagrass" : "water").Set(x, y, 8, "stone");
                    }
                }

                var waiting = new WaterFaces(content, atlas, scene, (x, y, z) => x <= end);
                Assert.That(waiting.Side.Count, Is.Zero);
                var there = new WaterFaces(content, atlas, scene, (x, y, z) => true);
                Assert.That(there.Side.Count, Is.EqualTo(3));
                Assert.That(there.Mark(end, Y, 7, 1, 0), Is.EqualTo(Edge));
                Assert.That(there.Mark(end, Y - 1, 7, 1, 0), Is.EqualTo(Calm));
                Assert.That(there.Mark(end, Y - 2, 7, 1, 0), Is.EqualTo(Calm));
            });
        }
    }
}
