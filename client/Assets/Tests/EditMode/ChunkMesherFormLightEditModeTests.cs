// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.World;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEngine;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>#4808: under a closed cell each face of a building form takes the light of the open side it looks toward instead of
    /// the shade of the cell above.</summary>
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
            Assert.That(SkyOfForm(data).Min, Is.GreaterThan(0.9f), "the open day beside it, not the shade of the cell above");
            data.Release();
        }

        /// <summary>Rain and snow lie on what looks up and has more daylight than shade: at the rim of a wide roof only the faces that
        /// look out take the open day beside them.</summary>
        [TestCase(BlockShape.Slab, 3)]
        [TestCase(BlockShape.Ramp, 3)]
        [TestCase(BlockShape.Stairs, 3)]
        [TestCase(BlockShape.Slab, 8)]
        [TestCase(BlockShape.Stairs, 8)]
        public void UnderAWideRoof_WhatLooksUpStaysDry(BlockShape shape, int x)
        {
            var scene = new Scene().Put(x, 5, 8, "bricks", Form(shape), Dye);
            for (int rx = 3; rx < 14; rx++)
            for (int rz = 3; rz < 14; rz++)
            {
                scene.Put(rx, 6, rz, "stone");
            }

            var data = scene.Build();
            float up = 0f, outward = 0f;
            for (int i = 0; i < data.SkyUv.Count; i++)
            {
                if (Mathf.Abs(data.SkyUv[i].y - 3f) < 0.01f)
                {
                    up = data.Normals[i].y > 0.01f ? Mathf.Max(up, data.SkyUv[i].x) : up;
                    outward = data.Normals[i].x < -0.99f ? Mathf.Max(outward, data.SkyUv[i].x) : outward;
                }
            }

            Assert.That(up, Is.InRange(0.3f, SkylightRules.ShadeFloor + 1e-4f), "neither black nor under the open sky");
            Assert.That(outward, x == 3 ? Is.GreaterThan(0.9f) : (IResolveConstraint)Is.LessThan(0.6f));
            data.Release();
        }

        /// <summary>A house wall one panel thick: the lamp of the room lights its inner side alone.</summary>
        [TestCase(BlockShape.Panel)]
        [TestCase(BlockShape.Slab)]
        public void AWallOfForms_KeepsTheLampInside(BlockShape shape)
        {
            var scene = new Scene();
            for (int x = 0; x < 16; x++)
            for (int y = 0; y < 16; y++)
            {
                scene.Put(x, y, 5, "bricks", Form(shape, 0, 4), x == 8 && y == 8 ? Dye : 0);
            }

            var data = scene.Put(8, 8, 8, "stone", glow: 0xFFFFFF).Build();
            float inside = 0f, outside = 0f;
            for (int i = 0; i < data.SkyUv.Count; i++)
            {
                if (Mathf.Abs(data.SkyUv[i].y - 3f) < 0.01f && data.Verts[i].z < 7f) // not the lamp itself
                {
                    inside = data.Normals[i].z > 0.9f ? Mathf.Max(inside, data.BlockLight[i].x) : inside;
                    outside = data.Normals[i].z < -0.9f ? Mathf.Max(outside, data.BlockLight[i].x) : outside;
                }
            }

            Assert.That(inside, Is.GreaterThan(0.1f));
            Assert.That(outside, Is.LessThan(0.02f));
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
