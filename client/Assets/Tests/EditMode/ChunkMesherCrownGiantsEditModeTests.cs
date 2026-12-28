// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// #4729: the giant trees in the mesher, on trees the world generator builds. Which one is a giant conifer and gets boughs and
    /// a spire, what its form costs in triangles, and which preset records the open leaf faces for the tufts.
    /// </summary>
    public sealed class ChunkMesherCrownGiantsEditModeTests
    {
        private const byte Leaf = 0, Bough = 1, Spire = 2; // BlockShapeGeometry.CrownForm*, internal to the client
        private static readonly Vector3i Root = new Vector3i(24, 40, 24);

        private GameContent _content;
        private BlockTextureAtlas _atlas;

        [OneTimeSetUp]
        public void Load()
        {
            _content = ChunkMesherGoldenEditModeTests.LoadContentOrIgnore();
            LogAssert.ignoreFailingMessages = true; // textures a headless editor cannot load
            _atlas = new BlockTextureAtlas(_content);
        }

        [OneTimeTearDown]
        public void Unload()
        {
            LookProbe.GiantBoughsOff = false;
            Object.DestroyImmediate(_atlas?.NormalTexture);
            Object.DestroyImmediate(_atlas?.Texture);
            LogAssert.ignoreFailingMessages = false;
        }

        /// <summary>A world of air with some cells in it.</summary>
        private sealed class Cells
        {
            public readonly Dictionary<ChunkCoord, ChunkData> Chunks = new Dictionary<ChunkCoord, ChunkData>();

            public BlockId Get(int x, int y, int z)
                => Chunks.TryGetValue(WorldConstants.WorldToChunk(new Vector3i(x, y, z)), out var c) ? c.Get(x & 15, y & 15, z & 15) : BlockId.Air;

            public bool Edited(int x, int y, int z)
                => Chunks.TryGetValue(WorldConstants.WorldToChunk(new Vector3i(x, y, z)), out var c) && c.IsEditedLocal(WorldConstants.LocalIndex(x & 15, y & 15, z & 15));

            public void Put(int x, int y, int z, BlockId id, bool placed = false)
            {
                var at = WorldConstants.WorldToChunk(new Vector3i(x, y, z));
                if (!Chunks.TryGetValue(at, out var c))
                {
                    Chunks[at] = c = new ChunkData(at);
                }

                c.Set(x & 15, y & 15, z & 15, id);
                if (placed)
                {
                    c.MarkEditedLocal(WorldConstants.LocalIndex(x & 15, y & 15, z & 15));
                }
            }
        }

        private BlockId Id(string key) => new BlockId(ChunkMesherGoldenEditModeTests.IdOf(_content, key));

        /// <summary>One giant tree from the generator's own builder (WorldGenerator.BuildGiantTreeForTest), standing on <see cref="Root"/>.</summary>
        private Cells Tree(string shape, double size, int hash = 5, bool placed = false)
        {
            var build = typeof(WorldGenerator).GetMethod("BuildGiantTreeForTest", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(build, "WorldGenerator.BuildGiantTreeForTest not found");
            var kind = System.Enum.Parse(build.GetParameters()[0].ParameterType, shape);
            var world = new Cells();
            BlockId log = Id(TreeWood.GiantLogKey), leaves = Id(TreeFoliage.GiantLeavesKey);
            foreach (var (dx, dy, dz, isLog) in (List<(int, int, int, bool)>)build.Invoke(null, new object[] { kind, size, hash }))
            {
                if (world.Get(Root.X + dx, Root.Y + dy, Root.Z + dz).IsAir) // the trunk comes first, the rest only fills air
                {
                    world.Put(Root.X + dx, Root.Y + dy, Root.Z + dz, isLog ? log : leaves, placed);
                }
            }

            return world;
        }

        /// <summary>What all chunks of a world mesh to, in numbers.</summary>
        private sealed class Meshed
        {
            public int Triangles, Boughs, Spires, OpenLeaves, FormedOpen;
            public readonly List<Vector3i> Formed = new List<Vector3i>();
            public readonly List<CrownCell> Crowns = new List<CrownCell>();
            public ulong Geometry = ChunkMesherGoldenEditModeTests.FnvOffset, Records = ChunkMesherGoldenEditModeTests.FnvOffset;
        }

        private Meshed Mesh(Cells world, QualityPreset tier, bool boughs = true)
        {
            var all = new Meshed();
            LookProbe.GiantBoughsOff = !boughs;
            using (new ChunkMesherTierGoldenEditModeTests.TierScope(tier, true))
            {
                var coords = new List<ChunkCoord>(world.Chunks.Keys);
                coords.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.Z.CompareTo(b.Z));
                foreach (var coord in coords)
                {
                    var data = ChunkMesher.BuildGeometry(world.Chunks[coord], _content, world.Get, _atlas,
                        floraTint: _ => new Color(0.2f, 0.6f, 0.2f), worldEdited: world.Edited);
                    Count(all, data, WorldConstants.ChunkOrigin(coord));
                    data.Release();
                }
            }

            LookProbe.GiantBoughsOff = false;
            return all;
        }

        private static void Count(Meshed all, ChunkMeshData data, Vector3i origin)
        {
            all.Triangles += data.OpaqueTris.Count / 3;
            all.Geometry = ChunkMesherGoldenEditModeTests.Mix(all.Geometry, ChunkMesherGoldenEditModeTests.HashData(data));
            all.Records = ChunkMesherGoldenEditModeTests.Mix(all.Records, ChunkMesherTierGoldenEditModeTests.HashRecords(data));
            foreach (var c in data.CrownCells)
            {
                all.Crowns.Add(c);
                all.Boughs += c.Form == Bough ? 1 : 0;
                all.Spires += c.Form == Spire ? 1 : 0;
                all.OpenLeaves += c.Form == Leaf && c.OpenFaces != 0 ? 1 : 0;
                all.FormedOpen += c.Form != Leaf && c.OpenFaces != 0 ? 1 : 0;
                if (c.Form != Leaf)
                {
                    all.Formed.Add(new Vector3i(origin.X + (int)c.Local.x, origin.Y + (int)c.Local.y, origin.Z + (int)c.Local.z));
                }
            }
        }

        private int TopOf(Cells world)
        {
            var log = Id(TreeWood.GiantLogKey);
            int y = Root.Y + 1;
            while (world.Get(Root.X, y + 1, Root.Z).Value == log.Value)
            {
                y++;
            }

            return y;
        }

        [Test]
        public void AGiantConifer_WearsBoughsAndOneSpire([Values(3.0, 4.0, 5.0)] double size, [Values(QualityPreset.Medium, QualityPreset.High)] QualityPreset tier)
        {
            var world = Tree("Conifer", size);
            var meshed = Mesh(world, tier);
            Assert.AreEqual(1, meshed.Spires, "one spire closes the cone");
            Assert.Greater(meshed.Boughs, 150);
            int top = TopOf(world);
            Assert.Contains(new Vector3i(Root.X, top + 2, Root.Z), meshed.Formed, "the spire stands in the upper leaf cell on the axis");
            var leaves = Id(TreeFoliage.GiantLeavesKey);
            foreach (var cell in meshed.Formed.FindAll(c => world.Get(c.X, c.Y, c.Z).Value == leaves.Value)) // the skin only: beside a bough there is air on the side away from the trunk
            {
                int dx = cell.X - Root.X, dz = cell.Z - Root.Z;
                Assert.IsTrue(world.Get(cell.X + System.Math.Sign(dx), cell.Y, cell.Z).IsAir || world.Get(cell.X, cell.Y, cell.Z + System.Math.Sign(dz)).IsAir
                    || (dx == 0 && dz == 0), $"a bough inside the crown at {cell}");
            }
        }

        [Test]
        public void TheOtherGiants_KeepTheirLeafCubes([Values("Broadleaf", "Jungle")] string shape, [Values(3.0, 4.0, 5.0)] double size, [Values(0, 5, 14)] int hash)
        {
            var meshed = Mesh(Tree(shape, size, hash), QualityPreset.High);
            Assert.IsEmpty(meshed.Formed, "a hollow crown is no cone");
            Assert.IsNotEmpty(meshed.Crowns);
        }

        [Test]
        public void WhatAPlayerBuiltOfGiantLeaves_StaysCubes()
        {
            Assert.IsEmpty(Mesh(Tree("Conifer", 4.0, placed: true), QualityPreset.High).Formed, "a conifer rebuilt block by block");

            var hut = new Cells(); // a wall and a floor of leaves beside no trunk at all
            for (int i = 0; i < 40; i++)
            {
                hut.Put(20 + (i % 8), 40 + (i / 8), 20, Id(TreeFoliage.GiantLeavesKey), placed: true);
                hut.Put(20 + (i % 8), 40, 20 + (i / 8), Id(TreeFoliage.GiantLeavesKey), placed: true);
            }

            Assert.IsEmpty(Mesh(hut, QualityPreset.High).Formed);

            var world = Tree("Conifer", 4.0); // and one leaf put back into a wild tree
            var wild = Mesh(world, QualityPreset.High);
            var cell = wild.Formed.Find(c => (c.X != Root.X || c.Z != Root.Z) && !world.Get(c.X, c.Y, c.Z).IsAir);
            world.Put(cell.X, cell.Y, cell.Z, Id(TreeFoliage.GiantLeavesKey), placed: true);
            var touched = Mesh(world, QualityPreset.High);
            Assert.IsFalse(touched.Formed.Contains(cell), "a placed leaf became a bough");
            Assert.AreEqual(wild.Boughs - 1, touched.Boughs);
        }

        /// <summary>A tunnel to the middle of the trunk: the boughs above and below it stay (the rule itself: GiantTrunkFinderTests).</summary>
        [Test]
        public void ATunnelToTheAxis_LeavesTheBoughsAroundIt([Values(3.0, 4.0, 5.0)] double size, [Values(12, 18, 23)] int height)
        {
            var world = Tree("Conifer", size);
            var wild = Mesh(world, QualityPreset.High);
            for (int dx = -12; dx <= 0; dx++)
            {
                world.Put(Root.X + dx, Root.Y + height, Root.Z, BlockId.Air);
                world.Put(Root.X + dx, Root.Y + height + 1, Root.Z, BlockId.Air);
            }

            var dug = Mesh(world, QualityPreset.High);
            Assert.AreEqual(1, dug.Spires);
            foreach (var cell in wild.Formed)
            {
                bool tunnel = cell.X <= Root.X && cell.Z == Root.Z && (cell.Y == Root.Y + height || cell.Y == Root.Y + height + 1);
                Assert.IsTrue(tunnel || dug.Formed.Contains(cell), $"the bough at {cell} became a cube");
            }
        }

        [Test]
        public void ALeafCutFromTheBareTrunk_GrowsNoBoughInItsPlace([Values(3.0, 4.0, 5.0)] double size)
        {
            var world = Tree("Conifer", size);
            int top = TopOf(world), side = Root.X - ((int)size / 2) - 1, cut = 0;
            for (int y = top - 8; y <= top; y++)
            {
                if (world.Get(side, y, Root.Z).Value == Id(TreeFoliage.GiantLeavesKey).Value)
                {
                    world.Put(side, y, Root.Z, BlockId.Air);
                    Assert.IsFalse(Mesh(world, QualityPreset.High).Formed.Contains(new Vector3i(side, y, Root.Z)), $"{top - y} below the top");
                    cut++;
                }
            }

            Assert.Greater(cut, 2);
        }

        [Test]
        public void LowAndPotato_MeshAGiantConiferAsBefore([Values(QualityPreset.Potato, QualityPreset.Low)] QualityPreset tier)
        {
            var world = Tree("Conifer", 4.0);
            Meshed with = Mesh(world, tier), without = Mesh(world, tier, boughs: false);
            Assert.AreEqual(without.Geometry, with.Geometry);
            Assert.AreEqual(without.Records, with.Records);
            Assert.IsEmpty(with.Crowns);
        }

        /// <summary>The triangles of a whole giant conifer in the chunk meshes and as clusters. The numbers are printed for LOOK.md §6;
        /// the test holds what a tree costs more.</summary>
        [Test]
        public void TheConiferForm_CostsFewTriangles([Values(3.0, 4.0, 5.0)] double size)
        {
            var world = Tree("Conifer", size);
            Meshed cubes = Mesh(world, QualityPreset.High, boughs: false), cone = Mesh(world, QualityPreset.High);
            int nearCubes = NearTriangles(cubes), nearCone = NearTriangles(cone);
            TestContext.WriteLine($"giant conifer, size {size:0}: far {cubes.Triangles} -> {cone.Triangles} triangles, near {nearCubes} -> {nearCone}; "
                + $"{cone.Crowns.Count} crown cells ({cubes.Crowns.Count} before), {cone.Boughs} boughs");
            Assert.Less(cone.Triangles, cubes.Triangles * 1.9f);
            Assert.Less(nearCone, nearCubes * 1.05f);
        }

        /// <summary>What the clusters of these cells draw: two triangles a face of the shared meshes.</summary>
        private static int NearTriangles(Meshed meshed)
        {
            var geometry = typeof(ChunkMesher).Assembly.GetType("BlocksBeyondTheStars.Client.BlockShapeGeometry");
            var form = geometry.GetMethod("CrownForm", BindingFlags.Public | BindingFlags.Static);
            var cluster = geometry.GetMethod("CrownCluster", BindingFlags.Public | BindingFlags.Static);
            int sum = 0;
            foreach (var c in meshed.Crowns)
            {
                object faces = c.Form != Leaf ? form.Invoke(null, new object[] { (int)c.Form, (int)c.Variant })
                    : cluster.Invoke(null, new object[] { (int)((uint)c.Hash % (c.Inner ? 6u : 12u)), c.Inner, 0 });
                sum += ((ICollection)faces).Count * 2;
            }

            return sum;
        }

        [Test]
        public void OnlyMedium_RecordsTheOpenLeafFacesForTheTufts([Values("Broadleaf", "Conifer")] string shape)
        {
            var world = Tree(shape, 4.0);
            Meshed medium = Mesh(world, QualityPreset.Medium), high = Mesh(world, QualityPreset.High);
            Assert.Greater(medium.OpenLeaves, 100);
            Assert.AreEqual(0, medium.FormedOpen, "a bough has no flat face for a tuft");
            Assert.AreEqual(0, high.OpenLeaves + high.FormedOpen, "High draws no tufts");
            Assert.AreEqual(medium.Geometry, high.Geometry, "the tufts are not in the chunk mesh");
            Assert.AreEqual(medium.Records, high.Records, "nothing else differs");
        }

        [Test]
        public void ALeafInTheOpen_HasSixOpenFaces_AndOneOnTheGroundFive()
        {
            var world = new Cells();
            world.Put(5, 45, 5, Id(TreeFoliage.LeavesKey));
            world.Put(9, 45, 9, Id(TreeFoliage.LeavesKey));
            world.Put(9, 44, 9, Id("stone"));
            var medium = Mesh(world, QualityPreset.Medium);
            Assert.AreEqual(2, medium.Crowns.Count);
            foreach (var cell in medium.Crowns)
            {
                for (int face = 0; face < 6; face++)
                {
                    bool open = cell.FaceOpen(face, out float sky);
                    Assert.AreEqual(cell.Local.x < 7f || face != 1, open, $"face {face}"); // the mesher's order: up, down, east, west, north, south
                    Assert.IsTrue(!open || face == 1 || sky > 0.9f, "a side under the open sky is lit");
                }
            }
        }

        /// <summary>A change between Medium and High has the chunks meshed again, or Medium would show crowns without tufts.</summary>
        [Test]
        public void MediumAndHigh_HaveTheirOwnMeshTier()
        {
            int Key(QualityPreset tier)
            {
                using (new ChunkMesherTierGoldenEditModeTests.TierScope(tier, true))
                {
                    Assert.AreEqual(tier == QualityPreset.Medium, GameLook.RecordCrownTufts);
                    return GameLook.MeshTierKey;
                }
            }

            Assert.AreNotEqual(Key(QualityPreset.Medium), Key(QualityPreset.High));
        }

        /// <summary>A chunk's tufts are made in small steps, so that a frame can stop between two of them.</summary>
        [Test]
        public void TheTuftsOfAFullChunk_AreMadeInSmallSteps()
        {
            var cells = new List<CrownCell>();
            uint open = 0u;
            for (int face = 0; face < 6; face++)
            {
                open |= CrownCell.OpenFace(face, 1f);
            }

            for (int i = 0; i < 500; i++)
            {
                cells.Add(new CrownCell { Local = new Vector3(i % 16, i / 256, i / 16 % 16), Hash = i * 92837111, OpenFaces = open });
            }

            const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
            var go = new GameObject("tufts");
            try
            {
                var crowns = go.AddComponent<CrownClusters>();
                crowns.Setup(cells, default);
                var tufts = go.AddComponent<CrownTufts>();
                tufts.Setup(crowns);
                Assert.IsTrue(tufts.HasData);
                typeof(CrownTufts).GetMethod("Begin", Hidden).Invoke(tufts, new object[] { Vector3.zero });
                var step = typeof(CrownTufts).GetMethod("Step", Hidden);
                var drawn = typeof(CrownTufts).GetField("_drawn", Hidden);
                int steps = 1;
                while (!(bool)step.Invoke(tufts, null))
                {
                    Assert.AreEqual(0, ((ICollection)drawn.GetValue(tufts)).Count, "half a chunk is shown");
                    Assert.Less(++steps, 100, "the work never ends");
                }

                Assert.AreEqual(3000, Faces(drawn.GetValue(tufts)), "a tuft on every open face");
                Assert.GreaterOrEqual(steps, 3000 / 262); // 256 faces and the rest of a cell

                tufts.Setup(crowns); // the chunk was meshed again: the old tufts stay until the new ones are done
                Assert.AreEqual(3000, Faces(drawn.GetValue(tufts)));
                crowns.Setup(null, default);
                tufts.Setup(crowns);
                Assert.IsFalse(tufts.HasData);
                Assert.AreEqual(0, ((ICollection)drawn.GetValue(tufts)).Count, "a chunk without crowns keeps nothing");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static int Faces(object parts)
        {
            int sum = 0;
            foreach (object part in (IEnumerable)parts)
            {
                object batch = part.GetType().GetField("Item2").GetValue(part);
                sum += (int)batch.GetType().GetProperty("Count").GetValue(batch);
            }

            return sum;
        }
    }
}
