// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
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
    /// Golden checksums of the chunk mesher's output (#1528): a deterministic synthetic world — terrain, caves,
    /// water and lava, glass, foliage, cross-plants, solid flora, props, ladders, hull plates, light blocks,
    /// shaped blocks — is meshed with the real atlas for three stacked chunks (deep, surface, sky), and every
    /// output list plus the packed GPU vertex stream is hashed. The pinned values come from the mesher as it
    /// was before the #1528 refactor (fixed neighbourhood, trait table, dense scratch), so any later change to
    /// the mesher must either reproduce them bit for bit or consciously re-pin — the same contract the world-gen
    /// goldens (#1503) give the generator.
    /// </summary>
    public sealed class ChunkMesherGoldenEditModeTests
    {
        internal const ulong FnvOffset = 14695981039346656037UL;
        private const ulong FnvPrime = 1099511628211UL;

        // Pinned 2026-09-04 from the pre-#1528 mesher (Windows, Unity 6000.4.9f1). 0 = not pinned yet: the test
        // then fails with the value to paste here. Re-pinned 2026-09-15 on purpose: built-in forms carry
        // proportional UVs and texture slots (#1900), and plants/props standing in water draw their cell's water (#1902).
        // Re-pinned 2026-10-05 (#2312): the synthetic world is built from block IDS, and ids follow the sorted block
        // keys — every block added since September shifted them, so the same scene meshed different blocks. Nothing in
        // the mesher changed (vertex and triangle counts are unchanged); when this fails right after a block was added
        // or removed, that is the cause, and re-pinning is the fix. Verified stable across two runs on 10-04 and 10-05.
        // Re-pinned 2026-10-13 (#2519): TEXCOORD2.x became a cutout code (1 crown, 2 rigid torch/lantern, 3 cross plant,
        // 4 plant under water); only the surface chunk carries those blocks, so only its checksum moved.
        // Re-pinned 2026-10-16 (#2683): stale since the guardian bay block (#2635, 2026-10-15) shifted the ids again —
        // that is why the deep chunk moved too — and this world stamps random shapes onto torch/lantern cells, which
        // since #2683 cull their neighbours like an unshaped light (a light's descriptor is its mount, not a form).
        // Re-pinned 2026-10-21 (#2881): opaque faces bake their coloured block light per corner, so the lit surface chunk
        // moved; the deep chunk was already stale from the ids alone — 18 blocks came with texture and tree variety
        // (#2840, #2871), and the pre-#2881 mesher gives the same new deep value (its lamp is walled into rock and lights
        // nothing). The sky chunk is empty and unchanged.
        // Re-pinned 2026-10-28 (#2984): both chunks were stale on main already from the ids alone (the giant mahogany and
        // the seven sapling blocks, #2968/#2977–#2980: main's mesher gives deep 0xbf001a6f0ba83a81, surface
        // 0x55dfde912240bb51), and see-through solids now keep their collision face toward water, plants and props, so the
        // collider tris of both chunks moved on top of that.
        // Re-pinned 2026-10-30 (#3005): the pumpkin block shifted the ids again (flora_pumpkin sorts before the crops), so
        // the synthetic world is built from other blocks; the mesher's only change is the palette tint of a species with a
        // palette, which none of the synthetic blocks has. The sky chunk is empty and unchanged.
        // Re-pinned 2026-10-30 (#3024): the four festival decorations (gift_box, paper_lantern, diya_lamp, flora_marigold)
        // shifted the ids once more; the mesher itself did not change. The sky chunk is empty and unchanged.
        // Re-pinned 2026-11-01 (#3055): the tangent of a natural top/bottom face now follows its 90° UV rotation (it stayed
        // on the unrotated U axis), and tufts are strewn on plain cube tops with a skylight of 0.5 or more (not on cave
        // floors). Vertex and triangle counts did not change (15838 / 12876 verts); the sky chunk is empty and unchanged.
        // Re-pinned 2026-11-02 (#3098, #3085): the transport crate shifted the ids and three new tiles (transport crate, its
        // lid, the energy fence's top) moved the atlas slots. Vertex and triangle counts did not change (15838 / 12876 verts).
        // Re-pinned 2026-11-02 (#3119, #3120): only the surface chunk's scatter points moved — no pebbles on stone/sand/snow/
        // basalt any more, and tufts only where the cell above sees the sky straight up. Vertex and triangle counts did not
        // change (15838 / 12876 verts, 6148 + 140 tris); the deep and sky chunks are unchanged.
        // Re-pinned 2026-11-04 (#3174, #3181): five new blocks (the lift gate pair, three plank sorts) shifted the ids and the
        // atlas slots. Vertex and triangle counts did not change (15838 / 12876 verts, 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-11-06 (#3265): the skylight rule (thin cover × nearest opening, wells) changes the baked sky values
        // of covered cells. Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-11-07 (#3334–#3342): the eight Ressaw / G.D.S. ruin blocks shift the block ids and so the atlas slots.
        // Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-11-08 (stale since #3383): the Sounders' new blocks shifted the block ids and atlas slots again.
        // Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-11-11 (#3498): the landmarks' six decoration blocks shifted the block ids and atlas slots again.
        // Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-11-12 (the school club's landmarks): six more building blocks (travertine, blackened sandstone,
        // green copper, three burger layers) shifted the block ids and atlas slots again.
        // Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-11-15 (the lost civilizations, #3644/#3645): fifteen more blocks (glyph stones, dark sandstone, the eye,
        // the red fluid, eight mural tiles, two maze stones) shifted the block ids and atlas slots again.
        // Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-11-15 (the abandoned bed, terrain generation 45): one more block shifted the ids and atlas slots;
        // geometry unchanged (the same vertex and triangle counts); sky unchanged.
        // Re-pinned 2026-11-21 (the sky-lights and the other side, #3894): six more blocks (the blue lamp pair, the relay
        // console, the capsule tank pair, the sound block) shifted the block ids and atlas slots again.
        // Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-11-24 (the bush sapling, #4003, on top of the SPS headquarters' four blocks of #3986, which had not
        // been re-pinned): five more blocks shifted the block ids and atlas slots again.
        // Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-11-24 (Mars's red sand and red rock, #4018): two more blocks shifted the block ids and atlas slots.
        // Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-11-29 (the Blast Cube, #4096): one more block shifted the block ids and atlas slots.
        // Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-12-03 (the city services' five machines, #4194–#4198): five more blocks shifted the block ids and
        // atlas slots. Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-12-04 (the city buildings' two machines: the tuning console #4214, the order kiosk #4217): two more
        // blocks shifted the block ids and atlas slots. Geometry did not change (15838 / 12876 verts, 7580 + 306 /
        // 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-12-05 (cut stone and stone bricks #4259, the vehicle workshop #4260): three more blocks shifted
        // the block ids and atlas slots. Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris);
        // sky unchanged.
        // Re-pinned 2026-12-05 (the hives and gems, #4267): seven more blocks (the fan, the two hives, quartz and lapis ore
        // and their blocks) shifted the block ids, and the block band grew from 400 to 512 slots (#4268), which moved the
        // extras band behind it. Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-12-11 (the furnishings, #4332): fifteen more blocks (the cushion, the four furniture lamps and their
        // unlit twins, the stove, fridge, wardrobe, toilet, sink and bathtub) shifted the block ids and atlas slots.
        // Geometry did not change (15838 / 12876 verts, 7580 + 306 / 6148 + 140 tris); sky unchanged.
        // Re-pinned 2026-12-13 (the bevel caps, #4358): a chamfer strip that ends flush against a neighbour without the
        // chamfer gets a triangle that closes the cut. Geometry grew by the caps alone, 3 vertices and 1 opaque triangle
        // each: 1164 caps in the deep chunk, 849 in the surface chunk (19330 / 15423 verts, 8744 + 306 / 6997 + 140 tris).
        // With the caps switched off the mesher reproduces the pins of 2026-12-11 bit for bit; the collider triangles
        // (3316 / 2886) and the sky chunk are unchanged.
        // Re-pinned 2026-12-18 (the wreck signs, #4444 and #4445): six more blocks (the five failing lamps and the alien
        // slime) shifted the block ids and atlas slots. Geometry did not change (19330 / 15423 verts, 8744 + 306 /
        // 6997 + 140 tris, 3316 / 2886 collider tris); sky unchanged.
        // Re-pinned 2026-12-23 (the restaurant and furnishings, #4594): eleven more blocks (four holo computer displays, three
        // lamps with their unlit twins, the light switch) shifted the block ids and atlas slots. Geometry did not change
        // (19330 / 15423 verts, 8744 + 306 / 6997 + 140 tris, 3316 / 2886 collider tris); sky unchanged.
        // Re-pinned 2026-12-24 (the look package): new gloss values of the materials and the light of the chamfers, both vertex
        // data. Geometry did not change (15423 verts, 6997 + 140 tris, 2886 collider tris); deep and sky unchanged. With the
        // changes switched off the mesher reproduces the pins of 2026-12-23 bit for bit.
        // Re-pinned 2026-12-26 (the third look round): six more blocks (the growth forms) shifted the block ids and atlas slots,
        // and a plant's crossed picture states the colour of its body. Geometry did not change (19330 / 15423 verts, 8744 + 306 /
        // 6997 + 140 tris, 3316 / 2886 collider tris); sky unchanged. With the content of 2026-12-25 and the pictures' old colour
        // mode the mesher reproduces the pins of 2026-12-24 bit for bit.
        // Re-pinned 2026-12-26 (water around building forms, #4708): a formed cell the wet rule calls wet draws its water, the water
        // beside it no longer closes toward it, and water under a dry form ends at the surface height. Vertices and transparent
        // triangles went from 19330 / 15423 and 306 / 140 to 19310 / 15411 and 296 / 134; the opaque triangles (8744 / 6997), the
        // collider triangles (3316 / 2886) and the sky chunk are unchanged.
        // Re-pinned 2026-12-28 (the lower layers of open water, #4728): every open side of water is drawn now, where only the top layer
        // was. The deep chunk gained seven sides beside air pockets and dry forms, the surface chunk three; the calm ones among them
        // (seven and two) are there twice, for a view that goes down and one that goes up (19310 / 15411 -> 19366 / 15431 verts,
        // 296 / 134 -> 324 / 144 transparent tris). The opaque triangles (8744 / 6997), the collider triangles (3316 / 2886) and the
        // sky chunk are unchanged.
        // Re-pinned 2026-12-29 (calm tiles and light on formed cells, merged colliders, #4808): hidden faces between equal forms
        // are gone. Deep 19366 -> 18884 verts and 3316 -> 3224 collider tris, surface 15431 -> 15227 and 2886 -> 2854; sky unchanged.
        private static readonly Dictionary<string, ulong> Pinned = new Dictionary<string, ulong>
        {
            ["deep (5,1,7)"] = 0x4746ffc8c5fb4771UL,
            ["surface (5,2,7)"] = 0xbe9215e429f2dcbfUL,
            ["sky (5,3,7)"] = 0xd6a8cf1a27eab505UL,
        };

        internal static GameContent LoadContentOrIgnore()
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            return ContentLoader.LoadFromDirectory(dataDir);
        }

        internal static ushort IdOf(GameContent content, string key)
        {
            var def = content.GetBlock(key);
            Assert.IsNotNull(def, $"Block '{key}' missing from content.");
            return def.NumericId.Value;
        }

        /// <summary>A small deterministic integer hash (the synthetic world's "noise").</summary>
        private static uint H(int x, int y, int z, int salt)
        {
            unchecked
            {
                uint h = 2166136261u ^ (uint)salt;
                h = (h ^ (uint)x) * 16777619u;
                h = (h ^ (uint)y) * 16777619u;
                h = (h ^ (uint)z) * 16777619u;
                h ^= h >> 13;
                h *= 0x5BD1E995u;
                h ^= h >> 15;
                return h;
            }
        }

        private static int SurfaceY(int x, int z)
            => 36 + (int)(H(x >> 2, 0, z >> 2, 1) % 7) + (int)(H(x, 0, z, 2) % 2); // gentle steps, a little roughness

        /// <summary>The synthetic world: one block per cell, purely a function of the world position.</summary>
        internal sealed class SyntheticWorld
        {
            private readonly ushort _stone, _dirt, _grass, _sand, _snow, _basalt, _ironWall, _water, _lava, _glass, _glassClear;
            private readonly ushort _leaves, _log, _fern, _puffball, _torch, _lantern, _ladder, _lightWhite, _flowerPot, _forceField;
            public readonly Dictionary<ChunkCoord, ChunkData> Chunks = new Dictionary<ChunkCoord, ChunkData>();

            public SyntheticWorld(GameContent content)
            {
                _stone = IdOf(content, "stone");
                _dirt = IdOf(content, "dirt");
                _grass = IdOf(content, "grass");
                _sand = IdOf(content, "sand");
                _snow = IdOf(content, "snow");
                _basalt = IdOf(content, "basalt");
                _ironWall = IdOf(content, "iron_wall");
                _water = IdOf(content, "water");
                _lava = IdOf(content, "lava");
                _glass = IdOf(content, "glass");
                _glassClear = IdOf(content, "glass_clear");
                _leaves = IdOf(content, "tree_leaves");
                _log = IdOf(content, "wood_log");
                _fern = IdOf(content, "flora_fern");
                _puffball = IdOf(content, "flora_puffball");
                _torch = IdOf(content, "torch");
                _lantern = IdOf(content, "lantern");
                _ladder = IdOf(content, "ladder");
                _lightWhite = IdOf(content, "light_white");
                _flowerPot = IdOf(content, "flower_pot");
                _forceField = IdOf(content, "force_field");
            }

            public ushort BlockAt(int x, int y, int z)
            {
                int sy = SurfaceY(x, z);
                if (y > sy)
                {
                    if (y == sy + 1)
                    {
                        uint r = H(x, y, z, 3) % 61;
                        if (r == 0) return _fern;
                        if (r == 1) return _puffball;
                        if (r == 2) return _torch;
                        if (r == 3) return _lantern;
                        if (r == 4) return _flowerPot;
                        if (r == 5) return _lightWhite;
                        if (r == 6 && sy < 39) return _water; // a puddle
                    }

                    // a few tree crowns + trunks
                    if (H(x >> 3, 0, z >> 3, 4) % 5 == 0)
                    {
                        int tx = (x & ~7) + 4, tz = (z & ~7) + 4, ty = SurfaceY(tx, tz);
                        if (x == tx && z == tz && y <= ty + 5) return _log;
                        int dx = x - tx, dy = y - (ty + 5), dz = z - tz;
                        if (dx * dx + dy * dy + dz * dz <= 5) return _leaves;
                    }

                    // a glass pane + a force field + a ladder against the tree line
                    if (x == 88 && y <= sy + 3 && z >= 118 && z <= 122) return (z & 1) == 0 ? _glass : _glassClear;
                    if (x == 91 && y <= sy + 2 && z == 120) return _forceField;
                    if (x == 86 && y <= sy + 4 && z == 116) return _ladder;
                    return 0;
                }

                if (y == sy)
                {
                    uint r = H(x, 0, z, 5) % 11;
                    return r < 6 ? _grass : r < 8 ? _dirt : r == 8 ? _sand : r == 9 ? _snow : _basalt;
                }

                if (y >= sy - 3)
                {
                    return H(x, y, z, 6) % 9 == 0 ? _ironWall : _dirt;
                }

                // caves with water and lava pockets, and a glass window in the rock
                uint c = H(x >> 1, y >> 1, z >> 1, 7) % 23;
                if (c == 0) return 0;
                if (c == 1) return y < 20 ? _lava : _water;
                if (c == 2) return _glass;
                return _stone;
            }

            public int ShapeAt(int x, int y, int z)
            {
                // shaped blocks only on solid rock/dirt cells, one in fourteen
                ushort b = BlockAt(x, y, z);
                if (b == 0 || b == _water || b == _lava || H(x, y, z, 8) % 14 != 0)
                {
                    return 0;
                }

                int shape = 1 + (int)(H(x, y, z, 9) % 18); // Slab .. Pot
                return ShapeCode.Pack(shape, (int)(H(x, y, z, 10) % 4));
            }

            public ChunkData ChunkAt(ChunkCoord coord)
            {
                if (Chunks.TryGetValue(coord, out var chunk))
                {
                    return chunk;
                }

                var origin = WorldConstants.ChunkOrigin(coord);
                chunk = new ChunkData(coord);
                for (int x = 0; x < WorldConstants.ChunkSize; x++)
                    for (int y = 0; y < WorldConstants.ChunkSize; y++)
                        for (int z = 0; z < WorldConstants.ChunkSize; z++)
                        {
                            chunk.Set(x, y, z, new BlockId(BlockAt(origin.X + x, origin.Y + y, origin.Z + z)));
                        }

                Chunks[coord] = chunk;
                return chunk;
            }
        }

        internal static ulong Mix(ulong h, ulong value)
        {
            for (int i = 0; i < 8; i++)
            {
                h ^= (value >> (i * 8)) & 0xFF;
                h *= FnvPrime;
            }

            return h;
        }

        internal static ulong MixF(ulong h, float f) => Mix(h, (ulong)(uint)System.BitConverter.SingleToInt32Bits(f));

        internal static ulong HashData(ChunkMeshData d)
        {
            ulong h = FnvOffset;
            foreach (var v in d.Verts) { h = MixF(h, v.x); h = MixF(h, v.y); h = MixF(h, v.z); }
            foreach (int i in d.OpaqueTris) h = Mix(h, (ulong)(uint)i);
            foreach (int i in d.TransparentTris) h = Mix(h, (ulong)(uint)i);
            foreach (int i in d.PaintTris) h = Mix(h, (ulong)(uint)i);
            foreach (int i in d.ColliderTris) h = Mix(h, (ulong)(uint)i);
            foreach (var c in d.Colors) { h = MixF(h, c.r); h = MixF(h, c.g); h = MixF(h, c.b); h = MixF(h, c.a); }
            foreach (var u in d.Uvs) { h = MixF(h, u.x); h = MixF(h, u.y); }
            foreach (var u in d.SkyUv) { h = MixF(h, u.x); h = MixF(h, u.y); }
            foreach (var u in d.LeafUv) { h = MixF(h, u.x); h = MixF(h, u.y); h = MixF(h, u.z); h = MixF(h, u.w); }
            foreach (var v in d.BlockLight) { h = MixF(h, v.x); h = MixF(h, v.y); h = MixF(h, v.z); }
            foreach (var v in d.BlockLightDir) { h = MixF(h, v.x); h = MixF(h, v.y); h = MixF(h, v.z); }
            foreach (var t in d.Tangents) { h = MixF(h, t.x); h = MixF(h, t.y); h = MixF(h, t.z); h = MixF(h, t.w); }
            foreach (var n in d.Normals) { h = MixF(h, n.x); h = MixF(h, n.y); h = MixF(h, n.z); }
            foreach (var v in d.ColliderVerts) { h = MixF(h, v.x); h = MixF(h, v.y); h = MixF(h, v.z); }
            foreach (var s in d.Scatter) { h = MixF(h, s.x); h = MixF(h, s.y); h = MixF(h, s.z); h = MixF(h, s.w); }
            h = MixF(h, d.Bounds.min.x); h = MixF(h, d.Bounds.min.y); h = MixF(h, d.Bounds.min.z);
            h = MixF(h, d.Bounds.max.x); h = MixF(h, d.Bounds.max.y); h = MixF(h, d.Bounds.max.z);
            h = MixF(h, d.ColliderBounds.min.x); h = MixF(h, d.ColliderBounds.min.y); h = MixF(h, d.ColliderBounds.min.z);
            h = MixF(h, d.ColliderBounds.max.x); h = MixF(h, d.ColliderBounds.max.y); h = MixF(h, d.ColliderBounds.max.z);
            var packed = MemoryMarshal.AsBytes(new System.ReadOnlySpan<ChunkMeshData.PackedVertex>(d.Packed, 0, d.PackedCount));
            foreach (byte b in packed) { h ^= b; h *= FnvPrime; }
            h = Mix(h, (ulong)(uint)d.PackedCount);
            return h;
        }

        [Test]
        public void SyntheticWorld_MeshesToThePinnedChecksums()
        {
            var content = LoadContentOrIgnore();
            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var world = new SyntheticWorld(content);
            var atlas = new BlockTextureAtlas(content);
            var failures = new List<string>();
            var report = new List<string>();
            try
            {
                var center = new ChunkCoord(5, 2, 7);
                // the mesher's neighbourhood (GameBootstrap snapshots dx/dz ∈ [-2,2], dy ∈ [-2,4] around the chunk)
                for (int dx = -2; dx <= 2; dx++)
                    for (int dy = -3; dy <= 5; dy++)
                        for (int dz = -2; dz <= 2; dz++)
                        {
                            world.ChunkAt(new ChunkCoord(center.X + dx, center.Y + dy, center.Z + dz));
                        }

                BlockId World(int x, int y, int z)
                    => world.Chunks.TryGetValue(WorldConstants.WorldToChunk(new Vector3i(x, y, z)), out var ch)
                        ? ch.Get(((x % 16) + 16) % 16, ((y % 16) + 16) % 16, ((z % 16) + 16) % 16)
                        : BlockId.Air;
                bool Loaded(int x, int y, int z) => world.Chunks.ContainsKey(WorldConstants.WorldToChunk(new Vector3i(x, y, z)));
                int Shape(int x, int y, int z) => world.ShapeAt(x, y, z);
                Color FloraTint(BlockId id) => new Color(0.2f + (id.Value % 7) * 0.1f, 0.6f, 0.1f + (id.Value % 3) * 0.2f);

                var lights = new List<(Vector3i Pos, int Rgb)>
                {
                    (new Vector3i(82, 40, 114), 0xFFFFFF),
                    (new Vector3i(90, 30, 118), 0xFF4020),
                    (new Vector3i(75, 45, 125), 0x2080FF),
                };

                foreach (var (name, coord) in new[] { ("deep (5,1,7)", new ChunkCoord(5, 1, 7)), ("surface (5,2,7)", center), ("sky (5,3,7)", new ChunkCoord(5, 3, 7)) })
                {
                    var data = ChunkMesher.BuildGeometry(world.ChunkAt(coord), content, World, atlas, FloraTint, null, lights, Shape, null, Loaded);
                    try
                    {
                        ulong actual = HashData(data);
                        report.Add($"{name}: 0x{actual:x16} ({data.Verts.Count} verts, {data.OpaqueTris.Count / 3} opaque + {data.TransparentTris.Count / 3} transparent tris, {data.ColliderTris.Count / 3} collider tris)");
                        ulong pinned = Pinned[name];
                        if (pinned != actual)
                        {
                            failures.Add($"{name}: pinned 0x{pinned:x16}, actual 0x{actual:x16}");
                        }
                    }
                    finally
                    {
                        data.Release();
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }

            TestContext.WriteLine(string.Join("\n", report));
            Assert.IsEmpty(failures, "Mesher output changed:\n" + string.Join("\n", failures) + "\n\n" + string.Join("\n", report));
        }
    }
}
