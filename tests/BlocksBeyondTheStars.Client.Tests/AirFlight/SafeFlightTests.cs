// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// A child cannot crash a ship, get stuck in a mountain or lose it (#4794): whole flights over landscapes that are as nasty as
/// they get, and after every frame every column under the hull is looked at.
/// </summary>
public sealed class SafeFlightTests
{
    private const int World = 6000;
    private const float Far = 5000f;
    private const float HalfWidth = 6f;
    private const float HalfLength = 11f;
    private const float Floor = AtmosphereFlightRules.MinOverGround - 0.05f;

    private readonly struct Trip
    {
        public Trip(AirPose end, float lowest, float highest)
        {
            End = end;
            Lowest = lowest;
            Highest = highest;
        }

        public AirPose End { get; }

        /// <summary>The smallest distance to the ground in the whole flight.</summary>
        public float Lowest { get; }

        public float Highest { get; }
    }

    private static Trip Fly(TestLand land, AirPose start, Func<float, AirInput> pilot, float seconds, float frame = 1f / 60f,
        float ceiling = 0f, FlightTier tier = FlightTier.Desktop, float look = 0.1f, int world = World,
        float halfWidth = HalfWidth, float halfLength = HalfLength)
    {
        var ship = new AtmosphereFlightModel(AtmosphereFlightRules.LimitsFor(tier, false), 1.2f, 1.2f);
        var heights = new FlightHeights(land, world);
        ship.Reset(start);
        float lowest = float.MaxValue;
        float highest = float.MinValue;
        int frames = (int)MathF.Round(seconds / frame);
        for (int i = 0; i < frames; i++)
        {
            ship.Step(pilot(i * frame), heights, halfWidth, halfLength, ceiling, Far, frame, look);
            lowest = Math.Min(lowest, ship.Pose.Y - land.UnderHull(ship.Pose, halfWidth, halfLength));
            highest = Math.Max(highest, ship.Pose.Y);
            Assert.True(float.IsFinite(ship.Pose.X) && float.IsFinite(ship.Pose.Y) && float.IsFinite(ship.Pose.Z));
        }

        return new Trip(ship.Pose, lowest, highest);
    }

    [Theory]
    [InlineData(1f / 144f)]
    [InlineData(1f / 60f)]
    [InlineData(1f / 20f)]
    [InlineData(0.1f)]
    [InlineData(0.25f)]
    [InlineData(1f)]
    public void ASteepWall_AtFullSpeed_AtAnyFrameRate(float frame)
    {
        var land = new TestLand(World, (_, z) => z is > 600 and < 900 ? 250f : 20f);
        var trip = Fly(land, new AirPose(100f, 80f, 0f, 0f, speed: 100f), _ => new AirInput(1f, boost: true), frame > 0.3f ? 90f : 25f, frame);

        Assert.True(trip.Lowest >= Floor, $"came down to {trip.Lowest}");
        Assert.True(trip.End.Z > 1000f, $"stands at {trip.End.Z}");
    }

    [Theory]
    [InlineData(FlightTier.DesktopLow)]
    [InlineData(FlightTier.Browser)]
    public void SlowMachines_LookingHalfAsOften_AreAsSafe(FlightTier tier)
    {
        var land = new TestLand(World, (_, z) => z is > 300 and < 420 ? 230f : 20f);
        var trip = Fly(land, new AirPose(100f, 40f, 0f, 0f), _ => new AirInput(1f, boost: true), 30f, 1f / 25f, tier: tier, look: 0.2f);

        Assert.True(trip.Lowest >= Floor, $"came down to {trip.Lowest}");
        Assert.True(trip.End.Z > 500f, $"stands at {trip.End.Z}");
    }

    [Fact]
    public void DivingIntoAWall_WithEveryKeyPressed()
    {
        var land = new TestLand(World, (_, z) => z > 400 ? 200f : 20f);
        var trip = Fly(land, new AirPose(100f, 150f, 0f, 0f, speed: 100f), _ => new AirInput(1f, 1f, -1f, 0f, 2f, true), 20f);

        Assert.True(trip.Lowest >= Floor, $"came down to {trip.Lowest}");
        Assert.True(trip.End.Z > 450f, $"stands at {trip.End.Z}");
    }

