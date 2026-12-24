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
    /// #4358 — the chamfer strip along a block edge cuts the corner off its cube. Where the strip ended flush against a
    /// covering neighbour (a block standing on a floor), the cut left a small right triangle of the neighbour's face
    /// uncovered, and the neighbour does not draw that face: the camera's background showed through — bright triangles
    /// at the foot of block edges, most visible in a dark cave. A cap triangle in the neighbour's plane closes the cut.
    /// It must not appear where the neighbour carries the same chamfer on (a column of blocks): there the strips meet.
    /// </summary>
    public sealed class ChunkMesherBevelCapEditModeTests
    {
        private const int FloorY = 4;
        private const int PillarX = 7, PillarZ = 7;

        private static GameContent LoadContentOrIgnore()
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            return ContentLoader.LoadFromDirectory(dataDir);
        }

        [Test]
        public void ABlockOnAFloor_ClosesTheCutAtTheFootOfEachEdge()
        {
            // One stone block on a stone floor: its four upright edges end on the floor.
            Assert.That(CapsInPlane(pillarHeight: 1, planeY: FloorY + 1), Is.EqualTo(4),
                "each upright edge of a block standing on a floor needs one cap where it meets the floor");
        }

        [Test]
        public void AColumnOfBlocks_HasNoCapBetweenItsBlocks_AndStillOneAtItsFoot()
        {
            // Two stone blocks on top of each other: the strips of the lower and the upper block meet, so nothing is
            // open between them — a cap there would stand in the edge as a fin.
            Assert.That(CapsInPlane(pillarHeight: 2, planeY: FloorY + 2), Is.EqualTo(0),
                "the strips of two stacked blocks meet; there is no cut to close between them");
            Assert.That(CapsInPlane(pillarHeight: 2, planeY: FloorY + 1), Is.EqualTo(4),
                "the column still stands on the floor");
        }

        [Test]
        public void TheTopOfABlock_NeedsNoCap()
        {
            // The strip's upper end meets the block's own corner triangle (the top face is open).
            Assert.That(CapsInPlane(pillarHeight: 1, planeY: FloorY + 2), Is.EqualTo(0));
        }

        /// <summary>A block between two rooms that meet only at its edges: room A at its sides toward -X and -Z, with a lamp, room B at
        /// its sides toward +X and +Z, dark or open to the sky. Each upright strip carries the light of the room it stands in —
        /// one light for the whole block drew black edges in the lit room, or the day in the covered one.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void AStripBetweenTwoFaces_TakesTheLightOfItsOwnRoom(bool dayInRoomB)
        {
            var content = LoadContentOrIgnore();
            var chunk = BlockBetweenTwoRooms(content, dayInRoomB);
            int n = WorldConstants.ChunkSize;
            var stone = content.GetBlock("stone").NumericId;
            BlockId World(int x, int y, int z) =>
                y >= n ? BlockId.Air : x >= 0 && y >= 0 && z >= 0 && x < n && z < n ? chunk.Get(x, y, z) : stone;

            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            var data = ChunkMesher.BuildGeometry(chunk, content, World, atlas);
            try
            {
                var (skyA, lampA) = StripLight(data, -1f, -1f);
                var (skyB, lampB) = StripLight(data, 1f, 1f);
                Assert.That(lampA, Is.GreaterThan(0.05f), "the strip in the lit room must carry its lamp's light");
                Assert.That(lampB, Is.LessThan(1e-6f), "no lamp reaches the strip in the other room");
                Assert.That(skyB, Is.EqualTo(dayInRoomB ? 1f : 0f).Within(1e-4f));
                Assert.That(skyA, Is.LessThan(0.6f), "the covered room's strip must not carry the open sky of the other room");
            }
            finally
            {
                data.Release();
                Object.DestroyImmediate(atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        /// <summary>A chunk of stone with the two rooms dug into it, one block high; <paramref name="dayInRoomB"/> takes the roof off B.</summary>
        private static ChunkData BlockBetweenTwoRooms(GameContent content, bool dayInRoomB)
        {
            var stone = content.GetBlock("stone").NumericId;
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            for (int x = 0; x < WorldConstants.ChunkSize; x++)
            {
                for (int y = 0; y < WorldConstants.ChunkSize; y++)
                {
                    for (int z = 0; z < WorldConstants.ChunkSize; z++)
                    {
                        bool block = x == PillarX && z == PillarZ;
                        bool roomA = y == FloorY + 1 && x > PillarX - 3 && x <= PillarX && z > PillarZ - 3 && z <= PillarZ;
                        bool roomB = (y == FloorY + 1 || (dayInRoomB && y > FloorY)) && x >= PillarX && x < PillarX + 3 && z >= PillarZ && z < PillarZ + 3;
                        if (block || !(roomA || roomB))
                        {
                            chunk.Set(x, y, z, stone);
                        }
                    }
                }
            }

            chunk.Set(PillarX - 2, FloorY + 1, PillarZ - 2, content.GetBlock("light_white").NumericId);
            return chunk;
        }

        /// <summary>The daylight and the lamp light on the block's upright chamfer strip that faces (dx, dz).</summary>
        private static (float Sky, float Lamp) StripLight(ChunkMeshData data, float dx, float dz)
        {
            var toward = new Vector3(dx, 0f, dz).normalized;
            var middle = new Vector3(PillarX + 0.5f, FloorY + 1.5f, PillarZ + 0.5f);
            foreach (int i in data.OpaqueTris)
            {
                var off = data.Verts[i] - middle;
                bool onBlock = Mathf.Max(Mathf.Abs(off.x), Mathf.Max(Mathf.Abs(off.y), Mathf.Abs(off.z))) < 0.5001f;
                if (onBlock && Vector3.Dot(data.Normals[i], toward) > 0.99f)
                {
                    return (data.SkyUv[i].x, data.BlockLight[i].magnitude);
                }
            }

            Assert.Fail($"no chamfer strip toward ({dx}, {dz})");
            return default;
        }

        /// <summary>Meshes a stone floor with a stone column of <paramref name="pillarHeight"/> blocks on it and counts
        /// the cap triangles in the horizontal plane <paramref name="planeY"/>: flat triangles inside the column's
        /// footprint with both legs one chamfer width long.</summary>
        private static int CapsInPlane(int pillarHeight, int planeY)
        {
            var content = LoadContentOrIgnore();
            var stone = content.GetBlock("stone");
            Assert.IsNotNull(stone, "Block 'stone' missing from content.");

            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            for (int x = 1; x < WorldConstants.ChunkSize - 1; x++)
            {
                for (int z = 1; z < WorldConstants.ChunkSize - 1; z++)
                {
                    chunk.Set(x, FloorY, z, stone.NumericId);
                }
            }

            for (int h = 1; h <= pillarHeight; h++)
            {
                chunk.Set(PillarX, FloorY + h, PillarZ, stone.NumericId);
            }

            BlockId World(int x, int y, int z) =>
                x >= 0 && y >= 0 && z >= 0 &&
                x < WorldConstants.ChunkSize && y < WorldConstants.ChunkSize && z < WorldConstants.ChunkSize
                    ? chunk.Get(x, y, z)
                    : BlockId.Air;

            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            var data = ChunkMesher.BuildGeometry(chunk, content, World, atlas);
            try
            {
                float capArea = ChunkMesher.BevelAmount * ChunkMesher.BevelAmount * 0.5f;
                int caps = 0;
                var tris = data.OpaqueTris;
                for (int t = 0; t + 2 < tris.Count; t += 3)
                {
                    Vector3 a = data.Verts[tris[t]], b = data.Verts[tris[t + 1]], c = data.Verts[tris[t + 2]];
                    if (!InFootprint(a, planeY) || !InFootprint(b, planeY) || !InFootprint(c, planeY))
                    {
                        continue;
                    }

                    float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                    if (Mathf.Abs(area - capArea) < capArea * 0.05f)
                    {
                        caps++;
                    }
                }

                return caps;
            }
            finally
            {
                data.Release();
                Object.DestroyImmediate(atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        /// <summary>A vertex in the plane <paramref name="planeY"/> inside the column's footprint.</summary>
        private static bool InFootprint(Vector3 v, int planeY)
            => Mathf.Abs(v.y - planeY) < 1e-4f
               && v.x >= PillarX - 1e-4f && v.x <= PillarX + 1f + 1e-4f
               && v.z >= PillarZ - 1e-4f && v.z <= PillarZ + 1f + 1e-4f;
    }
}
