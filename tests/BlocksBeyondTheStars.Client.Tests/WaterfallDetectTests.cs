// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The client's own reading of "falling water" (#1745). A builder lined the top of a wall with waterfall
/// blocks and saw one water cell under each; the sheet below was there on the server and invisible on the
/// client, because a column with water on both sides had only one open side and the old rule wanted two.
/// </summary>
public sealed class WaterfallDetectTests
{
    private static readonly BlockId Water = new(7);
    private static readonly BlockId Stone = new(1);

    private sealed class Grid
    {
        private readonly Dictionary<Vector3i, BlockId> _cells = new();

        public void Set(int x, int y, int z, BlockId id) => _cells[new Vector3i(x, y, z)] = id;

        public BlockId At(int x, int y, int z) => _cells.TryGetValue(new Vector3i(x, y, z), out var id) ? id : BlockId.Air;

        public bool Falling(int x, int y, int z) => WaterfallDetect.IsFalling(At, Water, x, y, z);

        public bool Free(int x, int y, int z) => WaterfallDetect.RunsFree(At, Water, x, y, z);

        public Grid Fill(int x0, int x1, int y0, int y1, int z0, int z1, BlockId id)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z1; z++)
                    {
                        Set(x, y, z, id);
                    }

            return this;
        }
    }

    /// <summary>A wall along z = -1, a water column hanging in front of it at (x, 0..4, 0).</summary>
    private static Grid ColumnsAgainstAWall(int fromX, int toX)
    {
        var g = new Grid();
        for (int x = fromX - 2; x <= toX + 2; x++)
        {
            for (int y = -1; y <= 6; y++)
            {
                g.Set(x, y, -1, Stone);
            }
        }

        for (int x = fromX; x <= toX; x++)
        {
            for (int y = 0; y <= 4; y++)
            {
                g.Set(x, y, 0, Water);
            }
        }

        return g;
    }

    [Fact]
    public void ALoneColumnAgainstAWall_IsFalling()
    {
        var g = ColumnsAgainstAWall(0, 0);
        Assert.True(g.Falling(0, 2, 0));
    }

    [Fact]
    public void TheTopCellOfAColumn_IsNotFalling()
    {
        // Nothing above it is water: it is the surface of the column, and draws as such.
        var g = ColumnsAgainstAWall(0, 0);
        Assert.False(g.Falling(0, 4, 0));
    }

    [Fact]
    public void EveryColumnOfACurtain_IsFalling()
    {
        // Eight columns side by side: each has water left and right, the wall behind, air only in front.
        var g = ColumnsAgainstAWall(0, 7);
        for (int x = 0; x <= 7; x++)
        {
            Assert.True(g.Falling(x, 2, 0), $"column {x} must read as falling");
        }
    }

    [Fact]
    public void ACurtainAlongAZWall_IsFallingToo()
    {
        var g = new Grid();
        for (int z = -2; z <= 9; z++)
        {
            for (int y = -1; y <= 6; y++)
            {
                g.Set(-1, y, z, Stone); // wall along x = -1
            }
        }

        for (int z = 0; z <= 7; z++)
        {
            for (int y = 0; y <= 4; y++)
            {
                g.Set(0, y, z, Water);
            }
        }

        Assert.True(g.Falling(0, 1, 3));
        Assert.True(g.Falling(0, 1, 0));
        Assert.True(g.Falling(0, 1, 7));
    }

    [Fact]
    public void ASubmergedPoolCell_IsNotFalling()
    {
        var g = new Grid();
        for (int x = 0; x < 5; x++)
            for (int z = 0; z < 5; z++)
                for (int y = 0; y < 3; y++)
                {
                    g.Set(x, y, z, Water);
                }

        Assert.False(g.Falling(2, 1, 2), "the middle of a deep pool has water all round");
    }

    [Fact]
    public void ADeepChannelBetweenBanks_IsNotFalling()
    {
        var g = new Grid();
        for (int z = 0; z < 6; z++)
        {
            for (int y = 0; y < 3; y++)
            {
                g.Set(-1, y, z, Stone);
                g.Set(1, y, z, Stone);
                g.Set(0, y, z, Water);
            }
        }

        Assert.False(g.Falling(0, 1, 3), "no side of a channel cell is open to the air");
    }

    [Fact]
    public void APoolCellWithOneOpenSide_IsNotFalling_WhenTheShoreBesideItIsClosed()
    {
        // A deep pool whose bank has a one-cell gap below the surface: the cell at the gap has one open side,
        // but its neighbours along the shore are shut in by the bank — that is a pool with a hole, not a sheet.
        var g = new Grid();
        for (int x = 0; x < 4; x++)
            for (int z = 0; z < 4; z++)
                for (int y = 0; y < 3; y++)
                {
                    g.Set(x, y, z, Water);
                }

        for (int z = -1; z <= 4; z++)
        {
            for (int y = 0; y < 3; y++)
            {
                g.Set(4, y, z, Stone); // the east bank …
            }
        }

        g.Set(4, 1, 2, BlockId.Air); // … with one gap at depth
        Assert.False(g.Falling(3, 1, 2));
    }

    // ---- #4728: a fall, or the open side of a standing body ----

    [Fact]
    public void EveryFallOfTheOldRule_AgainstAWall_StillRunsFree()
    {
        foreach (int width in new[] { 1, 2, 8 })
        {
            var g = ColumnsAgainstAWall(0, width - 1);
            for (int x = 0; x < width; x++)
                for (int y = 0; y <= 4; y++)
                {
                    Assert.Equal(g.Falling(x, y, 0), g.Free(x, y, 0));
                    Assert.Equal(y < 4, g.Free(x, y, 0));
                }
        }
    }

    [Fact]
    public void AStreamOfThreeByThree_HangingInTheAir_RunsFree()
    {
        var g = new Grid().Fill(0, 2, 0, 8, 0, 2, Water);
        for (int x = 0; x <= 2; x++)
            for (int z = 0; z <= 2; z++)
            {
                Assert.Equal(x != 1 || z != 1, g.Free(x, 4, z)); // the middle has no open side at all
            }
    }

    [Fact]
    public void AThickFallOffASkyIsland_RunsFree_AndALakeWallOfEightCellsStillStands()
    {
        foreach (var (top, free) in new[] { (WaterfallDetect.WallCells, false), (WaterfallDetect.WallCells + 1, true), (40, true) })
        {
            var g = new Grid().Fill(0, 6, 0, top, 0, 6, Water); // the top cell is the surface
            foreach (int y in new[] { 0, top / 2, top - 1 })
            {
                Assert.Equal(free, g.Free(6, y, 3));
                Assert.Equal(free, g.Free(0, y, 0));
            }
        }
    }

    [Fact]
    public void ANotchInAThickFall_RunsWithIt()
    {
        var g = new Grid().Fill(0, 4, 0, 20, 0, 4, Water).Fill(4, 4, 0, 20, 2, 2, BlockId.Air);
        Assert.False(g.Falling(3, 9, 2)); // open toward +x alone, and nobody beside it hangs that way
        Assert.True(g.Free(3, 9, 2));
    }

    [Fact]
    public void ALakeOpenAtItsSide_Stands_ThoughItsWholeRowLooksLikeACurtain()
    {
        var g = new Grid().Fill(0, 9, 0, 3, 0, 9, Water).Fill(-1, 9, -1, -1, -1, 10, Stone); // four deep, the side x = 10 is open
        for (int z = 1; z <= 8; z++)
            for (int y = 0; y <= 2; y++)
            {
                Assert.True(g.Falling(9, y, z));
                Assert.False(g.Free(9, y, z));
            }

        Assert.False(g.Free(9, 1, 9)); // the corner, open on two sides, with the lake behind both
    }

    [Fact]
    public void APoolThreeWide_StandsAgainstItsFarBank()
    {
        var g = new Grid().Fill(0, 2, 0, 2, 0, 9, Water).Fill(-1, -1, 0, 2, 0, 9, Stone);
        Assert.True(g.Falling(2, 1, 5));
        Assert.False(g.Free(2, 1, 5));
    }

    [Fact]
    public void TheLipOfAFall_RunsDownWithTheRest()
    {
        // A lake three deep on a cliff; a curtain eight wide hangs before it, from the lake's own surface down to the ground.
        var g = new Grid().Fill(-9, -1, 6, 8, 0, 7, Water).Fill(-9, -1, 0, 5, 0, 7, Stone).Fill(0, 0, 0, 8, 0, 7, Water);
        for (int z = 0; z <= 7; z++)
            for (int y = 0; y <= 7; y++)
            {
                Assert.True(g.Free(0, y, z), $"y {y}, z {z}");
            }

        Assert.False(g.Free(0, 8, 3)); // its surface
    }

    [Fact]
    public void TheStepOfAStream_Stands()
    {
        // The upper reach is two deep and five wide and ends in the open over a lower one: nothing hangs before the step.
        var g = new Grid().Fill(0, 9, 4, 5, 0, 4, Water).Fill(0, 9, 0, 3, 0, 4, Stone).Fill(10, 19, 1, 2, 0, 4, Water);
        for (int z = 1; z <= 3; z++)
        {
            Assert.True(g.Falling(9, 4, z));
            Assert.False(g.Free(9, 4, z));
        }
    }

    [Fact]
    public void WaterThatRunsOnIntoAMissingChunk_IsABody_ButAWallNextDoorIsNotKnownYet()
    {
        var lake = new Grid().Fill(-1, 0, 0, 2, 0, 9, Water); // of the lake only two cells are here
        Assert.False(WaterfallDetect.RunsFree(lake.At, Water, 0, 1, 5, (x, _, _) => x >= -1));
        var fall = ColumnsAgainstAWall(0, 7);
        Assert.True(WaterfallDetect.RunsFree((x, y, z) => z < 0 ? BlockId.Air : fall.At(x, y, z), Water, 3, 2, 0, (_, _, z) => z >= 0));
    }

    [Fact]
    public void PlantsStandingInTheLake_BelongToIt()
    {
        var g = new Grid().Fill(0, 9, 0, 3, 0, 9, Water).Fill(7, 7, 0, 3, 0, 9, new BlockId(9));
        Assert.True(g.Free(9, 1, 5)); // taken for a bank with one cell of water before it
        Assert.False(WaterfallDetect.RunsFree(g.At, Water, 9, 1, 5, null, (x, _, _) => x == 7));
    }

    /// <summary>A lake 20 x 15, four deep, on a bed of stone; its side at x = 20 is open.</summary>
    private static Grid Lake() => new Grid().Fill(0, 19, 0, 3, 0, 14, Water).Fill(0, 19, -1, -1, 0, 14, Stone);

    [Theory]
    [InlineData(18, 18, 0, 0, 7, 7)] // a stone on the bed right behind the side
    [InlineData(18, 18, 0, 3, 7, 7)] // the post of a jetty, up to the surface
    [InlineData(17, 17, 0, 3, 7, 7)]
    [InlineData(17, 18, 0, 0, 5, 9)] // a wide flat rock
    [InlineData(0, 17, 0, 0, 0, 14)] // the bed is one block higher from two cells behind the side on
    [InlineData(0, 18, 0, 0, 0, 14)] // and from right behind it
    [InlineData(0, 17, 0, 1, 0, 14)] // two blocks higher: half the water
    public void AnUnevenBedOrAPost_DoesNotMakeTheLakeRun(int x0, int x1, int y0, int y1, int z0, int z1)
    {
        var g = Lake().Fill(x0, x1, y0, y1, z0, z1, Stone);
        for (int z = 1; z <= 13; z++)
            for (int y = 0; y <= 2; y++)
            {
                Assert.False(g.Free(19, y, z), $"y {y}, z {z}");
            }
    }

    [Fact]
    public void WaterRunningDownAllAroundAPillar_IsNoLakeWithAPostInIt()
    {
        foreach (int thick in new[] { 1, 2, 5 })
        {
            var g = new Grid().Fill(-1, thick, 0, 6, -1, thick, Water).Fill(0, thick - 1, 0, 6, 0, thick - 1, Stone);
            for (int z = -1; z <= thick; z++)
            {
                Assert.True(g.Free(thick, 2, z), $"thick {thick}, z {z}");
            }
        }
    }

    /// <summary>A waterfall one cell wide in a slot of the rock, rock behind it and on both sides.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(8)]
    [InlineData(9)]
    public void AFallInASlotOfTheRock_Runs_HoweverHigh(int fed)
    {
        var g = new Grid().Fill(-3, 0, 0, fed, -3, 3, Stone).Fill(0, 0, 0, fed, 0, 0, Water);
        for (int y = 0; y < fed; y++)
        {
            Assert.False(g.Falling(0, y, 0)); // nobody beside it hangs the same way
            Assert.True(g.Free(0, y, 0), $"y {y}");
        }

        Assert.False(g.Free(0, fed, 0));
    }

    [Fact]
    public void AStreamOverACliff_RunsFromTwoCellsOfFallOn()
    {
        foreach (var (cliff, free) in new[] { (1, false), (2, true), (3, true), (7, true) })
        {
            // One deep on the cliff, with a sheet before it; a step of one block is just the stream's own edge.
            var g = new Grid().Fill(-9, -1, 0, cliff - 1, 0, 4, Stone).Fill(-9, 0, cliff, cliff, 0, 4, Water).Fill(0, 0, 0, cliff, 0, 4, Water);
            for (int y = 0; y < cliff; y++)
            {
                Assert.Equal(free, g.Free(0, y, 2));
            }
        }
    }

    [Fact]
    public void TheWholeOpenColumn_HasOneAnswer()
    {
        // Every column of a lake with a wild bed: random stones up to the surface, eight cells high at most.
        var rnd = new System.Random(4728);
        for (int round = 0; round < 40; round++)
        {
            int high = rnd.Next(2, 13);
            var g = new Grid().Fill(0, 9, 0, high, 0, 9, Water);
            for (int i = 0; i < 25; i++)
            {
                g.Fill(rnd.Next(5, 9), 8, 0, rnd.Next(0, high), i % 10, i % 10, Stone);
            }

            for (int z = 0; z <= 9; z++)
                for (int y = 1; y < high; y++)
                {
                    Assert.Equal(g.Free(9, 0, z), g.Free(9, y, z));
                }
        }
    }

    [Fact]
    public void AStoneEditBesideTheWater_CanTurnTheSideAboveIt()
    {
        var g = new Grid().Fill(0, 9, 0, 20, 0, 9, Water).Fill(10, 10, 0, 11, 0, 9, Stone); // the bank reaches up to y = 11
        Assert.False(g.Free(9, 18, 5));
        ushort At(int x, int y, int z) => g.At(x, y, z).Value;
        g.Set(10, 11, 5, BlockId.Air);
        Assert.True(g.Free(9, 18, 5));
        Assert.True(WaterfallDetect.EditTurnsASide(At, Water.Value, Stone.Value, 0, 10, 11, 5));
        Assert.True(WaterfallDetect.EditTurnsASide(At, Water.Value, 0, Stone.Value, 10, 11, 5)); // and closed again

        g.Fill(0, 6, 0, 20, 0, 9, Stone); // the far bank, three cells behind the side
        Assert.True(WaterfallDetect.EditTurnsASide(At, Water.Value, Stone.Value, 0, 6, 15, 5));
        Assert.False(WaterfallDetect.EditTurnsASide(At, Water.Value, Stone.Value, 0, 4, 15, 5)); // too far behind it
        Assert.False(WaterfallDetect.EditTurnsASide(At, Water.Value, Stone.Value, 0, 14, 15, 5)); // and before it
        Assert.False(WaterfallDetect.EditTurnsASide(At, Water.Value, Stone.Value, 0, 9, 22, 5)); // above the water
        Assert.False(WaterfallDetect.EditTurnsASide(At, Water.Value, Stone.Value, 99, 6, 15, 5)); // one block for another
        Assert.False(WaterfallDetect.EditTurnsASide(At, 0, Stone.Value, 0, 6, 15, 5)); // no water in the content
    }

    [Fact]
    public void WhateverAnEditNearTheWaterTurns_IsFound()
    {
        // Brute force: open or close random cells around a small open lake, and compare every side before and after.
        var rnd = new System.Random(47280);
        int turned = 0;
        for (int round = 0; round < 1500; round++)
        {
            int high = rnd.Next(2, 12);
            var g = new Grid().Fill(-1, 9, -1, high, -1, 9, Stone).Fill(4, 8, 0, high, 1, 7, Water).Fill(9, 9, rnd.Next(0, high), high, 0, 9, BlockId.Air);
            for (int i = 0; i < 6; i++)
            {
                g.Fill(rnd.Next(4, 8), 7, 0, rnd.Next(0, high), i + 1, i + 1, Stone);
            }

            int x = rnd.Next(2, 11), y = rnd.Next(0, high), z = rnd.Next(1, 8);
            var old = g.At(x, y, z);
            if (old == Water)
            {
                continue; // water that comes or goes re-meshes more than this
            }

            var before = Sides(g, high);
            var now = old.IsAir ? Stone : BlockId.Air;
            g.Set(x, y, z, now);
            if (Sides(g, high) != before)
            {
                turned++;
                Assert.True(WaterfallDetect.EditTurnsASide((a, b, c) => g.At(a, b, c).Value, Water.Value, old.Value, now.Value, x, y, z), $"round {round}");
            }
        }

        Assert.True(turned > 20, $"only {turned} edits turned a side");

        static string Sides(Grid g, int high)
        {
            var s = new System.Text.StringBuilder();
            for (int x = 3; x <= 9; x++)
                for (int y = 0; y <= high; y++)
                    for (int z = 0; z <= 8; z++)
                    {
                        s.Append(g.Free(x, y, z) ? '1' : '0');
                    }

            return s.ToString();
        }
    }

    [Fact]
    public void TheOpenSideOfALake_ThrowsNoSpray()
    {
        var g = new Grid().Fill(0, 9, 0, 7, 0, 9, Water).Fill(0, 9, -1, -1, 0, 9, Water).Fill(10, 10, -1, -1, 0, 9, Stone);
        Assert.True(WaterfallDetect.ImpactDrop(g.At, Water, 9, -1, 5, 16) >= 4);
        Assert.Equal(0, WaterfallDetect.FreeDrop(g.At, Water, 9, -1, 5, 16));

        var fall = ColumnsAgainstAWall(0, 0);
        fall.Set(0, -1, 0, Stone);
        Assert.Equal(4, WaterfallDetect.FreeDrop(fall.At, Water, 0, -1, 0, 16));
        Assert.Equal(3, WaterfallDetect.FreeDrop(fall.At, Water, 0, -1, 0, 3));
        Assert.Equal(0, WaterfallDetect.FreeDrop(fall.At, Water, 0, 1, 0, 16)); // in the column
        Assert.Equal(0, WaterfallDetect.FreeDrop(fall.At, Water, 0, -2, 0, 16)); // below the landing
    }

    [Fact]
    public void ImpactDrop_CountsTheColumnAboveTheLandingCell()
    {
        var g = ColumnsAgainstAWall(0, 0);
        g.Set(0, -1, 0, Stone); // the floor the column lands on
        Assert.Equal(4, WaterfallDetect.ImpactDrop(g.At, Water, 0, -1, 0, 16));
    }
}
