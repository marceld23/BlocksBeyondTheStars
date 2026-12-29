// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.Flight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>How a ship flies over a planet (#4794), over ground that is flat or known by two heights.</summary>
public sealed class AtmosphereFlightModelTests
{
    private const float Far = 5000f;
    private const float Frame = 1f / 60f;
    private static readonly AirGround Flat = new(20f, 20f, 3.5f, known: true);

    private static AtmosphereFlightModel Ship(float y, float speed = 0f, FlightTier tier = FlightTier.Desktop, bool small = false,
        float shipSpeed = 1f, float handling = 1f)
    {
        var ship = new AtmosphereFlightModel(AtmosphereFlightRules.LimitsFor(tier, small), shipSpeed, handling);
        ship.Reset(new AirPose(100f, y, 200f, 0f, speed: speed));
        return ship;
    }

    private static void Fly(AtmosphereFlightModel ship, AirInput input, float seconds, AirGround? ground = null, float ceiling = 0f,
        float finished = Far)
    {
        int frames = (int)MathF.Round(seconds / Frame);
        for (int i = 0; i < frames; i++)
        {
            ship.Step(input, ground ?? Flat, ceiling, finished, Frame);
        }
    }

    [Fact]
    public void HandsOff_StopsWithinTwoSeconds_AndHoldsItsHeight()
    {
        var ship = Ship(120f, 100f);
        Fly(ship, default, 2f);
        Assert.True(ship.Hovering);
        Assert.Equal(0f, ship.Speed);

        var at = ship.Pose;
        Fly(ship, default, 60f);
        Assert.Equal((at.X, 120f, at.Z), (ship.Pose.X, ship.Pose.Y, ship.Pose.Z));
    }

    [Fact]
    public void ReversingKey_BrakesFirst_ThenGoesBackSlowly()
    {
        var ship = Ship(120f, 60f);
        Fly(ship, new AirInput(throttle: -1f), 1.3f);
        float turned = ship.Pose.Z;
        Assert.InRange(ship.Speed, 0f, 10.01f);

        Fly(ship, new AirInput(throttle: -1f, boost: true), 4f);
        Assert.Equal(10f, ship.Speed, 2);
        Assert.True(ship.Pose.Z < turned);
    }

    [Theory]
    [InlineData(FlightTier.Desktop, false, 100f, true, 100f)]
    [InlineData(FlightTier.Desktop, false, 100f, false, 65f)]
    [InlineData(FlightTier.Desktop, false, 20f, true, 40f)]
    [InlineData(FlightTier.DesktopLow, false, 100f, true, 80f)]
    [InlineData(FlightTier.Browser, false, 100f, true, 45f)]
    [InlineData(FlightTier.Browser, false, 20f, false, 16.25f)]
    [InlineData(FlightTier.Desktop, true, 100f, true, 25f)]
    public void TopSpeed_ByHeightMachineAndBody(FlightTier tier, bool small, float overGround, bool boost, float expected)
    {
        var ship = Ship(20f + overGround, tier: tier, small: small);
        Fly(ship, new AirInput(throttle: 1f, boost: boost), 5f);
        Assert.Equal(expected, ship.Speed, 2);
        Assert.Equal(expected, ship.SpeedLimit, 2);
    }

    [Theory]
    [InlineData(5f, 120f)]
    [InlineData(1.2f, 120f)]
    [InlineData(0.1f, 80f)]
    [InlineData(0f, 100f)]
    [InlineData(float.NaN, 100f)]
    public void TheShip_ChangesTheTopSpeed_ByAFifthAtMost(float factor, float expected)
    {
        var ship = Ship(120f, shipSpeed: factor);
        Fly(ship, new AirInput(throttle: 1f, boost: true), 5f);
        Assert.Equal(expected, ship.Speed, 2);
    }

    [Theory]
    [InlineData(5000f, 100f)]
    [InlineData(400f, 50f)]
    [InlineData(10f, 12f)]
    [InlineData(0f, 12f)]
    public void TheShip_NeverOutrunsTheFinishedLand_ButAlwaysMoves(float finished, float expected)
    {
        var ship = Ship(120f);
        Fly(ship, new AirInput(throttle: 1f, boost: true), 5f, finished: finished);
        Assert.Equal(expected, ship.Speed, 2);
    }

    [Fact]
    public void Sideways_AtMostFifteen()
    {
        var ship = Ship(120f);
        Fly(ship, new AirInput(strafe: 1f, boost: true), 3f);
        Assert.Equal(15f, ship.Speed, 2);
        Assert.True(ship.Pose.X > 130f); // yaw 0 looks along +Z, right is +X
        Assert.Equal(200f, ship.Pose.Z, 2);
    }

