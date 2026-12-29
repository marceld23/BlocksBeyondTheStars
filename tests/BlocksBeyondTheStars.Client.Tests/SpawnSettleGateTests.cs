// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4297: the settle freeze after a server snap (the first spawn, a respawn, a beam, a landing) as a tested rule. The
/// controller used to write it inline in its Update; the last test replays that inline version against the rule.
/// </summary>
public sealed class SpawnSettleGateTests
{
    [Theory]
    [InlineData(false, 0.2f, SnapFloorHit.Counts)]
    [InlineData(false, 5f, SnapFloorHit.Counts)]       // a world spawn: any ground below counts
    [InlineData(true, 0.5f, SnapFloorHit.Counts)]      // right under the feet: the floor cell itself
    [InlineData(true, 0.6f, SnapFloorHit.Counts)]
    [InlineData(true, 0.61f, SnapFloorHit.NeedsFooting)] // a step down: only once the cell under the feet is known (#1449)
    [InlineData(true, 1.6f, SnapFloorHit.NeedsFooting)]
    [InlineData(true, 1.61f, SnapFloorHit.TooDeep)]    // the wrong chunk answering (#1276)
    public void FloorHit_CountsTheFloorTheServerPutTheFeetOn(bool snapOntoFloor, float distance, SnapFloorHit expected)
    {
        Assert.Equal(expected, SpawnSettleGate.FloorHit(snapOntoFloor, distance));
    }

    [Theory]
    [InlineData(0.6f, 6, true)]
    [InlineData(0.59f, 0, false)] // a chunk arrived a moment ago: the server is still streaming
    [InlineData(3f, 7, false)]    // the last arrivals still wait for their mesh
    public void ViewSettled_WaitsForAQuietStreamAndASmallBacklog(float sinceChunk, int pending, bool expected)
    {
        Assert.Equal(expected, SpawnSettleGate.ViewSettled(sinceChunk, pending));
    }

    [Fact]
    public void TheTimer_StandsStillWhileTheDeathPromptWaits()
    {
        Assert.Equal(1.25f, SpawnSettleGate.Advance(1f, 0.25f, awaitingConfirm: false));
        Assert.Equal(1f, SpawnSettleGate.Advance(1f, 0.25f, awaitingConfirm: true));
    }

    [Fact]
    public void GroundAndASettledView_Release_AndTheHintWaitsForMoreThanABlink()
    {
        var blink = SpawnSettleGate.Decide(groundBelow: true, viewSettled: true, snapOntoFloor: false, worldReady: false,
            awaitingConfirm: false, settleTimer: 0.1f);
        Assert.True(blink.Release);
        Assert.False(blink.ShowHint);

        var waiting = SpawnSettleGate.Decide(true, false, false, false, false, 0.5f);
        Assert.False(waiting.Release);
        Assert.True(waiting.ShowHint); // "Stabilising…" (#1462)
    }

    [Fact]
    public void ASnapInARevealedWorld_ReleasesAfterAShortQuietWindow_WithoutTheView()
    {
        Assert.False(SpawnSettleGate.Decide(true, false, snapOntoFloor: true, worldReady: true, false, 1f).Release);
        Assert.True(SpawnSettleGate.Decide(true, false, snapOntoFloor: true, worldReady: true, false, 1.01f).Release);
        Assert.False(SpawnSettleGate.Decide(true, false, snapOntoFloor: true, worldReady: false, false, 5f).Release);
        Assert.False(SpawnSettleGate.Decide(false, true, snapOntoFloor: true, worldReady: true, false, 5f).Release);
    }

    [Fact]
    public void TheGrace_ReleasesWithoutGround_ButNeverUnderTheDeathPrompt()
    {
        Assert.False(SpawnSettleGate.Decide(false, false, false, false, false, 8f).Release);
        Assert.True(SpawnSettleGate.Decide(false, false, false, false, false, 8.01f).Release); // the caller then hovers (#773)

        var prompt = SpawnSettleGate.Decide(true, true, true, true, awaitingConfirm: true, settleTimer: 20f);
        Assert.False(prompt.Release);
        Assert.False(prompt.ShowHint);
    }

