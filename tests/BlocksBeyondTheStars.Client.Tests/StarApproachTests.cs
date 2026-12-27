// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4725: the soft stop before the star's limit and the autopilot's way round it.</summary>
public sealed class StarApproachTests
{
    private const float Limit = 58f, Open = float.MaxValue;
    private static readonly Vector3 Star = new(200f, 0f, -300f);

    private static Vector3 At(float gap) => Star + new Vector3(Limit + gap, 0f, 0f);

    [Fact]
    public void TheBrake_LeavesFarSidewaysAndOutwardFlightAlone()
    {
        var toward = new Vector3(-0.3f, 0f, 0f);
        Assert.Equal(toward, StarApproach.Brake(At(StarApproach.Band), toward, Star, Limit, 0.3f, Open));
        Assert.Equal(toward, StarApproach.Brake(At(1f), toward, Star, 0f, 0.3f, Open)); // a star without a limit
        foreach (var free in new[] { new Vector3(0f, 0.1f, 0.3f), new Vector3(0.3f, 0f, 0.2f) })
        {
            Assert.Equal(free, StarApproach.Brake(At(1f), free, Star, Limit, 0.3f, Open));
        }

        var slanted = StarApproach.Brake(At(0f), new Vector3(-0.2f, 0f, 0.22f), Star, Limit, 0.3f, Open);
        Assert.Equal(0.22f, slanted.Z, 4); // only the part toward the star
        Assert.Equal(-0.075f, slanted.X, 4);
    }

    [Fact]
    public void TheBrake_ComesSoftly_AndNeverStopsTheShip()
    {
        float before = 1f;
        for (float gap = StarApproach.Band; gap >= 0f; gap -= 0.25f)
        {
            float share = -StarApproach.Brake(At(gap), new Vector3(-0.3f, 0f, 0f), Star, Limit, 0.3f, Open).X / 0.3f;
            Assert.InRange(share, StarApproach.SlowestShare - 0.001f, before + 0.001f);
            Assert.True(before - share < 0.02f, $"a jump at {gap}");
            before = share;
        }

        Assert.Equal(StarApproach.SlowestShare, before, 3);
    }

    [Fact]
    public void TheBrake_IsNotFeltInAPlanetsLandingZone()
    {
        var toward = new Vector3(-0.3f, 0f, 0f);
        Assert.Equal(toward, StarApproach.Brake(At(2f), toward, Star, Limit, 0.3f, 0f));
        Assert.Equal(toward, StarApproach.Brake(At(2f), toward, Star, Limit, 0.3f, -20f));
        Assert.InRange(-StarApproach.Brake(At(0f), toward, Star, Limit, 0.3f, 5f).X, 0.076f, 0.299f); // it comes in outside
    }

    /// <summary>The flown step becomes the next frame's speed (SettleFlightVelocity): the way to the limit must take a moment longer
    /// than without a brake, and about as long at 30 frames a second as at 144.</summary>
    [Theory]
    [InlineData(1f / 30f)]
    [InlineData(1f / 144f)]
    public void HeadOn_TheShipReachesTheLimit_WhateverTheFrameRate(float dt)
    {
        var flight = new Flight(At(40f), Vector3.UnitX * -1f, 14f);
        float seconds = 0f;
        while ((flight.Position - Star).Length() > Limit + 0.05f && seconds < 30f)
        {
            flight.Step(dt, Star);
            seconds += dt;
        }

        Assert.InRange(seconds, 3.4f, 5.5f);
    }

