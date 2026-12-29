// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4793: from the blue of a world to the black of space, by the height below the ceiling of the flight.</summary>
[Trait("Suite", "ClientCore")]
public sealed class AirSkyRulesTests
{
    private const float Ceiling = 300f;

    [Fact]
    public void TheSkyTurnsBlack_InTheLastBlocksBelowTheCeiling()
    {
        Assert.Equal(0f, AirSkyRules.Space01(0f, Ceiling));
        Assert.Equal(0f, AirSkyRules.Space01(Ceiling - AirSkyRules.FadeBlocks, Ceiling));
        Assert.InRange(AirSkyRules.Space01(Ceiling - 40f, Ceiling), 0.05f, 0.2f); // a dive begins here: dark blue, not black
        Assert.InRange(AirSkyRules.Space01(Ceiling - 10f, Ceiling), 0.9f, 1f);    // the way out begins here
        Assert.Equal(1f, AirSkyRules.Space01(Ceiling, Ceiling));
        Assert.Equal(1f, AirSkyRules.Space01(1e6f, Ceiling));
        Assert.Equal(0f, AirSkyRules.Space01(200f, 0f)); // the server has not named the ceiling yet
    }

    [Fact]
    public void OnTheGround_EveryNumberIsTheWorldsOwn()
    {
        Assert.Equal(0f, AirSkyRules.Horizon(0f));
        Assert.Equal(0f, AirSkyRules.Overhead(0f));
        Assert.Equal(1f, AirSkyRules.Air(0f));
        foreach (float gradient in new[] { 0f, 0.31f, 0.9f, 1f })
        {
            Assert.Equal(gradient, AirSkyRules.ZenithStrength(gradient, 1f, 0f));
            Assert.Equal(gradient, AirSkyRules.ZenithStrength(gradient, 0f, 0f));
        }
    }

    [Fact]
    public void TheSkyDarkensOverheadFirst_AndLeavesTheStarsFree()
    {
        for (float s = 0.05f; s < 1f; s += 0.05f)
        {
            Assert.True(AirSkyRules.Overhead(s) > AirSkyRules.Horizon(s));
        }

        Assert.Equal(1f, AirSkyRules.ZenithStrength(0.6f, 1f, 0.5f), 3);
        Assert.Equal(0f, AirSkyRules.ZenithStrength(0.6f, 1f, 1f)); // the veil would hide the stars
        Assert.Equal(0f, AirSkyRules.ZenithStrength(0f, 0f, 0.5f)); // at night they stay all the way up
        Assert.Equal(0f, AirSkyRules.Air(1f));
        Assert.Equal(1f, AirSkyRules.Horizon(1f));
    }
}
