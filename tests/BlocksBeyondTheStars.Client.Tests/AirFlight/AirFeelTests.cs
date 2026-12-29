// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Weather;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4804: how the air of a world feels in a ship: the thickness, the length and strength of a dive, the weather, the gusts,
/// the bumps and the hull.</summary>
public sealed class AirFeelTests
{
    private const long Seed = 20260729;

    private static readonly AirWeather Storm = new() { State = "storm", Intensity = 1f, Wind = 1f, Thickness = 1f, Speed = 60f, Height = 100f, Y = 100f };

    private static PlanetType Planet(string key)
        => TestContent.Shared.GetPlanet(key) ?? throw new InvalidOperationException(key);

    /// <summary>The values the server's own formula gave before it moved: the fog of every existing world depends on them.</summary>
    [Theory]
    [InlineData("sys0-p1", 1L, 0.24595101853971163)]
    [InlineData("sys0-p2", 1L, 0.2459418631265736)]
    [InlineData("sys3-p4-m1", 123456789012L, 0.6717143511100938)]
    [InlineData("sol-earth", -42L, 0.7977569237811857)]
    [InlineData("home", 20260729L, 0.5821194781414512)]
    public void TheDensity_IsTheServersOldFormula(string body, long seed, double expected)
    {
        Assert.Equal(expected, AirDensity.Of(null, airless: false, body, seed));
        Assert.Equal(expected, AirDensity.Of(new PlanetType(), airless: false, body, seed));
        Assert.Equal(0.0, AirDensity.Of(null, airless: true, body, seed));
    }

    [Fact]
    public void ATypesOwnDensity_Wins_AndIsClamped()
    {
        Assert.Equal(0.95, AirDensity.Of(new PlanetType { AtmosphereDensity = 0.95 }, airless: false, "a", 1));
        Assert.Equal(1.0, AirDensity.Of(new PlanetType { AtmosphereDensity = 7 }, airless: false, "a", 1));
        Assert.Equal(0.0, AirDensity.Of(new PlanetType { AtmosphereDensity = 0.95 }, airless: true, "a", 1));
    }

    [Fact]
    public void TheWorlds_FeelAsThickAsTheyAre()
    {
        float moon = AirFeel.Thickness(new PlanetType { Atmosphere = "none", AtmosphereHeight = 200 }, "m", Seed);
        float mars = AirFeel.Thickness(new PlanetType { AtmosphereDensity = 0.15, AtmosphereHeight = 300 }, "m", Seed);
        float usual = AirFeel.Thickness(new PlanetType { AtmosphereDensity = 0.5, AtmosphereHeight = 230 }, "m", Seed);
        float gas = AirFeel.Thickness(new PlanetType { SeaFluid = "gas", AtmosphereHeight = 420 }, "m", Seed);
        float venus = AirFeel.Thickness(new PlanetType { AtmosphereDensity = 0.95, AtmosphereHeight = 310 }, "m", Seed);
        Assert.Equal(0f, moon);
        Assert.InRange(mars, 0.15f, 0.25f);
        Assert.Equal(0.5f, usual, 3);
        Assert.InRange(gas, 0.75f, 1f);
        Assert.Equal(1f, venus, 3);
        Assert.Equal(AirFeel.UsualThickness, AirFeel.Thickness(null, "m", Seed));
        Assert.Equal(0f, AirFeel.Thickness(new PlanetType { SpaceSky = true, AtmosphereDensity = 0.9, AtmosphereHeight = 230 }, "m", Seed));
    }

    /// <summary>The same rule on the shipped planets.</summary>
    [Fact]
    public void ThickAir_IsDivedLongerAndHarder_ThanThinAir()
    {
        float last = -1f;
        foreach (string key in new[] { "sol_mars", "sol_venus" })
        {
            float air = AirFeel.Thickness(Planet(key), key, Seed);
            Assert.True(air > last, key);
            last = air;
        }

        for (int i = 1; i <= 20; i++)
        {
            float thin = (i - 1) / 20f, thick = i / 20f;
            Assert.True(AirFeel.GlowSeconds(thick) > AirFeel.GlowSeconds(thin));
            Assert.True(AirFeel.FilmSeconds(thick) > AirFeel.FilmSeconds(thin));
            Assert.True(AirFeel.DiveStrength(thick, 0f) > AirFeel.DiveStrength(thin, 0f));
        }

        Assert.Equal((2f, 7f), (AirFeel.GlowSeconds(0f), AirFeel.GlowSeconds(1f)));
        Assert.Equal((3.2f, 5.5f), (AirFeel.FilmSeconds(0f), AirFeel.FilmSeconds(1f)));
        Assert.Equal(AirFeel.AirlessStrength, AirFeel.DiveStrength(0f, 1f)); // no air, no storm
        Assert.Equal(1f, AirFeel.DiveStrength(1f, 1f));
        Assert.Equal(0.25f, AirFeel.DiveStrength(0.4f, 1f) - AirFeel.DiveStrength(0.4f, 0f), 3);
    }

