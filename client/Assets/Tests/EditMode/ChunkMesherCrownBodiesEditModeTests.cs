// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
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
    /// #4724: the crowns that are solid blocks (petals, giant leaf, mushroom cap, Fifi blossom) in the mesher: what is
    /// recorded for the near clusters, which faces are drawn where a cluster no longer fills its cell, and that the
    /// collision body stays the full cube.
    /// </summary>
    public sealed class ChunkMesherCrownBodiesEditModeTests
    {
        private const int C = 8;
        private const int Up = 0, Down = 1, East = 2, West = 3;
        private static readonly Vector3Int[] Dirs = { Vector3Int.up, Vector3Int.down, Vector3Int.right, Vector3Int.left };

        private GameContent _content;
        private BlockTextureAtlas _atlas;

        [OneTimeSetUp]
        public void Load()
        {
            _content = ChunkMesherGoldenEditModeTests.LoadContentOrIgnore();
            LogAssert.ignoreFailingMessages = true; // textures a headless editor cannot load
            _atlas = new BlockTextureAtlas(_content);
        }

        private BlockId Id(string key) => new BlockId(ChunkMesherGoldenEditModeTests.IdOf(_content, key));

        private ChunkMeshData Build(QualityPreset tier, System.Action<ChunkData> fill, bool planet = true, System.Action<ChunkData> fillEast = null,
            bool west = true)
        {
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            fill?.Invoke(chunk);
            var east = new ChunkData(new ChunkCoord(1, 0, 0));
            fillEast?.Invoke(east);
            ChunkData At(int x, int y, int z) => y < 0 || y > 15 || z < 0 || z > 15 || x < 0 || x > 31 ? null : x < 16 ? chunk : east;
            BlockId World(int x, int y, int z) => At(x, y, z)?.Get(x & 15, y, z) ?? BlockId.Air;
            using (new ChunkMesherTierGoldenEditModeTests.TierScope(tier, true))
            {
                return ChunkMesher.BuildGeometry(west ? chunk : east, _content, World, _atlas,
                    floraTint: planet ? _ => new Color(0.2f, 0.6f, 0.2f) : (System.Func<BlockId, Color>)null,
                    worldShape: (x, y, z) => At(x, y, z)?.GetShape(x & 15, y, z) ?? 0,
                    worldEdited: (x, y, z) => At(x, y, z)?.IsEditedLocal(WorldConstants.LocalIndex(x & 15, y, z)) ?? false);
            }
        }

        private static void Edit(ChunkData c, int x, int y, int z, BlockId id)
        {
            c.Set(x, y, z, id);
            c.MarkEditedLocal(WorldConstants.LocalIndex(x, y, z));
        }

        /// <summary>The drawn area (m²) of a cell's side, and the cutout code it carries.</summary>
        private static (float Area, float Code) Side(ChunkMeshData d, int x, int y, int z, int dir)
        {
            Vector3 n = Dirs[dir];
            var middle = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) + (n * 0.5f);
            float area = 0f, code = -9f;
            for (int t = 0; t + 2 < d.OpaqueTris.Count; t += 3)
            {
                Vector3 a = d.Verts[d.OpaqueTris[t]], b = d.Verts[d.OpaqueTris[t + 1]], c = d.Verts[d.OpaqueTris[t + 2]];
                Vector3 cross = Vector3.Cross(b - a, c - a);
                Vector3 off = ((a + b + c) / 3f) - middle;
                if (Vector3.Dot(cross.normalized, n) > 0.99f && Mathf.Abs(Vector3.Dot(off, n)) < 0.001f && off.magnitude < 0.5f)
                {
                    area += cross.magnitude * 0.5f;
                    code = d.LeafUv[d.OpaqueTris[t]].x;
                }
            }

            return (area, code);
        }

        private static bool Drawn(ChunkMeshData d, int x, int y, int z, int dir) => Side(d, x, y, z, dir).Area > 0.7f; // a cut edge takes 6 cm a side

        [Test]
        public void EveryBody_IsRecorded_WhereClustersRun_AndPaintedEverywhere()
        {
            foreach (string key in CrownBodies.Keys)
            {
                var id = Id(key);
                float nearCode = CrownBodies.HasCore(CrownBodies.KindOf(key)) ? ChunkMesher.LeafCodeCrownBodyStill : ChunkMesher.LeafCodeCrownBody;
                foreach (var tier in new[] { QualityPreset.High, QualityPreset.Medium, QualityPreset.Low, QualityPreset.Potato })
                {
                    bool near = tier == QualityPreset.High || tier == QualityPreset.Medium;
                    var d = Build(tier, c => c.Set(C, C, C, id));
                    try
                    {
                        Assert.AreEqual(near ? 1 : 0, d.CrownCells.Count, $"{key} on {tier}");
                        Assert.AreEqual(12, d.OpaqueTris.Count / 3, $"{key} on {tier}: a closed cube without cut edges");
                        Assert.AreEqual(12, d.ColliderTris.Count / 3, $"{key} on {tier}: the collider is the full cube");
                        Assert.AreEqual(near ? nearCode : ChunkMesher.LeafCodeCrownBodyStill, Side(d, C, C, C, Up).Code, 0.001f, $"{key} on {tier}");
                        if (near)
                        {
                            var cell = d.CrownCells[0];
                            Assert.IsFalse(cell.Inner);
                            Assert.Greater(cell.Sky, 0.5f, $"{key}: a cluster in the open must not take the dark of its own solid cell");
                            Assert.AreEqual(0f, cell.TintMode, "the picture's own colours");
                        }
                    }
                    finally
                    {
                        d.Release();
                    }
                }
            }
        }

        [Test]
        public void AFifiBlossom_KeepsItsGlow_AndIsRecordedAlthoughPlanted()
        {
            var d = Build(QualityPreset.High, c => Edit(c, C, C, C, Id("fifi_blossom")));
            try
            {
                Assert.AreEqual(1, d.CrownCells.Count);
                Assert.AreEqual(0.9f, d.CrownCells[0].Emission, 0.001f);
            }
            finally
            {
                d.Release();
            }
        }

        [Test]
        public void APlacedCap_StaysTheSmoothCube()
        {
            var d = Build(QualityPreset.High, c => Edit(c, C, C, C, Id("mushroom_cap")));
            try
            {
                Assert.IsEmpty(d.CrownCells);
                Assert.AreEqual(0f, Side(d, C, C, C, Up).Code, 0.001f);
                Assert.Greater(d.OpaqueTris.Count / 3, 12, "its edges are cut like any block's");
            }
            finally
            {
                d.Release();
            }
        }

        [Test]
        public void AShip_ShowsTheSmoothCube()
        {
            foreach (string key in CrownBodies.Keys)
            {
                var d = Build(QualityPreset.High, c => c.Set(C, C, C, Id(key)), planet: false);
                try
                {
                    Assert.IsEmpty(d.CrownCells, key);
                    Assert.AreEqual(0f, Side(d, C, C, C, Up).Code, 0.001f, key);
                }
                finally
                {
                    d.Release();
                }
            }
        }

        [Test]
        public void StemAndGround_DrawTheirFacesTowardACluster_ButAddNoCollider()
        {
            void Fill(ChunkData c)
            {
                c.Set(C, C - 1, C, Id("mushroom_stem"));
                c.Set(C, C, C, Id("mushroom_cap"));
                c.Set(C + 1, C, C, Id("mycelium")); // the slope the cap is pressed into
            }

            var high = Build(QualityPreset.High, Fill);
            var low = Build(QualityPreset.Low, Fill);
            try
            {
                Assert.IsTrue(Drawn(high, C, C - 1, C, Up), "the top of the stem under the cap");
                Assert.IsTrue(Drawn(high, C + 1, C, C, West), "the slope beside the cap");
                Assert.IsTrue(Drawn(high, C, C, C, East), "the painted cube closes the cut edge of the slope");
                Assert.IsFalse(Drawn(low, C, C - 1, C, Up));
                Assert.IsFalse(Drawn(low, C + 1, C, C, West));
                Assert.IsFalse(Drawn(low, C, C, C, East));
                Assert.AreEqual(low.ColliderHash, high.ColliderHash, "what is only drawn is no collider");
            }
            finally
            {
                high.Release();
                low.Release();
            }
        }

        [Test]
        public void CapOnCap_DrawsNothingBetween_AndItsGillsStayOneClosedFace()
        {
            var d = Build(QualityPreset.High, c =>
            {
                c.Set(C, C, C, Id("mushroom_cap"));
                c.Set(C + 1, C, C, Id("mushroom_cap"));
            });
            try
            {
                Assert.IsFalse(Drawn(d, C, C, C, East));
                Assert.IsFalse(Drawn(d, C + 1, C, C, West));
                Assert.AreEqual(ChunkMesher.LeafCodeCrownBodyStill, Side(d, C, C, C, Up).Code, 0.001f);
                if (GameLook.CapGills && _content.GetBlock("mushroom_cap").Faces?.Count > 0)
                {
                    Assert.AreEqual(0f, Side(d, C, C, C, Down).Code, 0.001f, "the gills are never taken away near the eye");
                }
            }
            finally
            {
                d.Release();
            }
        }

        [Test]
        public void PetalsAndSlab_FaceEachOther_AndABlossomFacesItsLeaf()
        {
            void Fill(ChunkData c)
            {
                c.Set(C, C, C, Id("paul_petals"));
                c.Set(C + 1, C, C, Id("paul_leaf"));
                c.Set(2, 2, 2, Id("fifi_leaf"));
                c.Set(3, 2, 2, Id("fifi_blossom"));
            }

            var d = Build(QualityPreset.Medium, Fill);
            var low = Build(QualityPreset.Low, Fill);
            try
            {
                Assert.IsTrue(Drawn(d, C, C, C, East), "the petal sways away from the leaf");
                Assert.IsTrue(Drawn(d, C + 1, C, C, West), "the leaf shows in the slit");
                Assert.IsFalse(Drawn(low, C, C, C, East), "without clusters both stand still");
                Assert.IsFalse(Drawn(low, C + 1, C, C, West));
                Assert.AreEqual(low.ColliderHash, d.ColliderHash, "what is only drawn is no collider");
                Assert.IsTrue(Drawn(d, 3, 2, 2, West), "the blossom's side toward the leaf");
                Assert.IsFalse(Drawn(d, 2, 2, 2, East), "the leaf's shell stays closed there, as before");
            }
            finally
            {
                d.Release();
                low.Release();
            }
        }

        [Test]
        public void ACellBesideAMinedOne_StaysACluster_AndClosesItsFarSide()
        {
            var d = Build(QualityPreset.High, c =>
            {
                c.Set(C, C, C, Id("mushroom_cap"));
                Edit(c, C + 1, C, C, BlockId.Air);
            });
            try
            {
                Assert.AreEqual(1, d.CrownCells.Count);
                Assert.IsTrue(Drawn(d, C, C, C, East));
            }
            finally
            {
                d.Release();
            }
        }

        [Test]
        public void AnInnerCell_IsMarkedInner()
        {
            var cap = Id("mushroom_cap");
            var d = Build(QualityPreset.High, c =>
            {
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                        {
                            c.Set(C + x, C + y, C + z, cap);
                        }
            });
            try
            {
                Assert.AreEqual(1, d.CrownCells.FindAll(c => c.Inner).Count, "only the middle one");
            }
            finally
            {
                d.Release();
            }
        }

        /// <summary>Both chunks decide the same about the cell on the other side: natural = a cluster, placed = a cube.</summary>
        [Test]
        public void AcrossAChunkBorder_TheFacesAgree()
        {
            foreach (bool placed in new[] { false, true })
            {
                void West(ChunkData c) => c.Set(15, C, C, Id("stone"));
                void East(ChunkData c)
                {
                    c.Set(0, C, C, Id("mushroom_cap"));
                    if (placed)
                    {
                        c.MarkEditedLocal(WorldConstants.LocalIndex(0, C, C));
                    }
                }

                var west = Build(QualityPreset.High, West, fillEast: East);
                var east = Build(QualityPreset.High, West, fillEast: East, west: false);
                try
                {
                    Assert.AreEqual(!placed, Drawn(west, 15, C, C, ChunkMesherCrownBodiesEditModeTests.East), $"placed {placed}: the stone toward the cap");
                    Assert.AreEqual(!placed, Drawn(east, 0, C, C, ChunkMesherCrownBodiesEditModeTests.West), $"placed {placed}: the cap toward the stone");
                }
                finally
                {
                    west.Release();
                    east.Release();
                }
            }
        }
    }
}
