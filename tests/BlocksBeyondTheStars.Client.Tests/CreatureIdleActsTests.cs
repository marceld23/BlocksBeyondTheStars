// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>What an animal does while it stands about: which body may do what, when it starts and stops, and that everybody
/// who watches it sees the same.</summary>
public sealed class CreatureIdleActsTests
{
    private const float Frame = 1f / 60f;

    private static readonly CreatureActBody Quadruped = new() { Head = true, Legs = 4, Tail = true, Ears = true };

    // --- the rules of a body ---

    [Fact]
    public void EveryBody_OnlyDoesWhatItHasThePartsFor()
    {
        int four = CreatureIdleActs.AllowedFor(Quadruped);
        Assert.True(Can(four, CreatureAct.Eat) && Can(four, CreatureAct.Scratch) && Can(four, CreatureAct.Shake) && Can(four, CreatureAct.Stretch));
        Assert.False(Can(four, CreatureAct.Preen));

        int bird = CreatureIdleActs.AllowedFor(new CreatureActBody { Head = true, Legs = 2, Wings = true, Tail = true });
        Assert.True(Can(bird, CreatureAct.Preen) && Can(bird, CreatureAct.Eat));
        Assert.False(Can(bird, CreatureAct.Scratch) || Can(bird, CreatureAct.Stretch) || Can(bird, CreatureAct.EarFlick));

        int person = CreatureIdleActs.AllowedFor(new CreatureActBody { Head = true, Legs = 2, Upright = true });
        Assert.False(Can(person, CreatureAct.Eat) || Can(person, CreatureAct.Sniff) || Can(person, CreatureAct.Scratch));
        Assert.True(Can(person, CreatureAct.Look));

        int worm = CreatureIdleActs.AllowedFor(new CreatureActBody { Head = true, Tail = true });
        Assert.True(Can(worm, CreatureAct.Sniff));
        Assert.False(Can(worm, CreatureAct.Eat) || Can(worm, CreatureAct.WeightShift) || Can(worm, CreatureAct.TailSwat));

        int titan = CreatureIdleActs.AllowedFor(new CreatureActBody { Head = true, Legs = 4, Heavy = true });
        Assert.True(Can(titan, CreatureAct.Eat));
        Assert.False(Can(titan, CreatureAct.Shake) || Can(titan, CreatureAct.Scratch));

        int beetle = CreatureIdleActs.AllowedFor(new CreatureActBody { Head = true, Legs = 6 });
        Assert.False(Can(beetle, CreatureAct.Scratch));

        Assert.Equal(0, CreatureIdleActs.AllowedFor(new CreatureActBody { Head = true, Legs = 4, Stiff = true }));
        Assert.Equal(0, CreatureIdleActs.AllowedFor(new CreatureActBody { Legs = 2 }));
    }

    [Fact]
    public void ABirdOnItsPerch_DoesNotBowToTheGround()
    {
        int can = CreatureIdleActs.OnPerch(CreatureIdleActs.AllowedFor(new CreatureActBody { Head = true, Legs = 2, Wings = true }));
        Assert.True(Can(can, CreatureAct.Preen));
        Assert.False(Can(can, CreatureAct.Eat) || Can(can, CreatureAct.Sniff));
    }

    [Fact]
    public void EveryAct_StartsAndEndsInTheOrdinaryPose_AndStaysWithinItsLimits()
    {
        foreach (CreatureAct act in Enum.GetValues<CreatureAct>().Where(a => a != CreatureAct.None))
        {
            foreach (float roll in new[] { 0f, 0.5f, 1f })
            {
                float length = CreatureIdleActs.Length(act, roll);
                Assert.InRange(length, 0.4f, 7.5f);
                AssertRest(CreatureIdleActs.Pose(act, 0f, length, 1f), act);
                AssertRest(CreatureIdleActs.Pose(act, length, length, 1f), act);
                for (float t = 0f; t < length; t += Frame)
                {
                    AssertGentle(CreatureIdleActs.Pose(act, t, length, -1f), act);
                }
            }
        }
    }