    /// <summary>The server must not move the player while the hull still glows.</summary>
    [Fact]
    public void TheServer_WaitsLongerThanTheLongestGlow()
    {
        Assert.True(AtmosphereFlightRules.CoverWaitSeconds >= AirFeel.GlowSeconds(1f) + AirRouteRun.DiveCloseSeconds + 3);
        Assert.True(AtmosphereFlightRules.CoverWaitSeconds < AtmosphereFlightRules.EntryStallSeconds);
    }

    [Fact]
    public void TheDive_Swells_Peaks_AndCalmsDown()
    {
        Assert.Equal(0f, AirFeel.DiveCourse(AirStage.Glow, 0f, 4f));
        Assert.Equal(0.85f, AirFeel.DiveCourse(AirStage.Glow, 2f, 4f), 3); // with the heat, half-way
        Assert.Equal(0.85f, AirFeel.DiveCourse(AirStage.Glow, 4f, 4f), 3);
        Assert.Equal(0.85f, AirFeel.DiveCourse(AirStage.Closing, 0f, 4f), 3);
        Assert.Equal(1f, AirFeel.DiveCourse(AirStage.Closing, 1.2f, 4f), 3);
        Assert.Equal(1f, AirFeel.DiveCourse(AirStage.Waiting, 0f, 4f), 3);
        Assert.Equal(0.25f, AirFeel.DiveCourse(AirStage.Waiting, 4f, 4f), 3);
        Assert.Equal(0.25f, AirFeel.DiveCourse(AirStage.Waiting, 60f, 4f), 3);
        Assert.Equal(0.25f, AirFeel.DiveCourse(AirStage.Thinning, 0f, 4f), 3);
        Assert.Equal(0f, AirFeel.DiveCourse(AirStage.Thinning, 1.5f, 4f), 3);
        foreach (var stage in new[] { AirStage.None, AirStage.Handover, AirStage.Returning })
        {
            Assert.Equal(0f, AirFeel.DiveCourse(stage, 1f, 4f));
        }
    }

    [Fact]
    public void TheLandingFilm_IsStrongestAtTheClouds_AndCalmAtItsEnds()
    {
        Assert.Equal(0f, AirFeel.FilmCourse(0f));
        Assert.Equal(1f, AirFeel.FilmCourse(0.7f), 3);
        Assert.Equal(0.25f, AirFeel.FilmCourse(1f), 3);

        var moon = new DescentAir(airless: true, 0.9f, 1f);
        var mars = new DescentAir(airless: false, 0.2f, 0f);
        var venus = new DescentAir(airless: false, 1f, 0f);
        Assert.Equal(AirFeel.AirlessStrength, moon.Strength);
        Assert.Equal(3.2f, moon.Seconds, 3);
        Assert.True(moon.Seconds < mars.Seconds && mars.Seconds < venus.Seconds);
        Assert.True(moon.Shake(0.7f) < mars.Shake(0.7f) && mars.Shake(0.7f) < venus.Shake(0.7f));
        Assert.InRange(default(DescentAir).Seconds, 3.2f, 5.5f); // before anything is read
        Assert.True(new DescentAir(airless: false, 0f, 0f).Strength > AirFeel.AirlessStrength); // the body's look says it has air
    }

    [Fact]
    public void TheKindsOfWeather_StandInOrder_AndAllAreKnown()
    {
        string[][] ranks = { new[] { "clear", "fog", "drizzle" }, new[] { "rain" }, new[] { "acid_rain", "ember_fall" }, new[] { "ion_storm" }, new[] { "storm", "blizzard", "gale", "toxic_storm" } };
        float last = -1f;
        foreach (string[] rank in ranks)
        {
            float share = AirFeel.WeatherShare(rank[0]);
            Assert.True(share > last, rank[0]);
            Assert.All(rank, state => Assert.Equal(share, AirFeel.WeatherShare(state)));
            last = share;
        }

        Assert.All(ranks.SelectMany(r => r), state => Assert.True(WeatherCatalog.Find(state) is not null, state));
        Assert.Equal(0f, AirFeel.WeatherShare(null));
    }

    [Fact]
    public void TheWeather_FollowsTheAir_TheWind_TheSpeed_AndTheHeight()
    {
        float full = AirFeel.WeatherStrength(Storm);
        Assert.Equal(1f, full, 3);
        Assert.True(AirFeel.WeatherStrength(Storm with { Thickness = 0.2f }) < full);
        Assert.True(AirFeel.WeatherStrength(Storm with { Wind = 0.2f }) < full);
        Assert.True(AirFeel.WeatherStrength(Storm with { Speed = 0f }) < full);
        Assert.Equal(0.5f, AirFeel.WeatherStrength(Storm with { Intensity = 0.5f }), 3);
        Assert.Equal(0f, AirFeel.WeatherStrength(Storm with { Thickness = 0f })); // no air
        Assert.Equal(0f, AirFeel.WeatherStrength(Storm with { Intensity = 0f }));
        Assert.Equal(0f, AirFeel.WeatherStrength(Storm with { Height = 1f }));    // on its place
        Assert.Equal(0f, AirFeel.WeatherStrength(Storm with { State = "clear" }));
        Assert.Equal(0f, AirFeel.WeatherStrength(Storm with { Intensity = float.NaN }));
    }

