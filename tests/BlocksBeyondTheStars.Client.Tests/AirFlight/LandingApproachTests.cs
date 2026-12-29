// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.Flight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4795, #4797: the ship flies to its place by itself: calmly, never through anything, and it ends exactly where the
/// landing film begins.</summary>
[Trait("Suite", "ClientCore")]
public sealed class LandingApproachTests
{
    private const int World = 6000;
    private const float HalfWidth = 6f, HalfLength = 11f, HullHeight = 9f;
    private const float Frame = 1f / 60f;

    private readonly record struct Trip(LandingApproach Ship, float Seconds, float Lowest, float LongestStep);

    private static Trip Fly(TestLand land, AirPose from, (float X, float Y, float Z) rest, float most = 90f, float hull = HullHeight, float frame = Frame,
        FlightTier tier = FlightTier.Desktop, bool small = false, int world = World, float halfWidth = HalfWidth, float halfLength = HalfLength)
    {
        var ship = new LandingApproach();
        var heights = new FlightHeights(land, world);
        ship.Begin(from, rest, hull, world);
        float lowest = float.MaxValue, longest = 0f, seconds = 0f;
        for (; seconds < most && ship.Step != ApproachStep.Hang; seconds += frame)
        {
            var before = ship.Pose;
            ship.Advance(heights, AtmosphereFlightRules.LimitsFor(tier, small), 1f, false, halfWidth, halfLength, 0f, 5000f, frame, 0.1f);
            var now = ship.Pose;
            lowest = Math.Min(lowest, now.Y - land.UnderHull(now, halfWidth, halfLength));
            longest = Math.Max(longest, MathF.Sqrt(((now.X - before.X) * (now.X - before.X)) + ((now.Z - before.Z) * (now.Z - before.Z))));
        }

        return new Trip(ship, seconds, lowest, longest);
    }

    private static void EndsAsTheFilmBegins(LandingApproach ship, (float X, float Y, float Z) rest, float hull)
    {
        Assert.Equal(ApproachStep.Hang, ship.Step);
        var first = TransitionFlightPath.Touchdown(0f, ship.Drop);
        Assert.Equal(TransitionFlightPath.TouchdownDrop(hull), ship.Drop, 3);
        Assert.Equal(rest.X + first.X, ship.Pose.X, 2);
        Assert.Equal(rest.Y + first.Y, ship.Pose.Y, 3);
        Assert.Equal(rest.Z + first.Z, ship.Pose.Z, 2);
        Assert.Equal((0f, first.RotX, first.RotZ, 0f), (ship.Pose.Yaw, ship.Pose.Pitch, ship.Pose.Bank, ship.Pose.Speed));
    }

    [Theory]
    [InlineData(4f, 3f, 5f)]
    [InlineData(9f, 6f, 11f)]
    [InlineData(22f, 16f, 34f)]
    public void TheLastPose_IsTheFirstOneOfTheFilm(float hull, float halfWidth, float halfLength)
    {
        var land = new TestLand(World, (_, _) => 20f);
        var rest = (300.5f, 20f, 250f);
        var trip = Fly(land, new AirPose(100f, 45f, 0f, 140f, speed: 15f), rest, hull: hull, halfWidth: halfWidth, halfLength: halfLength);
        EndsAsTheFilmBegins(trip.Ship, rest, hull);
    }

    /// <summary>Right above the place, facing away from it, low and high.</summary>
    [Theory]
    [InlineData(28f, 0f)]
    [InlineData(28f, 180f)]
    [InlineData(200f, 75f)]
    public void FromWhereverTheShipHangs_ItGetsThere(float y, float yaw)
    {
        var land = new TestLand(World, (_, _) => 20f);
        var trip = Fly(land, new AirPose(300f, y, 250f, yaw), (302.5f, 20f, 247f));
        EndsAsTheFilmBegins(trip.Ship, (302.5f, 20f, 247f), HullHeight);
        Assert.True(trip.Seconds < 20f, $"{trip.Seconds} s");
    }

