// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.World;
using NUnit.Framework;
using UnityEngine;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>#4808: equal slopes, slabs and panels in a row give the collision mesh one long face, and it stays closed.</summary>
    public sealed class ChunkMesherFormColliderEditModeTests : FormMeshFixture
    {
        [Test]
        public void ARoofOfRamps_CollidesWithOneSlope()
        {
            var scene = new Scene();
            for (int x = 4; x < 12; x++)
            {
                scene.Put(x, 4, 5, "wood_planks").Put(x, 5, 5, "bricks", Form(BlockShape.Ramp));
            }

            var data = scene.Build();
            // The slope, its two ends, and one rectangle each for the wall's front, back (with the high walls), bottom and two ends.
            Assert.That(data.ColliderTris.Count / 3, Is.EqualTo(2 + 2 + 10));
            data.Release();
        }

        [Test]
        public void AnAwningOfSlabs_CollidesLikeOneBoard()
        {
            var scene = new Scene();
            for (int x = 4; x < 8; x++)
            {
                scene.Put(x, 6, 4, "bricks", Form(BlockShape.Slab, x & 3));
            }

            var data = scene.Build();
            Assert.That(data.ColliderTris.Count / 3, Is.EqualTo(12));
            data.Release();
        }

        /// <summary>A ray per seam and thousands across: whoever comes from outside always meets the front of a collision face.</summary>
        [Test]
        public void NoHeap_HasAHoleInItsCollider()
        {
            var random = new System.Random(8480);
            for (int i = 0; i < 20; i++)
            {
                int x0 = i % 2 == 0 ? 5 : 13;
                var scene = Heap(random, x0);
                scene.SecondMissing = i % 4 == 3;
                var mesh = new List<Triangle>();
                for (int chunk = 0; chunk < (scene.SecondMissing ? 1 : 2); chunk++)
                {
                    var data = scene.Build(chunk);
                    mesh.AddRange(Collider(data, chunk * 16f));
                    data.Release();
                }

                Assert.That(RaysIntoABack(mesh, random, x0, 300), Is.Zero, $"heap {i}");
            }
        }

        [Test]
        public void WalkingAlongAJoinedRoof_TheGroundIsAlwaysThere()
        {
            var scene = new Scene();
            for (int x = 10; x < 22; x++)
            {
                scene.Put(x, 5, 5, "bricks", Form(BlockShape.Ramp)).Put(x, 6, 6, "bricks", Form(BlockShape.Ramp)).Put(x, 5, 6, "stone");
            }

            var mesh = new List<Triangle>();
            for (int chunk = 0; chunk < 2; chunk++)
            {
                var data = scene.Build(chunk);
                mesh.AddRange(Collider(data, chunk * 16f));
                data.Release();
            }

            for (int i = 0; i < 1200; i++)
            {
                var foot = new Vector3(10.005f + (0.00999f * i), 12f, 5.013f + (1.97f * ((i * 0.37f) % 1f)));
                Assert.That(FirstSide(mesh, foot, Vector3.down), Is.EqualTo(1), $"at {foot}");
            }
        }
    }
}
