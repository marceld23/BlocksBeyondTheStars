// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>A long flight goes back to the first lap by whole laps (#4794).</summary>
public sealed class LapShiftTests
{
    [Theory]
    [InlineData(6000, 0f, 0f)]
    [InlineData(6000, 11999f, -8000f)]
    [InlineData(800, 8000f, -8000f)]
    [InlineData(12000, -23990f, 11900f)]
    [InlineData(0, 90000f, 90000f)]
    public void Near_NothingMoves(int world, float x, float z)
    {
        Assert.False(LapShift.Wanted(x, z, world, out float dx, out float dz));
        Assert.Equal(0f, dx);
        Assert.Equal(0f, dz);
    }

    [Theory]
    [InlineData(6000, 12050f, 10f)]
    [InlineData(6000, -12050f, 10f)]
    [InlineData(6000, 10f, 9000f)]
    [InlineData(6000, 10f, -9000f)]
    [InlineData(5008, 30000f, -40000f)]
    [InlineData(800, -8200f, 8200f)]
    public void Far_WholeLaps_BackToTheFirst(int world, float x, float z)
    {
        Assert.True(LapShift.Wanted(x, z, world, out float dx, out float dz));
        int period = WorldConstants.LatitudePeriodFor(world);

        Assert.Equal(0f, dx % world);
        Assert.Equal(0f, dz % period);
        if (dx != 0f)
        {
            Assert.InRange(x + dx, 0f, world);
        }

        if (dz != 0f)
        {
            Assert.InRange(z + dz, 0f, period);
        }

        Assert.False(LapShift.Wanted(x + dx, z + dz, world, out _, out _));
        Assert.Equal(WorldConstants.WrapX((double)x, world), WorldConstants.WrapX((double)(x + dx), world), 2);
        Assert.Equal(WorldConstants.WrapZ((double)z, world), WorldConstants.WrapZ((double)(z + dz), world), 2);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void BrokenNumbers_MoveNothing(float x) => Assert.False(LapShift.Wanted(x, 0f, 6000, out _, out _));
}