    [Theory]
    [InlineData(1f / 144f)]
    [InlineData(1f / 60f)]
    [InlineData(1f / 15f)]
    public void AMountainInBetween_IsFlownOver(float frame)
    {
        var land = new TestLand(World, (_, z) => z is > 200 and < 420 ? 190f : 20f);
        var trip = Fly(land, new AirPose(100f, 40f, 0f, 0f), (110f, 20f, 700f), frame: frame);
        EndsAsTheFilmBegins(trip.Ship, (110f, 20f, 700f), HullHeight);
        Assert.True(trip.Lowest >= AtmosphereFlightRules.MinOverGround - 0.05f, $"came down to {trip.Lowest}");
    }

    /// <summary>A clearing between towers: until the ship is right above it, it stays over their tops.</summary>
    [Fact]
    public void ATowerBesideThePlace_IsNeverTouched()
    {
        var land = new TestLand(World, (x, z) => x is > 330 and < 360 && z is > 180 and < 320 ? 120f : 20f);
        foreach (float side in new[] { -200f, 200f })
        {
            var trip = Fly(land, new AirPose(345f + side, 60f, 250f, 0f), (300f, 20f, 250f));
            EndsAsTheFilmBegins(trip.Ship, (300f, 20f, 250f), HullHeight);
            Assert.True(trip.Lowest >= AtmosphereFlightRules.MinOverGround - 0.05f, $"came down to {trip.Lowest}");
        }
    }

    [Fact]
    public void OverTheSeam_TheShortWay_AndBackToTheFirstLap()
    {
        var land = new TestLand(World, (_, _) => 20f);
        var ship = Fly(land, new AirPose((2 * World) - 60f, 70f, 0f, 90f), (80f, 20f, 0f)).Ship;
        Assert.Equal(ApproachStep.Hang, ship.Step);
        Assert.Equal((2 * World) + 80f, ship.Pose.X, 1);
        Assert.True(ship.WantsHome(out float dx, out float dz));
        Assert.Equal((-2f * World, 0f), (dx, dz));
        ship.ShiftBy(dx, dz);
        Assert.Equal(80f, ship.Pose.X, 1);
        Assert.False(ship.WantsHome(out _, out _));
    }

    [Theory]
    [InlineData(FlightTier.Desktop, false, 1200f, 45f)]
    [InlineData(FlightTier.Browser, false, 600f, 45f)]
    [InlineData(FlightTier.Desktop, true, 300f, 35f)] // a moon without air is flown over slowly
    public void NobodyWaitsLong(FlightTier tier, bool small, float way, float most)
    {
        var land = new TestLand(World, (_, _) => 20f);
        var trip = Fly(land, new AirPose(100f, 60f, 0f, 90f), (100f, 20f, way), tier: tier, small: small);
        Assert.Equal(ApproachStep.Hang, trip.Ship.Step);
        Assert.True(trip.Seconds < most, $"{trip.Seconds} s");
    }

    [Fact]
    public void TheShip_NeverLeaps()
    {
        var land = new TestLand(World, (_, _) => 20f);
        var trip = Fly(land, new AirPose(100f, 60f, 0f, 200f), (150f, 20f, 500f));
        Assert.True(trip.LongestStep <= 130f * Frame, $"{trip.LongestStep} blocks in a frame");
    }

