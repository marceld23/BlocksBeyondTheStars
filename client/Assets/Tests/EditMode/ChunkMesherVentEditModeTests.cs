// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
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
    /// #4709 / #4710 — what the mesher makes of a geyser vent beyond the one in the pinned feature world: of which block it opens, that
    /// it stays closed under anything but air, how the shaft gets its dark, and that an ore a player placed beside it is no ground.
    /// </summary>
    public sealed class ChunkMesherVentEditModeTests
    {
        private const int V = 8; // the vent's height, so the ground's top is at 9

        private static void WithAtlas(System.Action<GameContent, BlockTextureAtlas> body)
        {
            var content = ChunkMesherGoldenEditModeTests.LoadContentOrIgnore();
            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            try
            {
                using (new ChunkMesherTierGoldenEditModeTests.TierScope(QualityPreset.Medium, true))
                {
                    body(content, atlas);
                }
            }
            finally
            {
                Object.DestroyImmediate(atlas.NormalTexture);
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        /// <summary>A chunk of dirt up to below the vent, with a vent at (<paramref name="x"/>, 8, 8), a level of
        /// <paramref name="ground"/> around it (empty = the vent stands free) and <paramref name="above"/> on it.</summary>
        private static ChunkData Chunk(GameContent content, string ground, string above = "", int x = 8)
        {
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            for (int cx = 0; cx < 16; cx++)
                for (int cz = 0; cz < 16; cz++)
                {
                    for (int y = 0; y < V; y++)
                    {
                        chunk.Set(cx, y, cz, Id(content, "dirt"));
                    }

                    if (ground != "")
                    {
                        chunk.Set(cx, V, cz, Id(content, ground));
                    }
                }

            chunk.Set(x, V, 8, Id(content, "geyser_vent"));
            if (above != "")
            {
                chunk.Set(x, V + 1, 8, Id(content, above));
            }

            return chunk;
        }

        private static BlockId Id(GameContent content, string key) => new BlockId(ChunkMesherGoldenEditModeTests.IdOf(content, key));

        /// <summary>Meshes the chunk as the planet streaming does. <paramref name="next"/> = a block at (16, 8, 8) in the chunk beside
        /// it, <paramref name="nextPlaced"/> whether a player put it there.</summary>
        private static void Mesh(GameContent content, BlockTextureAtlas atlas, ChunkData chunk, System.Action<ChunkMeshData> check,
            string next = "", bool nextPlaced = false)
        {
            bool Next(int x, int y, int z) => next != "" && x == 16 && y == V && z == 8;
            BlockId World(int x, int y, int z) => Next(x, y, z) ? Id(content, next)
                : x >= 0 && y >= 0 && z >= 0 && x < 16 && y < 16 && z < 16 ? chunk.Get(x, y, z) : BlockId.Air;
            var data = ChunkMesher.BuildGeometry(chunk, content, World, atlas, floraTint: _ => new Color(0.3f, 0.6f, 0.2f),
                worldEdited: (x, y, z) => nextPlaced && Next(x, y, z));
            try
            {
                check(data);
            }
            finally
            {
                data.Release();
            }
        }

        /// <summary>The vertices of the vent in cell (<paramref name="x"/>, 8, 8) between two heights, off the cell's sides.</summary>
        private static List<int> VentVerts(ChunkMeshData d, float low, float high, int x = 8)
        {
            var found = new List<int>();
            for (int i = 0; i < d.Verts.Count; i++)
            {
                var p = d.Verts[i];
                if (p.x > x + 0.1f && p.x < x + 0.9f && p.z > 8.1f && p.z < 8.9f && p.y > low && p.y < high)
                {
                    found.Add(i);
                }
            }

            return found;
        }

        private static List<int> Rim(ChunkMeshData d, int x = 8) => VentVerts(d, V + 1.05f, V + 1.3f, x);

        private static List<int> Shaft(ChunkMeshData d, int x = 8) => VentVerts(d, V + VentForm.Floor - 0.01f, V + 0.95f, x);

        /// <summary>Whether all these vertices show the block's tile, or all of them one of its variants (the vent's cell picks one).</summary>
        private static bool Wears(ChunkMeshData d, BlockTextureAtlas atlas, List<int> verts, BlockId block)
        {
            const float eps = 1e-4f;
            bool Within(Rect tile) => verts.TrueForAll(i => d.Uvs[i].x > tile.xMin - eps && d.Uvs[i].x < tile.xMax + eps
                && d.Uvs[i].y > tile.yMin - eps && d.Uvs[i].y < tile.yMax + eps);
            bool variant = atlas.TryGetVariants(block.Value, out var slots) && System.Array.Exists(slots, s => Within(atlas.TileUv(s)));
            return verts.Count > 0 && (variant || Within(atlas.TileUv(block.Value)));
        }

        [Test]
        public void AVent_OpensInTheGroundItself_AndInEarthUnderPlants() => WithAtlas((content, atlas) =>
        {
            foreach (var (ground, opening) in new[] { ("grass", "dirt"), ("chime_moss", "dirt"), ("snow", "snow"), ("crystal", "crystal") })
            {
                Mesh(content, atlas, Chunk(content, ground), d =>
                {
                    Assert.IsTrue(Wears(d, atlas, Rim(d), Id(content, opening)), $"the rim on {ground} is not of {opening}");
                    Assert.IsTrue(Wears(d, atlas, Shaft(d), Id(content, opening)), $"the shaft in {ground} is not of {opening}");
                });
            }
        });

        [Test]
        public void AVent_StaysClosed_UnderAnythingButAir() => WithAtlas((content, atlas) =>
        {
            Mesh(content, atlas, Chunk(content, "dirt"), d =>
            {
                Assert.IsNotEmpty(Shaft(d));
                Assert.IsFalse(ChunkMesherTierGoldenEditModeTests.VentTopIsWhole(d, 8, V + 1, 8), "the ground still covers the shaft");
            });
            foreach (string above in new[] { "flora_fern", "glass" })
            {
                Mesh(content, atlas, Chunk(content, "dirt", above), d =>
                {
                    Assert.IsEmpty(Shaft(d), "a shaft under " + above);
                    Assert.IsTrue(ChunkMesherTierGoldenEditModeTests.VentTopIsWhole(d, 8, V + 1, 8), "a hole in the ground under " + above);
                });
            }
        });

        /// <summary>The tint is what makes the shaft dark where traced light does not ask for the vertex's daylight.</summary>
        [Test]
        public void TheShaft_IsDrawnDark() => WithAtlas((content, atlas) => Mesh(content, atlas, Chunk(content, "dirt"), d =>
        {
            var shaft = Shaft(d);
            Assert.IsNotEmpty(shaft);
            foreach (int i in shaft) // the floor and the walls' feet
            {
                float tint = VentForm.Tint(d.Verts[i].y - V);
                Assert.AreEqual(2f, d.SkyUv[i].y, 1e-4f, "not the mode that multiplies the tile");
                Assert.AreEqual(0f, d.SkyUv[i].x, 1e-4f, "daylight on the shaft's floor");
                Assert.AreEqual(0f, d.Colors[i].r + d.Colors[i].g + d.Colors[i].a, 1e-4f, "gloss, metal or glow in the shaft");
                Assert.Less((d.LeafUv[i] - new Vector4(0f, tint, tint, tint)).magnitude, 1e-4f);
            }

            var top = VentVerts(d, V + 0.999f, V + 1.001f).FindAll(i => d.SkyUv[i].y == 2f); // the walls' upper ends, among the ground's corners
            Assert.IsNotEmpty(top);
            Assert.IsTrue(top.TrueForAll(i => Mathf.Abs(d.LeafUv[i].y - VentForm.Tint(1f)) < 1e-4f && d.SkyUv[i].x <= 0.5001f), "no fall of the light");
        }));

        /// <summary>#4710: crystal is the ground of some worlds, but one a player set beside a vent on open ground is decoration.</summary>
        [Test]
        public void APlacedCrystal_IsNoGround() => WithAtlas((content, atlas) =>
        {
            foreach (bool placed in new[] { false, true })
            {
                var worn = Id(content, placed ? "dirt" : "crystal");
                var chunk = Chunk(content, "");
                chunk.Set(9, V, 8, Id(content, "crystal"));
                if (placed)
                {
                    chunk.MarkEditedLocal(WorldConstants.LocalIndex(9, V, 8));
                }

                Mesh(content, atlas, chunk, d => Assert.IsTrue(Wears(d, atlas, Rim(d), worn), $"placed: {placed}"));
                Mesh(content, atlas, Chunk(content, "", x: 15), d => Assert.IsTrue(Wears(d, atlas, Rim(d, 15), worn), $"next chunk, placed: {placed}"),
                    "crystal", placed);
            }
        });
    }
}
