// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4302: the F that leaves the train neither swings nor fires — not in its frame and not on its release.</summary>
public sealed class TrainExitFireLatchTests
{
    [Fact]
    public void TheExitPress_TakesTheFireKey_UntilItComesUp()
    {
        bool latch = TrainExitFireLatch.Hold(false, exitThisFrame: true, fireDown: true, fireHeld: true);
        Assert.True(latch); // the exit frame: no swing, no shot

        latch = TrainExitFireLatch.Hold(latch, exitThisFrame: false, fireDown: false, fireHeld: true);
        Assert.True(latch); // still held: the bow does not draw, the beam does not fire

        latch = TrainExitFireLatch.Hold(latch, exitThisFrame: false, fireDown: false, fireHeld: false);
        Assert.False(latch); // released: nothing left to suppress

        latch = TrainExitFireLatch.Hold(latch, exitThisFrame: false, fireDown: true, fireHeld: true);
        Assert.False(latch); // a fresh press fires as always
    }

    [Fact]
    public void AnExitWithoutTheFireKey_LatchesNothing()
    {
        Assert.False(TrainExitFireLatch.Hold(false, exitThisFrame: true, fireDown: false, fireHeld: false));
        Assert.False(TrainExitFireLatch.Hold(false, exitThisFrame: true, fireDown: false, fireHeld: true)); // held from before
    }

    [Fact]
    public void WithoutAnExit_TheFireKeyIsNeverTaken()
    {
        foreach (bool down in new[] { false, true })
        {
            foreach (bool held in new[] { false, true })
            {
                Assert.False(TrainExitFireLatch.Hold(false, exitThisFrame: false, down, held));
            }
        }
    }
}
