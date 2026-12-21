// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4518: the flames from one look at the world to the next. A flame that appears near the player grows in, one whose
/// cell stopped burning shrinks out instead of vanishing, and the tracker says when the set changed — the flame view
/// writes its mesh only then.
/// </summary>
public sealed class FlameTrackerTests
{
    private static FlameTracker.Source At(int x, float distance = 5f, FlameKind kind = FlameKind.FireGround)
        => new() { X = x, Y = 10, Z = 3, Kind = kind, Mount = -1, Distance = distance };

    private static FlameTracker.Flame Only(FlameTracker tracker) => Assert.Single(tracker.Flames);

    [Fact]
    public void AFlameThatAppearsNearThePlayer_GrowsIn()
    {
        var tracker = new FlameTracker();

        Assert.True(tracker.Update(new[] { At(1) }, now: 20f));

        var flame = Only(tracker);
        Assert.Equal(20f, flame.Born);
        Assert.True(flame.Dies < 0f, "it burns");
    }

    [Fact]
    public void AFlameThatComesIntoViewFarAway_IsSimplyThere()
    {
        var tracker = new FlameTracker();

        tracker.Update(new[] { At(1, distance: FlameRules.GrowWithin + 1f) }, now: 20f);

        Assert.Equal(20f - FlameRules.GrowSeconds, Only(tracker).Born, 4);
    }

    [Fact]
    public void TheFirstLookAtAWorld_ShowsEveryFlameAtFullSize()
    {
        var tracker = new FlameTracker();

        tracker.Update(new[] { At(1, distance: 2f) }, now: 20f, settled: true);

        Assert.Equal(20f - FlameRules.GrowSeconds, Only(tracker).Born, 4);
    }

    [Fact]
    public void AnUnchangedSet_IsNoChange_SoTheMeshIsNotWrittenAgain()
    {
        var tracker = new FlameTracker();
        var sources = new[] { At(1), At(2), At(3) };
        Assert.True(tracker.Update(sources, now: 1f));

        Assert.False(tracker.Update(sources, now: 1.2f));
        Assert.False(tracker.Update(new[] { At(3, distance: 9f), At(1, distance: 4f), At(2) }, now: 1.4f)); // order and distance are no change

        Assert.Equal(3, tracker.Count);
    }

    [Fact]
    public void AFlameWhoseCellStoppedBurning_ShrinksOut_AndIsReported_ThenForgotten()
    {
        var tracker = new FlameTracker();
        tracker.Update(new[] { At(1), At(2) }, now: 1f);
        var ended = new List<FlameTracker.Source>();

        Assert.True(tracker.Update(new[] { At(2) }, now: 2f, settled: false, ended));

        Assert.Equal(1, Assert.Single(ended).X);
        Assert.Equal(2, tracker.Count); // still drawn while it shrinks
        var dying = Assert.Single(tracker.Flames, f => f.Source.X == 1);
        Assert.Equal(2f + FlameRules.DieSeconds, dying.Dies, 4);

        ended.Clear();
        Assert.False(tracker.Update(new[] { At(2) }, now: 2f + (FlameRules.DieSeconds * 0.5f), settled: false, ended)); // still shrinking
        Assert.Empty(ended); // reported once

        Assert.True(tracker.Update(new[] { At(2) }, now: 2f + FlameRules.DieSeconds + 0.01f, settled: false, ended));
        Assert.Equal(2, Only(tracker).Source.X);
    }

    [Fact]
    public void AFlameLitAgainWhileItShrinks_GrowsBackFromTheSizeItHas()
    {
        var tracker = new FlameTracker();
        tracker.Update(new[] { At(1) }, now: 1f);
        tracker.Update(System.Array.Empty<FlameTracker.Source>(), now: 5f);
        float half = 5f + (FlameRules.DieSeconds * 0.5f);

        Assert.True(tracker.Update(new[] { At(1) }, now: half));

        var flame = Only(tracker);
        Assert.True(flame.Dies < 0f, "it burns again");
        // Half shrunk, so half grown: it does not jump back to nothing and it does not pop to full size.
        Assert.Equal(half - (FlameRules.GrowSeconds * 0.5f), flame.Born, 3);
    }

    [Fact]
    public void AFlameThatChangesWhatItBurnsOn_IsAChange()
    {
        var tracker = new FlameTracker();
        tracker.Update(new[] { At(1, kind: FlameKind.FireGround) }, now: 1f);

        Assert.True(tracker.Update(new[] { At(1, kind: FlameKind.FireBlock) }, now: 1.2f));

        var flame = Only(tracker);
        Assert.Equal(FlameKind.FireBlock, flame.Source.Kind);
        Assert.Equal(1f, flame.Born); // the same flame: it does not grow in a second time
    }

    [Fact]
    public void ADyedTorch_RedyedIsAChange()
    {
        var tracker = new FlameTracker();
        var torch = At(1, kind: FlameKind.Torch);
        tracker.Update(new[] { torch }, now: 1f);
        torch.Tint = 0x3060FF;

        Assert.True(tracker.Update(new[] { torch }, now: 1.2f));
        Assert.Equal(0x3060FF, Only(tracker).Source.Tint);
    }

    [Fact]
    public void Clear_ForgetsEveryFlame()
    {
        var tracker = new FlameTracker();
        tracker.Update(new[] { At(1), At(2) }, now: 1f);

        tracker.Clear();

        Assert.Equal(0, tracker.Count);
        Assert.Empty(tracker.Flames);
    }
}
