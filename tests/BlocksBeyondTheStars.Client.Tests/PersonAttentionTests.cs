// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client.People;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4780: people look at the player for a moment and then away again, instead of staring.</summary>
public sealed class PersonAttentionTests
{
    /// <summary>Frame lengths from a fast screen to one that hangs.</summary>
    public static IEnumerable<object[]> Frames => new[] { 0.005f, 0.016f, 0.033f, 0.1f, 0.25f }.Select(f => new object[] { f });

    private static PersonGazeInput Near(float yaw = 20f) => new()
    {
        Player = new PersonSight(yaw, 2f, 3f),
        Awake = true,
        Granted = true,
    };

    /// <summary>The looks at the player over <paramref name="seconds"/>: when they began and how long they were.</summary>
    private static List<(float At, float Long)> Looks(PersonAttention p, PersonGazeInput input, float dt, float seconds)
    {
        var looks = new List<(float, float)>();
        float began = -1f, t = 0f;
        for (; t < seconds; t += dt)
        {
            p.Step(dt, input);
            if (p.AtPlayer && began < 0f)
            {
                began = t;
            }
            else if (!p.AtPlayer && began >= 0f)
            {
                looks.Add((began, t - began));
                began = -1f;
            }
        }

        if (began >= 0f)
        {
            looks.Add((began, t - began));
        }

        return looks;
    }

    [Theory]
    [MemberData(nameof(Frames))]
    public void A_look_at_a_player_who_passes_by_always_ends_and_a_break_follows(float dt)
    {
        for (int seed = 0; seed < 60; seed++)
        {
            var looks = Looks(new PersonAttention(seed), Near(), dt, 60f);
            Assert.InRange(looks.Count, 4, 11);
            Assert.True(looks[0].At <= 1.6f + dt, $"seed {seed}: the first look came after {looks[0].At} s");
            for (int i = 0; i < looks.Count - 1; i++)
            {
                Assert.InRange(looks[i].Long, 1.5f - (2f * dt), 3.5f + (2f * dt) + 0.001f);
                Assert.InRange(looks[i + 1].At - looks[i].At - looks[i].Long, 4f - (2f * dt) - 0.01f, 10f + (2f * dt) + 0.01f);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Frames))]
    public void The_eyes_go_first_and_the_head_follows(float dt)
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var p = new PersonAttention(seed);
            var input = new PersonGazeInput { Awake = true, Walking = true }; // looks ahead
            for (float t = 0f; t < 1f; t += dt)
            {
                p.Step(dt, input);
            }

            input = Near(40f) with { Walking = false, Talks = true };
            p.Step(0.005f, input);
            Assert.True(p.EyeX > 0.9f, "the eyes are there at once");
            Assert.True(Math.Abs(p.HeadYaw) < 1f, "the head is not");
            for (float t = 0f; t < 0.06f; t += 0.005f)
            {
                p.Step(0.005f, input);
            }

            Assert.True(p.LookYaw < 1f, "the head waits for a moment");
            for (float t = 0f; t < 1f; t += 0.005f)
            {
                p.Step(0.005f, input);
            }