    [Theory]
    [InlineData(18)]
    [InlineData(30)]
    [InlineData(60)]
    public void ANarrowCanyon_CanBeFlown_ScrapedAndLeft(int width)
    {
        // Walls 120 high that wind to and fro. The pilot sinks as deep as the ship lets him and steers wildly.
        var land = new TestLand(World, (x, z) => Math.Abs(x - 300 - (int)(40f * MathF.Sin(z / 60f))) <= width / 2 ? 10f : 130f);
        var trip = Fly(land, new AirPose(300f, 160f, 0f, 0f),
            t => new AirInput(1f, MathF.Sin(t * 1.3f), -1f, MathF.Sin(t * 0.9f) * 2f, 0f, t % 7f < 3f), 60f);
        Assert.True(trip.Lowest >= Floor, $"came down to {trip.Lowest}");

        // From the ground of the canyon straight up and away.
        var out1 = Fly(land, new AirPose(300f, 14f, 0f, 90f), t => t < 9.5f ? new AirInput(rise: 1f) : new AirInput(1f), 30f);
        Assert.True(out1.End.X > 400f && out1.End.Y >= 133f, $"{out1.End.X} {out1.End.Y}");
    }

    [Fact]
    public void AMountainAboveTheCeiling_IsStillFlownOver_AndTheShipComesBackDown()
    {
        var land = new TestLand(World, (_, z) => z is > 300 and < 500 ? 240f : 20f);
        var trip = Fly(land, new AirPose(100f, 180f, 0f, 0f), _ => new AirInput(1f, rise: 1f), 40f, ceiling: 200f);

        Assert.True(trip.Lowest >= Floor, $"came down to {trip.Lowest}");
        Assert.InRange(trip.Highest, 243f, 256f);
        Assert.True(trip.End.Z > 800f, $"stands at {trip.End.Z}");
        Assert.InRange(trip.End.Y, 195f, 202f);
    }

    [Fact]
    public void AShipThatIsInsideAMountain_RisesOutOfIt_AndFliesOn()
    {
        // A correction, or a tower that was built around the ship: up it goes, and the pilot can still turn.
        var land = new TestLand(World, (_, _) => 120f);
        var ship = new AtmosphereFlightModel(AtmosphereFlightRules.LimitsFor(FlightTier.Desktop, false), 1f, 1f);
        var heights = new FlightHeights(land, World);
        ship.Reset(new AirPose(50f, 20f, 50f, 0f));
        float before = 20f;
        for (int i = 0; i < 60 * 6; i++)
        {
            ship.Step(new AirInput(1f, rise: -1f, yawDelta: 0.5f), heights, HalfWidth, HalfLength, 0f, Far, 1f / 60f);
            Assert.True(ship.Pose.Y >= Math.Min(before, 127.5f));
            Assert.True(ship.Pose.Y - before <= 41f / 60f);
            before = ship.Pose.Y;
        }

        Assert.InRange(ship.Pose.Y, 127f, 131f);
        Assert.True(ship.Speed > 5f);
    }

    [Fact]
    public void Spikes_Everywhere_AndAPilotWhoSpinsAndStrafes()
    {
        var random = new Random(4794);
        var spikes = new float[256];
        for (int i = 0; i < spikes.Length; i++)
        {
            spikes[i] = random.Next(8) == 0 ? 60f + random.Next(160) : 20f + random.Next(15);
        }

        var land = new TestLand(World, (x, z) => spikes[((x >> 4) * 31 + (z >> 4) * 17) & 255]);
        for (int seed = 0; seed < 6; seed++)
        {
            var hands = new Random(seed);
            var input = default(AirInput);
            float next = 0f;
            var trip = Fly(land, new AirPose(5990f, 260f, 1490f, seed * 60f), t =>
            {
                if (t >= next)
                {
                    next = t + 0.2f + (float)hands.NextDouble() * 2f;
                    input = new AirInput(hands.Next(3) - 1, hands.Next(3) - 1, hands.Next(3) - 1.2f, hands.Next(-12, 13), hands.Next(-3, 4), hands.Next(2) == 0);
                }

                return input;
            }, 90f, seed % 2 == 0 ? 1f / 60f : 1f / 15f);
            Assert.True(trip.Lowest >= Floor, $"pilot {seed} came down to {trip.Lowest}");
        }
    }

    [Fact]
    public void TurningOnTheSpot_BesideATower_NeverPutsTheTailIntoIt()
    {
        var land = new TestLand(World, (x, _) => x >= 110 ? 200f : 20f);
        var trip = Fly(land, new AirPose(90f, 40f, 0f, 0f), _ => new AirInput(strafe: 1f, yawDelta: 1.5f), 25f);
        Assert.True(trip.Lowest >= Floor, $"came down to {trip.Lowest}");
    }

