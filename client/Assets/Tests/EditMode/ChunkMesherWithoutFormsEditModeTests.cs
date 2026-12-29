// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.World;
using NUnit.Framework;
using UnityEngine;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>#4808: what the mesher does for building forms leaves a chunk without them alone. The corner points, the triangles and
    /// the collision mesh of three small chunks, pinned before that change (places in thousandths, so no machine rounds them
    /// differently; the texture places depend on the atlas and are pinned elsewhere).</summary>
    public sealed class ChunkMesherWithoutFormsEditModeTests : FormMeshFixture
    {
        private static ulong HashOf(ChunkMeshData data)
        {
            ulong h = 14695981039346656037UL;
            void Add(int value) => h = (h ^ (uint)value) * 1099511628211UL;
            void AddPlace(Vector3 v)
            {
                Add(Mathf.RoundToInt(v.x * 1000f));
                Add(Mathf.RoundToInt(v.y * 1000f));
                Add(Mathf.RoundToInt(v.z * 1000f));
            }

            data.Verts.ForEach(AddPlace);
            data.ColliderVerts.ForEach(AddPlace);
            foreach (var tris in new[] { data.OpaqueTris, data.TransparentTris, data.ColliderTris })
            {
                Add(tris.Count);
                tris.ForEach(Add);
            }

            return h;
        }

        private static Scene House()
        {
            var scene = Ground();
            for (int x = 4; x < 12; x++)
            for (int y = 4; y < 8; y++)
            for (int z = 4; z < 11; z++)
            {
                bool wall = x == 4 || x == 11 || z == 4 || z == 10;
                bool door = z == 4 && x == 7 && y < 6;
                if (y == 7 || (wall && !door))
                {
                    scene.Put(x, y, z, y == 5 && x == 9 ? "glass" : y == 7 ? "wood_planks" : "bricks");
                }
            }

            return scene;
        }

        private static Scene Ground()
        {
            var scene = new Scene();
            for (int x = 0; x < 32; x++)
            for (int z = 0; z < 16; z++)
            {
                for (int y = 0; y < 4; y++)
                {
                    scene.Put(x, y, z, y == 3 && x > 12 && z > 12 ? "water" : "stone");
                }
            }

            return scene;
        }

        private static Scene Steps()
        {
            var scene = new Scene();
            for (int x = 0; x < 32; x++)
            for (int z = 0; z < 16; z++)
            for (int y = 0; y < 2 + ((x * 5 + z * 3) % 7); y++)
            {
                scene.Put(x, y, z, y % 2 == 0 ? "stone" : "iron_wall");
            }

            return scene;
        }

        [TestCase("ground", 3347, 7368471520761920859UL)]
        [TestCase("house", 4815, 14943388809338652183UL)]
        [TestCase("steps", 19010, 6140039510586183208UL)]
        public void AChunkWithoutForms_IsTheSameAsBefore(string which, int count, ulong hash)
        {
            var data = (which == "ground" ? Ground() : which == "house" ? House() : Steps()).Build();
            Assert.That((data.Verts.Count, HashOf(data)), Is.EqualTo((count, hash)));
            data.Release();
        }
    }
}