    [Fact]
    public void Heading_NinetyDegrees_FliesAlongX()
    {
        var ship = Ship(120f);
        ship.Step(new AirInput(yawDelta: 90f), Flat, 0f, Far, 0.25f);
        Assert.Equal(90f, ship.Pose.Yaw, 2);

        Fly(ship, new AirInput(throttle: 1f), 3f);
        Assert.True(ship.Pose.X > 180f);
        Assert.Equal(200f, ship.Pose.Z, 1);
        Assert.Equal(1f, ship.Course.X, 3);
        Assert.Equal(0f, ship.Course.Z, 3);
    }

    [Fact]
    public void RiseAndSink_FourteenBlocksASecond_AndStopWhenLetGo()
    {
        var ship = Ship(120f);
        Fly(ship, new AirInput(rise: 1f), 4f);
        Assert.InRange(ship.Pose.Y, 120f + 14f * 3.5f, 120f + 14f * 4f);
        Assert.False(ship.Hovering);

        Fly(ship, default, 1f);
        float y = ship.Pose.Y;
        Fly(ship, default, 5f);
        Assert.Equal(y, ship.Pose.Y);

        Fly(ship, new AirInput(rise: -1f), 2f);
        Assert.InRange(ship.Pose.Y, y - 28f, y - 24f);
    }

    [Fact]
    public void SinkingForever_EndsAtTheWishedHeight_Softly()
    {
        var ship = Ship(120f);
        float before = 120f;
        for (int i = 0; i < 60 * 20; i++)
        {
            ship.Step(new AirInput(rise: -1f), Flat, 0f, Far, Frame);
            Assert.True(ship.Pose.Y >= 20f + 7.5f);
            Assert.True(before - ship.Pose.Y <= 14.5f * Frame);
            before = ship.Pose.Y;
        }

        Assert.Equal(28f, ship.Pose.Y, 1);
    }

    [Fact]
    public void LookingDown_DivesWithSpeed_LevelView_KeepsTheHeight()
    {
        var ship = Ship(220f);
        Fly(ship, new AirInput(throttle: 1f), 3f);
        Assert.Equal(220f, ship.Pose.Y);

        ship.ViewPitch = 30f;
        Fly(ship, new AirInput(throttle: 1f), 2f);
        Assert.InRange(ship.Pose.Y, 100f, 200f);
        Assert.InRange(ship.Pose.Pitch, 15f, 25f); // nose down is positive

        Fly(ship, default, 4f);
        Assert.Equal(0f, ship.Pose.Pitch, 1); // standing it straightens itself, the pilot goes on looking down
        Assert.Equal(30f, ship.ViewPitch);
    }

    [Fact]
    public void TheView_HasItsLimits()
    {
        var ship = Ship(120f);
        Fly(ship, new AirInput(pitchDelta: 10f), 1f);
        Assert.Equal(50f, ship.ViewPitch);
        Fly(ship, new AirInput(pitchDelta: -10f), 1f);
        Assert.Equal(-35f, ship.ViewPitch);
    }

    [Fact]
    public void TheShipLeansIntoACurve_ButNotWithTheCameraMovementOff()
    {
        var turn = new AirInput(throttle: 1f, yawDelta: 110f * Frame);
        var ship = Ship(120f);
        Fly(ship, turn, 2f);
        Assert.InRange(ship.Pose.Bank, 24f, 25f);
        Fly(ship, default, 3f);
        Assert.Equal(0f, ship.Pose.Bank, 1);

        var calm = Ship(120f);
        calm.Calm = true;
        Fly(calm, turn, 2f);
        Assert.Equal(0f, calm.Pose.Bank);
    }

    [Fact]
    public void Ceiling_StopsSoftly_AndSaysSo()
    {
        var ship = Ship(120f);
        for (int i = 0; i < 60 * 20; i++)
        {
            float y = ship.Pose.Y;
            ship.Step(new AirInput(throttle: 1f, rise: 1f), Flat, 220f, Far, Frame);
            Assert.True(ship.Pose.Y <= 220f);
            Assert.True(ship.Pose.Y < 214f || (ship.Pose.Y - y) / Frame <= 6f);
        }

        Assert.Equal(220f, ship.Pose.Y, 2);
        Assert.True(ship.AtCeiling);
    }

