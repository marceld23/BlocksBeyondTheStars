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
    /// #4519 / #4521 — what the chunk mesher draws for a burning cell where the flame view draws the flames
    /// (<see cref="GameLook.FlameLook"/>): a bed of embers on the block below for something small, the cell's shell in
    /// charred leaves for a crown, a charred cube for a solid block — by the fuel kind the server stamped into the cell
    /// (<see cref="FireFuel"/>) — and the stick without the painted flame for a lit torch. Without the flame look the
    /// classic see-through flame cube and the classic torch stay, vertex for vertex.
    /// Meshed with the real atlas. The burning bodies are the vertices that carry the flame flicker (tint mode 7) on a
    /// tile that is not the fire block's own.
    /// </summary>
    public sealed class ChunkMesherFireEditModeTests
    {
        private const int C = 8; // chunk interior
        private const float FlickerMode = 7f;

        private static GameContent LoadContentOrIgnore()
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            return ContentLoader.LoadFromDirectory(dataDir);
        }

        private static BlockId Id(GameContent content, string key)
        {
            var def = content.GetBlock(key);
            Assert.IsNotNull(def, $"Block '{key}' missing from content.");
            return def.NumericId;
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

        /// <summary>One vertex of the mesh, with what the tests read of it.</summary>
        private struct Vert
        {
            public Vector3 Pos;   // chunk-local
            public Vector2 Uv;
            public float Mode;    // the tint mode
            public float Leaf;    // the cutout code
            public float Glow;    // the emission
            public bool Opaque;   // drawn by the opaque submesh
        }

        private static ChunkData Chunk(GameContent content, params (int X, int Y, int Z, string Key, int Shape)[] cells)
        {
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            foreach (var c in cells)
            {
                chunk.Set(c.X, c.Y, c.Z, Id(content, c.Key));
                if (c.Shape != 0)
                {
                    chunk.SetShape(c.X, c.Y, c.Z, c.Shape);
                }
            }

            return chunk;
        }

        /// <summary>Meshes the chunk as the world streaming does (with the neighbours' shapes) and returns every vertex a
        /// triangle uses.</summary>
        private static List<Vert> Mesh(GameContent content, BlockTextureAtlas atlas, ChunkData chunk, int flameLook)
        {
            bool Inside(int x, int y, int z) =>
                x >= 0 && y >= 0 && z >= 0 && x < WorldConstants.ChunkSize && y < WorldConstants.ChunkSize && z < WorldConstants.ChunkSize;
            BlockId World(int x, int y, int z) => Inside(x, y, z) ? chunk.Get(x, y, z) : BlockId.Air;
            int Shape(int x, int y, int z) => Inside(x, y, z) ? chunk.GetShapeLocal(WorldConstants.LocalIndex(x, y, z)) : 0;

            var data = ChunkMesher.BuildGeometry(chunk, content, World, atlas, worldShape: Shape, flameLook: flameLook);
            try
            {
                var verts = new List<Vert>();
                var seen = new HashSet<int>();
                void Take(List<int> tris, bool opaque)
                {
                    foreach (int i in tris)
                    {
                        if (seen.Add(i))
                        {
                            verts.Add(new Vert
                            {
                                Pos = data.Verts[i], Uv = data.Uvs[i], Mode = data.SkyUv[i].y, Leaf = data.LeafUv[i].x,
                                Glow = data.Colors[i].a, Opaque = opaque,
                            });
                        }
                    }
                }

                Take(data.OpaqueTris, true);
                Take(data.TransparentTris, false);
                return verts;
            }
            finally
            {
                data.Release();
            }
        }

        /// <summary>The atlas cell a texture coordinate lies in (column + row × columns).</summary>
        private static int TileOf(Vector2 uv)
            => Mathf.FloorToInt(uv.x * BlockTextureAtlas.Cols) + (Mathf.FloorToInt(uv.y * BlockTextureAtlas.Rows) * BlockTextureAtlas.Cols);

        /// <summary>The vertices inside the cell (C, C, C).</summary>
        private static List<Vert> InCell(List<Vert> verts)
            => verts.FindAll(v => v.Pos.x >= C - 0.001f && v.Pos.x <= C + 1.001f && v.Pos.y >= C - 0.001f && v.Pos.y <= C + 1.001f
                && v.Pos.z >= C - 0.001f && v.Pos.z <= C + 1.001f);

        /// <summary>The atlas cells <paramref name="verts"/> wear, as one sorted text.</summary>
        private static string Tiles(List<Vert> verts)
        {
            var tiles = new SortedSet<int>();
            foreach (var v in verts)
            {
                tiles.Add(TileOf(v.Uv));
            }

            return string.Join(",", tiles);
        }

        /// <summary>The one atlas cell all of <paramref name="verts"/> wear.</summary>
        private static int OneTile(List<Vert> verts, string what)
        {
            int tile = TileOf(verts[0].Uv);
            foreach (var v in verts)
            {
                Assert.AreEqual(tile, TileOf(v.Uv), $"{what}: all of it wears one tile");
            }

            return tile;
        }

        [Test]
        public void SomethingSmallThatBurns_IsABedOfEmbers_OnTheBlockBelow()
        {
            WithAtlas((content, atlas) =>
            {
                int fireTile = TileOf(atlas.TileUv(Id(content, "fire").Value).center);
                foreach (var kind in new[] { FireFuelKind.Ground, FireFuelKind.Unknown })
                {
                    var chunk = Chunk(content, (C, C - 1, C, "stone", 0), (C, C, C, "fire", FireFuel.Stamp(kind)));
                    var all = Mesh(content, atlas, chunk, GameLook.FlameFire);
                    var bed = all.FindAll(v => Mathf.Approximately(v.Mode, FlickerMode));

                    Assert.IsFalse(all.Exists(v => !v.Opaque), $"{kind}: no see-through flame cube");
                    Assert.AreEqual(4, bed.Count, $"{kind}: one quad of embers and nothing else of the fire cell");
                    Assert.AreNotEqual(fireTile, OneTile(bed, "the ember bed"), "the ember bed is not the flame picture");
                    foreach (var v in bed)
                    {
                        Assert.IsTrue(v.Opaque, "the ember bed is a cutout of the opaque pass");
                        Assert.That(v.Leaf, Is.EqualTo(ChunkMesher.LeafCodeRigid), "a rigid cutout: clipped, never swaying");
                        Assert.That(v.Glow, Is.GreaterThan(0.3f), "the embers glow");
                        Assert.That(v.Pos.y, Is.InRange(C + 0.001f, C + 0.02f), "a hair above the top of the block below");
                        Assert.That(v.Pos.x, Is.InRange((float)C, C + 1f));
                        Assert.That(v.Pos.z, Is.InRange((float)C, C + 1f));
                    }
                }
            });
        }

        [Test]
        public void AFireWithNothingUnderIt_DrawsNoBody()
        {
            WithAtlas((content, atlas) =>
            {
                var chunk = Chunk(content, (C, C, C, "fire", FireFuel.Stamp(FireFuelKind.Ground)));
                var all = Mesh(content, atlas, chunk, GameLook.FlameFire);

                Assert.IsEmpty(all, "a fire in the air is flames only: no ember bed without a block to lie on, and no flame cube");
            });
        }

        [Test]
        public void ABurningCrown_AndABurningBlock_KeepTheirBody_Charred()
        {
            WithAtlas((content, atlas) =>
            {
                int fireTile = TileOf(atlas.TileUv(Id(content, "fire").Value).center);
                var crown = InCell(Mesh(content, atlas, Chunk(content, (C, C, C, "fire", FireFuel.Stamp(FireFuelKind.Crown))), GameLook.FlameFire));
                var block = InCell(Mesh(content, atlas, Chunk(content, (C, C, C, "fire", FireFuel.Stamp(FireFuelKind.Block))), GameLook.FlameFire));

                Assert.AreEqual(24, crown.Count, "a burning crown: the six faces of its shell");
                Assert.AreEqual(24, block.Count, "a burning block: the six faces of its cube");
                int crownTile = OneTile(crown, "the charred crown"), blockTile = OneTile(block, "the charred block");
                Assert.AreNotEqual(fireTile, crownTile, "the charred crown is not the flame picture");
                Assert.AreNotEqual(fireTile, blockTile, "the charred block is not the flame picture");
                Assert.AreNotEqual(crownTile, blockTile, "charred leaves and charcoal are two tiles");
                foreach (var v in crown)
                {
                    Assert.IsTrue(v.Opaque, "the charred crown is drawn by the opaque pass");
                    Assert.That(v.Mode, Is.EqualTo(FlickerMode), "its glow flickers");
                    Assert.That(v.Leaf, Is.EqualTo(ChunkMesher.LeafCodeRigid), "a rigid cutout: the gaps between the leaves are clipped");
                    Assert.That(v.Glow, Is.GreaterThan(0.3f));
                }

                foreach (var v in block)
                {
                    Assert.IsTrue(v.Opaque, "the charred block is drawn by the opaque pass");
                    Assert.That(v.Mode, Is.EqualTo(FlickerMode), "its cracks flicker");
                    Assert.That(v.Leaf, Is.EqualTo(0f), "a closed cube, no cutout");
                    Assert.That(v.Glow, Is.GreaterThan(0.3f));
                }
            });
        }

        [Test]
        public void TwoBurningBlocksSideBySide_DrawNoFaceBetweenThem()
        {
            WithAtlas((content, atlas) =>
            {
                int stamp = FireFuel.Stamp(FireFuelKind.Block);
                var chunk = Chunk(content, (C, C, C, "fire", stamp), (C + 1, C, C, "fire", stamp));
                var all = Mesh(content, atlas, chunk, GameLook.FlameFire);

                Assert.AreEqual(40, all.Count, "two charred cubes share one hidden pair of faces: 2 x 5 faces");
            });
        }

        [Test]
        public void WithoutTheFlameLook_TheClassicFlameCubeStays()
        {
            WithAtlas((content, atlas) =>
            {
                int fireTile = TileOf(atlas.TileUv(Id(content, "fire").Value).center);
                foreach (var kind in new[] { FireFuelKind.Unknown, FireFuelKind.Ground, FireFuelKind.Crown, FireFuelKind.Block })
                {
                    var chunk = Chunk(content, (C, C - 1, C, "stone", 0), (C, C, C, "fire", FireFuel.Stamp(kind)));
                    // The torch's bit alone is not the fire's: the flame cube stays there as well.
                    foreach (int look in new[] { 0, GameLook.FlameTorch | GameLook.FlameLantern | GameLook.FlameCampfire })
                    {
                        var cube = Mesh(content, atlas, chunk, look).FindAll(v => !v.Opaque);

                        Assert.That(cube.Count, Is.GreaterThan(0), $"{kind}, look {look}: the see-through flame cube is drawn");
                        Assert.AreEqual(fireTile, OneTile(cube, "the flame cube"), "it wears the fire block's own tile");
                    }
                }
            });
        }

        [Test]
        public void ALitTorch_WearsItsStick_OnlyWhereItsFlameIsDrawn()
        {
            WithAtlas((content, atlas) =>
            {
                // The light's own vertices are the ones with the rigid cutout code (the stone under it has none).
                List<Vert> Light(string key, int look)
                    => Mesh(content, atlas, Chunk(content, (C, C - 1, C, "stone", 0), (C, C, C, key, 0)), look)
                        .FindAll(v => Mathf.Approximately(v.Leaf, ChunkMesher.LeafCodeRigid));

                var classic = Light("torch", 0);
                var stick = Light("torch", GameLook.FlameTorch);
                var fireOnly = Light("torch", GameLook.FlameFire);

                Assert.That(classic.Count, Is.GreaterThan(0), "the torch renders");
                Assert.AreEqual(classic.Count, stick.Count, "the same crossed cards, only another picture");
                int torchTile = TileOf(atlas.TileUv(Id(content, "torch").Value).center);
                Assert.AreEqual(torchTile, OneTile(classic, "the classic torch"), "the classic torch wears the torch block's own tile");
                Assert.AreNotEqual(torchTile, OneTile(stick, "the torch's stick"), "the stick is a tile of its own");
                Assert.AreEqual(torchTile, OneTile(fireOnly, "the torch"), "the fire's bit alone leaves the torch alone");
                for (int i = 0; i < classic.Count; i++)
                {
                    Assert.AreEqual(classic[i].Pos, stick[i].Pos, "the stick stands where the torch stood");
                    Assert.AreEqual(classic[i].Glow, stick[i].Glow, "and glows as it did");
                }

                // The unlit torch and the lantern keep their tiles under every look.
                int every = GameLook.FlameFire | GameLook.FlameTorch | GameLook.FlameLantern | GameLook.FlameCampfire;
                foreach (string key in new[] { "torch_off", "lantern" })
                {
                    var plain = Light(key, 0);
                    Assert.That(plain.Count, Is.GreaterThan(0), $"'{key}' renders");
                    Assert.AreEqual(Tiles(plain), Tiles(Light(key, every)), $"'{key}' keeps its tiles");
                }
            });
        }
    }
}
