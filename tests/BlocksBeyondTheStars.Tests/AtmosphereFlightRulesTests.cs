// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The rules of flying over a planet (#4790): speeds, heights, latitudes, what can be dived into.</summary>
public sealed class AtmosphereFlightRulesTests
{
    [Theory]
    [InlineData(FlightTier.Desktop, 250f, 100f, 40f)]
    [InlineData(FlightTier.DesktopLow, 200f, 80f, 40f)]
    [InlineData(FlightTier.Browser, 120f, 45f, 25f)]
    public void Limits_PerMachine(FlightTier tier, float cruiseTop, float fast, float slow)
    {
        var limits = AtmosphereFlightRules.LimitsFor(tier, smallBody: false);

        Assert.Equal(cruiseTop, limits.CruiseTop);
        Assert.Equal(fast, limits.Fast);
        Assert.Equal(slow, limits.Slow);
        Assert.Equal(float.MaxValue, limits.Cap);
        Assert.Equal(25f, AtmosphereFlightRules.LimitsFor(tier, smallBody: true).Cap);
    }

    [Theory]
    [InlineData(0f, 40f)]
    [InlineData(30f, 40f)]
    [InlineData(45f, 70f)]
    [InlineData(60f, 100f)]
    [InlineData(400f, 100f)]
    public void MaxSpeed_GrowsBetweenTheTwoHeights(float height, float expected)
    {
        var limits = AtmosphereFlightRules.LimitsFor(FlightTier.Desktop, smallBody: false);

        Assert.Equal(expected, AtmosphereFlightRules.MaxSpeed(limits, height, 1f), 3);
        Assert.Equal(expected * 1.2f, AtmosphereFlightRules.MaxSpeed(limits, height, 1.2f), 3);
    }

    [Theory]
    [InlineData(FlightTier.Desktop)]
    [InlineData(FlightTier.DesktopLow)]
    [InlineData(FlightTier.Browser)]
    public void MaxSpeed_OverASmallBody_NeverPasses25(FlightTier tier)
    {
        var limits = AtmosphereFlightRules.LimitsFor(tier, smallBody: true);

        Assert.Equal(25f, AtmosphereFlightRules.MaxSpeed(limits, 200f, 1.2f));
        Assert.True(AtmosphereFlightRules.MaxSpeed(limits, 0f, 0.8f) <= 25f);
    }

    [Theory]
    [InlineData(0.1f, 0.8f)]
    [InlineData(0.5f, 0.8f)]
    [InlineData(1f, 1f)]
    [InlineData(1.25f, 1.1f)]
    [InlineData(1.5f, 1.2f)]
    [InlineData(9f, 1.2f)]
    public void ShipFactor_StaysBetween08And12(float flightSpeed, float expected)
        => Assert.Equal(expected, AtmosphereFlightRules.ShipFactor(flightSpeed), 4);

    [Fact]
    public void SmallBody_BeginsBelow2000()
    {
        Assert.True(AtmosphereFlightRules.IsSmallBody(1984));
        Assert.False(AtmosphereFlightRules.IsSmallBody(2000));
    }

    [Fact]
    public void Ceiling_ClearsTheAtmosphereAndTheHighestMountain()
    {
        Assert.Equal(260f, AtmosphereFlightRules.Ceiling(200f, 96));
        Assert.Equal(310f, AtmosphereFlightRules.Ceiling(200f, 250));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(992, 992)]
    [InlineData(993, 992)]
    [InlineData(1400, 992)]
    [InlineData(-1400, -992)]
    [InlineData(2976 + 100, 100)] // one lap on
    public void EntryLatitude_IsHeldWithin60Degrees(int z, int expected)
        => Assert.Equal(expected, AtmosphereFlightRules.ClampEntryZ(z, 5952)); // a period of 2976

    [Fact]
    public void EntryLatitude_IsAThirdOfThePeriod_OnEveryBody()
    {
        for (int circumference = 256; circumference <= 16000; circumference += WorldConstants.ChunkSize)
        {
            int period = WorldConstants.LatitudePeriodFor(circumference);
            Assert.Equal(period / 3, AtmosphereFlightRules.ClampEntryZ((period / 2) - 1, circumference));
            Assert.Equal(-(period / 3), AtmosphereFlightRules.ClampEntryZ(-period / 2, circumference));
        }

        Assert.Equal(0, AtmosphereFlightRules.ClampEntryZ(500, 0));
    }

    [Theory]
    [InlineData(0f, 128)]
    [InlineData(60f, 128)]
    [InlineData(155f, 256)]
    [InlineData(250f, 384)]
    [InlineData(900f, 384)]
    public void SeeRadius_GrowsWithTheHeight(float height, int expected)
        => Assert.Equal(expected, AtmosphereFlightRules.SeeRadius(height));

    [Theory]
    [InlineData("p1", nameof(CelestialKind.Planet), true)]
    [InlineData("", nameof(CelestialKind.Planet), true)] // the launch body of the space scene
    [InlineData("m1", nameof(CelestialKind.Moon), true)]
    [InlineData("a1", nameof(CelestialKind.AsteroidField), true)]
    [InlineData("s1", nameof(CelestialKind.SpaceStation), false)]
    [InlineData("w1", nameof(CelestialKind.Wreck), false)]
    [InlineData("d1", nameof(CelestialKind.DebrisField), false)]
    [InlineData("p1", null, false)]
    [InlineData(FixedSystemRules.GuardianCoreBodyId, nameof(CelestialKind.Planet), false)]
    public void Dive_OnlyIntoBodiesWithGround(string bodyId, string? kind, bool expected)
    {
        Assert.Equal(expected, AtmosphereFlightRules.CanDiveInto(bodyId, kind, new PlanetType { Key = "rocky" }));
        Assert.False(AtmosphereFlightRules.CanDiveInto(bodyId, kind, new PlanetType { Key = "station", Void = true }));
        Assert.False(AtmosphereFlightRules.CanDiveInto(bodyId, kind, null));
    }

    [Fact]
    public void VerdictGrades_AreTheNumbersOfTheMessages()
    {
        Assert.Equal(LandingGrades.Good, new LandingVerdict(LandingRefusal.None, 10, 0).Grade);
        Assert.Equal(LandingGrades.Good, new LandingVerdict(LandingRefusal.None, 10, 1).Grade);
        Assert.Equal(LandingGrades.Legs, new LandingVerdict(LandingRefusal.None, 10, 2).Grade);
        Assert.Equal(LandingGrades.Legs, new LandingVerdict(LandingRefusal.None, 10, 3).Grade);
        Assert.Equal(LandingGrades.No, new LandingVerdict(LandingRefusal.Water, 10, 0).Grade);
    }
}