    [Theory]
    [InlineData("grass", "air", true)]
    [InlineData("dirt", null, true)]
    [InlineData("stone", "flora_flower_red", true)]
    [InlineData("stone", "air", false)]
    [InlineData("iron_plate", "air", false)]
    [InlineData(null, null, false)]
    public void ItEats_OnlyWhereSomethingGrows(string? ground, string? cover, bool food)
        => Assert.Equal(food, CreatureIdleActs.IsFood(ground, cover));

    // --- the choice ---

    [Fact]
    public void ACalmAnimal_EatsMoreThanAnythingElse_AndAFierceOneNever()
    {
        int can = CreatureIdleActs.AllowedFor(Quadruped);
        var calm = Picks(CreatureMood.Calm, can);
        Assert.Equal(CreatureAct.Eat, calm.OrderByDescending(p => p.Value).First().Key);
        Assert.False(calm.ContainsKey(CreatureAct.Threat));

        var fierce = Picks(CreatureMood.Fierce, can);
        Assert.False(fierce.ContainsKey(CreatureAct.Eat));
        Assert.True(fierce.ContainsKey(CreatureAct.Threat));
    }

    [Fact]
    public void NobodyDozesOffTheMomentItStops_OrDoesTheSameThingTwice()
    {
        int can = CreatureIdleActs.AllowedFor(Quadruped);
        for (long slot = 0; slot < 400; slot++)
        {
            Assert.NotEqual(CreatureAct.Doze, CreatureIdleActs.Pick(3, slot, CreatureMood.Calm, can, standing: 1f, CreatureAct.None));
            Assert.NotEqual(CreatureAct.Look, CreatureIdleActs.Pick(3, slot, CreatureMood.Alert, can, standing: 1f, CreatureAct.Look));
        }
    }

    [Fact]
    public void AHerd_DoesDifferentThings_AtTheSameMoment()
    {
        int can = CreatureIdleActs.AllowedFor(Quadruped);
        var acts = Enumerable.Range(0, 24)
            .Select(i => CreatureIdleActs.Pick(CreatureIdleActs.SeedOf("creature-" + i), 1000, CreatureMood.Even, can, 1f, CreatureAct.None));
        Assert.True(acts.Distinct().Count() >= 4);
    }

    // --- one animal over time ---

    [Fact]
    public void TheFirstAct_ComesAboutASecondAfterItStops()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var animal = new CreatureIdleActor(seed);
            float t = 0f;
            while (animal.Act == CreatureAct.None && t < 5f)
            {
                animal.Step(Frame, Standing(t));
                t += Frame;
            }

