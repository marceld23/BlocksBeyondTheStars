// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using NUnit.Framework;
using UnityEngine;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>#4808: the slanted faces of the building materials show the calm region of their tile that their <c>slope</c> entry names;
    /// a plain cube of the same material keeps its whole tile.</summary>
    public sealed class ShapeSlopeTextureEditModeTests : FormMeshFixture
    {
        [TestCase("wood_planks")]
        [TestCase("wood_planks_light")]
        [TestCase("wood_planks_mahogany")]
        [TestCase("bricks")]
        [TestCase("stone_bricks")]
        [TestCase("cut_stone")]
        [TestCase("concrete")]
        [TestCase("sandstone")]
        [TestCase("stone")]
        [TestCase("basalt")]
        [TestCase("ancient_brick")]
        [TestCase("travertine")]
        public void ASlope_ShowsItsRegion_AndACubeItsWholeTile(string key)
        {
            var def = Content.GetBlock(key);
            var slot = BlockFaceTextures.Resolve(def.Faces, ShapePart.Slope, FaceSide.Top);
            Assert.That(slot?.Rect, Is.Not.Null, "the material names a region for its slopes");
            var region = BlockFaceTextures.ToUv(slot.Rect);
            var data = new Scene().Put(5, 5, 5, key, Form(BlockShape.Ramp)).Build();
            int seen = 0;
            foreach (int i in data.OpaqueTris)
            {
                if (data.Normals[i].y < 0.5f)
                {
                    continue; // only the slope looks up
                }

                var uv = InItsTile(data.Uvs[i]);
                Assert.That(uv.x, Is.InRange(Mathf.Min(region.U0, region.U1) - 0.01f, Mathf.Max(region.U0, region.U1) + 0.01f));
                Assert.That(uv.y, Is.InRange(Mathf.Min(region.V0, region.V1) - 0.01f, Mathf.Max(region.V0, region.V1) + 0.01f));
                seen++;
            }
            Assert.That(seen, Is.EqualTo(6));
            data.Release();

            var cube = new Scene().Put(5, 5, 5, key).Build();
            float low = 1f, high = 0f;
            foreach (int i in cube.OpaqueTris)
            {
                var uv = InItsTile(cube.Uvs[i]);
                low = Mathf.Min(low, uv.x, uv.y);
                high = Mathf.Max(high, uv.x, uv.y);
            }

            Assert.That(high - low, Is.GreaterThan(0.85f));
            cube.Release();
        }

        /// <summary>A place in the atlas as fractions of the tile it lies in (a block may pick one of several tiles by its place).</summary>
        private static Vector2 InItsTile(Vector2 uv)
        {
            int column = Mathf.FloorToInt(uv.x * BlockTextureAtlas.Cols), row = Mathf.FloorToInt(uv.y * BlockTextureAtlas.Rows);
            var tile = Atlas.TileUv((ushort)((row * BlockTextureAtlas.Cols) + column));
            return new Vector2((uv.x - tile.xMin) / tile.width, (uv.y - tile.yMin) / tile.height);
        }
    }
}
