// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4911: walking on where the ground has not arrived — <see cref="StandInGround"/> with a small body that falls, stands and
/// walks like the controller: the physics knows only the chunks that are there, the rule stands in for the rest.
/// </summary>
public sealed class StandInGroundTests
{
    private const float Gravity = 20f;
    private const float Walk = 6f;

    /// <summary>A world of columns: the land by nature, what is really there, and which chunks have arrived.</summary>
    private sealed class World : IStandInWorld
    {
        public Func<int, int, int>? Natural { get; set; }                     // the top of the land (feet height)
        public Func<int, int, int, bool> Blocks { get; set; } = (_, _, _) => false;
        public Func<int, int, int, bool> Arrived { get; set; } = (_, _, _) => false;  // by chunk coordinates
        public Func<int, int, int, bool> DataOnly { get; set; } = (_, _, _) => false; // blocks here, collision not yet

        public bool Known(int x, int y, int z) => Arrived(x >> 4, y >> 4, z >> 4);

        public bool? Solid(int x, int y, int z)
            => Known(x, y, z) || DataOnly(x >> 4, y >> 4, z >> 4) ? Blocks(x, y, z) : null;

        public bool TryNaturalStand(int x, int z, float feetY, out float standY)
        {
            standY = Natural?.Invoke(x, z) ?? 0f;
            return Natural != null;
        }

        public static World Land(Func<int, int, int> natural) => new() { Natural = natural, Blocks = (x, y, z) => y < natural(x, z) };
    }

    private sealed class Body
    {
        private readonly World _world;

        public Body(World world, float x, float y, float z) => (_world, X, Y, Z) = (world, x, y, z);

        public StandInGround Rule { get; } = new();
        public float X { get; private set; }
        public float Y { get; set; }
        public float Z { get; private set; }
        public bool OnPhysics { get; private set; } = true;
        public float SlowestStep { get; private set; } = float.MaxValue; // blocks/s
        public float HardestRealLanding { get; private set; }
        public int Placed { get; private set; }

        public void Run(float seconds, float dt, float walk = Walk)
        {
            for (float t = 0f; t < seconds; t += dt)
            {
                Step(dt, walk);
            }
        }

        public void Step(float dt, float walk = Walk)
        {
            bool wasOn = OnPhysics || Rule.Standing;
            if (Rule.Begin(_world, X, Y, Z, OnPhysics, carried: false, dt, out var place))
            {
                (X, Y, Z) = place;
                _vy = 0f;
                OnPhysics = false;
                Placed++;
                Rule.Reset();
                return;
            }

            bool grounded = OnPhysics || Rule.Standing;
            float fell = _vy;
            _vy = grounded ? -1f : _vy - (Gravity * dt);
            float mx = walk, mz = 0f;
            Rule.Limit(_world, X, Y, Z, ref mx, ref mz, ref _vy, dt);
            SlowestStep = walk == 0f ? SlowestStep : Math.Min(SlowestStep, mx);
            X += mx * dt;
            Z += mz * dt;
            float to = Y + (_vy * dt);
            OnPhysics = Collide(Y, ref to);
            Y = to;
            if (OnPhysics && !wasOn && Rule.LandingIsReal)
            {
                HardestRealLanding = Math.Max(HardestRealLanding, -fell);
            }
        }

        private float _vy;

        /// <summary>The physics: only the blocks of chunks that are there stop the feet (with the controller's step).</summary>
        private bool Collide(float from, ref float to)
        {
            int cx = (int)Math.Floor(X), cz = (int)Math.Floor(Z);
            for (int c = (int)Math.Floor(from + 0.6f); c >= (int)Math.Floor(to); c--)
            {
                if (_world.Known(cx, c, cz) && _world.Blocks(cx, c, cz))
                {
                    if (to <= c + 1f)
                    {
                        to = c + 1f;
                        return true;
                    }

                    return false;
                }
            }

            return false;
        }
    }

