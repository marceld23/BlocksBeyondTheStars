// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.Flight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4798: the pilot's own lift-off, and that the flight model carries on from it without a jump.</summary>
public sealed class LiftOffRunTests
{
    private const float Frame = 1f / 60f;
    private const int Circ = 6144;
    private static readonly AirPose Pad = new(100f, 70f, 200f, 0f);

    [Theory]
    [InlineData(1f / 144f)]
    [InlineData(1f / 60f)]
    [InlineData(1f / 10f)]
    public void ItStartsAtRest_NeverSinks_AndEndsFortyBlocksUp(float dt)
    {
        var run = new LiftOffRun(Pad, 0f, calm: false);
        var pose = Pad;
        float time = 0f;
        while (!run.Over)
        {
            var next = run.Step(pose, default, dt);
            Assert.True(next.Y >= pose.Y - 1e-3f, $"sinks at {run.Time}");
            Assert.InRange(MathF.Abs(next.X - Pad.X) + MathF.Abs(next.Z - Pad.Z), 0f, 0.15f);
            Assert.InRange(next.Y - pose.Y, 0f, 40f * dt); // well inside what the server allows
            if (run.Time < 1.5f)
            {
                Assert.Equal(Pad.Y, next.Y); // the engines are only catching
            }

            pose = next;
            time += dt;
            Assert.InRange(time, 0f, 5f);
        }

        Assert.Equal(Pad.Y + LiftOffRun.Height, pose.Y, 2);
        Assert.Equal((0f, 0f, 0f), (pose.Pitch, pose.Bank, pose.Yaw));
        Assert.Equal(AtmosphereFlightModel.RiseSpeed, run.Climb, 2);
        Assert.InRange(time, LiftOffRun.Seconds - 0.01f, LiftOffRun.Seconds + (2f * dt));
    }

    [Fact]
    public void Steering_TakesOver_OnlyFromTheMomentTheShipHangsInTheAir()
    {
        foreach (var input in new[] { new AirInput(throttle: 1f), new AirInput(strafe: -1f), new AirInput(rise: -1f), new AirInput(yawDelta: 1f) })
        {
            var run = new LiftOffRun(Pad, 0f, calm: false);
            var pose = Pad;
            while (!run.Over)
            {
                pose = run.Step(pose, input, Frame);
            }

            Assert.InRange(run.Time, LiftOffRun.TakeOverAt, LiftOffRun.TakeOverAt + 0.1f);
            Assert.InRange(pose.Y - Pad.Y, 4.9f, 6f);
        }
    }

    /// <summary>A hand resting on the mouse is no steering.</summary>
    [Fact]
    public void AShakingHand_TakesNothingOver()
    {
        var run = new LiftOffRun(Pad, 0f, calm: false);
        var pose = Pad;
        while (!run.Over)
        {
            pose = run.Step(pose, new AirInput(throttle: 0.1f, yawDelta: 0.02f), Frame);
        }

        Assert.Equal(LiftOffRun.Seconds, run.Time, 3);
    }

    [Fact]
    public void InAPause_ItStandsStill()
    {
        var run = new LiftOffRun(Pad, 0f, calm: false);
        var pose = Pad;
        for (int i = 0; i < 200; i++)
        {
            pose = run.Step(pose, default, Frame);
        }

        float time = run.Time;
        Assert.Equal(pose, run.Step(pose, new AirInput(throttle: 1f), 0f));
        Assert.Equal((time, false), (run.Time, run.Over));
    }

    /// <summary>The scene goes back by whole laps under the ship; the lift-off goes with it.</summary>
    [Fact]
    public void AfterALap_ItGoesOnInTheNewPlace()
    {
        var run = new LiftOffRun(Pad, 0f, calm: false);
        var pose = Pad;
        for (int i = 0; i < 120; i++)
        {
            pose = run.Step(pose, default, Frame);
        }

        pose = run.Step(new AirPose(pose.X - Circ, pose.Y, pose.Z, pose.Yaw, pose.Pitch, pose.Bank), default, Frame);
        Assert.InRange(pose.X, Pad.X - Circ - 0.1f, Pad.X - Circ + 0.1f);
    }

    [Fact]
    public void WithCameraMovementOff_TheHullDoesNotTremble()
    {
        var run = new LiftOffRun(Pad, 0f, calm: true);
        var pose = Pad;
        while (!run.Over)
        {
            pose = run.Step(pose, default, Frame);
            Assert.Equal((Pad.X, Pad.Z, 0f), (pose.X, pose.Z, MathF.Abs(pose.Bank)));
        }
    }

    /// <summary>A pad close under the top of the sky of a small moon.</summary>
    [Theory]
    [InlineData(20f)]
    [InlineData(4f)]
    public void ItStaysUnderTheSky(float room)
    {
        var run = new LiftOffRun(Pad, Pad.Y + room, calm: false);
        var pose = Pad;
        while (!run.Over)
        {
            pose = run.Step(pose, default, Frame);
        }

        Assert.Equal(Pad.Y + Math.Max(5f, room - 2f), pose.Y, 2);
    }

    /// <summary>Whenever the pilot takes the ship, neither its place nor its speed jumps.</summary>
    [Theory]
    [InlineData(2.8f)]
    [InlineData(3.2f)]
    [InlineData(3.7f)]
    [InlineData(4.4f)]
    [InlineData(9f)]
    public void TheModel_CarriesOn_WithoutAJerk(float takesAt)
    {
        var heights = new FlightHeights(new TestLand(Circ, (_, _) => Pad.Y), Circ);
        var model = new AtmosphereFlightModel(AtmosphereFlightRules.LimitsFor(FlightTier.Desktop, false), 1f, 1f);
        var run = new LiftOffRun(Pad, 0f, calm: false);
        var pose = Pad;
        float rise = 0f;
        for (float time = 0f; time < 8f; time += Frame)
        {
            var input = time >= takesAt ? new AirInput(throttle: 1f) : default;
            AirPose next;
            bool own = !run.Over;
            if (own)
            {
                next = run.Step(pose, input, Frame);
                if (run.Over)
                {
                    model.Rising(run.Climb);
                    own = false;
                }
                else
                {
                    model.Reset(next);
                }
            }
            else
            {
                next = pose;
            }

            if (!own)
            {
                next = model.Step(input, heights, 5f, 8f, 0f, 5000f, Frame);
            }

            float now = (next.Y - pose.Y) / Frame;
            Assert.True(now > -4f, $"sinks at {time}: {now}");
            Assert.True(MathF.Abs(now - rise) < 2.5f, $"jerk at {time}: {rise} -> {now}");
            Assert.InRange(MathF.Abs(next.Pitch - pose.Pitch), 0f, 2f);
            (pose, rise) = (next, now);
        }

        // Taken over early and flown level, the ship goes up to the height it keeps over the ground by itself.
        Assert.True(pose.Y > Pad.Y + AirAvoidance.WishedClearance - 1f, $"ends {pose.Y - Pad.Y} up");
    }
}
