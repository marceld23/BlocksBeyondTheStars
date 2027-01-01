// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4918: how high the grav boots jump and bounce, with the numbers of the shipped item.</summary>
public sealed class GravBootRulesTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static ItemDefinition Item => Content.GetItem("grav_boots")!;

    private static GravBootsProperties Boots => Item.GravBoots!;

    private static float Jump(float g, bool boots = true, float bio = 1f)
        => GravBootRules.FullJump(GravBootRules.PlainJump(g) * bio, 0.6f, boots ? Boots : null, g);

    [Theory]
    [InlineData(0.2f, 6.1f, 9.8f, 9.8f)] // a wreck
    [InlineData(0.35f, 3.5f, 5.6f, 8.0f)]
    [InlineData(0.55f, 2.2f, 3.6f, 5.9f)]
    [InlineData(0.85f, 1.4f, 2.3f, 3.8f)]
    [InlineData(1.0f, 1.2f, 2.0f, 3.2f)]
    [InlineData(1.3f, 1.2f, 2.0f, 2.8f)]
    [InlineData(1.6f, 1.2f, 2.0f, 2.5f)]
    public void AFullJump_IsAsHighAsPlanned(float g, float plain, float springs, float boots)
    {
        Assert.Equal(0.6f, Item.JumpBoost, 3);
        Assert.Equal(plain, GravBootRules.PlainJump(g), 0.051f);
        Assert.Equal(springs, Jump(g, boots: false), 0.051f);
        Assert.Equal(boots, Jump(g), 0.051f);
    }

    [Fact]
    public void TheBoots_AreNeverWorseThanSpringBoots_AndDoLessWhereThePullIsStrong()
    {
        float before = float.MaxValue;
        for (float g = 0.2f; g <= 2.5f; g += 0.01f)
        {
            float jump = Jump(g);
            Assert.True(jump >= Jump(g, boots: false), $"{g:0.00} g");
            Assert.True(jump <= before + 1e-4f, $"at {g:0.00} g the jump rises again");
            before = jump;
        }

        Assert.True(Jump(1.6f) < Jump(0.35f) - 5f);
    }

    [Fact]
    public void NoJump_PassesTwelveBlocks_WhateverIsWornTogether()
    {
        // The bio lab's strongest jump preparation (+40 %) in a wreck: 13.7 blocks on spring boots before.
        Assert.Equal(12f, Jump(0.2f, boots: false, bio: 1.4f), 3);
        Assert.Equal(12f, Jump(0.2f, bio: 1.4f), 3);
        Assert.Equal(1.4f * 6.125f, GravBootRules.FullJump(1.4f * 6.125f, 0f, null, 0.2f), 3); // without boots nothing is cut off
        for (float g = 0.35f; g <= 2.5f; g += 0.05f)
        {
            Assert.True(Jump(g, bio: 1.4f) <= 8f, $"on a body ({g:0.00} g) eight blocks are the most");
        }
    }

    /// <summary>The bounces after a clean fall, each from the height of the one before.</summary>
    private static List<float> Chain(float g, float fall)
    {
        var bounces = new List<float>();
        for (float next = fall; bounces.Count < 50;)
        {
            next = GravBootRules.BounceHeight(Boots, next, GravBootRules.SpeedFor(next, g), g);
            if (next <= 0f)
            {
                break;
            }

            bounces.Add(next);
        }

        return bounces;
    }

    [Theory]
    [InlineData(0.2f, 4f, 1.6f)]
    [InlineData(0.2f, 10f, 4.0f, 1.6f)]
    [InlineData(0.2f, 17f, 6.8f, 2.7f, 1.1f)] // the fall a player reported
    [InlineData(0.2f, 20f, 8.0f, 3.2f, 1.3f)]
    [InlineData(0.2f, 40f, 10f, 4.0f, 1.6f)]
    [InlineData(0.35f, 4f, 1.6f)]
    [InlineData(0.35f, 10f, 4.0f, 1.6f)]
    [InlineData(0.35f, 20f, 8.0f, 3.2f, 1.3f)]
    [InlineData(0.35f, 80f, 10f, 4.0f, 1.6f)]
    [InlineData(1f, 4f, 1.6f)]
    [InlineData(1f, 10f, 4.0f, 1.6f)]
    [InlineData(1f, 20f, 8.0f, 3.2f, 1.3f)]
    [InlineData(1f, 40f, 9.0f, 3.6f, 1.4f)]
    [InlineData(1.6f, 4f, 1.6f)]
    [InlineData(1.6f, 10f, 4.0f, 1.6f)]
    [InlineData(1.6f, 20f, 5.6f, 2.3f)]
    [InlineData(1.6f, 200f, 5.6f, 2.3f)]
    public void EveryChainOfBounces_IsAsPlanned_AndEnds(float g, float fall, params float[] planned)
    {
        var bounces = Chain(g, fall);
        Assert.Equal(planned.Length, bounces.Count);
        for (int i = 0; i < planned.Length; i++)
        {
            Assert.Equal(planned[i], bounces[i], 0.051f);
        }
    }

    [Fact]
    public void ABrakedFall_BouncesOnlyAsItsSpeedSays()
    {
        Assert.Equal(0f, GravBootRules.BounceHeight(Boots, 300f, 2.5f, 1f)); // the wing's sink, the landing after a panel
        float from8 = GravBootRules.BounceHeight(Boots, 300f, GravBootRules.SpeedFor(8f, 1f), 1f);
        Assert.InRange(from8, 3.2f, 4.8f);
    }

    [Fact]
    public void AMissingOrBrokenPull_StaysInsideTheRails()
    {
        foreach (float g in new[] { float.NaN, 0f, -1f, 100f })
        {
            Assert.InRange(Jump(g), 1.2f, 12f);
            Assert.InRange(GravBootRules.SpeedFor(5f, g), 1f, 40f);
        }
    }
}
