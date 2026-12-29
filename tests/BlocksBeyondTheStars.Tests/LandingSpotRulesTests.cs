// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Flight;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The ground a ship can stand on (#4795): heights, fluids, trunks, thin roofs, rock at the wings, and the search order.
/// </summary>
public sealed class LandingSpotRulesTests
{
    /// <summary>A ship of 5 × 7 with wings two cells wide at its second level.</summary>
    private static readonly LandingShip Ship = new(5, 7, -2, 6, -1, 6, 4);

    /// <summary>Ground at a height per column; single cells can be set.</summary>
    private sealed class Ground : ILandingGround
    {
        public Func<int, int, int> Height { get; set; } = (_, _) => 10;

        public Dictionary<(int X, int Y, int Z), LandingCell> Cells { get; } = new();

        public int TopY(int x, int z)
        {
            int top = Height(x, z);
            foreach (var ((cx, cy, cz), kind) in Cells)
            {
                top = cx == x && cz == z && kind != LandingCell.Air ? Math.Max(top, cy) : top;
            }

            return top;
        }

        public LandingCell CellAt(int x, int y, int z)
            => Cells.TryGetValue((x, y, z), out var kind) ? kind : y <= Height(x, z) ? LandingCell.Solid : LandingCell.Air;
    }

    [Theory]
    [InlineData(0, LandingVerdict.GradeGood)]
    [InlineData(1, LandingVerdict.GradeGood)]
    [InlineData(2, LandingVerdict.GradeLegs)]
    [InlineData(3, LandingVerdict.GradeLegs)]
    public void ASlope_IsLevelledByTheLegs(int step, byte grade)
    {
        var ground = new Ground { Height = (x, _) => x <= 0 ? 10 : 10 + step };

        var verdict = LandingSpotRules.CheckGround(ground, Ship, 0, 0);

        Assert.Equal(new LandingVerdict(LandingRefusal.None, 11 + step, step), verdict);
        Assert.Equal(grade, verdict.Grade);
    }

    [Fact]
    public void ASteeperSlope_IsUneven()
    {
        var verdict = LandingSpotRules.CheckGround(new Ground { Height = (x, _) => x <= 0 ? 10 : 14 }, Ship, 0, 0);

        Assert.Equal(LandingRefusal.Uneven, verdict.Refusal);
        Assert.Equal(LandingVerdict.GradeNo, verdict.Grade);
    }

    [Theory]
    [InlineData(LandingCell.Water, LandingRefusal.Water)]
    [InlineData(LandingCell.Lava, LandingRefusal.Lava)]
    [InlineData(LandingCell.Trunk, LandingRefusal.Tree)]
    [InlineData(LandingCell.Soft, LandingRefusal.None)]
    [InlineData(LandingCell.Built, LandingRefusal.None)]
    public void WhatLiesOnTheGround_Decides(LandingCell kind, LandingRefusal refusal)
    {
        var ground = new Ground();
        ground.Cells[(1, 11, 2)] = kind;

        Assert.Equal(refusal, LandingSpotRules.CheckGround(ground, Ship, 0, 0).Refusal);
    }

    [Fact]
    public void NoGround_IsNoPlace()
    {
        Assert.Equal(LandingRefusal.NoGround, LandingSpotRules.CheckGround(new Ground { Height = (x, _) => x == 2 ? int.MinValue : 10 }, Ship, 0, 0).Refusal);
        Assert.Equal(LandingRefusal.NoGround, LandingSpotRules.CheckGround(new Ground(), new LandingShip(0, 0, 0, 0, 0, 0, 0), 0, 0).Refusal);
    }

    [Theory]
    [InlineData(1, LandingRefusal.ThinRoof)]
    [InlineData(3, LandingRefusal.ThinRoof)]
    [InlineData(4, LandingRefusal.None)]
    public void ARoofOverACave_NeedsThreeCellsUnderItsTop(int caveBelow, LandingRefusal refusal)
    {
        var ground = new Ground();
        ground.Cells[(0, 10 - caveBelow, 0)] = LandingCell.Air;

        Assert.Equal(refusal, LandingSpotRules.CheckGround(ground, Ship, 0, 0).Refusal);
    }

    [Theory]
    [InlineData(-4, 14, LandingRefusal.Rock)] // under the end of the wing (x −2 of the ship), at the height of the hull
    [InlineData(-4, 11, LandingRefusal.None)] // lower than the hull
    [InlineData(-5, 20, LandingRefusal.None)] // beside the wing
    [InlineData(-4, 17, LandingRefusal.None)] // over the roof
    public void ARockBesideTheShip_CountsWhereTheHullIs(int x, int y, LandingRefusal refusal)
    {
        var ground = new Ground();
        ground.Cells[(x, y, 0)] = LandingCell.Solid;

        Assert.Equal(refusal, LandingSpotRules.CheckGround(ground, Ship, 0, 0).Refusal);
    }

    [Fact]
    public void ACrownAtTheHull_IsNoObstacle_ButItsTrunkIs()
    {
        var ground = new Ground();
        ground.Cells[(-4, 14, 0)] = LandingCell.Soft;
        Assert.True(LandingSpotRules.CheckGround(ground, Ship, 0, 0).Ok);

        ground.Cells[(-3, 14, 0)] = LandingCell.Trunk;
        Assert.Equal(LandingRefusal.Tree, LandingSpotRules.CheckGround(ground, Ship, 0, 0).Refusal);
    }

    [Fact]
    public void AHullThatReachesUnderItsFloor_StandsHigher()
        => Assert.Equal(13, LandingSpotRules.CheckGround(new Ground(), Ship with { MinY = -2 }, 0, 0).DeckY);

    [Fact]
    public void TheSearch_StartsAtTheWish_AndGoesOutward()
    {
        var order = LandingSpotRules.SearchOrder;

        Assert.Equal((0, 0), order[0]);
        Assert.Equal(order.Count, order.Distinct().Count());
        for (int i = 1; i < order.Count; i++)
        {
            Assert.True(Sq(order[i - 1]) <= Sq(order[i]));
        }

        Assert.InRange(Math.Sqrt(Sq(order[^1])), LandingSpotRules.FarRadius - LandingSpotRules.FarStep, LandingSpotRules.FarRadius);
        Assert.Contains((16, 0), order);
        Assert.Contains((-200, 0), order);

        static int Sq((int Dx, int Dz) o) => (o.Dx * o.Dx) + (o.Dz * o.Dz);
    }
}
