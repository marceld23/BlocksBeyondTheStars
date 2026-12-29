// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.World;
using NUnit.Framework;
using UnityEngine;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>#4808: a building form under a closed cell takes the light of its brightest open neighbour instead of the shade of the
    /// cell above it.</summary>
    public sealed class ChunkMesherFormLightEditModeTests : FormMeshFixture
    {
        private const int Dye = 0x3366CC; // marks the form's vertices: their tint mode is 3

        private static (float Min, float Max) SkyOfForm(ChunkMeshData data)
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (var s in data.SkyUv)
            {
                if (Mathf.Abs(s.y - 3f) < 0.01f)
                {
                    min = Mathf.Min(min, s.x);
                    max = Mathf.Max(max, s.x);
                }
            }

            Assert.That(max, Is.GreaterThanOrEqualTo(min), "the form is drawn");
            return (min, max);
        }

        [TestCase(BlockShape.Slab)]
        [TestCase(BlockShape.Ramp)]
        [TestCase(BlockShape.Stairs)]
        public void UnderAnEave_AFormIsNotBlack(BlockShape shape)
        {
            var data = new Scene().Put(5, 5, 5, "bricks", Form(shape), Dye).Put(5, 6, 5, "stone").Put(5, 7, 5, "stone").Build();
            var (min, max) = SkyOfForm(data);
            Assert.That(min, Is.GreaterThan(0.9f), "the open day beside it, not the shade of the cell above");
            Assert.That(max, Is.EqualTo(min).Within(1e-5f), "one light for the whole form, as before");
            data.Release();
        }

        /// <summary>The cell above is solid and holds no lamp light at all, however bright the room is.</summary>
        [TestCase(BlockShape.Slab)]
        [TestCase(BlockShape.Ramp)]
        [TestCase(BlockShape.Table)]
        public void UnderAClosedCell_AFormTakesTheLampBesideIt(BlockShape shape)
        {
            var data = new Scene().Put(5, 5, 5, "bricks", Form(shape), Dye).Put(5, 6, 5, "stone").Put(8, 5, 5, "stone", glow: 0xFFFFFF).Build();
            float least = float.MaxValue;
            for (int i = 0; i < data.SkyUv.Count; i++)
            {
                if (Mathf.Abs(data.SkyUv[i].y - 3f) < 0.01f)
                {
                    least = Mathf.Min(least, data.BlockLight[i].x);
                }
            }

            Assert.That(least, Is.InRange(0.1f, 2f));
            data.Release();
        }

        [Test]
        public void UnderTheOpenSky_NothingChanges()
        {
            var data = new Scene().Put(5, 5, 5, "bricks", Form(BlockShape.Ramp), Dye).Build();
            Assert.That(SkyOfForm(data).Min, Is.EqualTo(1f).Within(1e-4f));
            data.Release();
        }

        [Test]
        public void WithoutAnOpenNeighbour_ItStaysDark()
        {
            var scene = new Scene();
            for (int x = 3; x < 8; x++)
            for (int y = 3; y < 8; y++)
            for (int z = 3; z < 8; z++)
            {
                scene.Put(x, y, z, "stone");
            }

            var data = scene.Put(5, 5, 5, "bricks", Form(BlockShape.LowRamp), Dye).Build();
            Assert.That(SkyOfForm(data).Max, Is.LessThan(0.6f), "the shade a closed cell near the ground has");
            data.Release();
        }
    }
}
