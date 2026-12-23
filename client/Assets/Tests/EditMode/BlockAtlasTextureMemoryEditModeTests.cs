// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using BlocksBeyondTheStars.Shared.Content;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// The normal atlas is derived straight from the colour atlas's memory into its own (#4578), without the managed
    /// copies <c>GetPixels32</c> and <c>SetPixels32</c> would make. That only works while both are RGBA32 and the first
    /// mip comes first, row by row from the bottom — which is what these tests hold.
    /// </summary>
    public sealed class BlockAtlasTextureMemoryEditModeTests
    {
        [Test]
        public void ColourAtlasMemory_ReadsLikeItsPixels()
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(ContentLoader.LoadFromDirectory(dataDir));
            try
            {
                Assert.AreEqual(TextureFormat.RGBA32, atlas.Texture.format);
                Assert.AreEqual(TextureFormat.RGBA32, atlas.NormalTexture.format);
                Assert.AreEqual(atlas.Texture.width, atlas.NormalTexture.width);
                Assert.AreEqual(atlas.Texture.height, atlas.NormalTexture.height);
                AssertSamePixels(atlas.Texture.GetPixels32(), atlas.Texture);
            }
            finally
            {
                Object.DestroyImmediate(atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [Test]
        public void PixelsWrittenIntoTextureMemory_SurviveTheUpload()
        {
            var tex = new Texture2D(8, 4, TextureFormat.RGBA32, mipChain: true, linear: true);
            try
            {
                var memory = tex.GetRawTextureData<Color32>().AsSpan();
                var expected = new Color32[8 * 4];
                for (int i = 0; i < expected.Length; i++)
                {
                    expected[i] = new Color32((byte)i, (byte)(255 - i), (byte)(i * 3), (byte)(i * 7));
                    memory[i] = expected[i];
                }

                tex.Apply(updateMipmaps: true);
                CollectionAssert.AreEqual(expected, tex.GetPixels32());
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        private static void AssertSamePixels(Color32[] pixels, Texture2D tex)
        {
            var memory = tex.GetRawTextureData<Color32>().AsReadOnlySpan();
            Assert.GreaterOrEqual(memory.Length, pixels.Length);
            int different = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 a = pixels[i], b = memory[i];
                different += a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a ? 0 : 1;
            }

            Assert.AreEqual(0, different, "pixels that differ between the texture's memory and GetPixels32");
        }
    }
}
