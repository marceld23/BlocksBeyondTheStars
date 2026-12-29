// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>What a flying ship knows of the ground (#4794): everything under its way, over both seams, for few questions.</summary>
public sealed class FlightHeightsTests
{
    private const int World = 6000;

    private static AirGround Look(TestLand land, float x, float z, float dirX, float dirZ, float speed)
    {
        var heights = new FlightHeights(land, World);
        var ground = default(AirGround);
        for (int i = 0; i < 40; i++)
        {
            ground = heights.Sample(x, z, dirX, dirZ, speed, 6f, 12f);
        }

        return ground;
    }

    [Fact]
    public void FlatGround_IsKnown_HereAndAhead()
    {
        var ground = Look(new TestLand(World, (_, _) => 40f), 500f, 0f, 0f, 1f, 60f);

        Assert.True(ground.Known);
        Assert.Equal(40f, ground.Here);
        Assert.Equal(40f, ground.Ahead);
    }

    [Fact]
    public void ATowerOfOneColumn_AnywhereOnTheWay_IsSeen()
    {
        for (int i = 0; i < 40; i++)
        {
            int tx = 495 + (i * 7) % 11;
            int tz = 40 + i * 4;
            var ground = Look(new TestLand(World, (x, z) => x == tx && z == tz ? 180f : 40f) { Seed = (_, _) => 40f }, 500f, 0f, 0f, 1f, 60f);
            Assert.Equal(180f, ground.Ahead);
            Assert.InRange(ground.AheadSeconds, 0f, tz / 60f);
        }
    }

    [Fact]
    public void WhatIsBuilt_AndAFloatingIsland_BeatTheSeed_ButASeedMountainIsNeverForgotten()
    {
        var built = Look(new TestLand(World, (_, z) => z is >= 96 and < 104 ? 95f : 20f) { Seed = (_, _) => 20f }, 500f, 0f, 0f, 1f, 60f);
        var seed = Look(new TestLand(World, (_, _) => 20f) { Seed = (_, z) => z is >= 96 and < 104 ? 95f : 20f }, 500f, 0f, 0f, 1f, 60f);

        Assert.Equal(95f, built.Ahead);
        Assert.Equal(95f, seed.Ahead);
        Assert.Equal(20f, built.Here);
    }

    [Theory]
    [InlineData(1f, 0f)]
    [InlineData(-1f, 0f)]
    [InlineData(0f, 1f)]
    [InlineData(0f, -1f)]
    [InlineData(0.7f, 0.7f)]
    public void BothSeams_HideNothing(float dirX, float dirZ)
    {
        // A wall just behind the seam in every direction from the corner of the map.
        int half = WorldConstants.LatitudePeriodFor(World) / 2;
        var land = new TestLand(World, (x, z) => (x is > 60 and < 5940) || half - Math.Abs(z) > 60 ? 150f : 30f);
        foreach (float lap in new[] { -World, 0f, World, 3f * World })
        {
            var ground = Look(land, lap, half, dirX, dirZ, 60f);
            Assert.True(ground.Known);
            Assert.Equal(30f, ground.Here);
            Assert.Equal(150f, ground.Ahead);
        }
    }

    [Theory]
    [InlineData(60f)]
    [InlineData(120f)]
    public void NeverAsksMoreThan45_AndKnowsTheWayWithinASecond(float speed)
    {
        var land = new TestLand(World, (_, _) => 30f);
        var heights = new FlightHeights(land, World);
        var ground = default(AirGround);
        int before = 0;
        for (int i = 0; i < 10; i++)
        {
            ground = heights.Sample(700f, 50f, 0.6f, 0.8f, speed, 6f, 12f);
            Assert.InRange(land.Questions - before, 0, FlightHeights.MaxQuestions);
            before = land.Questions;
        }

        Assert.True(ground.Known);
    }

    [Fact]
    public void AStandingShip_StopsAsking_ButLooksAgainNowAndThen()
    {
        float tower = 30f;
        var land = new TestLand(World, (_, _) => 30f) { Seed = (_, _) => tower };
        var heights = new FlightHeights(land, World);
        for (int i = 0; i < 20; i++)
        {
            heights.Sample(700f, 50f, 0f, 1f, 0f, 6f, 12f);
        }

        int asked = land.Questions;
        heights.Sample(700f, 50f, 0f, 1f, 0f, 6f, 12f);
        Assert.Equal(asked, land.Questions);

        tower = 77f;
        for (int i = 0; i < 80; i++)
        {
            heights.Sample(700f, 50f, 0f, 1f, 0f, 6f, 12f);
        }

        Assert.Equal(77f, heights.Sample(700f, 50f, 0f, 1f, 0f, 6f, 12f).Here);
    }

    [Fact]
    public void UnfinishedGround_IsUnknown_AndKnownAsSoonAsItArrives()
    {
        bool arrived = false;
        var land = new TestLand(World, (_, _) => 30f) { IsFinished = (_, z) => arrived || z < 90 };
        var heights = new FlightHeights(land, World);
        var ground = default(AirGround);
        for (int i = 0; i < 15; i++)
        {
            ground = heights.Sample(700f, 0f, 0f, 1f, 80f, 6f, 12f);
        }

        Assert.False(ground.Known);
        for (int i = 0; i < 5; i++)
        {
            ground = heights.Sample(700f, 0f, 0f, -1f, 12f, 6f, 12f);
        }

        Assert.True(ground.Known); // the other way is there

        arrived = true;
        for (int i = 0; i < 20; i++)
        {
            ground = heights.Sample(700f, 0f, 0f, 1f, 80f, 6f, 12f);
        }

        Assert.True(ground.Known);
    }

    [Fact]
    public void ALongFlight_DoesNotRememberTheWholeWorld()
    {
        var land = new TestLand(World, (_, _) => 30f);
        var heights = new FlightHeights(land, World);
        for (int i = 0; i < 6000; i++)
        {
            heights.Sample(i * 10f, i * 7f, 0.82f, 0.57f, 100f, 10f, 20f);
        }

        Assert.InRange(heights.RememberedSquares, 100, 7000);
    }
}
