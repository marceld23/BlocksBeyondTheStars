// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.World;
using NUnit.Framework;
using UnityEngine;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>#4891 - the bells of ships that stand in the world as blocks: an engine block that names the side of its exhaust gets
    /// the bell of a flying ship there, on every graphics level; one without a side is drawn as it always was.</summary>
    public sealed class ChunkMesherStandingBellsEditModeTests : FormMeshFixture
    {
        /// <summary>An engine of 2 x 2 blocks from (x, 6, 7), with a hull plate before each on the side away from the exhaust.</summary>
        private static Scene Engine(int side, int x = 7, int glow = 0)
        {
            var scene = new Scene();
            var (dx, _, dz) = ShapeCode.FaceDirection(side < 0 ? 5 : side);
            for (int across = 0; across < 2; across++)
            for (int y = 6; y < 8; y++)
            {
                int cx = x + (dz != 0 ? across : 0), cz = 7 + (dx != 0 ? across : 0);
                scene.Put(cx, y, cz, "engine_nozzle", side < 0 ? 0 : CubeFacing.Pack(side), glow: glow);
                scene.Put(cx - dx, y, cz - dz, "iron_wall");
            }

            return scene;
        }

        /// <summary>The corners that stick out of the engine blocks on the exhaust's side.</summary>
        private static List<Vector3> Behind(ChunkMeshData data, int side)
        {
            var (dx, _, dz) = ShapeCode.FaceDirection(side);
            float plane = dx > 0 || dz > 0 ? 8f : -7f;
            return data.Verts.Where(v => (v.x * dx) + (v.z * dz) > plane + 0.05f).ToList();
        }

        private static void Build(Scene scene, System.Action<ChunkMeshData> check, int chunk = 0, QualityPreset preset = QualityPreset.High)
        {
            using (new ChunkMesherTierGoldenEditModeTests.TierScope(preset, true))
            {
                var data = scene.Build(chunk);
                try
                {
                    Assert.AreEqual(data.Verts.Count, data.Normals.Count);
                    Assert.AreEqual(data.Verts.Count, data.Colors.Count);
                    check(data);
                }
                finally
                {
                    data.Release();
                }
            }
        }

        [Test]
        public void EverySide_GetsTheBellOnItsSide([Values(2, 3, 4, 5)] int side, [Values] QualityPreset preset)
        {
            Build(Engine(side), data =>
            {
                var bell = Behind(data, side);
                Assert.Greater(bell.Count, 20, "a round bell behind the engine");
                var (dx, _, dz) = ShapeCode.FaceDirection(side);
                foreach (var v in bell)
                {
                    float across = dx != 0 ? v.z : v.x;
                    Assert.That(across, Is.InRange(7f - 1e-3f, 9f + 1e-3f));
                    Assert.That(v.y, Is.InRange(6f - 1e-3f, 8f + 1e-3f));
                }

                // Its outside looks outward: from the side, the eye meets the front of the metal.
                float at = dx > 0 || dz > 0 ? 8.1f : 6.9f;
                var from = dx != 0 ? new Vector3(at, 7f, 0f) : new Vector3(0f, 7f, at);
                Assert.AreEqual(1, FirstSide(Drawn(data), from, dx != 0 ? Vector3.forward : Vector3.right));
                Assert.IsTrue(data.ColliderVerts.All(v => (v.x * dx) + (v.z * dz) <= (dx > 0 || dz > 0 ? 8f : -7f) + 1e-3f), "nobody bumps into a bell");
            }, preset: preset);
        }

        [Test]
        public void ABlockWithoutASide_AndAWalledEngine_HaveNoBell()
        {
            Build(Engine(-1), data => Assert.IsEmpty(Behind(data, 5)));
            var walled = Engine(5);
            for (int x = 7; x < 9; x++)
            for (int y = 6; y < 8; y++)
            {
                walled.Put(x, y, 6, "iron_wall");
            }

            Build(walled, data => Assert.IsTrue(data.Verts.All(v => v.z >= 6f - 0.05f)));
        }

        [Test]
        public void AnEngineOverTwoChunks_IsDrawnOnce_ByTheChunkOfItsLowestBlock()
        {
            Build(Engine(5, x: 15), data => Assert.Greater(Behind(data, 5).Count(v => v.x > 16.1f), 5, "the bell reaches over the border"));
            Build(Engine(5, x: 15), data => Assert.IsEmpty(Behind(data, 5)), chunk: 1);
        }

        [Test]
        public void TheThroatIsDark_UnlessSomebodyMadeTheEngineGlow()
        {
            float Shine(int glow) // the most any corner behind the engine shines by itself (the colour's fourth channel)
            {
                float most = 0f;
                Build(Engine(5, glow: glow), data =>
                {
                    for (int i = 0; i < data.Verts.Count; i++)
                    {
                        most = data.Verts[i].z < 6.95f ? Mathf.Max(most, data.Colors[i].a) : most;
                    }
                });
                return most;
            }

            Assert.AreEqual(0f, Shine(0));
            Assert.Greater(Shine(0xFF3010), 0.1f);
        }
    }
}