            Assert.InRange(t, 0.55f, 1.75f);
        }
    }

    [Fact]
    public void WhenItWalksOn_TheActIsLetGoQuickly_AndItGoesOnChewing()
    {
        var animal = Until(CreatureAct.Eat, out float t);
        for (float e = 0f; e < 1.6f; e += Frame)
        {
            animal.Step(Frame, Standing(t += Frame, CreatureAct.Eat));
        }

        Assert.True(animal.Pose().Graze > 0.9f, "the head is down");
        var walking = Standing(t);
        walking.Still = false;
        float jaw = 0f;
        for (float e = 0f; e < 0.35f; e += Frame)
        {
            animal.Step(Frame, walking);
        }

        Assert.Equal(0f, animal.Pose().Graze);
        for (float e = 0f; e < 0.8f; e += Frame)
        {
            animal.Step(Frame, walking);
            jaw = Math.Max(jaw, animal.Pose().Jaw);
        }

        Assert.True(jaw > 3f, "still chewing");
    }

    [Fact]
    public void AMeal_IsHeardTwice()
    {
        var animal = Until(CreatureAct.Eat, out float t);
        int heard = 0;
        while (animal.Act == CreatureAct.Eat)
        {
            animal.Step(Frame, Standing(t += Frame, CreatureAct.Eat));
            heard += animal.TakeChew() ? 1 : 0;
        }

        Assert.Equal(2, heard);
    }

    [Fact]
    public void OnBareRock_ItOnlySniffs()
    {
        var animal = new CreatureIdleActor(9);
        for (float t = 0f; t < 20f; t += Frame)
        {
            var now = Standing(t, CreatureAct.Eat);
            now.Food = () => false;
            animal.Step(Frame, now);
            Assert.NotEqual(CreatureAct.Eat, animal.Act);
        }
    }

    [Fact]
    public void TwoPlayers_SeeTheSameAnimalDoTheSame()
    {
        var here = new CreatureIdleActor(CreatureIdleActs.SeedOf("c-42"));
        var there = new CreatureIdleActor(CreatureIdleActs.SeedOf("c-42"));
        for (float t = 0f; t < 40f; t += Frame)
        {
            here.Step(Frame, Standing(t));
            there.Step(Frame, Standing(t));
            Assert.Equal(here.Act, there.Act);
            Assert.Equal(here.Side, there.Side);
        }
    }

    [Fact]
    public void SomethingMoreImportant_EndsTheAct_AndAPauseHoldsIt()
    {
        var animal = Until(CreatureAct.Eat, out float t);
        float held = animal.Pose().Graze;
        animal.Step(0f, Standing(t)); // the world is paused
        Assert.Equal(held, animal.Pose().Graze);

        var busy = Standing(t);
        busy.Free = false;
        for (float e = 0f; e < 0.4f; e += Frame)
        {
            animal.Step(Frame, busy);
        }

        Assert.Equal(CreatureAct.None, animal.Act);
    }

    // --- the way to the ground ---

    [Theory]
    [InlineData(0, 12f)] // no neck: the head and a little of the body
    [InlineData(1, 12f)]
    [InlineData(3, 5f)]  // a giraffe
    public void TheMouth_GoesDownToTheGround_AndNotIntoIt(int necks, float bodyTip)
    {
        var y = new float[necks + 1];
        var z = new float[necks + 1];
        for (int i = 0; i <= necks; i++)
        {
            y[i] = 1.3f + (0.55f * i);
            z[i] = 0.85f + (0.18f * i);
        }

        float mouthY = y[necks] - 0.4f, mouthZ = z[necks] + 0.9f;
        var reach = CreatureGrazeReach.Solve(y, z, mouthY, mouthZ, 0.08f, bodyTip);
        double height = CreatureGrazeReach.MouthHeight(y, z, necks + 1, mouthY, mouthZ, reach.NeckDeg, reach.HeadDeg, reach.BodyDeg);

        Assert.InRange(height, 0.079, 0.45);
        Assert.InRange(reach.BodyDeg, 0f, bodyTip);
        Assert.InRange((reach.NeckDeg * necks) + reach.HeadDeg, 0f, CreatureGrazeReach.MaxNoseDown + 0.01f);
    }

    /// <summary>A long body comes down as a whole when it tips, so that its hind feet reach the ground. Not counted, that put
    /// the mouth and the belly of a body of three or four segments into the ground.</summary>
    [Theory]
    [InlineData(0.655f, 1.04f, 0.671f, 0.7425f)] // three segments
    [InlineData(0.93f, 1.315f, 0.946f, 0.99f)]   // four
    public void ALongBody_CountsWhatTheTipLowersItBy(float jointZ, float mouthZ, float hipReach, float bellyZ)
    {
        const float JointY = 0.65f, MouthY = 0.4375f, BellyY = 0.26f, Clearance = 0.24f, StandDrop = 0.01f, Goal = 0.05f;
        float most = CreatureGrazeReach.TipLimit(Clearance, jointZ, StandDrop, hipReach, 12f);
        Assert.InRange(most, 3f, 11.9f);

        var reach = CreatureGrazeReach.Solve(new[] { JointY }, new[] { jointZ }, MouthY, mouthZ, Goal, most, StandDrop, hipReach);
        float down = StandDrop + CreatureLegSolve.TipRoom(hipReach, reach.BodyDeg);
        double mouth = CreatureGrazeReach.MouthHeight(new[] { JointY }, new[] { jointZ }, 1, MouthY, mouthZ, reach.NeckDeg, reach.HeadDeg, reach.BodyDeg) - down;
        Assert.InRange(mouth, Goal - 0.001, Goal + 0.05);

        double tip = most * Math.PI / 180.0; // the belly, even at the furthest tip
        double belly = (BellyY * Math.Cos(tip)) - (bellyZ * Math.Sin(tip)) - StandDrop - CreatureLegSolve.TipRoom(hipReach, most);
        Assert.True(belly > 0.0, $"the belly is at {belly}");
    }

    [Fact]
    public void ABodyWithItsBellyOnTheGround_DoesNotTip()
    {
        Assert.Equal(0f, CreatureGrazeReach.TipLimit(0f, 0.6f, 0.01f, 0.5f, 12f));
        Assert.Equal(12f, CreatureGrazeReach.TipLimit(3f, 0.6f, 0.01f, 0.5f, 12f)); // high on its legs: as far as any
    }

    [Fact]
    public void AMouthAlreadyOnTheGround_StaysWhereItIs()
    {
        var reach = CreatureGrazeReach.Solve(new[] { 0.3f }, new[] { 0.5f }, 0.05f, 1f, 0.08f, 12f);
        Assert.Equal(0f, reach.HeadDeg);
        Assert.Equal(0f, reach.BodyDeg);
        Assert.Equal(0f, CreatureGrazeReach.Solve(Array.Empty<float>(), Array.Empty<float>(), 1f, 1f, 0f, 12f).HeadDeg);
    }

    private static bool Can(int set, CreatureAct act) => (set & CreatureIdleActs.Bit(act)) != 0;

    private static CreatureIdleMoment Standing(double clock, CreatureAct only = CreatureAct.None) => new()
    {
        Still = true,
        Free = true,
        Clock = clock,
        Mood = CreatureMood.Calm,
        Can = only == CreatureAct.None ? CreatureIdleActs.AllowedFor(Quadruped) : CreatureIdleActs.Bit(only),
    };

    private static CreatureIdleActor Until(CreatureAct act, out float t)
    {
        var animal = new CreatureIdleActor(21);
        t = 0f;
        while (animal.Act != act)
        {
            animal.Step(Frame, Standing(t += Frame, act));
            Assert.True(t < 5f, "it never began");
        }

        return animal;
    }

    private static Dictionary<CreatureAct, int> Picks(CreatureMood mood, int can)
    {
        var seen = new Dictionary<CreatureAct, int>();
        for (long slot = 0; slot < 2000; slot++)
        {
            var act = CreatureIdleActs.Pick(77, slot, mood, can, standing: 10f, CreatureAct.None);
            seen[act] = seen.GetValueOrDefault(act) + 1;
        }

        return seen;
    }

    private static void AssertRest(CreatureActPose p, CreatureAct act)
    {
        foreach (float part in new[]
        {
            p.Graze, p.HeadPitch, p.HeadYaw, p.HeadRoll, p.BodyPitch, p.BodyRoll, p.BodyDrop, p.Jaw, p.TailYaw, p.TailLift, p.EarPitch,
            p.EarFlop, p.EarFlick, p.Lid, p.WingLift, p.Leg,
        })
        {
            Assert.True(Math.Abs(part) < 0.02f, $"{act} does not start or end at rest: {part}");
        }
    }

    private static void AssertGentle(CreatureActPose p, CreatureAct act)
    {
        Assert.True(p.Graze is >= 0f and <= 1f && p.Lid is >= 0f and <= 1f && p.Leg is >= 0f and <= 1f, $"{act}: a share left 0..1");
        Assert.True(Math.Abs(p.BodyPitch) <= 8f && Math.Abs(p.BodyRoll) <= 5f && p.BodyDrop is >= 0f and <= 0.1f, $"{act}: the body bends too far");
        Assert.True(Math.Abs(p.HeadPitch) <= 25f && Math.Abs(p.HeadYaw) <= 55f && Math.Abs(p.HeadRoll) <= 16f, $"{act}: the head turns too far");
        Assert.True(p.Jaw is >= 0f and <= 22f, $"{act}: the jaw opens too far");
    }
}
