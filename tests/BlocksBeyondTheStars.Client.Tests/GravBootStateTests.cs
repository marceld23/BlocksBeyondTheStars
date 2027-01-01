// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4918: the grav boots' state, driven by a small body that moves the way <c>PlayerController.Move</c> does (the
/// order of its steps is held by <see cref="GravBootWiringTests"/>).</summary>
public sealed class GravBootStateTests
{
    private static readonly GravBootsProperties Boots = new(); // the defaults are the shipped numbers (GravBootsServerTests)

    /// <summary>A body over a floor: the vertical half of the movement step, in its order.</summary>
    private sealed class Body
    {
        public readonly GravBootState State = new();
        public readonly List<float> Reported = new();
        public readonly List<float> Bounces = new();
        public readonly List<float> Path = new();
        public float Y;
        public float V;
        public float Floor;
        public float G = 1f;
        public float Dt = 1f / 60f;
        public bool Worn = true;
        public bool BounceOn = true;
        public bool Jump;      // held
        public bool Descend;
        public bool Jetpack;   // thrust this frame
        public bool Wing;      // open this frame: sinks at 2.5
        public bool Panel;     // a menu is open: ApplyGravityOnly
        public bool Water;     // the body swims
        public float JumpBoost = 0.6f;
        public float Peak;
        public float Seconds;
        private bool _grounded = true;
        private bool _wasGrounded = true;

        public float PlainSpeed => GravBootRules.SpeedFor(GravBootRules.PlainJump(G), G);

        private float Gravity => GravBootRules.Gravity * G;

        public void Step()
        {
            float landing = V;
            bool grounded = _grounded;
            if (Panel)
            {
                if (grounded)
                {
                    State.Hold(Y);
                    V = -1f;
                }
                else
                {
                    V -= Gravity * Dt;
                    State.Air(Y, carried: true);
                }

                Move();
                return;
            }

            bool landed = grounded && !_wasGrounded && !Water;
            var land = State.Land(Y);
            if (grounded || Water)
            {
                State.Hold(Y);
            }

            if (Water)
            {
                V = Math.Max(V, -3f);
            }
            else if (grounded)
            {
                float jump = GravBootState.JumpSpeed(PlainSpeed, 1f, Worn ? JumpBoost : 0f, Worn ? Boots : null, G);
                float bounce = landed && Worn && BounceOn && !Descend ? GravBootState.BounceSpeed(land, Boots, -landing, G) : 0f;
                if (GravBootState.BounceWins(bounce, Jump, jump))
                {
                    V = bounce;
                    State.Bounce(Y, GravBootRules.HeightOf(bounce, G));
                    Bounces.Add(GravBootRules.HeightOf(bounce, G));
                }
                else if (Jump)
                {
                    V = jump;
                    State.Jump(Y);
                }
                else
                {
                    V = -1f;
                }
            }
            else
            {
                V -= Gravity * Dt;
                if (Worn)
                {
                    V = State.Cut(V, Jump, PlainSpeed, Dt);
                }

                if (Jetpack)
                {
                    V = Math.Min(6.5f, V + ((Gravity + 6f) * Dt));
                }
                else if (Wing)
                {
                    V = Math.Max(V, -2.5f);
                }

                State.Air(Y, carried: Jetpack || Wing, ownWay: !(Jetpack || Wing));
            }

            Move();
            if (landed && -landing > FallRules.SafeSpeed * FallRules.SafeSpeedShare(G) && !land.Flat)
            {
                Reported.Add(-landing);
            }

            _wasGrounded = grounded;
        }

        private void Move()
        {
            Y += V * Dt;
            _grounded = Y <= Floor;
            Y = Math.Max(Y, Floor);
            Peak = Math.Max(Peak, Y);
            Seconds += Dt;
            Path.Add(Y);
        }

        public Body For(float seconds)
        {
            for (float end = Seconds + seconds - (Dt / 2f); Seconds < end;)
            {
                Step();
            }

            return this;
        }

        public Body Until(Func<Body, bool> done)
        {
            for (int i = 0; i < 100_000 && !done(this); i++)
            {
                Step();
            }

            return this;
        }

        /// <summary>Walks off an edge this high.</summary>
        public Body Drop(float height)
        {
            Y = height;
            Peak = height;
            State.Hold(Y);
            V = -1f;
            _grounded = false;
            _wasGrounded = true;
            Step();
            return this;
        }
    }

