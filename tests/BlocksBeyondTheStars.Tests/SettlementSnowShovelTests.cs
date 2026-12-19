// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4463: weather snow settles in a generated village on purpose (#4352), but the village's protection then refused to let
/// anybody shovel it ("the snow in the settlement cannot be mined", a child's report of 2026-12-19). A drift is a layer
/// that comes and goes by itself, nobody's build: it is free to take, like a plant in the greenhouse. The village's own
/// blocks stay protected.
/// </summary>
public sealed class SettlementSnowShovelTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private const int Cx = NpcLifeWorld.Cx, Cz = NpcLifeWorld.Cz;

    /// <summary>A hand-made inhabited template, 9 × 6 × 9.</summary>
    private const string Roundhouse = "stone_roundhouse_home";

    [Fact]
    public void ADriftInAVillage_CanBeShovelled_WhileTheVillagesWallStaysProtected()
    {
        using var w = new NpcLifeWorld(Content, "village_snow");
        int ox = Cx + 4, oz = Cz - 4;
        w.Server.StampSettlementForTest(Roundhouse, ox, w.PadY, oz);
        var p = w.Player.State;
        p.Inventory.SetSlot(0, new ItemStack("basic_drill", 1));

        var drift = OpenFloorCell(w, ox, oz);
        w.Server.DepositWeatherSnowForTest(drift.X, drift.Y, drift.Z);
        Assert.Equal(Content.GetBlock("snow")!.NumericId.Value, w.Server.World.GetBlock(drift).Value);
        Assert.True(w.Server.IsSettlementProtectedForTest(drift), "the drift lies inside the village's protection");

        p.Position = new Vector3f(drift.X + 0.5f, drift.Y, drift.Z + 0.5f) + new Vector3f(1.5f, 0f, 0f);
        w.Server.MineBlock(NpcLifeWorld.Owner, drift.X, drift.Y, drift.Z);

        Assert.True(w.Server.World.GetBlock(drift).IsAir, "the drift is shovelled away: " + LastRejection(w));
        Assert.DoesNotContain(drift, w.Server.WeatherDepositCellsForTest);

        // The village itself is not free to take: a wall one above the floor still refuses.
        var wall = VillageWall(w, ox, oz);
        ushort block = w.Server.World.GetBlock(wall).Value;
        p.Position = new Vector3f(wall.X + 0.5f, w.Feet, wall.Z + 0.5f) + new Vector3f(wall.X < ox + 4 ? -1.5f : 1.5f, 0f, 0f);
        w.Server.MineBlock(NpcLifeWorld.Owner, wall.X, wall.Y, wall.Z);
        Assert.Equal(block, w.Server.World.GetBlock(wall).Value);
        Assert.Equal("@srv.protect.settlement", LastRejection(w));
    }

    /// <summary>An empty cell of the village one above its foundation, on solid ground — where a snowfall leaves a drift.</summary>
    private static Vector3i OpenFloorCell(NpcLifeWorld w, int ox, int oz)
    {
        for (int x = ox; x < ox + 9; x++)
            for (int z = oz; z < oz + 9; z++)
            {
                var c = new Vector3i(x, w.Feet, z);
                if (w.Server.World.GetBlock(c).IsAir && !w.Server.World.GetBlock(new Vector3i(x, w.PadY, z)).IsAir
                    && w.Server.World.GetBlock(new Vector3i(x, w.Feet + 1, z)).IsAir)
                {
                    return c;
                }
            }

        throw new InvalidOperationException("the roundhouse has no open floor cell");
    }

    /// <summary>A standing wall cell of the roundhouse one above its floor.</summary>
    private static Vector3i VillageWall(NpcLifeWorld w, int ox, int oz)
    {
        for (int x = ox; x < ox + 9; x++)
            for (int z = oz; z < oz + 9; z++)
            {
                var c = new Vector3i(x, w.Feet, z);
                if (w.Server.IsSettlementLayoutCellForTest(c) && !w.Server.World.GetBlock(c).IsAir)
                {
                    Assert.True(w.Server.IsSettlementProtectedForTest(c));
                    return c;
                }
            }

        throw new InvalidOperationException("the roundhouse has no wall one above its floor");
    }

    private static string? LastRejection(NpcLifeWorld w)
        => w.Transport.Sent.Where(s => s.Conn == w.Player.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;
}