            Assert.InRange(p.HeadYaw, 38f, 42f);
            Assert.InRange(p.EyeX, -0.1f, 0.1f);
        }
    }

    [Theory]
    [MemberData(nameof(Frames))]
    public void No_limit_is_ever_passed_whatever_comes(float dt)
    {
        var rng = new Random(7);
        for (int seed = 0; seed < 60; seed++)
        {
            var p = new PersonAttention(seed) { Neck = seed % 2 == 0 ? 60f : 30f, BodyTurn = seed % 3 == 0 ? HeadLimits.ArmouredBodyTurn : HeadLimits.BodyTurn };
            bool machine = seed % 5 == 0;
            var input = default(PersonGazeInput);
            float told = 0f;
            for (int i = 0; i < 1500; i++)
            {
                if (i % 25 == 0)
                {
                    PersonSight Any() => rng.NextDouble() < 0.4 ? new PersonSight((float)(rng.NextDouble() * 360) - 180f, (float)(rng.NextDouble() * 160) - 80f, 2f) : default;
                    input = new PersonGazeInput
                    {
                        Work = rng.NextDouble() < 0.2 ? Any() : default,
                        Loud = rng.NextDouble() < 0.2 ? Any() : default,
                        Partner = Any(),
                        Player = Any(),
                        Speaking = rng.NextDouble() < 0.5,
                        Talks = rng.NextDouble() < 0.3,
                        Greets = rng.NextDouble() < 0.3,
                        Granted = rng.NextDouble() < 0.7,
                        MayGlance = true,
                        Awake = rng.NextDouble() < 0.9,
                        Walking = rng.NextDouble() < 0.3,
                        Machine = machine,
                    };
                }

                p.Step(dt, input);
                Assert.InRange(Math.Abs(p.LookYaw), 0f, Math.Min(PersonAttention.MaxYaw, p.Neck + p.BodyTurn) + 0.001f);
                Assert.InRange(Math.Abs(p.HeadYaw), 0f, PersonAttention.MaxYaw + 0.001f);
                Assert.InRange(Math.Abs(p.LookPitch), 0f, PersonAttention.MaxPitch + 0.001f);
                Assert.InRange(Math.Abs(p.UpperTurn), 0f, p.BodyTurn + 0.001f);
                Assert.InRange(p.EyeX, -1f, 1f);
                Assert.InRange(p.EyeY, -1f, 1f);
                float speed = machine ? PersonAttention.MachineSpeed : PersonAttention.HeadSpeed;
                Assert.True(Math.Abs(p.LookYaw - told) <= (speed * dt) + 0.01f, $"{Math.Abs(p.LookYaw - told)} degrees in {dt} s");
                Assert.True(!p.AtPlayer || input.Granted, "nobody looks without a place");
                told = p.LookYaw;
            }
        }
    }

    private static float Gaze(PersonAttention p) => p.HeadYaw + (p.EyeX * PersonAttention.MaxEyeYaw);

    [Theory]
    [InlineData(60f, false)]
    [InlineData(30f, false)]
    [InlineData(45f, true)]
    public void A_look_around_goes_past_the_player(float neck, bool machine)
    {
        for (int seed = 0; seed < 40; seed++)
        {
            for (float yaw = -90f; yaw <= 90f; yaw += 7.5f)
            {
                var p = new PersonAttention(seed) { Neck = neck };
                var input = Near(yaw) with { Granted = false, Machine = machine };
                float still = 0f, last = float.NaN, left = 0f, right = 0f;
                for (float t = 0f; t < 40f; t += 0.05f)
                {
                    p.Step(0.05f, input);
                    Assert.Equal(PersonTarget.Around, p.Target);
                    still = Math.Abs(Gaze(p) - last) < 0.1f ? still + 0.05f : 0f;
                    last = Gaze(p);
                    Assert.True(still < 0.2f || Math.Abs(Gaze(p) - yaw) > PersonAttention.KeepOff - 1f, $"seed {seed}: it rests {Gaze(p) - yaw} degrees beside the player at {yaw}");
                    Assert.True(Math.Abs(p.LookYaw) <= Math.Min(neck, 40f) + 0.01f, "it turns no further than for a slow look around");
                    (left, right) = (Math.Min(left, p.LookYaw), Math.Max(right, p.LookYaw));
                }

                Assert.True(right - left > 5f, "the head goes on moving");
            }
        }
    }

    [Fact]
    public void Who_walks_into_a_look_around_is_let_go_after_a_moment()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var p = new PersonAttention(seed);
            for (int i = 0; i < 40; i++)
            {
                p.Step(0.05f, new PersonGazeInput { Awake = true });
            }

            float there = p.LookYaw, at = 0f;
            for (float t = 0f; t < 3f; t += 0.05f)
            {
                p.Step(0.05f, Near(there) with { Granted = false });
                at += Math.Abs(Gaze(p) - there) < 5f ? 0.05f : 0f;
            }

            Assert.InRange(at, 0.3f, 1.5f);
        }
    }

    [Theory]
    [InlineData(60f, 20f)]
    [InlineData(45f, 20f)]
    [InlineData(30f, 8f)]
    public void Somebody_on_a_chair_looks_over_the_shoulder_at_the_player_it_talks_to(float neck, float body)
    {
        foreach (float yaw in new[] { 60f, 85f, 95f, 120f, 150f, -95f, -150f })
        {
            var p = new PersonAttention(4) { Neck = neck, BodyTurn = body };
            for (int i = 0; i < 60; i++)
            {
                p.Step(0.02f, Near(yaw) with { Greets = true });
            }

            Assert.Equal(PersonTarget.Talk, p.Target);
            Assert.Equal(Math.Sign(yaw) * Math.Min(Math.Abs(yaw), Math.Min(PersonAttention.MaxYaw, neck + body)), p.LookYaw, 2);
            Assert.True(yaw * p.EyeX > 0f || Math.Abs(yaw) < 61f, "the eyes go on to the corner");
        }

        // Right behind it the head would go from one shoulder to the other.
        Assert.Equal(PersonTarget.Around, PersonGazeTargets.Pick(Near(178f) with { Talks = true }, PersonTarget.Talk));
        Assert.Equal(PersonTarget.Around, PersonGazeTargets.Pick(Near(120f), PersonTarget.Player)); // one who only passes by
    }

    /// <summary>Two seats side by side, each on the other's right or left: both look at the other as long as the chat lasts.</summary>
    [Theory]
    [InlineData(1f, 1f)]
    [InlineData(0.6f, 1f)]
    [InlineData(1f, 0.6f)]
    [InlineData(0.6f, 0.7f)]
    public void Two_on_a_bench_look_at_each_other(float size, float otherSize)
    {
        for (int turn = 0; turn < 4; turn++)
        {
            double facing = turn * Math.PI / 2;
            for (float apart = -1.5f; apart <= 1.5f; apart += 0.5f)
            {
                if (Math.Abs(apart) < 0.6f)
                {
                    continue;
                }

                var (ax, az) = Seat(0f, size);
                var (bx, bz) = Seat(apart, otherSize);
                var sight = PersonSight.Toward((float)(facing * 180 / Math.PI), bx - ax, 0f, bz - az);
                var p = new PersonAttention(turn);
                for (int i = 0; i < 50; i++)
                {
                    p.Step(0.02f, new PersonGazeInput { Awake = true, Partner = sight });
                    Assert.Equal(PersonTarget.Partner, p.Target);
                }

                Assert.True(Math.Sign(p.LookYaw) == Math.Sign(sight.Yaw) && Math.Abs(p.LookYaw) > 65f, $"it looks {p.LookYaw} degrees round, the other sits at {sight.Yaw}");
            }

            (float X, float Z) Seat(float side, float scale)
            {
                double ahead = ChildFigure.SeatedForward(scale);
                return ((float)((side * Math.Cos(facing)) + (ahead * Math.Sin(facing))), (float)((-side * Math.Sin(facing)) + (ahead * Math.Cos(facing))));
            }
        }
    }

    [Fact]
    public void The_upper_body_helps_only_with_a_far_look()
    {
        var p = new PersonAttention(3);
        for (int i = 0; i < 60; i++)
        {
            p.Step(0.02f, Near(30f) with { Talks = true });
        }

        Assert.Equal(0f, p.UpperTurn);
        for (int i = 0; i < 60; i++)
        {
            p.Step(0.02f, Near(80f) with { Talks = true });
        }

        Assert.Equal(PersonAttention.MaxTurn, p.UpperTurn);
        Assert.Equal(PersonAttention.MaxYaw, p.LookYaw);
        Assert.True(p.EyeX > 0.5f, "the eyes do the rest");
    }

    [Fact]
    public void The_same_person_looks_at_the_same_moments_and_another_one_at_others()
    {
        var one = Looks(new PersonAttention(11), Near(), 0.02f, 60f);
        Assert.Equal(one, Looks(new PersonAttention(11), Near(), 0.02f, 60f));
        Assert.NotEqual(one, Looks(new PersonAttention(12), Near(), 0.02f, 60f));
    }

    [Fact]
    public void In_a_talk_the_look_stays_with_short_glances_aside()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var p = new PersonAttention(seed);
            float at = 0f, off = 0f, longest = 0f, now = 0f;
            for (float t = 0f; t < 60f; t += 0.01f)
            {
                p.Step(0.01f, Near(0f) with { Talks = true });
                Assert.Equal(PersonTarget.Talk, p.Target);
                bool aside = Math.Abs((p.EyeX * PersonAttention.MaxEyeYaw) + p.HeadYaw) > 8f;
                now = aside ? now + 0.01f : 0f;
                longest = Math.Max(longest, now);
                (at, off) = aside ? (at, off + 0.01f) : (at + 0.01f, off);
            }

            Assert.InRange(at / (at + off), 0.78f, 0.95f);
            Assert.InRange(longest, 0.4f, 1.1f);
        }
    }

    [Fact]
    public void Who_listens_looks_at_the_other_more_than_who_speaks()
    {
        float speaker = 0f, listener = 0f;
        for (int seed = 0; seed < 60; seed++)
        {
            speaker += AtPartner(seed, speaks: true) / 60f;
            listener += AtPartner(seed, speaks: false) / 60f;
        }

        Assert.InRange(speaker, 0.52f, 0.72f);
        Assert.InRange(listener, 0.78f, 0.92f);

        static float AtPartner(int seed, bool speaks)
        {
            var p = new PersonAttention(seed);
            var input = new PersonGazeInput { Partner = new PersonSight(0f, 0f, 1.5f), Speaking = speaks, Awake = true };
            int at = 0;
            for (int i = 0; i < 3000; i++)
            {
                p.Step(0.02f, input);
                at += Math.Abs((p.EyeX * PersonAttention.MaxEyeYaw) + p.HeadYaw) < 8f ? 1 : 0;
            }

            return at / 3000f;
        }
    }

    [Fact]
    public void One_of_two_who_chat_spares_the_player_one_short_look()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var input = Near(50f) with { Partner = new PersonSight(-20f, 0f, 1.5f), MayGlance = true };
            var looks = Looks(new PersonAttention(seed), input, 0.02f, 40f);
            Assert.InRange(Assert.Single(looks).Long, PersonAttention.GlanceSeconds - 0.05f, PersonAttention.GlanceSeconds + 0.05f);
            Assert.Empty(Looks(new PersonAttention(seed), input with { MayGlance = false }, 0.02f, 40f));
        }
    }

    [Fact]
    public void A_machine_turns_evenly_and_never_glances_aside()
    {
        for (int seed = 0; seed < 30; seed++)
        {
            var p = new PersonAttention(seed);
            for (int i = 0; i < 3000; i++)
            {
                p.Step(0.02f, Near(15f) with { Talks = i > 1500, Machine = true });
                Assert.Equal(0f, p.EyeX);
                if (i > 1600)
                {
                    Assert.Equal(15f, p.LookYaw);
                }
            }
        }
    }

    [Fact]
    public void What_counts_more_gets_the_look()
    {
        var all = new PersonGazeInput
        {
            Awake = true,
            Work = new PersonSight(1f, 0f, 1f),
            Loud = new PersonSight(2f, 0f, 1f),
            Partner = new PersonSight(3f, 0f, 1f),
            Player = new PersonSight(4f, 0f, 1f),
            Talks = true,
        };
        Assert.Equal(PersonTarget.Work, PersonGazeTargets.Pick(all, default));
        Assert.Equal(PersonTarget.Loud, PersonGazeTargets.Pick(all with { Work = default }, default));
        all = all with { Work = default, Loud = default };
        Assert.Equal(PersonTarget.Partner, PersonGazeTargets.Pick(all, default));
        all = all with { Partner = default };
        Assert.Equal(PersonTarget.Talk, PersonGazeTargets.Pick(all, default));
        Assert.Equal(PersonTarget.Player, PersonGazeTargets.Pick(all with { Talks = false }, default));
        Assert.Equal(PersonTarget.Around, PersonGazeTargets.Pick(all with { Player = default }, default));
        Assert.Equal(PersonTarget.None, PersonGazeTargets.Pick(all with { Awake = false }, default));

        // The edge behind the shoulder does not make the head go back and forth.
        var edge = Near(95f);
        Assert.Equal(PersonTarget.Around, PersonGazeTargets.Pick(edge, PersonTarget.Around));
        Assert.Equal(PersonTarget.Player, PersonGazeTargets.Pick(edge, PersonTarget.Player));
        Assert.Equal(PersonTarget.Around, PersonGazeTargets.Pick(Near(80f) with { Walking = true }, PersonTarget.Player));
    }

    [Fact]
    public void Three_people_look_and_a_nearer_one_does_not_take_the_place_of_a_look_that_has_begun()
    {
        var places = new PersonGazeBudget();
        for (int frame = 0; frame < 5; frame++)
        {
            for (int person = 1; person <= 3; person++)
            {
                places.Ask(frame, person, 5f, false, false);
            }
        }

        for (int frame = 5; frame < 9; frame++)
        {
            Assert.False(places.Ask(frame, 9, 0.5f, false, false));
            Assert.All(Enumerable.Range(1, 3), p => Assert.True(places.Ask(frame, p, 5f, false, false)));
        }

        // Who talks to the player comes first, one frame later, and there are still three.
        places.Ask(9, 7, 6f, talks: true, greets: false);
        int looking = Enumerable.Range(1, 3).Count(p => places.Ask(9, p, 5f, false, false));
        Assert.Equal(3, looking);
        Assert.True(places.Ask(10, 7, 6f, talks: true, greets: false));
        Assert.Equal(2, Enumerable.Range(1, 3).Count(p => places.Ask(10, p, 5f, false, false)));
    }

    [Fact]
    public void A_sight_is_measured_against_the_body()
    {
        var right = PersonSight.Toward(0f, 2f, 0f, 0f);
        Assert.Equal(90f, right.Yaw, 3);
        Assert.Equal(0f, right.Pitch, 3);
        Assert.Equal(-45f, PersonSight.Toward(90f, 2f, 2f, 0f).Pitch, 3); // up
        Assert.Equal(-90f, PersonSight.Toward(180f, 2f, 0f, 0f).Yaw, 3);
        Assert.False(PersonSight.Toward(0f, 0f, 1f, 0f).Valid);
    }
}