    /// <summary>E in fast flight over level ground: the answer names the place the ship has just passed. It brakes, turns and comes
    /// back; it does not stop like against a wall.</summary>
    [Theory]
    [InlineData(65f, 3f, 60)]
    [InlineData(65f, 5f, 60)]
    [InlineData(65f, 8f, 60)]
    [InlineData(65f, 3f, 144)]
    [InlineData(65f, 5f, 144)]
    [InlineData(65f, 8f, 144)]
    [InlineData(100f, 3f, 60)]
    [InlineData(100f, 5f, 60)]
    [InlineData(100f, 8f, 60)]
    [InlineData(100f, 3f, 144)]
    [InlineData(100f, 5f, 144)]
    [InlineData(100f, 8f, 144)]
    public void InFastFlight_JustPastThePlace_ItBrakesCalmly(float speed, float past, int fps)
    {
        const float hardest = 170f; // blocks per second, in a second: a little more than the brake of the flight model
        var land = new TestLand(World, (_, _) => 20f);
        var rest = (300f, 20f, 250f);
        var ship = new LandingApproach();
        var heights = new FlightHeights(land, World);
        float frame = 1f / fps, seconds = 0f, worst = 0f, vx = 0f, vz = speed;
        ship.Begin(new AirPose(300f, 60f, 250f + past, 0f, speed: speed), rest, HullHeight, World);
        for (; seconds < 30f && ship.Step != ApproachStep.Hang; seconds += frame)
        {
            var before = ship.Pose;
            ship.Advance(heights, AtmosphereFlightRules.LimitsFor(FlightTier.Desktop, false), 1f, false, HalfWidth, HalfLength, 0f, 5000f, frame, 0.1f);
            var (nx, nz) = ((ship.Pose.X - before.X) / frame, (ship.Pose.Z - before.Z) / frame);
            worst = Math.Max(worst, MathF.Sqrt(((nx - vx) * (nx - vx)) + ((nz - vz) * (nz - vz))));
            (vx, vz) = (nx, nz);
        }

        EndsAsTheFilmBegins(ship, rest, HullHeight);
        Assert.True(worst <= hardest * frame, $"{worst} blocks per second in one frame");
        Assert.True(seconds < 20f, $"{seconds} s");
    }

    [Fact]
    public void InAPause_TheShipStandsStill()
    {
        var land = new TestLand(World, (_, _) => 20f);
        var ship = new LandingApproach();
        ship.Begin(new AirPose(0f, 60f, 0f, 0f, speed: 20f), (0f, 20f, 100f), HullHeight, World);
        ship.Advance(new FlightHeights(land, World), AtmosphereFlightRules.LimitsFor(FlightTier.Desktop, false), 1f, false, 6f, 11f, 0f, 5000f, 0f, 0.1f);
        Assert.Equal((0f, 60f, 0f, ApproachStep.Travel), (ship.Pose.X, ship.Pose.Y, ship.Pose.Z, ship.Step));
    }

    [Fact]
    public void SomethingTallOnThePlace_LiftsTheShip_InsteadOfHittingIt()
    {
        var land = new TestLand(World, (x, z) => Math.Abs(x - 300) < 4 && Math.Abs(z - 250) < 4 ? 100f : 20f);
        var trip = Fly(land, new AirPose(100f, 60f, 250f, 90f), (300f, 20f, 250f));
        Assert.Equal(ApproachStep.Hang, trip.Ship.Step);
        Assert.True(trip.Lowest >= AtmosphereFlightRules.MinOverGround - 0.05f, $"came down to {trip.Lowest}");
        Assert.True(trip.Ship.Drop > TransitionFlightPath.TouchdownDrop(HullHeight));
    }

    [Fact]
    public void Steering_GivesTheShipBack_ButNotAKeyThatWasHeldAlready()
    {
        var ship = new LandingApproach();
        ship.Begin(default, (0f, 0f, 100f), HullHeight, World);
        var full = new AirInput(1f);
        for (int i = 0; i < 120; i++)
        {
            Assert.False(ship.SteeredAway(full, Frame)); // still flying forward as the landing began
            Assert.False(ship.SteeredAway(new AirInput(1f, 0.2f), Frame)); // a worn stick
        }

        Assert.False(ship.SteeredAway(default, Frame));
        Assert.False(ship.SteeredAway(full, 0.1f)); // a touch of the key
        Assert.False(ship.SteeredAway(default, Frame));
        Assert.False(ship.SteeredAway(full, 0.2f));
        Assert.True(ship.SteeredAway(full, 0.1f));

        ship.Begin(default, (0f, 0f, 100f), HullHeight, World);
        ship.SteeredAway(full, Frame);
        Assert.True(ship.SteeredAway(new AirInput(1f, rise: 1f), 0.1f) || ship.SteeredAway(new AirInput(1f, rise: 1f), 0.3f)); // another key counts at once
    }
}
