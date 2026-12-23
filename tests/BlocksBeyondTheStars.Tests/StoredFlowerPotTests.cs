// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// "The pots are still blocks" (#4572): cities built before v2026.12.20 stored their flower pots without a form (#4462 only
/// gave it to settlements stamped from then on). A stored pot without a form is a pot again when its chunk is loaded; every
/// other prop keeps what the save says.
/// </summary>
public sealed class StoredFlowerPotTests
{
    [Fact]
    public void AStoredPotWithoutAForm_IsAPotAfterTheReload_AndOtherPropsStayAsSaved()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "old_pots");
        int y = w.Feet;
        const int x = NpcLifeWorld.Cx, z = NpcLifeWorld.Cz;
        int turned = ShapeCode.Pack((int)BlockShape.Pot, 1);
        w.Set(x, y, z, "flower_pot");                 // as the old city stamp stored it
        w.Set(x + 1, y, z, "flower_pot", turned);     // one a player turned
        w.Set(x + 2, y, z, "rug");                    // an inlaid carpet
        w.Set(x + 3, y, z, "bed");                    // a wreck's short bed
        w.Set(x + 4, y, z, "stone");
        Assert.Equal(0, w.Server.World.GetShape(new Vector3i(x, y, z)));

        w.Restart();

        Assert.Equal("flower_pot", w.Content.BlockById(w.Server.World.GetBlock(new Vector3i(x, y, z)))!.Key);
        Assert.Equal((int)BlockShape.Pot, ShapeCode.ShapeOf(w.Server.World.GetShape(new Vector3i(x, y, z))));
        Assert.Equal(turned, w.Server.World.GetShape(new Vector3i(x + 1, y, z)));
        foreach (int dx in new[] { 2, 3, 4 })
        {
            Assert.Equal(0, w.Server.World.GetShape(new Vector3i(x + dx, y, z)));
        }
    }

    [Theory]
    [InlineData("flower_pot", true)]
    [InlineData("rug", false)]
    [InlineData("bed", false)]
    [InlineData("ladder", false)]
    [InlineData("diya_lamp", false)]
    [InlineData("stone", false)]
    [InlineData(null, false)]
    public void OnlyAPotWithoutAForm_IsHealed(string? key, bool healed)
    {
        int pot = ShapeCode.Pack(PropShapes.DefaultPlaceShape("flower_pot"), 0);
        Assert.Equal(healed ? pot : 0, PropShapes.StoredShape(key, 0));
        Assert.Equal(77, PropShapes.StoredShape(key, 77));
    }
}
