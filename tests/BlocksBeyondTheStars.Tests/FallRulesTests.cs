// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4903: the one rule for a harmless landing that the client and the server share.</summary>
public sealed class FallRulesTests
{
    private static float Safe(float g) => FallRules.SafeSpeed * FallRules.SafeSpeedShare(g);

    [Theory]
    [InlineData(0.35f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    [InlineData(1.6f)]
    [InlineData(2.5f)]
    public void EveryBody_KeepsAboutFiveHarmlessBlocks(float g)
    {
        Assert.Equal(14f * MathF.Sqrt(g), Safe(g), 3);
        Assert.Equal(4.9f, Drop(g), 2);
    }

    [Fact]
    public void AWrecksFaintPull_CountsTheLandingSpeed_AndNoBodyIsThatLight()
    {
        Assert.Equal(FallRules.SafeSpeed, Safe(0.2f));
        Assert.InRange(Drop(0.2f), 24f, 25f);
        foreach (WorldConstants.WorldSizeClass cls in Enum.GetValues<WorldConstants.WorldSizeClass>())
        {
            Assert.True(BodyGravity.BandFor(cls).Lo > FallRules.FaintPull, $"{cls} keeps its rule");
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void AMissingGravity_CountsAsOneG(float g) => Assert.Equal(FallRules.SafeSpeed, Safe(g));

    [Theory]
    [InlineData(0.2f)]
    [InlineData(0.35f)]
    [InlineData(0.55f)]
    [InlineData(1f)]
    [InlineData(1.6f)]
    [InlineData(2.5f)]
    public void APlainJumpOnFlatGround_NeverHurts(float g)
    {
        // PlayerController.RecomputeGravity: 7 blocks per second at 1 g, 1.225 blocks high; higher on light worlds, never lower.
        float height = 1.225f * MathF.Max(1f, 1f / g);
        float landing = MathF.Sqrt(2f * 20f * g * height);
        Assert.True(landing < Safe(g), $"at {g} g a jump lands at {landing:0.0}, harmless is {Safe(g):0.0}");
    }

    /// <summary>The blocks of drop that end at the harmless speed (the player's gravity is 20 at 1 g).</summary>
    private static float Drop(float g) => Safe(g) * Safe(g) / (2f * 20f * g);
}
