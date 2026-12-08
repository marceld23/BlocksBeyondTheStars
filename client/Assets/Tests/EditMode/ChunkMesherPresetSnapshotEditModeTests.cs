// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Primitives;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// #4304: a chunk build reads the graphics preset once, at its start, and its cells read only that snapshot. The test
    /// switches the preset from inside the build — on the build's first read of the world, which comes right after the
    /// snapshot — and the chunk must come out exactly as a build that ran on the starting tier alone (the pins of
    /// <see cref="ChunkMesherTierGoldenEditModeTests"/>). The scenes cover the ground cover, the near drawers' records, the
    /// crown far forms, the terrain forms and the device forms' soft edges.
    /// </summary>
    public sealed class ChunkMesherPresetSnapshotEditModeTests
    {
        private static readonly string[] SceneNames = { "features, planet", "synthetic surface, terrain forms" };

        [TestCase(QualityPreset.Medium, QualityPreset.Low)]
        [TestCase(QualityPreset.Low, QualityPreset.High)]
        [TestCase(QualityPreset.High, QualityPreset.Potato)]
        public void APresetChangeDuringTheBuild_ChangesNothingInIt(QualityPreset start, QualityPreset during)
        {
            var content = ChunkMesherGoldenEditModeTests.LoadContentOrIgnore();
            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            var failures = new List<string>();
            try
            {
                var scenes = ChunkMesherTierGoldenEditModeTests.BuildScenes(content);
                foreach (string name in SceneNames)
                {
                    var scene = scenes.Find(s => s.Name == name);
                    string key = $"{name} @ {start}";
                    var pin = ChunkMesherTierGoldenEditModeTests.Pinned[key];
                    using (new ChunkMesherTierGoldenEditModeTests.TierScope(start, scene.LinearColour))
                    {
                        bool switched = false;
                        var world = scene.World;
                        scene.World = (x, y, z) =>
                        {
                            if (!switched)
                            {
                                switched = true;
                                FxKit.Configure(during, false, 0.7f, false, true);
                            }

                            return world(x, y, z);
                        };
                        var data = ChunkMesherTierGoldenEditModeTests.Build(scene, content, atlas);
                        try
                        {
                            Assert.IsTrue(switched, "the build never read the world");
                            Assert.AreEqual(during, FxKit.Preset);
                            ulong geometry = ChunkMesherGoldenEditModeTests.HashData(data);
                            ulong records = ChunkMesherTierGoldenEditModeTests.HashRecords(data);
                            if (geometry != pin.Geometry || records != pin.Records)
                            {
                                failures.Add($"{key}, switched to {during}: 0x{geometry:x16} / 0x{records:x16}, "
                                             + $"pinned 0x{pin.Geometry:x16} / 0x{pin.Records:x16}");
                            }
                        }
                        finally
                        {
                            data.Release();
                            scene.World = world;
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(atlas.NormalTexture);
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }

            Assert.IsEmpty(failures, "A preset change during the build reached its cells:\n" + string.Join("\n", failures));
        }
    }
}