    public static IEnumerable<object[]> FrameRates() => new[]
    {
        new object[] { 1f / 240f }, new object[] { 1f / 60f }, new object[] { 1f / 15f }, new object[] { 1f / 3f },
    };

    [Theory]
    [MemberData(nameof(FrameRates))]
    public void WhereTheGroundNeverArrives_TheWalkGoesOnAtTheLandsHeight(float dt)
    {
        var world = World.Land((_, _) => 21);
        world.Arrived = (cx, _, _) => cx < 1; // everything from x = 16 on is missing
        var body = new Body(world, 8f, 21f, 8f);
        float lowest = float.MaxValue;
        for (float t = 0f; t < 60f; t += dt)
        {
            body.Step(dt);
            lowest = Math.Min(lowest, body.Y);
        }

        Assert.Equal(21f, lowest, 2);
        Assert.Equal(21f, body.Y, 2);
        Assert.True(body.Rule.Standing && body.Rule.Missing && body.Rule.Hint);
        Assert.InRange(body.X, 8f + (60f * Walk * StandInGround.SlowestScale), 8f + (60f * Walk)); // slower, and on and on
        Assert.InRange(body.SlowestStep, Walk * StandInGround.SlowestScale * 0.99f, Walk);
        Assert.Equal(0f, body.HardestRealLanding);
    }

    [Fact]
    public void TheWalk_GetsSlowerTheLongerTheGroundIsMissing_AndRecoversOnRealGround()
    {
        var world = World.Land((_, _) => 21);
        world.Arrived = (cx, _, _) => cx < 1;
        var body = new Body(world, 15.9f, 21f, 8f);
        body.Run(0.3f, 0.05f);
        Assert.Equal(1f, body.Rule.SpeedScale); // a short gap is not felt …
        Assert.False(body.Rule.Hint);           // … nor named
        float last = 1f;
        for (int i = 0; i < 10; i++)
        {
            body.Run(0.5f, 0.05f);
            Assert.True(body.Rule.SpeedScale <= last);
            last = body.Rule.SpeedScale;
        }

        Assert.Equal(StandInGround.SlowestScale, last, 3);
        world.Arrived = (_, _, _) => true;
        body.Run(4f, 0.05f);
        Assert.Equal(1f, body.Rule.SpeedScale);
        Assert.False(body.Rule.Missing);
        Assert.Equal(21f, body.Y, 3);
    }

    [Theory]
    [MemberData(nameof(FrameRates))]
    public void HillsAreWalked_AndACliffIsRisen_WithoutAStop(float dt)
    {
        var world = World.Land((x, _) => x < 40 ? 21 + Math.Max(0, (x - 16) / 4) : 60); // steps, then a wall of 33 blocks
        world.Arrived = (cx, _, _) => cx < 1;
        var body = new Body(world, 8f, 21f, 8f);
        float y = body.Y;
        for (float t = 0f; t < 30f; t += dt)
        {
            float x = body.X;
            body.Step(dt);
            Assert.True(body.X > x);
            Assert.True(body.Y - y <= (StandInGround.RiseSpeed * dt) + 1e-3f || body.Y - y <= 1.001f);
            y = body.Y;
        }

        Assert.Equal(60f, body.Y, 2);
    }

    [Theory]
    [MemberData(nameof(FrameRates))]
    public void ALateChunk_TakesTheBodyAsItStands(float dt)
    {
        var world = World.Land((_, _) => 21);
        world.Arrived = (cx, _, _) => cx < 1;
        var body = new Body(world, 12f, 21f, 8f);
        body.Run(3f, dt);
        world.Arrived = (_, _, _) => true;
        body.Run(3f, dt);
        Assert.Equal(21f, body.Y, 3);
        Assert.Equal(0, body.Placed); // nothing to correct
        Assert.True(body.OnPhysics && body.Rule.LandingIsReal && !body.Rule.Missing);
        Assert.Equal(0f, body.HardestRealLanding);
    }

