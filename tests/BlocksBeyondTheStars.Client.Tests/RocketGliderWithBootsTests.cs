// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using Vector2 = System.Numerics.Vector2;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Grav boots (#4918) and the rocket hang glider (#4919) worn together: both rules on one body, in the order of
/// <c>PlayerController.Move</c> (held by <see cref="RocketGliderFlightWiringTests"/> and <see cref="GravBootWiringTests"/>).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class RocketGliderWithBootsTests
{
    private const float Dt = 1f / 60f;

    private static readonly GravBootsProperties Boots = new();

    private sealed class Body
    {
        private readonly GravBootState _boots = new();
        private readonly RocketGlide _rule = new();
        private bool _grounded = true, _wasGrounded = true;
        private float _takeoff;

        public float G { get; init; } = 1f;
        public bool Air { get; init; } = true;
        public Func<Body, (bool Jump, bool Crouch)> Keys { get; set; } = _ => default;
        public float Y { get; private set; }
        public float V { get; private set; }
        public float Time { get; private set; }
        public float Peak { get; private set; }
        public float Fastest { get; private set; } // upward
        public float LandedAt { get; private set; }
        public int Landings { get; private set; }
        public int Hurts { get; private set; }
        public List<float> Bounces { get; } = new();
        public List<RocketGlide.Flight> Flown { get; } = new();

        private float Plain => GravBootRules.SpeedFor(GravBootRules.PlainJump(G), G);

        private float Safe => FallRules.SafeSpeed * FallRules.SafeSpeedShare(G);

        public Body Drop(float height)
        {
            (Y, Peak, V, _takeoff, _grounded) = (height, height, 0f, height, false);
            _boots.Hold(height);
            return this;
        }

        public Body For(float seconds)
        {
            for (int i = 0; i < seconds * 60f; i++)
            {
                Step();
            }

            return this;
        }

        public Body UntilLanded()
        {
            for (int i = 0, from = Landings; i < 60 * 200 && Landings == from; i++)
            {
                Step();
            }

            return this;
        }

        private void Step()
        {
            var (jump, crouch) = Keys(this);
            float before = V;
            bool landed = _grounded && !_wasGrounded;
            var land = _boots.Land(Y);
            _wasGrounded = _grounded;
            if (_grounded)
            {
                _boots.Hold(Y);
                _rule.Held(jump);
                _takeoff = Y;
                Landed(landed, land, -before, jump, crouch);
            }
            else
            {
                V = _boots.Cut(V - (GravBootRules.Gravity * G * Dt), jump, Plain, Dt);
                var flight = _rule.Step(new RocketGlide.Frame
                {
                    Dt = Dt,
                    Jump = jump,
                    Crouch = crouch,
                    Thrown = V > 6.5f,
                    Energy = 100f,
                    Air = Air,
                    VerticalSpeed = V,
                    Gravity = GravBootRules.Gravity * G,
                    RocketAccel = (GravBootRules.Gravity * G) + 6f,
                    MaxRise = 6.5f,
                    SafeFallSpeed = Safe,
                    FeetY = Y,
                    TakeoffY = _takeoff,
                    Facing = Vector2.UnitY,
                }, () => Y);
                V = _rule.VerticalSpeed;
                if (Flown.Count == 0 || Flown[^1] != flight)
                {
                    Flown.Add(flight);
                }

                _boots.Air(Y, carried: _rule.Carries, ownWay: !_rule.Carries);
            }

            Time += Dt;
            Fastest = Math.Max(Fastest, V);
            Y = Math.Max(0f, Y + (V * Dt));
            Peak = Math.Max(Peak, Y);
            _grounded = Y <= 0f;
        }

        private void Landed(bool landed, GravBootState.Landing land, float speed, bool jump, bool crouch)
        {
            float leap = GravBootState.JumpSpeed(Plain, 1f, 0.6f, Boots, G);
            float bounce = landed && !crouch ? GravBootState.BounceSpeed(land, Boots, speed, G) : 0f;
            if (landed)
            {
                Landings++;
                LandedAt = speed;
                Hurts += speed > Safe && !land.Flat ? 1 : 0;
            }

            if (GravBootState.BounceWins(bounce, jump, leap))
            {
                V = bounce;
                _boots.Bounce(Y, GravBootRules.HeightOf(bounce, G));
                Bounces.Add(GravBootRules.HeightOf(bounce, G));
            }
            else if (jump)
            {
                V = leap;
                _boots.Jump(Y);
            }
            else
            {
                V = -1f;
            }
        }
    }

    [Theory]
    [InlineData(0.35f, 4.8f)]
    [InlineData(1f, 2.5f)]
    [InlineData(1.6f, 2.5f)]
    public void OnFlatGround_TheBootsJump_AndTheGliderStaysFolded(float g, float height)
    {
        var body = new Body { G = g, Keys = b => (b.Time < 0.1f, false) }.UntilLanded();
        Assert.Equal(height, body.Peak, 0.3f); // the tap's height of GravBootStateTests
        Assert.Equal(new[] { RocketGlide.Flight.None }, body.Flown);
        Assert.Empty(body.Bounces);
        Assert.Equal(0, body.Hurts);
    }

    [Fact]
    public void AFullJumpIsNotCutByTheRocket_ThenItBurns_AndLetGoTheWingOpens()
    {
        // 0.35 g: the boots throw the body up at 10.6, the rocket gives 6.5 at most.
        var body = new Body { G = 0.35f, Keys = b => (b.Time < 3f, false) }.UntilLanded();
        Assert.True(body.Fastest > 10f, $"{body.Fastest}");
        Assert.Equal(new[] { RocketGlide.Flight.None, RocketGlide.Flight.Rocket, RocketGlide.Flight.Drop, RocketGlide.Flight.Wing }, body.Flown);
        Assert.True(body.Peak > 20f);
        Assert.Equal(RocketGlide.SinkSpeed, body.LandedAt, 2);
        Assert.Empty(body.Bounces);
    }

    [Fact]
    public void ASecondPressInTheAir_FiresTheRocket_AndThenTheWingOpens()
    {
        var body = new Body { Keys = b => (b.Time < 0.1f || b.Time is > 0.5f and < 2f, false) }.UntilLanded();
        Assert.Equal(new[] { RocketGlide.Flight.None, RocketGlide.Flight.Rocket, RocketGlide.Flight.Drop, RocketGlide.Flight.Wing }, body.Flown);
        Assert.Equal(RocketGlide.SinkSpeed, body.LandedAt, 2);
        body.For(2f);
        Assert.Equal((1, 0), (body.Landings, body.Hurts));
        Assert.Empty(body.Bounces);
    }

    [Theory]
    [InlineData(0.55f)]
    [InlineData(1f)]
    [InlineData(1.6f)]
    public void ADeepFall_IsTheWings_AndEndsStanding(float g)
    {
        var body = new Body { G = g }.Drop(30f).UntilLanded();
        Assert.Contains(RocketGlide.Flight.Wing, body.Flown);
        Assert.Equal(RocketGlide.SinkSpeed, body.LandedAt, 2);
        Assert.Empty(body.For(1f).Bounces);
    }

    [Theory]
    [InlineData(3f)]
    [InlineData(4.5f)]
    public void TheWingFoldedHighUp_AndCrouchLetGoTooLate_LandsUnhurtWithoutABounce(float letGo)
    {
        // Crouch is free at the landing, so it is the flight that keeps the boots from bouncing, not the key.
        bool down = false;
        var body = new Body
        {
            Keys = b =>
            {
                down |= b.Y < 25f;
                return (false, down && b.Y > letGo);
            },
        }.Drop(40f).UntilLanded();
        Assert.Equal(new[] { RocketGlide.Flight.Wing, RocketGlide.Flight.Drop }, body.Flown.ToArray()[^2..]);
        Assert.InRange(body.LandedAt, 9f, RocketGlide.MaxFall);
        body.For(1f);
        Assert.Empty(body.Bounces);
        Assert.Equal(0, body.Hurts);
    }

    [Fact]
    public void AShortFall_TooLowForTheWing_StillBounces()
    {
        var body = new Body().Drop(5f).UntilLanded();
        Assert.DoesNotContain(RocketGlide.Flight.Wing, body.Flown);
        Assert.InRange(body.LandedAt, 9f, RocketGlide.MaxFall); // the cap holds here too
        body.For(0.1f);
        Assert.InRange(Assert.Single(body.Bounces), GravBootRules.LeastBounce, 5f);
        Assert.Equal(0, body.Hurts);
    }

    [Fact]
    public void WithoutAir_AFreeFallAfterTheRocket_IsTheBootsAgain()
    {
        var body = new Body { G = 0.35f, Air = false, Keys = b => (b.Time < 2f, false) }.UntilLanded();
        Assert.DoesNotContain(RocketGlide.Flight.Wing, body.Flown);
        Assert.DoesNotContain(RocketGlide.Flight.Drop, body.Flown);
        Assert.NotEmpty(body.For(0.1f).Bounces);
    }
}
