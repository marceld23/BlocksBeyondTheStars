// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using NUnit.Framework;
using UnityEngine;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>#4808: a cube and a slope, slab or panel that meet with a full side close each other, without a groove and without a
    /// face between them, and two forms hide the sides that lie behind each other.</summary>
    public sealed class ChunkMesherFormSidesEditModeTests : FormMeshFixture
    {
        [Test]
        public void TheHighWallOfARamp_ClosesTheCubeBehindIt_WithoutAGroove()
        {
            // The ramp's high wall and the cube's side toward -Z share the plane z = 6.
            var data = new Scene().Put(5, 4, 5, "bricks", Form(BlockShape.Ramp)).Put(5, 4, 6, "wood_planks").Build();
            Assert.That(AreaInPlane(Drawn(data), 2, 6f, 5, 4), Is.EqualTo(0f).Within(0.01f), "neither side is drawn, but for the caps at the cut edges");
            Assert.That(AreaInPlane(Collider(data), 2, 6f, 5, 4), Is.Zero, "nor is one in the collision mesh");
            bool flush = data.Verts.Exists(v => Mathf.Abs(v.z - 6f) < 1e-4f && Mathf.Abs(v.y - 5f) < 1e-4f && v.x > 5.01f && v.x < 5.2f);
            Assert.That(flush, Is.True, "the top of the cube reaches the ridge of the ramp: its edge there is not cut");
            data.Release();
        }

        [TestCase(BlockShape.Slab)]
        [TestCase(BlockShape.Panel)]
        [TestCase(BlockShape.Ramp)]
        [TestCase(BlockShape.LowRamp)]
        [TestCase(BlockShape.CornerRamp)]
        [TestCase(BlockShape.InnerCornerRamp)]
        public void AFormOnACube_LeavesNothingBetweenThem(BlockShape shape)
        {
            var data = new Scene().Put(5, 4, 5, "stone").Put(5, 5, 5, "bricks", Form(shape)).Build();
            Assert.That(AreaInPlane(Drawn(data), 1, 5f, 5, 5), Is.EqualTo(0f).Within(0.01f));
            Assert.That(AreaInPlane(Collider(data), 1, 5f, 5, 5), Is.Zero);
            data.Release();
        }

        /// <summary>A side that is not full stays: the cube's edges toward it are cut. Its collision face is covered by the cube's.</summary>
        [Test]
        public void TheSideOfASlab_StaysDrawnBesideACube()
        {
            var data = new Scene().Put(5, 4, 5, "bricks", Form(BlockShape.Slab)).Put(6, 4, 5, "stone").Build();
            Assert.That(AreaInPlane(Drawn(data), 0, 6f, 4, 5), Is.GreaterThan(1.2f), "the slab's half and the cube's cut face");
            Assert.That(AreaInPlane(Collider(data), 0, 6f, 4, 5), Is.EqualTo(1f).Within(1e-4f), "the cube's face alone");
            data.Release();
        }

        [Test]
        public void RampsInARow_ShowOnlyTheirTwoEnds()
        {
            var scene = new Scene();
            for (int x = 4; x < 9; x++)
            {
                scene.Put(x, 5, 5, x % 2 == 0 ? "bricks" : "wood_planks", Form(BlockShape.Ramp), dye: x == 6 ? 0x3366CC : 0);
            }

            var data = scene.Build();
            for (int x = 4; x <= 9; x++)
            {
                float expected = x == 4 || x == 9 ? 0.5f : 0f;
                Assert.That(Sum(Drawn(data), x), Is.EqualTo(expected).Within(1e-4f), $"drawn at x = {x}");
                Assert.That(Sum(Collider(data), x), Is.EqualTo(expected).Within(1e-4f), $"collision at x = {x}");
            }

            data.Release();
            static float Sum(List<Triangle> mesh, int x) => AreaInPlane(mesh, 0, x, 5, 5);
        }

        [Test]
        public void ALowerSide_IsHiddenBehindAHigherOne_NotTheOtherWayRound()
        {
            var data = new Scene().Put(5, 4, 5, "bricks", Form(BlockShape.Panel)).Put(6, 4, 5, "bricks", Form(BlockShape.Slab)).Build();
            Assert.That(AreaInPlane(Drawn(data), 0, 6f, 4, 5), Is.EqualTo(0.5f).Within(1e-4f), "the slab's side alone");
            Assert.That(AreaInPlane(Collider(data), 0, 6f, 4, 5), Is.EqualTo(0.5f).Within(1e-4f));
            data.Release();
        }

        [TestCase("glass")]
        [TestCase("water")]
        [TestCase("torch")]
        public void BesideSomethingOneSeesPast_ARampKeepsItsWall(string beside)
        {
            var data = new Scene().Put(5, 4, 5, "bricks", Form(BlockShape.Ramp)).Put(5, 4, 6, beside).Build();
            Assert.That(AreaInPlane(Drawn(data), 2, 6f, 5, 4), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(AreaInPlane(Collider(data), 2, 6f, 5, 4), Is.GreaterThan(0.99f));
            data.Release();
        }

        [Test]
        public void AGlassSlab_DoesNotCloseACube()
        {
            var data = new Scene().Put(5, 4, 5, "stone").Put(5, 5, 5, "glass", Form(BlockShape.Slab)).Build();
            Assert.That(AreaInPlane(Drawn(data), 1, 5f, 5, 5), Is.GreaterThan(0.7f), "the stone's top shows through the glass");
            data.Release();
        }

        [Test]
        public void OverAChunkBorder_TheSidesGo_OnceTheNeighbourIsThere()
        {
            var scene = new Scene().Put(15, 4, 5, "bricks", Form(BlockShape.Ramp, 3)).Put(16, 4, 5, "stone");
            int toward = BlockShapeFacts.SlopeFillsSide(Form(BlockShape.Ramp, 3), 1, 0, 0) ? 3 : 1;
            scene.Put(15, 4, 5, "bricks", Form(BlockShape.Ramp, toward));

            scene.SecondMissing = true;
            var alone = scene.Build();
            Assert.That(AreaInPlane(Drawn(alone), 0, 16f, 4, 5), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(AreaInPlane(Collider(alone), 0, 16f, 4, 5), Is.EqualTo(1f).Within(1e-4f));
            alone.Release();

            scene.SecondMissing = false;
            var first = scene.Build();
            var second = scene.Build(1);
            Assert.That(AreaInPlane(Drawn(first), 0, 16f, 4, 5), Is.Zero);
            Assert.That(AreaInPlane(Drawn(second), 0, 0f, 4, 5), Is.EqualTo(0f).Within(0.01f));
            Assert.That(AreaInPlane(Collider(first), 0, 16f, 4, 5) + AreaInPlane(Collider(second), 0, 0f, 4, 5), Is.Zero);
            first.Release();
            second.Release();
        }

        /// <summary>A painted form is its own surface and closes nothing: the cubes around it and the slab itself keep their faces.</summary>
        [Test]
        public void APaintedSlab_ClosesNothing()
        {
            int painted = ShapeCode.WithDesign(Form(BlockShape.Slab), DesignId);
            var data = new Scene().Put(5, 4, 5, "stone").Put(5, 5, 5, "bricks", painted).Put(6, 5, 5, "stone").Build();
            Assert.That(AreaInPlane(Drawn(data), 1, 5f, 5, 5), Is.GreaterThan(0.7f), "the top of the cube below it");
            Assert.That(AreaInPlane(Drawn(data), 0, 6f, 5, 5), Is.GreaterThan(0.7f), "the side of the cube beside it");
            Assert.That(AreaInPlane(Painted(data), 1, 5f, 5, 5), Is.EqualTo(1f).Within(1e-4f), "its own underside");
            Assert.That(AreaInPlane(Painted(data), 0, 6f, 5, 5), Is.EqualTo(0.5f).Within(1e-4f), "its own side");
            data.Release();
        }

        /// <summary>Natural ground is drawn in steps on a planet: a slope or a slab closes the step beside it like a cube.</summary>
        [Test]
        public void ASlabOnNaturalGround_LeavesNothingBetweenThem()
        {
            using (new ChunkMesherTierGoldenEditModeTests.TierScope(QualityPreset.High, true))
            {
                var data = new Scene().Put(5, 4, 5, "stone").Put(5, 5, 5, "bricks", Form(BlockShape.Slab)).Build(0, terrainForms: true);
                Assert.That(AreaInPlane(Drawn(data), 1, 5f, 5, 5), Is.EqualTo(0f).Within(0.02f));
                Assert.That(AreaInPlane(Collider(data), 1, 5f, 5, 5), Is.Zero);
                data.Release();
            }
        }

        /// <summary>Heaps of cubes, glass and forms in every orientation, half of them over a chunk border: from outside one never sees
        /// the back of a face, not even along the cut edges. The same as a ship is built (<paramref name="painted"/>).</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void NoHeap_HasAHoleToLookThrough(bool painted)
        {
            var random = new System.Random(4808);
            for (int i = 0; i < 20; i++)
            {
                int x0 = i % 2 == 0 ? 5 : 13;
                var scene = Heap(random, x0, painted ? "steel_wall" : "iron_wall"); // painted iron wears raised panels that are open below
                var mesh = BothChunks(scene, false, painted ? _ => new Color(0.2f, 0.4f, 0.8f) : (System.Func<BlockId, Color>)null);
                Assert.That(RaysIntoABack(mesh, random, x0, 300), Is.Zero, $"heap {i}");
            }
        }

        /// <summary>The same with natural ground, which is drawn in steps with cut edges of their own.</summary>
        [Test]
        public void FormsOnNaturalGround_LeaveNoHoleToLookThrough()
        {
            var random = new System.Random(4808);
            using (new ChunkMesherTierGoldenEditModeTests.TierScope(QualityPreset.High, true))
            {
                int stepped = 0;
                for (int i = 0; i < 30; i++)
                {
                    int x0 = i % 2 == 0 ? 5 : 13;
                    var scene = Ground(random, x0);
                    var mesh = BothChunks(scene, true, null);
                    stepped += mesh.Count != BothChunks(scene, false, null).Count ? 1 : 0;
                    Assert.That(RaysIntoABack(mesh, random, x0, 300), Is.Zero, $"ground {i}");
                }

                Assert.That(stepped, Is.GreaterThan(10), "the ground is drawn in steps");
            }
        }

        private static List<Triangle> BothChunks(Scene scene, bool terrainForms, System.Func<BlockId, Color> paintTint)
        {
            var mesh = new List<Triangle>();
            for (int chunk = 0; chunk < 2; chunk++)
            {
                var data = scene.Build(chunk, terrainForms, paintTint);
                mesh.AddRange(Drawn(data, chunk * 16f));
                data.Release();
            }

            return mesh;
        }
    }
}