    /// <summary>A house wall, a tower, a heap: what was built where the body came to stand carries it from now on.</summary>
    [Fact]
    public void AChunkWithABuildAtTheSameSpot_PutsTheBodyOnTopOfIt()
    {
        var world = World.Land((_, _) => 21);
        world.Arrived = (cx, _, _) => cx < 1;
        world.Blocks = (x, y, _) => y < 21 || (x >= 16 && y < 27);
        var body = new Body(world, 14f, 21f, 8f);
        body.Run(2f, 1f / 30f);
        Assert.Equal(21f, body.Y, 2);
        world.Arrived = (_, _, _) => true;
        body.Run(1f, 1f / 30f);
        Assert.Equal(27f, body.Y, 2);
        Assert.Equal(1, body.Placed);
        Assert.Equal(0f, body.HardestRealLanding);
    }

    [Fact]
    public void ABridgeThatGoesOn_TakesTheBodyBackUp_AndTheWayDownWasNoFall()
    {
        var world = World.Land((_, _) => 20);
        world.Blocks = (_, y, z) => y < 20 || (y == 44 && z is >= 6 and <= 9); // a deck 25 blocks over the land
        world.Arrived = (cx, _, _) => cx < 1;
        var body = new Body(world, 14f, 45f, 8f);
        float last = body.Y;
        for (int i = 0; i < 60; i++)
        {
            body.Step(1f / 30f);
            Assert.True(last - body.Y <= (StandInGround.SinkSpeed / 30f) + 0.05f); // let down gently
            last = body.Y;
        }

        Assert.InRange(body.Y, 30f, 40f);
        Assert.True(body.Rule.Missing && body.Rule.Hint); // on the way down already
        world.Arrived = (_, _, _) => true;
        body.Run(1f, 1f / 30f, walk: 0f);
        Assert.Equal(45f, body.Y, 2);
        Assert.Equal(0f, body.HardestRealLanding);
    }

    [Theory]
    [MemberData(nameof(FrameRates))]
    public void InACave_TheHeightIsKept(float dt)
    {
        var world = World.Land((_, _) => 60);
        world.Blocks = (_, y, _) => y < 60 && y is < 20 or > 23; // a tunnel four high, its floor at 20
        world.Arrived = (cx, _, _) => cx < 1;
        var body = new Body(world, 8f, 20f, 8f);
        body.Run(6f, dt);
        Assert.True(body.Rule.Missing);
        Assert.Equal(20f, body.Y, 2);
        world.Arrived = (_, _, _) => true;
        body.Run(1f, dt);
        Assert.Equal(20f, body.Y, 2);
        Assert.True(body.X > 20f);
    }

    [Fact]
    public void WhereTheCaveEndedInRock_TheBodyIsPutBackToItsEnd_NotOntoTheHill()
    {
        var world = World.Land((_, _) => 60);
        world.Blocks = (x, y, _) => y < 60 && (x >= 18 || y is < 20 or > 23);
        world.Arrived = (cx, _, _) => cx < 1;
        var body = new Body(world, 14f, 20f, 8f);
        body.Run(3f, 1f / 30f);
        Assert.True(body.X > 20f);
        world.Arrived = (_, _, _) => true;
        body.Step(1f / 30f);
        Assert.Equal(20f, body.Y, 2);
        Assert.InRange(body.X, 14f, 16.2f);
    }

    /// <summary>A tunnel that comes out of the hillside: from there on the land is the floor.</summary>
    [Fact]
    public void OutOfTheHillside_TheLandIsTheFloorAgain()
    {
        var world = World.Land((x, _) => x < 30 ? 60 : 18);
        world.Arrived = (cx, _, _) => cx < 1;
        world.Blocks = (_, y, _) => y < 20 || y > 23;
        var body = new Body(world, 14f, 20f, 8f);
        body.Run(8f, 1f / 30f);
        Assert.True(body.X > 31f);
        Assert.Equal(18f, body.Y, 2);
    }

