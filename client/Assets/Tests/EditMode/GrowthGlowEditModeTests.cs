// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// The soft glow of the growth forms in the mesh (<see cref="ChunkMesher.WithGrowthGlow"/>): the crossed picture and the
    /// recorded plant, which the body is drawn from, carry this world's strength, and a mesh without a world carries none.
    /// </summary>
    public sealed class GrowthGlowEditModeTests
    {
        private GameContent _content;

        [SetUp]
        public void LoadContent()
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            _content = ContentLoader.LoadFromDirectory(dataDir);
        }

        /// <summary>The table is static: the next test's meshes must not glow.</summary>
        [TearDown]
        public void PutOut()
        {
            if (_content != null)
            {
                ChunkMesher.UseGrowthGlow(_content, GlowLevel.None);
            }
        }

        [Test]
        public void TheMesh_CarriesTheGlowOfTheWorld(
            [ValueSource(typeof(GrowthForms), nameof(GrowthForms.Keys))] string key,
            [Values(GlowLevel.None, GlowLevel.Low, GlowLevel.Normal, GlowLevel.Luminous)] GlowLevel level)
        {
            ChunkMesher.UseGrowthGlow(_content, level);
            AssertEmission(key, true, GrowthGlow.StrengthOf(key, level));
        }

        [Test]
        public void WithoutAWorldsColours_AndForOtherPlants_NothingChanges()
        {
            ChunkMesher.UseGrowthGlow(_content, GlowLevel.Luminous);
            AssertEmission(GrowthForms.PrismClusterKey, false, 0f);
            AssertEmission("flora_grasstuft", true, 0f);
            AssertEmission("flora_glowcap", true, ChunkMesher.EmissionFor(_content, _content.GetBlock("flora_glowcap").NumericId));
        }

        private void AssertEmission(string key, bool onPlanet, float expected)
        {
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            chunk.Set(8, 8, 8, _content.GetBlock(key).NumericId);
            const int size = WorldConstants.ChunkSize;
            LogAssert.ignoreFailingMessages = true; // the atlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(_content);
            var data = ChunkMesher.BuildGeometry(chunk, _content,
                (x, y, z) => x >= 0 && y >= 0 && z >= 0 && x < size && y < size && z < size ? chunk.Get(x, y, z) : BlockId.Air, atlas,
                onPlanet ? _ => new Color(0.5f, 0.6f, 0.4f) : (System.Func<BlockId, Color>)null);
            try
            {
                Assert.That(data.Colors.Count, Is.GreaterThan(0), key);
                foreach (var colour in data.Colors)
                {
                    Assert.That(colour.a, Is.EqualTo(expected).Within(1e-4f), $"{key}: the crossed picture");
                }

                foreach (var plant in data.PlantCells) // none on a tier without bodies
                {
                    Assert.That(plant.Emission, Is.EqualTo(expected).Within(1e-4f), $"{key}: the body");
                }
            }
            finally
            {
                data.Release();
                Object.DestroyImmediate(atlas.NormalTexture);
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