    [Theory]
    [InlineData(0.2f, 9.8f, 7.2f, 4.4f)]
    [InlineData(0.35f, 8.0f, 4.8f, 3.0f)]
    [InlineData(0.55f, 5.9f, 3.6f, 2.1f)]
    [InlineData(0.85f, 3.8f, 2.7f, 1.3f)]
    [InlineData(1.0f, 3.2f, 2.5f, 1.1f)]
    [InlineData(1.3f, 2.8f, 2.5f, 0.9f)]
    [InlineData(1.6f, 2.5f, 2.5f, 0.8f)]
    public void HeldOrTapped_TheJumpIsAsHighAndAsLongAsPlanned(float g, float held, float tapped, float seconds)
    {
        var body = new Body { G = g, Jump = true }.For(0.1f);
        body.Until(b => b.V < 0f);
        Assert.Equal(held, body.Peak, 0.2f); // a frame's step adds a little to the pure height
        body.Jump = false;
        body.Until(b => b.Y <= 0f);
        Assert.Equal(seconds, body.Seconds, 0.12f);

        var tap = new Body { G = g, Jump = true }.For(0.1f);
        tap.Jump = false;
        tap.Until(b => b.Y <= 0f);
        Assert.Equal(tapped, tap.Peak, 0.15f);
        Assert.True(tap.Peak > GravBootRules.PlainJump(g) * 1.15f, "a tap is clearly higher than without the boots");
    }

    [Fact]
    public void TheShortestTap_JumpsLikeATapOfATenthOfASecond()
    {
        var one = new Body { Jump = true };
        one.Step(); // one frame, or a press remembered from before the landing
        one.Jump = false;
        one.Until(b => b.Y <= 0f);
        var tenth = new Body { Jump = true }.For(0.1f);
        tenth.Jump = false;
        tenth.Until(b => b.Y <= 0f);
        Assert.Equal(tenth.Peak, one.Peak, 0.01f);
    }

