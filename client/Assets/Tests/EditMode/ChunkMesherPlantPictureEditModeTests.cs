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
    /// The colour of a plant's crossed picture: the one its body wears near the eye. The picture took the species' colour for
    /// every plant, so a dyed flower or a tree's coloured fruit changed colour where the body gives way to the picture — and
    /// kept the wrong one at every distance on the tiers without bodies. Meshed with the real atlas, one plant per chunk.
    /// </summary>
    public sealed class ChunkMesherPlantPictureEditModeTests
    {
        private const int C = 8; // chunk interior
        private const int Dye = 0x2060C0;

        private static readonly Color DyeColour = new Color(0x20 / 255f, 0x60 / 255f, 0xC0 / 255f);
        private static readonly Color Species = new Color(0.7f, 0.3f, 0.2f);

        private GameContent _content;
        private BlockTextureAtlas _atlas;

        /// <summary>One content and one atlas for all cases, made inside the first test: only there may a test look past log messages.</summary>
        private void LoadOrIgnore()
        {
            if (_atlas != null)
            {
                return;
            }

            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            _content = ContentLoader.LoadFromDirectory(dataDir);
            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            _atlas = new BlockTextureAtlas(_content);
            LogAssert.ignoreFailingMessages = false;
        }

        [OneTimeTearDown]
        public void DropTheAtlas()
        {
            if (_atlas != null)
            {
                Object.DestroyImmediate(_atlas.NormalTexture);
                Object.DestroyImmediate(_atlas.Texture);
            }
        }

        /// <summary>The one look all vertices of the plant's picture carry: tint mode, tint and cutout code.</summary>
        private (float Mode, Color Tint, float Code) Picture(string key, int cellTint, bool planet = true)
        {
            LoadOrIgnore();
            var def = _content.GetBlock(key);
            Assert.IsNotNull(def, $"Block '{key}' missing from content.");
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            chunk.Set(C, C, C, def.NumericId);
            chunk.SetModifier(C, C, C, cellTint, 0);
            BlockId World(int x, int y, int z) =>
                x >= 0 && y >= 0 && z >= 0 &&
                x < WorldConstants.ChunkSize && y < WorldConstants.ChunkSize && z < WorldConstants.ChunkSize
                    ? chunk.Get(x, y, z)
                    : BlockId.Air;

            // The game's own resolver answers black for a plant that keeps its tile's colours (GameBootstrap.FloraTintFor).
            System.Func<BlockId, Color> tints = id =>
                BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.KeepsOwnColour(_content.BlockById(id)?.Key ?? string.Empty) ? Color.black : Species;
            var data = ChunkMesher.BuildGeometry(chunk, _content, World, _atlas, planet ? tints : null);
            try
            {
                Assert.That(data.OpaqueTris.Count, Is.GreaterThan(0), $"'{key}' must render.");
                var seen = new HashSet<(float, Vector4)>();
                foreach (int i in data.OpaqueTris)
                {
                    seen.Add((data.SkyUv[i].y % 16f, data.LeafUv[i]));
                }

                Assert.That(seen.Count, Is.EqualTo(1), $"'{key}' is one picture in one colour.");
                foreach (var (mode, leaf) in seen)
                {
                    return (mode, new Color(leaf.y, leaf.z, leaf.w), leaf.x);
                }

                return default;
            }
            finally
            {
                data.Release();
            }
        }

        /// <summary>The shader's decode (BbtsAccentPick), which the plant body's small mark does not reach.</summary>
        private static float AccentPick(float code) => Mathf.Round((code - Mathf.Round(code)) * 10f);

        private static void AssertColour(Color expected, Color actual, string what)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(1e-4f), what + " (red)");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(1e-4f), what + " (green)");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(1e-4f), what + " (blue)");
        }

        [TestCase("flora_fruit_round")]
        [TestCase("flora_fruit_banana")]
        [TestCase("flora_fern")]
        public void APlantWithAColourOfItsOwn_WearsIt_AndTurnsWithTheSeasonLikeItsBody(string key)
        {
            var picture = Picture(key, Dye);
            AssertColour(DyeColour, picture.Tint, $"'{key}' wears the cell's colour, not the species'");
            Assert.That(picture.Mode, Is.EqualTo(1f), "the flora mode: the body's own recipe");
            Assert.That(AccentPick(picture.Code), Is.EqualTo(0f), "a dyed plant is one colour");
        }

        [Test]
        public void ADyedFlower_WearsTheDye_OnItsBlossomOnly()
        {
            var picture = Picture("flora_flower", Dye);
            AssertColour(DyeColour, picture.Tint, "the dye");
            Assert.That(picture.Mode, Is.EqualTo(3f), "the shader looks for the dyed blossom in the dye mode only");
            Assert.That(AccentPick(picture.Code), Is.EqualTo(4f), "the pick of a dyed blossom");
        }

        [Test]
        public void AWildPlant_KeepsItsSpeciesColour()
        {
            var picture = Picture("flora_fern", 0);
            Assert.That(picture.Mode, Is.EqualTo(1f));
            Assert.That(picture.Tint.r / picture.Tint.b, Is.EqualTo(Species.r / Species.b).Within(1e-3f), "the species' hue, wobbled in brightness only");
        }

        /// <summary>#1716: a crop keeps its tile's colours on every world. A black tint in the flora mode reads as "take the
        /// planet's hue", which painted the far picture of a berry bush violet on a violet world.</summary>
        [TestCase("flora_cropberry")]
        [TestCase("flora_cropgrain")]
        [TestCase("flora_marigold")]
        public void ACropOrAnAuthoredPlant_ShowsItsOwnTile(string key)
            => Assert.That(Picture(key, 0).Mode, Is.EqualTo(0f), key);

        [Test]
        public void AboardAShip_ADyedPlantKeepsItsDye_WithoutThePlanetsFloraTint()
        {
            var picture = Picture("flora_fern", Dye, planet: false);
            AssertColour(DyeColour, picture.Tint, "the dye");
            Assert.That(picture.Mode, Is.EqualTo(3f), "the flora mode is off where no planet sets the flora tint");
        }
    }
}