    /// <summary>The controller's former inline version (PlayerController.Update before #4297), replayed over a grid of
    /// every flag and timers around each threshold.</summary>
    [Fact]
    public void TheRule_MatchesTheFormerInlineGate_InEveryState()
    {
        float[] timers = { 0f, 0.39f, 0.4f, 0.41f, 0.99f, 1f, 1.01f, 7.99f, 8f, 8.01f, 30f };
        float[] distances = { 0f, 0.59f, 0.6f, 0.61f, 1.59f, 1.6f, 1.61f, 9f };
        float[] quiet = { 0f, 0.59f, 0.6f, 2f };
        int[] backlogs = { 0, 6, 7 };
        foreach (bool snap in new[] { false, true })
        {
            foreach (float d in distances)
            {
                foreach (bool footing in new[] { false, true })
                {
                    bool oldFloor = !snap || d <= 0.6f || (d <= 1.6f && footing);
                    var hit = SpawnSettleGate.FloorHit(snap, d);
                    Assert.Equal(oldFloor, hit == SnapFloorHit.Counts || (hit == SnapFloorHit.NeedsFooting && footing));
                }
            }

            foreach (float q in quiet)
            {
                foreach (int pending in backlogs)
                {
                    bool viewSettled = q >= 0.6f && pending <= 6;
                    Assert.Equal(viewSettled, SpawnSettleGate.ViewSettled(q, pending));
                    foreach (bool ground in new[] { false, true })
                    {
                        foreach (bool ready in new[] { false, true })
                        {
                            foreach (bool confirm in new[] { false, true })
                            {
                                foreach (float t in timers)
                                {
                                    bool quickSnap = snap && ready && t > 1.0f;
                                    bool hint = !confirm && t > 0.4f;
                                    bool release = !confirm && ((ground && (viewSettled || quickSnap)) || t > 8f);
                                    var step = SpawnSettleGate.Decide(ground, viewSettled, snap, ready, confirm, t);
                                    Assert.Equal(hint, step.ShowHint);
                                    Assert.Equal(release, step.Release);
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ArrivingInTheAir_IsNeverHeld(bool spawned, bool settling)
    {
        var step = SpawnSettleGate.AirArrival(airborne: true, spawned, settling);
        Assert.False(step.Hold);
        Assert.Equal(!spawned, step.TakeFlightPose); // once in each world
    }

    [Fact]
    public void TheLanding_IsHeldUntilTheFloorStands()
    {
        var step = SpawnSettleGate.AirArrival(airborne: false, spawned: true, settling: true);
        Assert.True(step.Hold);
        Assert.False(step.LeaveSnaps);
        Assert.False(SpawnSettleGate.Decide(groundBelow: false, viewSettled: true, snapOntoFloor: true, worldReady: true,
            awaitingConfirm: false, settleTimer: 3f).Release);
        Assert.True(SpawnSettleGate.Decide(groundBelow: true, viewSettled: false, snapOntoFloor: true, worldReady: true,
            awaitingConfirm: false, settleTimer: 1.1f).Release); // the land is there already: about a second
    }

    /// <summary>The flight ended elsewhere than it began: another world, or the old pad.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void APilotPutBackOnAPad_IsHeldAsEver(bool spawned, bool settling)
    {
        var step = SpawnSettleGate.AirArrival(airborne: false, spawned, settling);
        Assert.False(step.TakeFlightPose);
        Assert.False(step.LeaveSnaps); // his snap is taken now
        Assert.Equal(settling, step.Hold);
    }

    [Fact]
    public void ASnapInTheAir_WaitsForTheLanding()
    {
        Assert.True(SpawnSettleGate.AirArrival(airborne: true, spawned: true, settling: false).LeaveSnaps);
        Assert.False(SpawnSettleGate.AirArrival(airborne: false, spawned: true, settling: false).LeaveSnaps);
    }
}
