// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4419: a sleeping creature lies down onto its ground, never into it — the lying-down lowers the body by a share
/// of the leg length, but never past the body's own clearance above the ground.</summary>
public sealed class CreatureRestPoseTests
{
    /// <summary>The standard body: the belly slab's underside sits 0.52 body units above the feet, whatever the legs.</summary>
    private const float BellyAboveFeet = 0.52f;

    [Theory]
    [InlineData(2.33f, 0.75f, true)]  // Lyxette's sleeper (sp4, a giant by size), shortest legs
    [InlineData(2.33f, 1.40f, true)]  // the same species with the longest legs
    [InlineData(1.30f, 0.75f, false)] // an ordinary animal
    [InlineData(1.30f, 1.40f, false)] // an ordinary animal on long legs — 0.36 blocks deep before the fix
    [InlineData(0.40f, 1.40f, false)] // the smallest size
    public void ASleeper_LiesDown_WithItsBellyAboveTheGround(float size, float legLong, bool giant)
    {
        float unit = 0.5f * size;
        float legLength = 1.1f * unit * 0.9f * legLong; // CreatureBuilder: hip height = body height · 0.9 · leg share
        float limit = CreatureRestPose.LieDownLimit(BellyAboveFeet * unit, unit);

        float drop = CreatureRestPose.BodyDrop(rest: 1f, perched: false, lurk: 0f, legLength, giant, limit);

        float bellyY = BellyAboveFeet * unit - drop;
        Assert.True(bellyY >= CreatureRestPose.Margin(unit) - 1e-5f, $"belly at {bellyY:0.000}, below the margin");
        Assert.True(drop > 0f, "a sleeper still lies down");
    }

    [Fact]
    public void AShortLeggedSleeper_KeepsTheFullLieDown_WhenItsBellyHasRoom()
    {
        // A body far above the ground: the clearance never bites, the drop is the plain share of the leg length.
        float drop = CreatureRestPose.BodyDrop(rest: 1f, perched: false, lurk: 0f, legLength: 1f, giant: false, limit: 5f);
        Assert.Equal(CreatureRestPose.LieShare, drop, 5);
    }

    [Fact]
    public void AGiant_KneelsLessDeep()
    {
        float giant = CreatureRestPose.BodyDrop(1f, false, 0f, 1f, giant: true, limit: 5f);
        float normal = CreatureRestPose.BodyDrop(1f, false, 0f, 1f, giant: false, limit: 5f);
        Assert.True(giant < normal);
    }

    [Fact]
    public void LyingDown_IsBlendedIn_AndAwakeNothingDrops()
    {
        Assert.Equal(0f, CreatureRestPose.BodyDrop(0f, false, 0f, 1f, false, 5f));
        float half = CreatureRestPose.BodyDrop(0.5f, false, 0f, 1f, false, 5f);
        float full = CreatureRestPose.BodyDrop(1f, false, 0f, 1f, false, 5f);
        Assert.Equal(full * 0.5f, half, 5);
    }

    [Fact]
    public void ALurkingAmbusher_FlattensOnlyDownToItsClearance()
    {
        float limit = CreatureRestPose.LieDownLimit(0.2f, 0.5f);
        float drop = CreatureRestPose.BodyDrop(0f, false, lurk: 1f, legLength: 1.5f, giant: false, limit);
        Assert.Equal(limit, drop, 5);
    }

    [Fact]
    public void APerchedBird_SettlesALittle()
        => Assert.Equal(CreatureRestPose.PerchShare, CreatureRestPose.BodyDrop(0f, true, 0f, 1f, false, 5f), 5);

    [Theory]
    [InlineData(0f)]
    [InlineData(0.01f)]
    [InlineData(-0.3f)] // a part already below the feet (a hanging fin): the body does not go down at all
    public void ABodyAlreadyAtTheGround_DoesNotGoDown(float lowestPartY)
    {
        float limit = CreatureRestPose.LieDownLimit(lowestPartY, 0.5f);
        Assert.Equal(0f, limit);
        Assert.Equal(0f, CreatureRestPose.BodyDrop(1f, false, 0f, 1f, false, limit));
    }

    [Theory]
    [InlineData(0.1f, 0.02f)] // a tiny body: the 2 cm floor
    [InlineData(1.0f, 0.04f)]
    [InlineData(4.0f, 0.16f)] // a titan's unit
    public void TheMargin_GrowsWithTheBody(float unit, float expected)
        => Assert.Equal(expected, CreatureRestPose.Margin(unit), 5);
}
