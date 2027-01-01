// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4919: the rocket hang glider's rule — <see cref="RocketGlide"/> flown by a small body that jumps, falls and lands like the
/// controller (its jump, gravity, walk and jetpack numbers), 60 steps a second.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class RocketGlideTests
{
    private const float Dt = 1f / 60f;

    /// <summary>What the player does in a frame.</summary>
    private struct Keys
    {
        public bool Jump, Crouch, Panel;
        public float Forward, Side;
    }

    /// <summary>A body over a ground that only depends on the way flown (x ahead).</summary>
    private sealed class Body
    {
        private readonly RocketGlide _rule = new();
        private readonly float _gravity, _jump, _walk;
        private bool _grounded = true;
        private float _takeoff;
        private Vector2 _actual;

        public Body(float g, float energy = 100f)
        {
            _gravity = 20f * g;
            _jump = MathF.Sqrt(2f * _gravity * 1.225f * MathF.Max(1f, 1f / g));
            _walk = Math.Clamp(6f / MathF.Sqrt(g), 3.3f, 9.6f);
            Safe = 14f * FallRules.SafeSpeedShare(g);
            Energy = energy;
        }

        public Func<float, float> Ground { get; set; } = _ => 0f;

        public Func<float, bool> AirAt { get; set; } = _ => true;

        public float JumpFactor { get; set; } = 1f;

        /// <summary>Suit energy a second that the sky gives (an ion storm).</summary>
        public float Refill { get; set; }

        public float Safe { get; }
        public float Energy { get; private set; }
        public float X { get; private set; }
        public float Z { get; private set; }
        public float Y { get; private set; }
        public float Vy { get; private set; }
        public float Top { get; private set; }
        public float Time { get; private set; }
        public float LandedAt { get; private set; }
        public bool Landed { get; private set; }
        public int Openings { get; private set; }
        public int Ignitions { get; private set; }
        public bool SaidNoAir { get; private set; }
        public float MaxJolt { get; private set; }
        public RocketGlide.Flight Now => _rule.Now;
        public Vector2 Level => _rule.Velocity;

        public void Put(float x, float y, bool falling = true)
        {
            (X, Y, Vy) = (x, y, 0f);
            _grounded = !falling;
            _takeoff = y;
        }

        /// <summary>Flies until the body lands (or the time is over).</summary>
        public Body Fly(Func<Body, Keys> keys, float seconds = 200f)
        {
            Landed = false;
            for (int i = 0; i < seconds * 60f && !Landed; i++)
            {
                Step(keys(this));
            }

            return this;
        }

        public void Step(Keys k)
        {
            Time += Dt;
            var walk = k.Panel ? Vector2.Zero : new Vector2(k.Side, k.Forward) * _walk;
            if (_grounded)
            {
                _takeoff = Y;
                _rule.Held(k.Jump);
                Vy = k.Jump && !k.Panel ? _jump * MathF.Sqrt(JumpFactor) : -1f;
                Move(walk);
                return;
            }

            var before = _rule.Now;
            var level = _rule.Velocity;
            Vy -= _gravity * Dt;
            _rule.Step(new RocketGlide.Frame
            {
                Dt = Dt,
                Jump = k.Jump && !k.Panel,
                Crouch = k.Crouch && !k.Panel,
                Side = k.Panel ? 0f : k.Side,
                Forward = k.Panel ? 0f : k.Forward,
                Energy = Energy,
                Air = AirAt(Y),
                VerticalSpeed = Vy,
                Gravity = _gravity,
                RocketAccel = _gravity + 6f,
                MaxRise = 6.5f,
                SafeFallSpeed = Safe,
                FeetY = Y,
                TakeoffY = _takeoff,
                Facing = new Vector2(0f, 1f),
                Walk = walk,
                Actual = _actual,
            }, () => Y - Ground(X));
            Vy = _rule.VerticalSpeed;
            Openings += before != RocketGlide.Flight.Wing && Now == RocketGlide.Flight.Wing ? 1 : 0;
            Ignitions += before != RocketGlide.Flight.Rocket && Now == RocketGlide.Flight.Rocket ? 1 : 0;
            SaidNoAir |= _rule.MissesAir;
            MaxJolt = before == RocketGlide.Flight.Wing || Now == RocketGlide.Flight.Wing
                ? MathF.Max(MaxJolt, (_rule.Velocity - level).Length()) : MaxJolt;
            Energy = Math.Clamp(Energy + ((Refill - (Now == RocketGlide.Flight.Rocket ? 9f : 0f)) * Dt), 0f, 1000f);
            Move(_rule.Velocity);
        }

        private void Move(Vector2 level)
        {
            float ahead = X + (level.Y * Dt);
            bool free = Ground(ahead) <= Y + 0.3f;
            _actual = free ? level : new Vector2(level.X, 0f);
            X = free ? ahead : X;
            Z += level.X * Dt;
            float to = Y + (Vy * Dt), ground = Ground(X);
            if (to <= ground && Vy < 0f)
            {
                Landed = !_grounded;
                LandedAt = Landed ? -Vy : LandedAt;
                Y = ground;
                _grounded = true;
                return;
            }

            Y = to;
            _grounded = false;
            Top = MathF.Max(Top, Y);
        }
    }

    private static float Roof(float x) => x is >= 3f and < 9f ? 8f : 0f;

    /// <summary>Burns everything, then glides with the stick full forward.</summary>
    private static Func<Body, Keys> BurnThenGlide()
    {
        bool up = true;
        return b =>
        {
            up &= b.Energy > 0f;
            return new Keys { Jump = up, Forward = 1f };
        };
    }

    [Theory]
    [InlineData(0.35f, 100f, 419f)]
    [InlineData(0.8f, 100f, 371f)]
    [InlineData(1f, 100f, 361f)]
    [InlineData(1.6f, 100f, 343f)]
    [InlineData(0.35f, 150f, 616f)]
    [InlineData(0.8f, 150f, 553f)]
    [InlineData(1f, 150f, 539f)]
    [InlineData(1.6f, 150f, 514f)]
    public void AFullSuit_CarriesAsFarAsPlanned(float g, float energy, float blocks)
    {
        var body = new Body(g, energy).Fly(BurnThenGlide());
        Assert.InRange(body.X, blocks - 6f, blocks + 6f);
        Assert.InRange(body.Top, energy > 100f ? 108f : 72f, energy > 100f ? 112f : 76f);
        Assert.InRange(body.Time, energy > 100f ? 59f : 40f, energy > 100f ? 64f : 44f);
        Assert.Equal(RocketGlide.SinkSpeed, body.LandedAt, 2);
        Assert.Equal(1, body.Openings);
    }

    [Theory]
    [InlineData(0.55f)]
    [InlineData(1f)]
    [InlineData(1.6f)]
    public void LettingGoOverARoof_LandsOnThatRoof(float g)
    {
        // The roof is 8 high and 6 deep; the player rises beside it, goes over its middle and lets go of everything.
        for (float above = 1f; above <= 10f; above += 0.5f)
        {
            float release = 8f + above;
            bool free = false;
            var body = new Body(g) { Ground = Roof }.Fly(b =>
            {
                free |= b.Y >= release && b.X >= 5f;
                return free ? default : new Keys { Jump = b.Y < release, Forward = b.Y > 8.3f && b.X < 5.5f ? 1f : 0f };
            });
            Assert.True(body.Y == 8f && body.X is >= 3f and < 9f, $"{g} g, let go {above} over the roof: landed at {body.X:0.0} / {body.Y:0.0}");
            Assert.True(body.LandedAt <= body.Safe, $"{g} g, {above}: {body.LandedAt:0.0} m/s");
        }
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.1f)]
    public void AHop_NeverOpensTheWing(float forward)
    {
        for (float hold = 0.1f; hold <= 0.6f; hold += 0.05f)
        {
            var body = new Body(1f);
            body.Fly(b => new Keys { Jump = b.Time < hold, Forward = forward });
            Assert.True(body.Openings == 0, $"Jump held for {hold:0.00} s");
            Assert.True(body.LandedAt <= body.Safe);
        }
    }

    [Theory]
    [InlineData(0.8f)]
    [InlineData(1f)]
    [InlineData(1.6f)]
    public void CrouchLetGoTooLate_IsStillASafeLanding(float g)
    {
        foreach (float letGo in new[] { -1f, 2f, 4.9f, 8f, 15f })
        {
            bool down = false;
            var body = new Body(g).Fly(b =>
            {
                down |= b.Energy <= 40f;
                return new Keys { Jump = !down, Crouch = down && b.Y > letGo };
            });
            Assert.True(body.LandedAt <= RocketGlide.FallCap(body.Safe) + 0.01f, $"{g} g, {letGo}: {body.LandedAt:0.0} m/s");
            Assert.True(body.LandedAt < body.Safe);
            Assert.True(body.Top > 30f);
        }
    }

    [Fact]
    public void CrouchIsTheFastWayDown_AndLettingItGoHighUpOpensTheWingAgain()
    {
        var body = new Body(1f);
        body.Put(0f, 100f);
        body.Fly(_ => default, 3f);
        Assert.Equal(RocketGlide.Flight.Wing, body.Now);
        body.Fly(_ => new Keys { Crouch = true }, 3f);
        Assert.Equal(RocketGlide.Flight.Drop, body.Now);
        Assert.Equal(-RocketGlide.MaxFall, body.Vy, 3);
        body.Fly(_ => default, 1f);
        Assert.Equal(RocketGlide.Flight.Wing, body.Now);
        Assert.Equal(-RocketGlide.SinkSpeed, body.Vy, 3);
        Assert.Equal(2, body.Openings);
    }

    [Fact]
    public void APanelOpenedWhileClimbing_LetsTheBodySinkStraightDown()
    {
        bool open = false;
        float at = 0f;
        var body = new Body(1f).Fly(b =>
        {
            if (!open && b.Energy <= 50f)
            {
                open = true;
                at = b.X;
            }

            return new Keys { Jump = true, Forward = 1f, Panel = open }; // the fingers are still on the keys
        });
        Assert.Equal(1, body.Openings);
        Assert.Equal(1, body.Ignitions);
        Assert.Equal(RocketGlide.SinkSpeed, body.LandedAt, 2);
        Assert.InRange(body.X - at, 0f, 0.01f);
    }

    [Fact]
    public void AGlideUnderAPanel_RunsOutAndSinksOn()
    {
        var body = new Body(1f);
        body.Put(0f, 200f);
        body.Fly(_ => new Keys { Forward = 1f }, 5f);
        Assert.Equal(RocketGlide.GlideSpeed, body.Level.Y, 2);
        float from = body.X;
        body.Fly(_ => new Keys { Forward = 1f, Panel = true }, 5f);
        Assert.Equal(Vector2.Zero, body.Level);
        Assert.InRange(body.X - from, 7f, 9f);
        Assert.Equal(RocketGlide.Flight.Wing, body.Now);
    }

    [Fact]
    public void EmptyInAnIonStorm_OpensTheWingOnce_AndTheRocketWaitsForAFreshPress()
    {
        var body = new Body(1f, 30f) { Refill = 3f };
        body.Fly(_ => new Keys { Jump = true }, 20f);
        Assert.Equal(1, body.Openings);
        Assert.Equal(1, body.Ignitions);
        Assert.Equal(RocketGlide.Flight.Wing, body.Now);
        Assert.True(body.Energy > 10f);

        body.Step(default);
        body.Fly(_ => new Keys { Jump = true }, 0.5f);
        Assert.Equal(2, body.Ignitions);
        Assert.Equal(RocketGlide.Flight.Rocket, body.Now);
    }

    [Fact]
    public void WithoutAir_ItIsAJetpack_WithTodaysFall_AndSaysWhy()
    {
        var body = new Body(1f) { AirAt = _ => false }.Fly(BurnThenGlide());
        Assert.Equal(0, body.Openings);
        Assert.True(body.SaidNoAir);
        Assert.True(body.LandedAt > 40f, $"{body.LandedAt}");
    }

    [Fact]
    public void BackUnderTheAirsEdge_TheWingOpensAgain()
    {
        // The air ends at 60: above it the wing folds, the fall back down opens it at once.
        var body = new Body(1f) { AirAt = y => y < 60f };
        bool up = true;
        body.Fly(b =>
        {
            up &= b.Energy > 0f;
            return new Keys { Jump = up };
        });
        Assert.True(body.Top > 65f);
        Assert.Equal(1, body.Openings);
        Assert.Equal(RocketGlide.SinkSpeed, body.LandedAt, 2);
    }

    [Theory]
    [InlineData(4f, 0)]
    [InlineData(6f, 0)]
    [InlineData(12f, 1)]
    public void SteppingOffAnEdge_OpensOnlyOverADeepDrop_AndNeverHurts(float edge, int openings)
    {
        foreach (float g in new[] { 0.55f, 1f, 1.6f })
        {
            var body = new Body(g) { Ground = x => x < 1f ? edge : 0f };
            body.Put(0f, edge, falling: false);
            for (int i = 0; i < 600 && !body.Landed; i++)
            {
                body.Step(new Keys { Forward = 1f });
            }

            Assert.True(body.Landed);
            Assert.Equal(openings, body.Openings);
            Assert.True(body.LandedAt < body.Safe, $"{edge} at {g} g: {body.LandedAt:0.0} m/s");
        }
    }

    [Fact]
    public void AHighJumpOnFlatGround_IsNoFall()
    {
        // Spring or grav boots: up 2 to 12 blocks, Jump tapped. The feet never come under the take-off.
        foreach (float factor in new[] { 1.6f, 6f, 10f })
        {
            var body = new Body(1f) { JumpFactor = factor }.Fly(b => new Keys { Jump = b.Time < 0.5f * Dt, Forward = 1f });
            Assert.Equal(0, body.Openings);
            Assert.Equal(0, body.Ignitions);
            Assert.True(body.Top > 1.225f * factor * 0.95f);
        }
    }

    [Fact]
    public void WhileTheBootsThrowTheBodyUp_TheRocketWaits_AndNothingCountsAsBurned()
    {
        var rule = new RocketGlide();
        var frame = new RocketGlide.Frame { Dt = 0.1f, Jump = true, Thrown = true, Energy = 100f, Air = true, VerticalSpeed = 8f, Gravity = 20f, RocketAccel = 26f, MaxRise = 6.5f, SafeFallSpeed = 14f };
        for (int i = 0; i < 10; i++)
        {
            Assert.Equal(RocketGlide.Flight.None, rule.Step(frame, () => 100f));
            Assert.Equal(8f, rule.VerticalSpeed);
        }

        frame.Jump = frame.Thrown = false;
        frame.VerticalSpeed = -8f;
        frame.Dt = 1f;
        Assert.Equal(RocketGlide.Flight.None, rule.Step(frame, () => 100f));
    }

    [Fact]
    public void BackBrakesInAboutFourBlocks_AndTheSidesDrift()
    {
        var body = new Body(1f);
        body.Put(0f, 200f);
        body.Fly(_ => new Keys { Forward = 1f }, 5f);
        float from = body.X;
        body.Fly(_ => new Keys { Forward = -1f }, 3f);
        Assert.InRange(body.X - from, 3.5f, 4.5f);
        Assert.Equal(Vector2.Zero, body.Level);
        body.Fly(_ => new Keys { Side = 1f }, 3f);
        Assert.Equal(RocketGlide.SideSpeed, body.Level.X, 3);
        Assert.True(body.Z > 5f);
    }

    [Fact]
    public void TheRocketOutOfAGlide_TakesTheSpeedBackWithoutAJolt()
    {
        var body = new Body(1f);
        body.Put(0f, 200f);
        body.Fly(_ => new Keys { Forward = 1f }, 5f);
        float y = body.Y;
        body.Fly(_ => new Keys { Jump = true, Forward = 1f }, 0.45f);
        Assert.True(body.Vy >= 0f && y - body.Y < 0.7f, $"{body.Vy:0.0} m/s, {y - body.Y:0.00} blocks");
        Assert.True(body.MaxJolt < 0.25f, $"{body.MaxJolt}");
        body.Fly(_ => new Keys { Jump = true, Forward = 1f }, 1f);
        Assert.Equal(6f, body.Level.Y, 3); // the walk's again
    }

    [Fact]
    public void AWall_TakesTheGlide_AndTheBodySinksAlongIt()
    {
        var body = new Body(1f) { Ground = x => x < 30f ? 0f : 300f };
        body.Put(0f, 60f);
        body.Fly(_ => new Keys { Forward = 1f });
        Assert.InRange(body.X, 29f, 30f);
        Assert.InRange(body.Level.Y, 0f, 0.2f);
        Assert.Equal(RocketGlide.SinkSpeed, body.LandedAt, 2);
    }

    [Fact]
    public void AWingTheServerRefuses_StaysFoldedUntilTheGround()
    {
        var rule = new RocketGlide();
        var frame = new RocketGlide.Frame { Dt = 0.4f, Energy = 100f, Air = true, VerticalSpeed = -5f, Gravity = 20f, SafeFallSpeed = 14f, FeetY = 50f, TakeoffY = 60f };
        Assert.Equal(RocketGlide.Flight.Wing, rule.Step(frame, () => 50f));
        rule.Refuse();
        Assert.Equal(RocketGlide.Flight.Drop, rule.Step(frame, () => 50f));
        rule.Held(jumpHeld: false);
        Assert.Equal(RocketGlide.Flight.Wing, rule.Step(frame, () => 50f));
    }

    [Fact]
    public void TheRayUnderTheFeet_IsOnlyAskedWhenTheRestSaysYes()
    {
        int asked = 0;
        var rule = new RocketGlide();
        var frame = new RocketGlide.Frame { Dt = 0.4f, Jump = true, Energy = 100f, Air = true, VerticalSpeed = -5f, Gravity = 20f, SafeFallSpeed = 14f, FeetY = 50f, TakeoffY = 60f };
        float Ray()
        {
            asked++;
            return 50f;
        }

        rule.Step(frame, Ray);
        frame.Jump = false;
        frame.Crouch = true;
        rule.Step(frame, Ray);
        frame.Crouch = false;
        frame.Air = false;
        rule.Step(frame, Ray);
        Assert.Equal(0, asked);
        frame.Air = true;
        rule.Step(frame, Ray);
        rule.Step(frame, Ray); // open: nobody asks again
        Assert.Equal(1, asked);
    }

    [Theory]
    [InlineData(0.2f)]
    [InlineData(0.35f)]
    [InlineData(1f)]
    [InlineData(2.5f)]
    public void TheFallCap_IsUnderEveryWorldsSafeLanding(float g)
    {
        float safe = 14f * FallRules.SafeSpeedShare(g);
        Assert.True(RocketGlide.FallCap(safe) < safe);
        Assert.True(RocketGlide.FallCap(safe) <= 10f);
    }
}