    /// <summary>The mesh of a chunk closes its top against a missing chunk above: that lid is no ground where the land is
    /// higher.</summary>
    [Fact]
    public void TheClosedTopOfTheChunkBelow_IsNoGround()
    {
        var world = World.Land((x, _) => x < 16 ? 16 : 20);
        world.Arrived = (cx, cy, _) => cx < 1 || cy < 1;
        var body = new Body(world, 14f, 16f, 8f);
        body.Run(3f, 1f / 60f);
        Assert.Equal(20f, body.Y, 2);
        Assert.True(body.Rule.Missing);
    }

    /// <summary>A quarry through the chunk that is here into one that is not: held at the edge, never lifted back to the land.</summary>
    [Fact]
    public void AShaftIntoMissingGround_HoldsAtItsEdge()
    {
        var world = World.Land((_, _) => 30);
        world.Blocks = (_, _, _) => false; // dug out all the way down
        world.Arrived = (_, cy, _) => cy == 1;
        var body = new Body(world, 8f, 30f, 8f);
        body.Run(3f, 1f / 60f, walk: 0f);
        Assert.Equal(16f, body.Y, 2);
        world.Arrived = (_, _, _) => true;
        body.Run(0.5f, 1f / 60f, walk: 0f);
        Assert.True(body.Y < 16f); // now the shaft is known, and it goes down
    }

    /// <summary>The air over the land is open by nature: a jump or a fall through missing air chunks is none of the rule's.</summary>
    [Fact]
    public void MissingAirOverTheLand_IsOpen()
    {
        var world = World.Land((_, _) => 14);
        world.Arrived = (_, cy, _) => cy <= 0;
        var body = new Body(world, 8f, 40f, 8f);
        var rule = body.Rule;
        float mx = 0f, mz = 0f, vy = -5f;
        rule.Begin(world, 8f, 40f, 8f, realGround: false, carried: false, 0.02f, out _);
        rule.Limit(world, 8f, 40f, 8f, ref mx, ref mz, ref vy, 0.02f);
        Assert.Equal(-5f, vy);
        Assert.False(rule.Missing || rule.Standing);
    }

    [Theory]
    [MemberData(nameof(FrameRates))]
    public void AFastFall_EndsExactlyOnTheStandInFloor_AndIsNoRealLanding(float dt)
    {
        var world = World.Land((_, _) => 21);
        var rule = new StandInGround();
        float y = 90f, vy = -70f, mx = 0f, mz = 0f;
        for (float t = 0f; t < 20f && !rule.Standing; t += dt)
        {
            rule.Begin(world, 8f, y, 8f, realGround: false, carried: false, dt, out _);
            vy -= Gravity * dt;
            rule.Limit(world, 8f, y, 8f, ref mx, ref mz, ref vy, dt);
            y += vy * dt;
            Assert.True(y >= 21f - 1e-3f, $"fell through to {y}");
        }

        Assert.Equal(21f, y, 2);
        rule.Begin(world, 8f, y, 8f, realGround: false, carried: false, dt, out _);
        Assert.False(rule.LandingIsReal);

        // The chunk comes: the first touch of its ground is still none of the player's, the next one is.
        world.Arrived = (_, _, _) => true;
        rule.Begin(world, 8f, 21f, 8f, realGround: true, carried: false, dt, out _);
        Assert.False(rule.LandingIsReal);
        rule.Limit(world, 8f, 21f, 8f, ref mx, ref mz, ref vy, dt);
        rule.Begin(world, 8f, 21f, 8f, realGround: true, carried: false, dt, out _);
        Assert.True(rule.LandingIsReal);
    }

    [Fact]
    public void OffARealCliff_IntoAMissingValley_TheBodyFallsToTheValleysLand()
    {
        var world = World.Land((x, _) => x < 16 ? 100 : 20);
        world.Arrived = (cx, cy, _) => cx < 1 || cy > 3;
        var body = new Body(world, 15f, 100f, 8f);
        body.Run(20f, 1f / 60f);
        Assert.Equal(20f, body.Y, 2);
    }

