// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4338: an item frame built before its icon was ready is tried again — not every frame, but after half a second and
/// then at doubling intervals up to 8 s; never with nothing waiting; a newly noted frame starts the short interval anew.
/// </summary>
public sealed class IconRetryQueueTests
{
    [Fact]
    public void NothingWaiting_IsNeverDue()
    {
        var queue = new IconRetryQueue();
        Assert.False(queue.Due(0f));
        Assert.False(queue.Due(1000f));
    }

    [Fact]
    public void ANotedFrame_IsDueAfterHalfASecond_NotBefore()
    {
        var queue = new IconRetryQueue();
        queue.Note("", 7, now: 10f);
        Assert.Equal(1, queue.Count);
        Assert.False(queue.Due(10.2f));
        Assert.True(queue.Due(10.5f));
        Assert.False(queue.Due(10.6f)); // asked again on the very next frame: not yet
    }

    [Fact]
    public void RetriesBackOff_DoublingUpToEightSeconds()
    {
        var queue = new IconRetryQueue();
        queue.Note("ship-1", 3, now: 0f);
        float now = IconRetryQueue.FirstDelay;
        Assert.True(queue.Due(now));
        float[] gaps = { 1f, 2f, 4f, 8f, 8f };
        foreach (float gap in gaps)
        {
            Assert.False(queue.Due(now + gap - 0.01f));
            Assert.True(queue.Due(now + gap));
            now += gap;
        }
    }

    [Fact]
    public void ANewFrame_StartsTheShortIntervalAnew()
    {
        var queue = new IconRetryQueue();
        queue.Note("", 1, now: 0f);
        Assert.True(queue.Due(0.5f));
        Assert.True(queue.Due(1.5f));
        Assert.True(queue.Due(3.5f)); // the next one would be 4 s later
        queue.Note("", 2, now: 4f);
        Assert.True(queue.Due(4.5f));
    }

    [Fact]
    public void NotingTheSameFrameTwice_KeepsOneEntryAndDoesNotPostponeIt()
    {
        var queue = new IconRetryQueue();
        queue.Note("", 1, now: 0f);
        queue.Note("", 1, now: 0.4f);
        Assert.Equal(1, queue.Count);
        Assert.True(queue.Due(0.5f));
    }

    [Fact]
    public void ForgettingTheLastFrame_OrClearing_EndsTheRetries()
    {
        var queue = new IconRetryQueue();
        queue.Note("", 1, now: 0f);
        queue.Note("ship-1", 1, now: 0f);
        queue.Forget("", 1);
        Assert.Equal(new[] { ("ship-1", 1) }, queue.Waiting);
        queue.Forget("ship-1", 1);
        Assert.False(queue.Due(100f));

        queue.Note("", 5, now: 0f);
        queue.Clear();
        Assert.Equal(0, queue.Count);
        Assert.False(queue.Due(100f));
    }
}