    public static TheoryData<float, float> FramesAndPulls()
    {
        var data = new TheoryData<float, float>();
        foreach (float fps in new[] { 6f, 15f, 30f, 60f, 144f })
        {
            foreach (float g in new[] { 0.2f, 0.35f, 1f, 1.6f, 2.5f })
            {
                data.Add(fps, g);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(FramesAndPulls))]
    public void AnOwnJumpOnFlatGround_NeverBounces_AndIsNeverReported(float fps, float g)
    {
        foreach (bool worn in new[] { true, false })
        {
            var body = new Body { G = g, Dt = 1f / fps, Worn = worn, Jump = true };
            body.Step();
            body.Step();
            body.Dt = 0.3f; // one long frame in the middle of it
            body.Step();
            body.Dt = 1f / fps;
            body.For(4f); // hops on with the key held …
            body.Jump = false;
            body.For(6f); // … and comes to rest
            Assert.Empty(body.Bounces);
            Assert.Empty(body.Reported);
            Assert.Equal(0f, body.Y);
        }
    }

    [Fact]
    public void SpringBoots_CostNothingOnFlatGround_ThoughTheyLandedTooFastOnAnAsteroid()
    {
        // 0.35 g: a spring jump lands at 8.85 blocks/s and 8.28 are harmless, about 1 health for every jump.
        float landing = GravBootState.JumpSpeed(GravBootRules.SpeedFor(GravBootRules.PlainJump(0.35f), 0.35f), 1f, 0.6f, null, 0.35f);
        Assert.True(landing > FallRules.SafeSpeed * FallRules.SafeSpeedShare(0.35f));
        var state = new GravBootState();
        state.Hold(10f);
        state.Jump(10f);
        state.Air(15f, carried: false);
        Assert.True(state.Land(10f).Flat);
        Assert.True(state.Land(9.1f).Flat);
        Assert.False(state.Land(8.5f).Flat); // over an edge it is a fall again
    }

    [Theory]
    [InlineData(0.2f, 17f, 3)]
    [InlineData(0.35f, 20f, 3)]
    [InlineData(1f, 20f, 3)]
    [InlineData(1.6f, 20f, 2)]
    [InlineData(1f, 4f, 1)]
    public void AFall_Bounces_EveryBounceIsLower_AndTheBootsComeToRest(float g, float height, int bounces)
    {
        foreach (float fps in new[] { 30f, 60f, 144f })
        {
            var body = new Body { G = g, Dt = 1f / fps }.Drop(height).For(25f);
            Assert.Equal(bounces, body.Bounces.Count);
            for (int i = 1; i < body.Bounces.Count; i++)
            {
                Assert.True(body.Bounces[i] < body.Bounces[i - 1]);
            }

            Assert.Equal(0f, body.Y);
            Assert.True(body.Reported.Count <= 1, "only the fall itself may hurt, no bounce on the spot");
        }
    }

    [Fact]
    public void AtSixFramesASecond_AFallStillBounces_AndEnds()
    {
        var body = new Body { Dt = 1f / 6f }.Drop(20f).For(30f);
        Assert.InRange(body.Bounces.Count, 1, 4);
        Assert.True(body.Bounces[0] is > 4f and < 9f);
        Assert.Equal(0f, body.Y);
    }

    [Fact]
    public void LessThanFourBlocks_IsAStepDown()
    {
        Assert.Empty(new Body().Drop(3.5f).For(3f).Bounces);
        Assert.Single(new Body().Drop(4f).For(3f).Bounces);
    }

    [Fact]
    public void BouncingOverAnEdge_IsReported()
    {
        var body = new Body().Drop(12f).Until(b => b.Bounces.Count == 1);
        body.Reported.Clear();
        body.Floor = -30f; // the bounce carried it past a cliff
        body.For(3f);
        Assert.NotEmpty(body.Reported);
        Assert.True(body.Reported[0] > 30f);
    }

    [Fact]
    public void JumpingOffACliff_IsReported_AndBounces()
    {
        var body = new Body { Jump = true };
        body.Step();
        body.Jump = false;
        body.Floor = -20f;
        body.For(8f);
        Assert.Single(body.Reported);
        Assert.NotEmpty(body.Bounces);
    }

    [Fact]
    public void JumpHeldAtTheLanding_TakesTheLargerOfTheTwo()
    {
        var deep = new Body { Jump = true }.Drop(30f).Until(b => b.Bounces.Count == 1);
        Assert.Equal(9f, deep.Bounces[0], 0.1f); // the bounce beats the jump's 3.2

        var low = new Body { Jump = true }.Drop(5f);
        low.Until(b => b.V > 0f);
        Assert.Empty(low.Bounces); // a bounce of 2 blocks loses against the full jump
        low.Peak = 0f;
        low.Until(b => b.V < 0f);
        Assert.Equal(3.2f, low.Peak, 0.2f);
    }

    [Fact]
    public void DescendHeld_OrTheSettingOff_LandsAndStands()
    {
        Assert.Empty(new Body { Descend = true }.Drop(20f).For(4f).Bounces);
        Assert.Empty(new Body { BounceOn = false }.Drop(20f).For(4f).Bounces);
        var midChain = new Body().Drop(20f).Until(b => b.Bounces.Count == 1);
        midChain.Descend = true;
        midChain.For(5f);
        Assert.Single(midChain.Bounces);
    }

    [Fact]
    public void BehindAPanel_TheLandingIsNoBounce_AndClosingItStartsNone()
    {
        var body = new Body().Drop(20f);
        body.Panel = true;
        body.For(3f);
        body.Panel = false;
        body.For(3f);
        Assert.Empty(body.Bounces);

        // Opened and closed again on the way down: an ordinary landing.
        var closed = new Body().Drop(20f);
        closed.Panel = true;
        closed.For(0.5f);
        closed.Panel = false;
        closed.For(5f);
        Assert.NotEmpty(closed.Bounces);
    }

    [Fact]
    public void Water_TakesTheFall()
    {
        var body = new Body { }.Drop(20f).For(0.8f);
        body.Water = true;
        body.For(3f);
        body.Water = false;
        body.For(3f);
        Assert.Empty(body.Bounces);
        Assert.Empty(body.Reported);
    }

    [Fact]
    public void AnOpenWing_LandsSoftly_AndNeverBounces()
    {
        var body = new Body { Wing = true }.Drop(20f).For(15f);
        Assert.Empty(body.Bounces);
        Assert.Empty(body.Reported);
    }

    [Fact]
    public void AfterTheJetpack_AFreeFallIsReported_AlsoFromAnOwnJump()
    {
        foreach (bool worn in new[] { true, false })
        {
            var body = new Body { Worn = worn, Jump = true };
            body.Step();
            body.Jetpack = true;
            body.For(4f); // up to about 20 blocks
            body.Jetpack = false;
            body.Jump = false;
            body.For(10f);
            Assert.Single(body.Reported);
            Assert.Equal(worn, body.Bounces.Count > 0);
        }

        var hovering = new Body { Jump = true };
        hovering.Step();
        hovering.Jetpack = true;
        hovering.For(1f);
        var state = hovering.State;
        Assert.True(state.Land(0f).Tame); // thrust up to the landing: none
    }

    [Fact]
    public void AGiantsPush_MakesTheJumpAnOrdinaryFall()
    {
        var state = new GravBootState();
        state.Hold(0f);
        state.Jump(0f);
        state.Knocked();
        state.Air(9f, carried: false);
        var landing = state.Land(0f);
        Assert.Equal(9f, landing.Depth);
        Assert.False(landing.Flat);
        Assert.True(GravBootState.BounceSpeed(landing, Boots, GravBootRules.SpeedFor(9f, 1f), 1f) > 0f);
    }

    [Fact]
    public void AfterATeleport_NoHeightFromBeforeCounts()
    {
        var state = new GravBootState();
        state.Hold(100f);
        state.Air(100f, carried: false);
        state.Reset();
        Assert.True(state.Land(0f).Flat);
        Assert.Equal(0f, GravBootState.BounceSpeed(state.Land(0f), Boots, 30f, 1f));
        state.Air(50f, carried: false); // let go at this height: the fall counts from here
        Assert.Equal(50f, state.Land(0f).Depth);
    }

    [Theory]
    [InlineData(0f)]   // no boots at all
    [InlineData(0.6f)] // spring boots
    public void WithoutTheBoots_TheMovementIsBitForBitTheOneOfBefore(float jumpBoost)
    {
        int reports = 0;
        foreach (float g in new[] { 0.2f, 0.35f, 1f, 1.6f, 2.5f })
        {
            foreach (float fps in new[] { 20f, 60f, 144f })
            {
                float plain = GravBootRules.SpeedFor(GravBootRules.PlainJump(g), g);
                var random = new Random(4918);
                var today = new Today(plain * (float)Math.Sqrt(1f + jumpBoost), 20f * g, fps);
                var now = new GravBootState();
                float y = 0f, v = 0f;
                bool grounded = true, wasGrounded = true, held = false;
                float floor = 0f, from = 0f; // where the way down counts from: the jump's take-off, or the highest point
                bool jumped = false;
                for (int i = 0; i < 4000; i++)
                {
                    if (random.Next(40) == 0)
                    {
                        held = !held;
                    }

                    if (random.Next(300) == 0)
                    {
                        floor = random.Next(-30, 1); // over an edge, or a ledge
                    }

                    // The new path, as Move drives it for a player whose boots are null.
                    float prevVy = v;
                    bool landed = grounded && !wasGrounded;
                    var land = now.Land(y);
                    float depth = from - y;
                    if (grounded)
                    {
                        (from, jumped) = (y, held);
                        now.Hold(y);
                        v = held ? GravBootState.JumpSpeed(plain, 1f, jumpBoost, null, g) : -1f;
                        if (held)
                        {
                            now.Jump(y);
                        }
                    }
                    else
                    {
                        v -= 20f * g / fps;
                        now.Air(y, carried: false);
                        from = jumped ? from : Math.Max(from, y);
                    }

                    wasGrounded = grounded;
                    y += v / fps;
                    grounded = y <= floor;
                    y = Math.Max(y, floor);

                    today.Step(held, floor);
                    Assert.Equal(today.Y, y);
                    Assert.Equal(today.V, v);

                    // The report: the one of before, but for a landing on flat ground.
                    if (landed && -prevVy > FallRules.SafeSpeed * FallRules.SafeSpeedShare(g))
                    {
                        Assert.Equal(depth <= 1f, land.Flat);
                        reports += land.Flat ? 0 : 1;
                    }
                }
            }
        }

        Assert.True(reports > 20, "the walk falls deep now and then");
    }

    /// <summary>The vertical movement before #4918, written out: the jump impulse, gravity, and nothing else.</summary>
    private sealed class Today(float jump, float gravity, float fps)
    {
        public float Y;
        public float V;
        private bool _grounded = true;

        public void Step(bool held, float floor)
        {
            if (_grounded)
            {
                V = held ? jump : -1f;
            }
            else
            {
                V -= gravity / fps;
            }

            Y += V / fps;
            _grounded = Y <= floor;
            Y = Math.Max(Y, floor);
        }
    }
}