    /// <summary>Blocks that have arrived without their collision are read as they are: their floor, and their walls.</summary>
    [Theory]
    [MemberData(nameof(FrameRates))]
    public void BlocksWithoutTheirCollision_CarryAndStop(float dt)
    {
        var world = World.Land((_, _) => 21);
        world.Blocks = (x, y, _) => y < 24 || (x >= 24 && y < 30); // three blocks of fill, then a wall of six
        world.Arrived = (cx, _, _) => cx < 1;
        world.DataOnly = (_, _, _) => true;
        var body = new Body(world, 12f, 24f, 8f);
        body.Run(4f, dt);
        Assert.Equal(24f, body.Y, 2);
        Assert.InRange(body.X, 21f, 24f);
    }

    [Fact]
    public void AShipsDeckOrALift_IsLeftToThePhysics()
    {
        var world = World.Land((_, _) => 21);
        var rule = new StandInGround();
        float mx = 3f, mz = 0f, vy = -1f;
        rule.Begin(world, 8f, 25f, 8f, realGround: true, carried: true, 0.02f, out _);
        rule.Limit(world, 8f, 25f, 8f, ref mx, ref mz, ref vy, 0.02f);
        Assert.Equal((3f, -1f), (mx, vy));
        Assert.False(rule.Missing || rule.Standing);
    }

    [Fact]
    public void WithoutAMapOfTheLand_TheHeightIsKept()
    {
        var world = new World { Arrived = (cx, _, _) => cx < 1, Blocks = (_, y, _) => y < 21 };
        var body = new Body(world, 8f, 21f, 8f);
        body.Run(10f, 1f / 30f);
        Assert.True(body.X > 30f);
        Assert.Equal(21f, body.Y, 2);
    }

    /// <summary>Round the world and over its seam: the land's height is the same one lap on, on both ground axes.</summary>
    [Fact]
    public void TheLandsHeight_IsTheSameAcrossTheSeam()
    {
        const int circumference = 6000;
        var source = FarTerrainSource.Create(TestContent.Shared, 424242, new FarTerrainWorldInfo
        {
            WorldId = 1,
            LocationId = "sys0-p1",
            PlanetType = "rocky",
            Circumference = circumference,
            TerrainGeneration = WorldDescription.CurrentTerrainGeneration,
        })!;
        int period = WorldConstants.LatitudePeriodFor(circumference);
        float last = float.NaN;
        for (int x = -40; x < 40; x++)
        {
            float at = source.StandHeight(x, 17, 500f);
            Assert.Equal(at, source.StandHeight(x + circumference, 17 + period, 500f));
            Assert.Equal(at, source.StandHeight(x - circumference, 17 - (2 * period), 500f));
            Assert.Equal(source.GroundHeight(WorldConstants.WrapX(x, circumference), 17) + 1, at);
            Assert.True(float.IsNaN(last) || Math.Abs(at - last) < 12f); // and it goes on over the seam
            last = at;
        }
    }

    [Fact]
    public void OverASea_TheBodyIsHeldAtSwimmingHeight()
    {
        var source = FarTerrainSource.Create(TestContent.Shared, 424242, new FarTerrainWorldInfo
        {
            WorldId = 1,
            LocationId = "sys0-p1",
            PlanetType = "ocean",
            Circumference = 6000,
            TerrainGeneration = WorldDescription.CurrentTerrainGeneration,
        })!;
        int seas = 0;
        for (int x = 0; x < 3000 && seas < 20; x += 37)
        {
            var land = source.Sample(x, 300, detail: false);
            if (land.Surface != FarSurface.Water || source.GroundHeight(x, 300) + 3 > land.Top)
            {
                continue;
            }

            seas++;
            Assert.Equal(land.Top - SwimRules.FloatDepth, source.StandHeight(x, 300, land.Top), 3);
        }

        Assert.True(seas > 0);
    }
}
