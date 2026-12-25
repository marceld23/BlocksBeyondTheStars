// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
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
    /// The mesher's side of the terrain steps and of the crystals' far forms (LOOK.md §17 and §5): both change what is drawn and
    /// nothing else. The collision mesh is the one of the plain blocks, vertex for vertex; every vertex stream stays in step; the
    /// cut edges, and only they, carry their mark for the shader; and the switch (<see cref="LookProbe.BevelOff"/>) really brings the older mesh
    /// back. The rules themselves and the closed surface are tested without Unity (TerrainStepsTests, CrystalFarFormsTests).
    /// </summary>
    public sealed class ChunkMesherTerrainStepsEditModeTests
    {
        private GameContent _content;
        private BlockTextureAtlas _atlas;
        private bool _bevelOff;

        [SetUp]
        public void SetUp()
        {
            _bevelOff = LookProbe.BevelOff;
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            _content = ContentLoader.LoadFromDirectory(dataDir);
            _atlas = new BlockTextureAtlas(_content);
        }

        [TearDown]
        public void TearDown()
        {
            LookProbe.BevelOff = _bevelOff;
            if (_atlas != null)
            {
                Object.DestroyImmediate(_atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(_atlas.Texture);
                _atlas = null;
            }

            LogAssert.ignoreFailingMessages = false;
        }

        [Test]
        public void TerrainSteps_LeaveTheColliderAlone_AndMarkTheirCuts([Values(QualityPreset.Medium, QualityPreset.High)] QualityPreset preset)
        {
            var terrace = Terrace();
            var cubes = Build(terrace, preset, forms: false, bevelOff: false);
            var steps = Build(terrace, preset, forms: true, bevelOff: false);
            var older = Build(terrace, preset, forms: true, bevelOff: true);
            try
            {
                Assert.That(Cuts(cubes), Is.Zero, "plain blocks need no mark: the shader knows their strips by their place");
                Assert.That(Cuts(older), Is.Zero, "the older forms have no cut edges");
                Assert.That(Cuts(steps), Is.GreaterThan(200), "the terrace must have steps, and their free edges are cut");
                Assert.That(steps.Verts.Count, Is.LessThan(older.Verts.Count), "the steps are meant to be the calmer and cheaper forms");
                AssertSameCollider(cubes, steps);
                AssertSameCollider(cubes, older);
                AssertStreamsInStep(steps);
            }
            finally
            {
                cubes.Release();
                steps.Release();
                older.Release();
            }
        }

        [TestCase("flora_crystal")]
        [TestCase("flora_shardbloom")]
        [TestCase("flora_emberbloom")]
        public void ACrystalsFarForm_LeavesTheColliderAlone_AndCostsAboutTheCone(string key)
        {
            var crystal = _content.GetBlock(key);
            Assert.IsNotNull(crystal, $"Block '{key}' missing from content.");
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            chunk.Set(7, 4, 7, crystal.NumericId);
            var cone = Build(chunk, QualityPreset.Low, forms: false, bevelOff: true);
            var stones = Build(chunk, QualityPreset.Low, forms: false, bevelOff: false);
            try
            {
                Assert.That(stones.Verts.Count, Is.InRange(1, CrystalFarForms.MaxVertices));
                Assert.That(stones.Verts, Is.Not.EqualTo(cone.Verts), "the far form must not be the cone it collides with");
                AssertSameCollider(cone, stones);
                AssertStreamsInStep(stones);
            }
            finally
            {
                cone.Release();
                stones.Release();
            }
        }

        /// <summary>Four terraces of stone, each four blocks wide and three high.</summary>
        private ChunkData Terrace()
        {
            var stone = _content.GetBlock("stone");
            Assert.IsNotNull(stone, "Block 'stone' missing from content.");
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            for (int x = 0; x < WorldConstants.ChunkSize; x++)
            {
                for (int z = 0; z < WorldConstants.ChunkSize; z++)
                {
                    for (int y = 0; y < 3 * (1 + (x / 4)); y++)
                    {
                        chunk.Set(x, y, z, stone.NumericId);
                    }
                }
            }

            return chunk;
        }

        private ChunkMeshData Build(ChunkData chunk, QualityPreset preset, bool forms, bool bevelOff)
        {
            int n = WorldConstants.ChunkSize;
            BlockId World(int x, int y, int z) =>
                x >= 0 && y >= 0 && z >= 0 && x < n && y < n && z < n ? chunk.Get(x, y, z) : BlockId.Air;

            LookProbe.BevelOff = bevelOff;
            using (new ChunkMesherTierGoldenEditModeTests.TierScope(preset, true))
            {
                return ChunkMesher.BuildGeometry(chunk, _content, World, _atlas, terrainForms: forms);
            }
        }

        /// <summary>How many polygons carry the mark of a cut (<c>Normal.w</c> = −1 once packed: a negative relief byte). Only slanted
        /// ones may: a cap that closes the end of a strip lies flat in the block beside it, and marked it would shine as an edge.</summary>
        private static int Cuts(ChunkMeshData data)
        {
            int cuts = 0;
            foreach (int run in data.ReliefRuns)
            {
                Assert.That(run >> 8, Is.LessThan(data.Verts.Count));
                if ((run & 0x80) != 0)
                {
                    cuts++;
                    Vector3 n = data.Normals[run >> 8];
                    Assert.That(Mathf.Max(Mathf.Abs(n.x), Mathf.Max(Mathf.Abs(n.y), Mathf.Abs(n.z))), Is.LessThan(0.9f), "a flat polygon is marked as a cut edge");
                }
            }

            return cuts;
        }

        private static void AssertSameCollider(ChunkMeshData expected, ChunkMeshData actual)
        {
            Assert.That(actual.ColliderVerts, Is.EqualTo(expected.ColliderVerts));
            Assert.That(actual.ColliderTris, Is.EqualTo(expected.ColliderTris));
            Assert.That(actual.ColliderHash, Is.EqualTo(expected.ColliderHash));
        }

        private static void AssertStreamsInStep(ChunkMeshData data)
        {
            int n = data.Verts.Count;
            Assert.That(new[]
            {
                data.Colors.Count, data.Uvs.Count, data.SkyUv.Count, data.LeafUv.Count, data.BlockLight.Count, data.BlockLightDir.Count,
                data.Tangents.Count, data.Normals.Count,
            }, Is.All.EqualTo(n));
            foreach (int i in data.OpaqueTris)
            {
                Assert.That(i, Is.InRange(0, n - 1));
            }
        }
    }
}
