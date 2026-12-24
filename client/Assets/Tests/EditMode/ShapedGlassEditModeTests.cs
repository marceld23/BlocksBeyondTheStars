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
    /// #3287: every cube material takes a form — glass too. A shaped see-through cell must be drawn in the transparent
    /// submesh like a glass cube (and clear glass keep its clear-pane code), or a glass stair renders as a solid block.
    /// Meshed with the real atlas.
    /// </summary>
    public sealed class ShapedGlassEditModeTests
    {
        private const int C = 8; // chunk interior

        private static GameContent LoadContentOrIgnore()
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            return ContentLoader.LoadFromDirectory(dataDir);
        }

        private static ChunkMeshData MeshOneShaped(GameContent content, BlockTextureAtlas atlas, string key, BlockShape shape)
        {
            var def = content.GetBlock(key);
            Assert.IsNotNull(def, $"Block '{key}' missing from content.");
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            chunk.Set(C, C, C, def.NumericId);
            chunk.SetShape(C, C, C, ShapeCode.Pack(shape, 0));

            BlockId World(int x, int y, int z) =>
                x >= 0 && y >= 0 && z >= 0 &&
                x < WorldConstants.ChunkSize && y < WorldConstants.ChunkSize && z < WorldConstants.ChunkSize
                    ? chunk.Get(x, y, z)
                    : BlockId.Air;

            return ChunkMesher.BuildGeometry(chunk, content, World, atlas);
        }

        private static void WithAtlas(System.Action<GameContent, BlockTextureAtlas> body)
        {
            var content = LoadContentOrIgnore();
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

        [TestCase("glass")]
        [TestCase("glass_clear")]
        public void AShapedGlassStair_IsDrawnSeeThrough(string key)
        {
            WithAtlas((content, atlas) =>
            {
                var data = MeshOneShaped(content, atlas, key, BlockShape.Stairs);
                Assert.That(data.TransparentTris.Count, Is.GreaterThan(0), $"a {key} stair belongs to the transparent submesh");
                Assert.That(data.OpaqueTris.Count, Is.EqualTo(0), $"no face of a {key} stair may be drawn opaque");
            });
        }

        [Test]
        public void AClearGlassStair_KeepsTheClearPaneCode()
        {
            WithAtlas((content, atlas) =>
            {
                var data = MeshOneShaped(content, atlas, "glass_clear", BlockShape.Stairs);
                foreach (int i in data.TransparentTris)
                {
                    Assert.That(data.LeafUv[i].x, Is.EqualTo(-1f), "clear glass is marked by leaf code -1, like the clear cube");
                }
            });
        }

        [Test]
        public void AShapedStoneStair_StaysOpaque()
        {
            WithAtlas((content, atlas) =>
            {
                var data = MeshOneShaped(content, atlas, "stone", BlockShape.Stairs);
                Assert.That(data.OpaqueTris.Count, Is.GreaterThan(0), "control: an opaque material still meshes opaque");
                Assert.That(data.TransparentTris.Count, Is.EqualTo(0));
            });
        }

        /// <summary>A pane in the wall between a lit room and the open air: its faces toward the open show the lamp light of the room
        /// behind them, its faces toward the room none. A shaped pane follows the cube's rule.</summary>
        [TestCase(BlockShape.Cube)]
        [TestCase(BlockShape.Slab)]
        [TestCase(BlockShape.Stairs)]
        [TestCase(BlockShape.Sphere)]
        public void APaneOfALitRoom_ShinesOutward_AndStaysPlainGlassInside(BlockShape shape)
        {
            WithAtlas((content, atlas) =>
            {
                var chunk = LitRoomWithAPane(content, shape);
                BlockId World(int x, int y, int z) =>
                    x >= 0 && y >= 0 && z >= 0 &&
                    x < WorldConstants.ChunkSize && y < WorldConstants.ChunkSize && z < WorldConstants.ChunkSize
                        ? chunk.Get(x, y, z)
                        : BlockId.Air;

                var data = ChunkMesher.BuildGeometry(chunk, content, World, atlas);
                int outward = 0, inward = 0;
                foreach (int i in data.TransparentTris)
                {
                    float toOpen = data.Normals[i].x; // the room lies toward -X
                    if (toOpen > 0.5f)
                    {
                        outward++;
                        Assert.That(data.BlockLight[i].magnitude, Is.GreaterThan(0.05f), $"{shape}: the lit room must show at {data.Verts[i]}");
                    }
                    else if (toOpen < -0.5f)
                    {
                        inward++;
                        Assert.That(data.BlockLight[i].magnitude, Is.LessThan(1e-6f), $"{shape}: no lamp behind the pane at {data.Verts[i]}");
                    }
                }

                Assert.That(outward, Is.GreaterThan(0), $"{shape}: a face toward the open");
                Assert.That(inward, Is.GreaterThan(0), $"{shape}: a face toward the room");
            });
        }

        /// <summary>A stone hut with a lamp in it and one pane at the chunk's centre, in the wall toward +X.</summary>
        private static ChunkData LitRoomWithAPane(GameContent content, BlockShape shape)
        {
            var stone = content.GetBlock("stone").NumericId;
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            for (int x = C - 6; x <= C; x++)
            {
                for (int y = C - 3; y <= C + 3; y++)
                {
                    for (int z = C - 3; z <= C + 3; z++)
                    {
                        bool wall = x == C - 6 || x == C || Mathf.Abs(y - C) == 3 || Mathf.Abs(z - C) == 3;
                        if (wall)
                        {
                            chunk.Set(x, y, z, stone);
                        }
                    }
                }
            }

            chunk.Set(C - 4, C, C, content.GetBlock("light_white").NumericId);
            chunk.Set(C, C, C, content.GetBlock("glass").NumericId);
            if (shape != BlockShape.Cube)
            {
                chunk.SetShape(C, C, C, ShapeCode.Pack(shape, 0));
            }

            return chunk;
        }
    }
}