    [Fact]
    public void AboveTheCeiling_ItSinksBackGently()
    {
        var ship = Ship(250f);
        ship.Step(new AirInput(rise: 1f), Flat, 220f, Far, Frame);
        Assert.InRange(ship.Pose.Y, 249.5f, 250f);
        Fly(ship, new AirInput(rise: 1f), 20f, ceiling: 220f);
        Assert.InRange(ship.Pose.Y, 218f, 221f);
    }

    [Fact]
    public void AboveTheCruiseHeight_ItSinksSlowly_AndHoldsItWhileThePilotRises()
    {
        var ship = Ship(20f + 120f + 60f, tier: FlightTier.Browser);
        Fly(ship, default, 5f);
        Assert.InRange(ship.Pose.Y, 200f - 15.1f, 200f - 13f);
        Fly(ship, default, 60f);
        Assert.InRange(ship.Pose.Y, 139.9f, 141f);

        Fly(ship, new AirInput(rise: 1f), 4f);
        Assert.True(ship.Pose.Y > 180f); // the way to orbit is never barred
    }

    [Fact]
    public void UnknownGround_HalvesTheSpeed_AndKeepsMoreDistance()
    {
        var unknown = new AirGround(20f, 20f, 3.5f, known: false);
        var ship = Ship(120f);
        Fly(ship, new AirInput(throttle: 1f, boost: true), 5f, unknown);
        Assert.Equal(50f, ship.Speed, 2);

        var low = Ship(30f);
        Fly(low, new AirInput(rise: -1f), 8f, unknown);
        Assert.Equal(20f + 8f + 24f, low.Pose.Y, 1);
    }

    [Fact]
    public void ShiftBy_MovesNothingButThePlace()
    {
        var ship = Ship(120f, 50f);
        Fly(ship, new AirInput(throttle: 1f, yawDelta: 1f), 1f);
        var before = ship.Pose;
        ship.ShiftBy(-12000f, 3008f);
        var after = ship.Pose;

        Assert.Equal(before.X - 12000f, after.X, 2);
        Assert.Equal(before.Z + 3008f, after.Z, 2);
        Assert.Equal((before.Y, before.Yaw, before.Pitch, before.Bank, before.Speed), (after.Y, after.Yaw, after.Pitch, after.Bank, after.Speed));
        ship.Step(new AirInput(throttle: 1f), Flat, 0f, Far, Frame);
        Assert.InRange(ship.Pose.X - after.X, -2f, 2f);
    }

    [Fact]
    public void BrokenNumbers_NeverReachThePose()
    {
        var ship = Ship(120f, 20f);
        float n = float.NaN;
        float i = float.PositiveInfinity;
        ship.Step(new AirInput(n, i, n, n, i, true), Flat, n, n, Frame);
        ship.Step(new AirInput(1f), Flat, i, i, n);
        ship.Step(new AirInput(1f), Flat, 0f, Far, i);
        ship.Step(new AirInput(1f), Flat, 0f, Far, -1f);
        var p = ship.Pose;
        foreach (float value in new[] { p.X, p.Y, p.Z, p.Yaw, p.Pitch, p.Bank, p.Speed })
        {
            Assert.True(float.IsFinite(value));
        }
    }

    [Theory]
    [InlineData(1f / 144f)]
    [InlineData(1f / 60f)]
    [InlineData(1f / 20f)]
    [InlineData(1f / 10f)]
    public void AWallOneHundredAndFiftyHigh_AtFullSpeed_IsFlownOver(float frame)
    {
        // The wall as two heights: here and in so many seconds, measured ten times a second.
        const float wall = 600f;
        var ship = Ship(70f, 100f);
        var ground = default(AirGround);
        float next = 0f;
        for (float t = 0f; t < 14f; t += frame)
        {
            if (t >= next)
            {
                next += 0.1f;
                float here = ship.Pose.Z >= wall - 12f ? 170f : 20f;
                float seconds = Math.Max(0f, wall - 12f - ship.Pose.Z) / Math.Max(ship.Speed, 12f);
                ground = new AirGround(here, seconds <= 3.5f ? 170f : 20f, Math.Min(seconds, 3.5f), known: true);
            }

            ship.Step(new AirInput(throttle: 1f, boost: true), ground, 0f, Far, frame);
            Assert.True(ship.Pose.Z < wall || ship.Pose.Y >= 173f - 0.05f, $"z {ship.Pose.Z} y {ship.Pose.Y}");
        }

        Assert.True(ship.Pose.Z > wall + 100f, $"stands at {ship.Pose.Z}");
    }
}
