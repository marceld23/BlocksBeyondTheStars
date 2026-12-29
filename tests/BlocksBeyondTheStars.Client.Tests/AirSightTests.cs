// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4792: how far a pilot over a planet sees.</summary>
[Trait("Suite", "ClientCore")]
public sealed class AirSightTests
{
    [Theory]
    [InlineData(0, true, 512)]
    [InlineData(2048, true, 2048)]
    [InlineData(0, false, 0)]
    [InlineData(1024, false, 1024)]
    public void FarView_IsAtLeast512_WhileTheLandFarAwayIsAskedFor(int setting, bool asked, int expected)
        => Assert.Equal(expected, AirSight.FarView(setting, asked));

    [Fact]
    public void AStorm_LeavesSomeSightInTheAir_ButNeverPastTheFinishedLand()
    {
        Assert.Equal(AirSight.MinSight, AirSight.HazeEnd(far: 60f, sight: 900f, airborne: true));
        Assert.Equal(100f, AirSight.HazeEnd(far: 60f, sight: 100f, airborne: true));
        Assert.Equal(900f, AirSight.HazeEnd(far: 2000f, sight: 900f, airborne: true));
        Assert.Equal(60f, AirSight.HazeEnd(far: 60f, sight: 30f, airborne: false)); // on foot as ever
    }

    [Fact]
    public void TheFinishedRadius_GrowsSlowly_AndShrinksFaster()
    {
        Assert.Equal(124f, AirSight.Follow(100f, 1000f, 0.1f), 3);
        Assert.Equal(952f, AirSight.Follow(1000f, 100f, 0.1f), 3);
        Assert.Equal(101f, AirSight.Follow(100f, 101f, 0.1f), 3);
        Assert.Equal(99f, AirSight.Follow(100f, 99f, 0.1f), 3);
        Assert.Equal(100f, AirSight.Follow(100f, 1000f, 0f), 3);
    }
}
