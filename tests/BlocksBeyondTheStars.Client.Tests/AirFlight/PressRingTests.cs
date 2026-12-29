// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4793: the ring that fills while the pilot keeps pushing.</summary>
public sealed class PressRingTests
{
    /// <summary>Whoever flies at a planet and just goes on dives in too: a second later than with a new push, and only once.</summary>
    [Theory]
    [InlineData(10)]
    [InlineData(60)]
    [InlineData(240)]
    public void ThePushThatBroughtTheShipHere_CountsASecondLater(int fps)
    {
        var ring = new PressRing();
        for (int i = 0; i < fps * 0.9f; i++)
        {
            Assert.False(ring.Step(true, true, 1f / fps));
        }

        Assert.Equal(0f, ring.Fill);
        Assert.False(ring.Armed);

        int frames = 0, full = 0;
        for (int i = 0; i < fps * 8; i++)
        {
            frames += full == 0 ? 1 : 0;
            full += ring.Step(true, true, 1f / fps) ? 1 : 0;
        }

        Assert.InRange((0.9f * fps + frames) / fps, 2.9f, 3.2f);
        Assert.Equal(1, full);
    }

    [Fact]
    public void ANewPush_CountsAtOnce()
    {
        var ring = new PressRing();
        ring.Step(true, true, 0.1f);
        ring.Step(true, false, 1f / 60f);
        Assert.True(ring.Armed);
        ring.Step(true, true, 0.1f);
        Assert.True(ring.Fill > 0f);
    }

    /// <summary>Along the planet instead of at it: that push never begins to count.</summary>
    [Fact]
    public void AnOldPushTheWrongWay_NeverCounts()
    {
        var ring = new PressRing();
        for (int i = 0; i < 600; i++)
        {
            Assert.False(ring.Step(true, true, 1f / 60f, counts: false));
        }

        Assert.False(ring.Armed);
        Assert.Equal(0f, ring.Fill);
    }

    /// <summary>Two seconds, whether the machine draws 10 or 240 pictures a second.</summary>
    [Theory]
    [InlineData(10)]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(240)]
    public void ItFills_InTwoSeconds_AtAnyFrameRate(int fps)
    {
        var ring = Armed();
        int frames = 0;
        while (!ring.Step(true, true, 1f / fps))
        {
            Assert.InRange(++frames, 0, (fps * 2) + 1);
        }

        Assert.InRange((frames + 1) / (float)fps, 2f - (1.5f / fps), 2f + (1.5f / fps));
        Assert.Equal(1f, ring.Fill);
    }

    [Fact]
    public void ItIsFullOnce_AndWantsANewPush()
    {
        var ring = Armed();
        int full = 0;
        for (int i = 0; i < 600; i++)
        {
            full += ring.Step(true, true, 1f / 60f) ? 1 : 0;
        }

        Assert.Equal(1, full);
    }

    /// <summary>"Keep climbing" (#4798): the push that brought the ship to the top counts, but only once — a no of the server does not
    /// ask again by itself while the key is still down.</summary>
    [Fact]
    public void WhereItGoesOn_ThePushCountsAtOnce_AndOnlyOnce()
    {
        var ring = new PressRing(patience: 0f);
        ring.Step(false, true, 1f / 60f);
        int full = 0;
        for (int i = 0; i < 600; i++)
        {
            bool offered = i is < 200 or > 260; // the clouds of the climb come and go
            full += ring.Step(offered, true, 1f / 60f) ? 1 : 0;
        }

        Assert.Equal(1, full);
        ring.Step(false, false, 0f); // let go behind the clouds
        ring.Step(true, true, 0.1f);
        Assert.True(ring.Fill > 0f);
    }

    [Fact]
    public void LetGo_ItRunsEmptyInASecond_AndStaysArmed()
    {
        var ring = Armed();
        for (int i = 0; i < 90; i++)
        {
            ring.Step(true, true, 1f / 60f);
        }

        Assert.Equal(0.75f, ring.Fill, 2);
        for (int i = 0; i < 30; i++)
        {
            ring.Step(true, false, 1f / 60f);
        }

        Assert.Equal(0.25f, ring.Fill, 2);
        for (int i = 0; i < 30; i++)
        {
            ring.Step(true, false, 1f / 60f);
        }

        Assert.Equal(0f, ring.Fill);
        Assert.True(ring.Armed);
    }

    [Fact]
    public void APushTheWrongWay_EmptiesTheRing_AndTheRightWayGoesOn()
    {
        var ring = Armed();
        ring.Step(true, true, 0.2f);
        float before = ring.Fill;
        ring.Step(true, true, 0.05f, counts: false);
        Assert.True(ring.Fill < before);
        float turnedAway = ring.Fill;
        ring.Step(true, true, 0.05f);
        Assert.True(ring.Fill > turnedAway);
    }

    [Fact]
    public void NoLongerOffered_NothingIsLeft()
    {
        var ring = Armed();
        ring.Step(true, true, 0.2f);
        ring.Step(false, true, 0.02f);
        Assert.Equal(0f, ring.Fill);
        Assert.False(ring.Armed);
        ring.Step(true, true, 0.2f);
        Assert.Equal(0f, ring.Fill); // still the old push
    }

    [Fact]
    public void AHitch_AndAHeldClock_DoNotFillIt()
    {
        var ring = Armed();
        Assert.False(ring.Step(true, true, 30f));
        Assert.InRange(ring.Fill, 0f, 0.2f);
        float fill = ring.Fill;
        ring.Step(true, true, 0f);
        ring.Step(true, true, float.NaN);
        Assert.Equal(fill, ring.Fill);
    }

    private static PressRing Armed()
    {
        var ring = new PressRing();
        ring.Step(true, false, 1f / 60f);
        return ring;
    }
}
