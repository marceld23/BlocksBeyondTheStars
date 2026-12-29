// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4804: the shaking of a ship over time.</summary>
public sealed class AirShakeTests
{
    private const long Seed = 20260729;

    private static AirShakeInput Dive(AirStage stage, float strength) => new(AirRoute.SpaceToAir, stage, strength, 4f, 0f, still: true);

    private static AirShakeInput Weather(float strength, bool still = false) => new(AirRoute.None, AirStage.None, 0f, 2f, strength, still);

    private static void Run(AirShake shake, in AirShakeInput now, float seconds, int framesPerSecond = 60)
    {
        for (int i = 0; i < (int)Math.Round(seconds * framesPerSecond); i++)
        {
            shake.Step(1f / framesPerSecond, in now, Seed);
        }
    }

    [Theory]
    [InlineData(15)]
    [InlineData(144)]
    public void ADive_SwellsPeaksAndCalms_AtAnyFrameRate(int framesPerSecond)
    {
        var shake = new AirShake();
        Run(shake, Dive(AirStage.Glow, 1f), 4f, framesPerSecond);
        Assert.InRange(shake.Dive, 0.84f, 0.86f);
        Run(shake, Dive(AirStage.Closing, 1f), 1.2f, framesPerSecond);
        Assert.InRange(shake.Dive, 0.97f, 1f);
        Run(shake, Dive(AirStage.Waiting, 1f), 5f, framesPerSecond);
        Assert.InRange(shake.Dive, 0.24f, 0.27f);
        Run(shake, Dive(AirStage.Thinning, 1f), 1.7f, framesPerSecond);
        Assert.Equal(0f, shake.Dive);
        Assert.True(shake.Quiet);
    }

    [Fact]
    public void ThinAir_ShakesLess_AndAirlessLeast()
    {
        float Peak(float thickness)
        {
            var shake = new AirShake();
            Run(shake, Dive(AirStage.Closing, AirFeel.DiveStrength(thickness, 0f)), 2f);
            return shake.Dive;
        }

        Assert.True(Peak(0f) < Peak(0.2f) && Peak(0.2f) < Peak(0.5f) && Peak(0.5f) < Peak(1f));
    }

    /// <summary>The server may move the player early, the pilot may turn back: the stages jump, the shaking does not.</summary>
    [Fact]
    public void AJumpOfTheStages_IsNoJumpOfTheShaking()
    {
        var shake = new AirShake();
        float last = 0f;
        foreach (var stage in new[] { AirStage.Waiting, AirStage.Returning, AirStage.Closing, AirStage.None, AirStage.Glow })
        {
            for (int i = 0; i < 40; i++)
            {
                shake.Step(1f / 60f, Dive(stage, 1f), Seed);
                Assert.True(Math.Abs(shake.Dive - last) <= (1.5f / 60f) + 0.0001f, $"{stage} {i}");
                last = shake.Dive;
            }
        }
    }

    [Fact]
    public void BadWeather_ComesInGusts_AndGoesSoftly()
    {
        var shake = new AirShake();
        shake.Step(1f / 60f, Weather(1f), Seed);
        Assert.InRange(shake.Weather, 0f, 0.02f); // no blow out of nothing
        float least = 1f, most = 0f;
        int bumps = 0;
        Run(shake, Weather(1f), 3f);
        for (int i = 0; i < 60 * 60; i++)
        {
            shake.Step(1f / 60f, Weather(1f), Seed);
            (least, most) = (Math.Min(least, shake.Weather), Math.Max(most, shake.Weather));
            bumps += shake.NewBump > 0f ? 1 : 0;
        }

        Assert.True(least < 0.45f && most > 0.85f, $"{least} to {most}");
        Assert.InRange(bumps, 4, 12);

        Run(shake, Weather(1f, still: true), 0.8f); // a landing begins
        Assert.Equal(0f, shake.Weather);
    }

    [Fact]
    public void LightWeather_HasNoBumps()
    {
        var shake = new AirShake();
        for (int i = 0; i < 60 * 60; i++)
        {
            shake.Step(1f / 60f, Weather(0.15f), Seed);
            Assert.Equal(0f, shake.NewBump);
        }
    }

    /// <summary>In a pause the world's clock gives 0: the hull stands where it was.</summary>
    [Fact]
    public void WithoutTime_NothingMoves()
    {
        var shake = new AirShake();
        Run(shake, Weather(1f), 5f);
        var before = (shake.Time, shake.Weather, shake.Dive);
        shake.Step(0f, Weather(1f), Seed);
        shake.Step(float.NaN, Weather(1f), Seed);
        Assert.Equal(before, (shake.Time, shake.Weather, shake.Dive));
        Assert.Equal(0f, shake.NewBump);
        shake.Clear();
        Assert.True(shake.Quiet);
    }
}