    [Fact]
    public void GroundThatNeverArrives_IsCrossedSlowly_AndHigh()
    {
        // What stands there is 20 higher than what the seed tells.
        var land = new TestLand(World, (_, _) => 60f) { IsFinished = (_, z) => z < 200, Seed = (_, _) => 40f };
        var trip = Fly(land, new AirPose(100f, 68f, 0f, 0f), _ => new AirInput(1f, boost: true), 20f);

        Assert.True(trip.End.Z > 300f, $"stands at {trip.End.Z}");
        Assert.InRange(trip.End.Speed, 12f, 60.1f); // half of 120
        Assert.True(trip.Lowest >= Floor, $"came down to {trip.Lowest}");
    }

    [Theory]
    [InlineData(1f, 0f)]
    [InlineData(-1f, 0f)]
    [InlineData(0f, 1f)]
    [InlineData(0f, -1f)]
    public void AWallBehindTheSeam_IsSeenInTime(float dirX, float dirZ)
    {
        int half = WorldConstants.LatitudePeriodFor(World) / 2;
        var land = new TestLand(World, (x, z) => (x is > 50 and < 200) || (x is > 5800 and < 5950) || (half - Math.Abs(z) is > 50 and < 200) ? 180f : 20f);
        float yaw = MathF.Atan2(dirX, dirZ) * 180f / MathF.PI;
        var start = new AirPose(dirX == 0f ? 1000f : -dirX * 30f, 70f, dirZ == 0f ? 0f : half - dirZ * 30f, yaw);
        var trip = Fly(land, start, _ => new AirInput(1f, boost: true), 20f);

        Assert.True(trip.Lowest >= Floor, $"came down to {trip.Lowest}");
        Assert.True(MathF.Abs(trip.End.X - start.X) + MathF.Abs(trip.End.Z - start.Z) > 500f);
    }

    [Fact]
    public void TwentyAndOneHundredFortyFourPictures_GiveTheSamePath()
    {
        var land = new TestLand(World, (x, z) => 40f + 35f * MathF.Sin(x / 90f) * MathF.Cos(z / 70f));
        static AirInput Pilot(float t, float frame) => t switch
        {
            < 4f => new AirInput(1f, boost: true),
            < 6f => new AirInput(1f, yawDelta: 40f * frame),
            < 9f => new AirInput(1f, 0.5f, -1f),
            < 11f => new AirInput(0f, 0f, 1f, -30f * frame),
            < 14f => new AirInput(-1f),
            _ => default,
        };

        var start = new AirPose(500f, 160f, 0f, 30f);
        var slow = Fly(land, start, t => Pilot(t + 0.0001f, 1f / 20f), 17f, 1f / 20f).End;
        var fast = Fly(land, start, t => Pilot(t + 0.0001f, 1f / 144f), 17f, 1f / 144f).End;

        Assert.True(MathF.Abs(slow.X - fast.X) < 2.5f && MathF.Abs(slow.Z - fast.Z) < 2.5f && MathF.Abs(slow.Y - fast.Y) < 1.5f
            && MathF.Abs(slow.Yaw - fast.Yaw) < 0.5f, $"{slow.X} {slow.Y} {slow.Z} {slow.Yaw} / {fast.X} {fast.Y} {fast.Z} {fast.Yaw}");
    }

    [Fact]
    public void AGiantShip_RoundASmallBody_AgainAndAgain()
    {
        // 800 blocks round, 384 from seam to seam: the ship looks almost half round the world. A ring of rock lies in its way.
        const int world = 800;
        var land = new TestLand(world, (x, z) => 30f + ((x / 40 + (z + 192) / 40) % 5 == 0 ? 90f : 0f));
        var trip = Fly(land, new AirPose(20f, 150f, 0f, 20f), t => new AirInput(1f, 0f, -1f, t % 9f < 1f ? 0.4f : 0f, 0f, true), 60f, 1f / 30f,
            world: world, halfWidth: 28f, halfLength: 60f);

        Assert.True(trip.Lowest >= Floor, $"came down to {trip.Lowest}");
        Assert.True(MathF.Abs(trip.End.X) + MathF.Abs(trip.End.Z) > 800f, $"stands at {trip.End.X} {trip.End.Y} {trip.End.Z}, {trip.End.Speed}");
    }

    [Fact]
    public void AFreeze_DoesNotThrowTheShip()
    {
        var land = new TestLand(World, (_, _) => 20f);
        var trip = Fly(land, new AirPose(0f, 120f, 0f, 0f, speed: 100f), _ => new AirInput(1f, boost: true), 5f, 5f);
        Assert.InRange(trip.End.Z, 20f, 31f); // one frame of five seconds counts a quarter of a second
    }
}
