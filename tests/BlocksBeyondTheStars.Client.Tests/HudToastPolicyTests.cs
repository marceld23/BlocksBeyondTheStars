// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The HUD status toast's lifetime (#1860): it used to stay until the next server line replaced it, so "Life support lost —
/// watch your oxygen!" sat over a player breathing station air for the rest of the session. The pure policy decides the hold
/// (warnings longer, long messages as long as they take to read, #4386), the fade and the expiry.
/// </summary>
public sealed class HudToastPolicyTests
{
    [Theory]
    [InlineData("Mode: Survival · PvP: False", 8f)]
    [InlineData("Crafted: Iron plate", 8f)]
    // The resolved warning lines of ui.base.air_lost / ui.station.air_lost (EN + DE) and the base's ui.base.air_left.
    [InlineData("Warning: the base is no longer airtight — air only reaches the core zone!", 15f)]
    [InlineData("Warnung: Die Station ist nicht mehr luftdicht — Helm zu!", 15f)]
    [InlineData("Life support lost — watch your oxygen!", 15f)]
    [InlineData("Lebenserhaltung verloren — achte auf deinen Sauerstoff!", 15f)]
    [InlineData("  ⚠ Hull breach", 15f)] // leading whitespace and the glyph prefix count
    public void ShortMessages_HoldEightSeconds_WarningsFifteen(string message, float seconds)
        => Assert.Equal(seconds, HudToastPolicy.HoldSeconds(message));

    [Fact]
    public void ALongMessage_HoldsAsLongAsItTakesToRead()
    {
        Assert.Equal(8f, HudToastPolicy.HoldSeconds(new string('a', 78))); // the plain hold still covers it
        Assert.Equal(12f, HudToastPolicy.HoldSeconds(new string('a', 130)), 2);
        Assert.Equal(HudToastPolicy.HoldMaxSeconds, HudToastPolicy.HoldSeconds(new string('a', 280)));
        Assert.Equal(HudToastPolicy.HoldMaxSeconds, HudToastPolicy.HoldSeconds("Warning: " + new string('a', 280)));
        Assert.Equal(15f, HudToastPolicy.HoldSeconds("Warning: " + new string('a', 100))); // never shorter than a warning's own
    }

    [Fact]
    public void AChineseOrJapaneseCharacter_CountsAsTwo()
    {
        Assert.Equal(HudToastPolicy.HoldSeconds(new string('a', 130)), HudToastPolicy.HoldSeconds(new string('床', 65)));
        Assert.Equal(HudToastPolicy.HoldSeconds(new string('a', 130)), HudToastPolicy.HoldSeconds(new string('가', 65)));
    }

    [Fact]
    public void WarningDetectionIsAPrefixMatch_NotASubstringOne()
    {
        Assert.True(HudToastPolicy.IsWarning("Warning: reactor"));
        Assert.False(HudToastPolicy.IsWarning("No warning here")); // 'warning' mid-sentence is not a warning line
        Assert.False(HudToastPolicy.IsWarning(string.Empty));
        Assert.False(HudToastPolicy.IsWarning(null));
        Assert.Equal(8f, HudToastPolicy.HoldSeconds(null));
    }

    [Fact]
    public void AlphaHoldsAtOne_ThenFadesLinearlyToZero()
    {
        const float hold = 8f;
        Assert.Equal(1f, HudToastPolicy.Alpha(0f, hold));
        Assert.Equal(1f, HudToastPolicy.Alpha(7.99f, hold));
        Assert.Equal(1f, HudToastPolicy.Alpha(hold, hold)); // the fade starts AFTER the hold
        Assert.Equal(0.5f, HudToastPolicy.Alpha(hold + (HudToastPolicy.FadeSeconds / 2f), hold), 4);
        Assert.Equal(0f, HudToastPolicy.Alpha(hold + HudToastPolicy.FadeSeconds, hold), 4);
        Assert.Equal(0f, HudToastPolicy.Alpha(hold + 5f, hold)); // never below zero once faded
    }

    [Fact]
    public void ExpiresOnceHoldAndFadeHaveRun()
    {
        const float hold = 15f;
        Assert.False(HudToastPolicy.Expired(14.9f, hold));
        Assert.False(HudToastPolicy.Expired(hold, hold)); // still fading
        Assert.False(HudToastPolicy.Expired(hold + HudToastPolicy.FadeSeconds - 0.01f, hold));
        Assert.True(HudToastPolicy.Expired(hold + HudToastPolicy.FadeSeconds, hold));
    }

    [Fact]
    public void FadeIsHalfASecond()
    {
        // The ScreenshotDirector outwaits one HUD refresh interval (0.1 s) after blanking the message; the natural fade must be
        // short as well so a shot never catches a ghost of an old line.
        Assert.Equal(0.5f, HudToastPolicy.FadeSeconds);
    }
}