    [Fact]
    public void AboveTheClouds_ItIsCalm()
    {
        var clouds = Storm with { CloudBase = 150f, CloudTop = 190f };
        Assert.Equal(1f, AirFeel.WeatherStrength(clouds with { Y = 150f }), 3);
        Assert.InRange(AirFeel.WeatherStrength(clouds with { Y = 170f }), 0.4f, 0.6f);
        Assert.Equal(0f, AirFeel.WeatherStrength(clouds with { Y = 190f }));
        Assert.Equal(0f, AirFeel.WeatherStrength(clouds with { Y = 400f }));
    }

    /// <summary>Gusts, not an even buzz: over a minute the strength is now low, now high, and it never jumps.</summary>
    [Fact]
    public void TheGusts_RiseAndFall_WithoutAJump()
    {
        float least = 1f, most = 0f, last = AirFeel.Gust(0, Seed);
        for (double t = 0; t < 60; t += 1 / 60.0)
        {
            float gust = AirFeel.Gust(t, Seed);
            Assert.InRange(gust, 0.3f, 1f);
            Assert.True(Math.Abs(gust - last) < 0.06f, $"jump at {t}");
            (least, most, last) = (Math.Min(least, gust), Math.Max(most, gust), gust);
        }

        Assert.True(least < 0.45f && most > 0.85f, $"{least} to {most}");
    }

    /// <summary>A bump now and then: each one is felt and heard once, whatever the frame rate.</summary>
    [Theory]
    [InlineData(15)]
    [InlineData(144)]
    public void EveryBump_IsAnnouncedOnce(int framesPerSecond)
    {
        int bumps = 0;
        double step = 1.0 / framesPerSecond;
        for (int i = 0; i < 300 * framesPerSecond; i++)
        {
            float size = AirFeel.BumpBetween(i * step, (i + 1) * step, Seed);
            if (size > 0f)
            {
                bumps++;
                Assert.InRange(size, 0.6f, 1f);
                Assert.True(AirFeel.Bump(((i + 1) * step) + 0.1, Seed) > 0.4f * size);
            }
        }

        int expected = Enumerable.Range(0, 60).Count(cell => Enumerable.Range(0, 500).Any(k => AirFeel.Bump((cell * 5) + (k * 0.01), Seed) > 0f));
        Assert.Equal(expected, bumps);
        Assert.InRange(bumps, 25, 58);
    }

    [Fact]
    public void TheHull_StaysInBounds_FollowsTheStrength_AndNeverJumps()
    {
        var last = AirFeel.Sway(0, Seed, 1f);
        float widest = 0f;
        for (int i = 0; i < 144 * 60; i++)
        {
            double t = i / 144.0;
            var s = AirFeel.Sway(t, Seed, 1f);
            Assert.InRange(s.Pitch, -1.5f, 1.5f);
            Assert.InRange(s.Yaw, -0.8f, 0.8f);
            Assert.InRange(s.Roll, -3f, 3f);
            Assert.InRange(s.Lift, -0.6f, 0.25f);
            Assert.True(Math.Abs(s.Roll - last.Roll) < 0.35f && Math.Abs(s.Lift - last.Lift) < 0.08f, $"jump at {t}");
            widest = Math.Max(widest, Math.Abs(s.Roll));
            last = s;

            Assert.Equal(default, AirFeel.Sway(t, Seed, 0f));
            Assert.Equal(s.Roll * 0.5f, AirFeel.Sway(t, Seed, 0.5f).Roll, 4);
        }

        Assert.True(widest > 1.5f, $"{widest}"); // it is seen
        Assert.NotEqual(AirFeel.Sway(7, Seed, 1f), AirFeel.Sway(7, Seed + 1, 1f));
    }

    /// <summary>The camera's shake is the square of its level: held at this level it follows the strength in proportion.</summary>
    [Fact]
    public void TheCamerasLevel_MakesTheAngleFollowTheStrength()
    {
        Assert.Equal(0f, AirFeel.CameraLevel(0f, 0.3f));
        float half = AirFeel.CameraLevel(0.5f, 0.3f), full = AirFeel.CameraLevel(1f, 0.3f);
        Assert.Equal(0.3f, full * full, 4);
        Assert.Equal(0.15f, half * half, 4);
    }
}