    /// <summary>Straight across the star, from several sides, past it, to a station close behind it, and to a point somebody set on
    /// the star itself: the ship arrives, never inside the limit, without a long detour and without standing still.</summary>
    [Theory]
    [InlineData(-300f, 0f, 0f, 300f, 0f, 0f, 10f)]
    [InlineData(-300f, 0f, 0f, 300f, 0f, 20f, 10f)]
    [InlineData(0f, 0f, 700f, 0f, 0f, -500f, 10f)]
    [InlineData(-300f, 60f, 10f, 300f, -40f, 0f, 10f)]
    [InlineData(-200f, 0f, 0f, 75f, 0f, 0f, 10f)]
    [InlineData(-59f, 0f, 0f, 300f, 0f, 0f, 10f)]
    [InlineData(1f, 0f, 62f, 0f, 0f, -90f, 10f)]
    [InlineData(0f, 200f, 0f, 0f, -200f, 0f, 10f)]
    [InlineData(-300f, 0f, 0f, 0f, 0f, 0f, 10f)]
    [InlineData(-300f, 0f, 0f, 30f, 0f, 0f, 10f)]
    [InlineData(300f, 0f, 0f, 250f, 0f, 250f, 10f)]
    public void TheAutopilot_FliesRoundTheStar(float fx, float fy, float fz, float tx, float ty, float tz, float arrive)
    {
        foreach (float top in new[] { 9f, 14f, 40f })
        {
            foreach (float dt in new[] { 1f / 25f, 1f / 60f })
            {
                var from = Star + new Vector3(fx, fy, fz);
                var target = Star + new Vector3(tx, ty, tz);
                float straight = (target - from).Length(), way = 0f, slowest = float.MaxValue;
                var flight = new Flight(from, Vector3.Normalize(target - from), top);
                float seconds = 0f;
                for (; seconds < 400f; seconds += dt)
                {
                    var goal = StarApproach.Reachable(flight.Position, target, Star, Limit);
                    if ((goal - flight.Position).Length() <= arrive)
                    {
                        break;
                    }

                    var before = flight.Position;
                    flight.Steer(StarApproach.Course(flight.Position, goal, Star, Limit), dt);
                    flight.Step(dt, Star);
                    float step = (flight.Position - before).Length();
                    way += step;
                    slowest = seconds > 3f ? Math.Min(slowest, step / dt) : slowest;
                    Assert.True((flight.Position - Star).Length() >= Limit - 0.01f, "inside the limit");
                }

                Assert.True(seconds < 400f, $"never arrived at {top} units a second");
                Assert.True(way < straight + 130f, $"{way:0} units flown for {straight:0}");
                Assert.True(slowest > top * 0.2f, $"slowed down to {slowest:0.0} of {top}");
            }
        }
    }

    [Fact]
    public void ACourseThatDoesNotMeetTheStar_IsNotTouched()
    {
        var from = Star + new Vector3(-300f, 0f, 0f);
        foreach (var target in new[] { from + new Vector3(100f, 0f, 0f), from - Vector3.UnitX, Star + new Vector3(0f, 0f, 200f) })
        {
            Assert.Equal(target, StarApproach.Course(from, target, Star, Limit));
            Assert.Equal(target, StarApproach.Reachable(from, target, Star, Limit));
        }

        Assert.Equal(Star, StarApproach.Course(from, Star, Star, 0f)); // no ball, no way round
        Assert.Equal(Star, StarApproach.Reachable(from, Star, Star, 0f));
    }

    /// <summary>The helm as SpaceView flies it: the nose turns at 60 and 45 degrees a second, thrust builds up in 0.4 seconds, the step
    /// is braked and held out of the limit, and what was really flown is the next frame's speed.</summary>
    private sealed class Flight
    {
        private readonly float _top;
        private float _yaw, _pitch;
        private Vector3 _speed;

        public Flight(Vector3 at, Vector3 heading, float top)
        {
            Position = at;
            _top = top;
            _yaw = MathF.Atan2(heading.X, heading.Z);
            _pitch = MathF.Asin(Math.Clamp(heading.Y, -1f, 1f));
            _speed = Heading * top;
        }

        public Vector3 Position { get; private set; }

        private Vector3 Heading => new(MathF.Sin(_yaw) * MathF.Cos(_pitch), MathF.Sin(_pitch), MathF.Cos(_yaw) * MathF.Cos(_pitch));

        public void Steer(Vector3 at, float dt)
        {
            var to = Vector3.Normalize(at - Position);
            float turn = MathF.IEEERemainder(MathF.Atan2(to.X, to.Z) - _yaw, MathF.PI * 2f), most = MathF.PI / 3f * dt;
            _yaw += Math.Clamp(turn, -most, most);
            float pitch = Math.Clamp(MathF.Asin(Math.Clamp(to.Y, -1f, 1f)), -1.396f, 1.396f);
            _pitch += Math.Clamp(pitch - _pitch, -MathF.PI / 4f * dt, MathF.PI / 4f * dt);
        }

        public void Step(float dt, Vector3 star)
        {
            var want = (Heading * _top) - _speed;
            float most = _top * dt / 0.4f;
            _speed += want.Length() > most ? Vector3.Normalize(want) * most : want;
            var move = StarApproach.Brake(Position, _speed * dt, star, Limit, _top * dt, Open);
            var to = SpaceKeepOut.PushOutOfSphere(Position + move, star, Limit);
            _speed = (to - Position) / dt;
            Position = to;
        }
    }
}
