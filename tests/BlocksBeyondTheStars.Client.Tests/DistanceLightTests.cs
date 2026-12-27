// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4720: how much of a world's day level reaches its light, and where the client applies it.</summary>
public sealed class DistanceLightTests
{
    // Linear luma of today's world light: a sun-like noon, a clear noon under a red dwarf, a snow world, a full storm, a midnight.
    private const float Noon = 0.83f, RedNoon = 0.61f, SnowNoon = 0.52f, Storm = 0.49f, Midnight = 0.09f;

    [Fact]
    public void AClearDay_TakesTheWholeLevel()
    {
        Assert.Equal(SunDistance.FarLevel, DistanceLight.Share(SunDistance.FarLevel, Noon), 3);
        Assert.Equal(SunDistance.NearLevel, DistanceLight.Share(SunDistance.NearLevel, Noon), 3);
        Assert.Equal(1f, DistanceLight.Share(1f, Noon));
    }

    /// <summary>The farthest world under a sun-like star stays brighter by day than a world under a red dwarf always was.</summary>
    [Fact]
    public void TheFarthestDay_IsStillADay()
    {
        Assert.True(Noon * DistanceLight.Share(SunDistance.FarLevel, Noon) > RedNoon);
        Assert.Equal(DistanceLight.DayFloor, RedNoon * DistanceLight.Share(SunDistance.FarLevel, RedNoon), 3);
        Assert.Equal(DistanceLight.DayFloor, SnowNoon * DistanceLight.Share(SunDistance.FarLevel, SnowNoon), 3);
    }

    /// <summary>A storm, a dusk and a night on a far world are exactly as bright as they were: distance never adds up with them.</summary>
    [Theory]
    [InlineData(Storm)]
    [InlineData(0.35f)]
    [InlineData(Midnight)]
    [InlineData(0f)]
    public void WhatIsAlreadyDim_GetsNoDimmer(float luma)
        => Assert.Equal(1f, DistanceLight.Share(SunDistance.FarLevel, luma));

    [Fact]
    public void ANight_IsNotBrighterNearTheStar_AndWhiteGroundDoesNotBurnOut()
    {
        Assert.Equal(1f, DistanceLight.Share(SunDistance.NearLevel, Midnight));
        Assert.Equal(DistanceLight.DayCeiling, 0.95f * DistanceLight.Share(SunDistance.NearLevel, 0.95f), 3);
        Assert.Equal(1f, DistanceLight.Share(SunDistance.NearLevel, 1.2f), 3); // brighter than the ceiling already: untouched
    }

    /// <summary>From midnight to noon the light only ever rises, without a step, whatever the distance.</summary>
    [Fact]
    public void AMorning_RisesWithoutADip()
    {
        foreach (float level in new[] { SunDistance.FarLevel, 0.9f, 1f, 1.05f, SunDistance.NearLevel })
        {
            float before = 0f;
            for (int i = 1; i <= 1200; i++)
            {
                float luma = i / 1000f, now = luma * DistanceLight.Share(level, luma);
                Assert.True(now >= before - 1e-5f && now - before < 0.0025f, $"level {level}, luma {luma}: {before} -> {now}");
                before = now;
            }
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void ABrokenLevel_ChangesNothing(float level) => Assert.Equal(1f, DistanceLight.Share(level, Noon));

    /// <summary>An older server sends no level; its worlds stay as bright as they were.</summary>
    [Fact]
    public void AnEnvironmentWithoutALevel_IsNeutral() => Assert.Equal(1f, new WorldEnvironment().DayLevel);

    /// <summary>The light takes the level once its own colour rules are through (only then its brightness is known) and before a
    /// lightning strike; the sky and a mist of the world's own take the same share, and a station or the flight view none.</summary>
    [Fact]
    public void TheClient_AppliesItOnceToTheLight_AndTheSameShareToTheSky()
    {
        string sky = Read("Sky.cs"), look = Read("SunDistanceLook.cs");
        int golden = sky.IndexOf("GoldenLight(tint, sunColor", StringComparison.Ordinal);
        int level = sky.IndexOf("tint = SunDistanceLook.OnLight(tint, Game);", StringComparison.Ordinal);
        int bolt = sky.IndexOf("WeatherFx.LightningFlash", StringComparison.Ordinal);
        int publish = sky.IndexOf("Shader.SetGlobalColor(LightId, ShaderColor.Srgb(tint));", StringComparison.Ordinal);
        int firstSky = sky.IndexOf("sky = LuminousSky(", StringComparison.Ordinal);
        Assert.True(golden > 0 && golden < level && level < bolt && bolt < publish && publish < firstSky);
        Assert.Contains("(Mathf.Max(held, top) / top * SunDistanceLook.Share)", Read("Sky.Look.cs"));
        Assert.Contains("own ? SunDistanceLook.OnMist(ToColor(lit)) : ToColor(lit);", Read("Sky.Mist.cs"));
        Assert.Contains("!Off && AirLook.OnGround(game) ? game.Environment.DayLevel : 1f;", look);
        Assert.Contains("(srgb.linear * Share).gamma;", look); // never on the sRGB value
        Assert.Contains("case \"sundistance\": SunDistanceLook.Off = true;", Read("LookProbe.cs"));
    }

    private static string Read(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file)).Replace("\r\n", "\n");
}
