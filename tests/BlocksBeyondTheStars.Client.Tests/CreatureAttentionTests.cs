// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>What an animal makes of the player: a glance with the eyes first, a short freeze of a shy one, joy of your own —
/// and only a few of a herd look at once.</summary>
public sealed class CreatureAttentionTests
{
    private const float Frame = 1f / 60f;

    [Fact]
    public void TheEyes_GoFirst_AndTheHeadFollows()
    {
        var animal = new CreatureAttention(1);
        var you = Near(yaw: 40f);
        you.Hostile = true; // looks at once
        Run(animal, 2f * Frame, you);
        Assert.True(animal.EyeYaw > animal.HeadYaw, $"eyes {animal.EyeYaw}, head {animal.HeadYaw}");

        Run(animal, 2f, you);
        Assert.InRange(animal.HeadYaw, 36f, CreatureAttention.MaxYaw);
        Assert.InRange(animal.EyeYaw, -2f, 2f);
    }

    [Theory]
    [InlineData(-80f, -CreatureAttention.MaxUp)]
    [InlineData(80f, CreatureAttention.MaxDown)]
    public void ItLooksUpAndDown_ButNotFurtherThanANeckAllows(float pitch, float limit)
    {
        var animal = new CreatureAttention(1);
        var you = Near(yaw: 0f);
        you.PitchDeg = pitch;
        you.Hostile = true;
        Run(animal, 3f, you);
        Assert.InRange(animal.HeadPitch, limit - 1f, limit + 1f);
    }

    [Fact]
    public void BehindIt_OrWithoutAPlace_ItDoesNotLook()
    {
        var animal = new CreatureAttention(1);
        var behind = Near(yaw: 160f);
        behind.Hostile = true;
        Run(animal, 2f, behind);
        Assert.False(animal.Looking);

        var crowd = Near(yaw: 20f);
        crowd.Hostile = true;
        crowd.Granted = false;
        Run(animal, 2f, crowd);
        Assert.False(animal.Looking);
        Assert.InRange(animal.HeadYaw, -0.5f, 0.5f);
    }

    [Fact]
    public void ACalmAnimal_GlancesNowAndThen()
    {
        var animal = new CreatureAttention(4);
        int looking = 0, all = 0;
        for (float t = 0f; t < 60f; t += Frame)
        {
            animal.Step(Frame, Near(yaw: 20f));
            looking += animal.Looking ? 1 : 0;
            all++;
        }

        Assert.InRange(looking / (float)all, 0.05f, 0.7f);
    }

    [Fact]
    public void AShyAnimal_FreezesOnce_WhenYouComeNear()
    {
        var animal = new CreatureAttention(3);
        Run(animal, 5f, Away());
        var you = Near(yaw: 30f);
        you.Shy = true;
        Run(animal, 0.3f, you);
        Assert.True(animal.Notice > 0.9f);

        Run(animal, 2.5f, you);
        Assert.Equal(0f, animal.Notice);
        for (float t = 0f; t < 20f; t += Frame)
        {
            animal.Step(Frame, you);
            Assert.Equal(0f, animal.Notice); // you are no news any more
        }

        Run(animal, 5f, Away());
        Run(animal, 0.3f, you);
        Assert.True(animal.Notice > 0.9f, "after a while away you are");
    }

    /// <summary>The freeze itself is every shy animal's own; turning the head to the player takes one of the few places, and
    /// nobody turns its head to something straight behind it.</summary>
    [Theory]
    [InlineData(40f, false)]
    [InlineData(179f, true)]
    [InlineData(-179f, true)]
    public void AShyAnimal_FreezesWithoutTurningItsHead_WhenItMayNotLook(float yaw, bool granted)
    {
        var animal = new CreatureAttention(3);
        Run(animal, 5f, Away());
        var you = Near(yaw);
        you.Shy = true;
        you.Granted = granted;
        float most = 0f;
        for (float t = 0f; t < 1f; t += Frame)
        {
            animal.Step(Frame, you);
            most = Math.Max(most, animal.Notice);
            Assert.InRange(animal.HeadYaw, -0.5f, 0.5f);
        }

        Assert.True(most > 0.9f, "it has noticed");
    }

    [Theory]
    [InlineData(false, false, false)] // not shy
    [InlineData(true, true, false)]   // shy, but yours
    [InlineData(true, false, true)]   // hostile
    public void OnlyAShyWildOne_Freezes(bool shy, bool owned, bool hostile)
    {
        var animal = new CreatureAttention(3);
        Run(animal, 5f, Away());
        var you = Near(yaw: 0f);
        you.Shy = shy;
        you.Owned = owned;
        you.Hostile = hostile;
        Run(animal, 0.3f, you);
        Assert.Equal(0f, animal.Notice);
    }

    [Fact]
    public void YourOwnAnimal_IsGladWhenYouComeBack_NotAllTheTime()
    {
        var animal = new CreatureAttention(3);
        var here = Near(yaw: 0f);
        here.Owned = true;
        here.Distance = 3f;
        Run(animal, 7f, Away());
        Run(animal, 0.5f, here);
        Assert.True(animal.Greeting > 0.9f);
        Run(animal, CreatureAttention.GreetSeconds, here);
        Assert.Equal(0f, animal.Greeting);
        Run(animal, 20f, here);
        Assert.Equal(0f, animal.Greeting);

        animal.Greet(); // fed
        Run(animal, 0.5f, here);
        Assert.True(animal.Greeting > 0.9f);
    }

    [Fact]
    public void TheLittleHop_DipsFirst_ThenLeavesTheGround_AndEnds()
    {
        var animal = new CreatureAttention(3);
        animal.Greet();
        float first = 0f, highest = 0f;
        for (float t = 0f; t < CreatureAttention.GreetSeconds + 0.1f; t += Frame)
        {
            animal.Step(Frame, Near(yaw: 0f));
            first = first == 0f && Math.Abs(animal.Hop) > 0.05f ? animal.Hop : first;
            highest = Math.Max(highest, animal.Hop);
        }

        Assert.True(first < 0f, "it pushes off before it jumps");
        Assert.InRange(highest, 0.8f, 1f);
        Assert.Equal(0f, animal.Hop);
    }

    [Fact]
    public void OfAHerd_OnlyTheNearestFewLook()
    {
        var places = new CreatureGazeBudget();
        int granted = 0;
        for (int frame = 1; frame <= 2; frame++)
        {
            granted = 0;
            for (int animal = 9; animal >= 0; animal--)
            {
                bool may = places.Ask(frame, animal, distance: 2f + animal, angry: false);
                granted += may ? 1 : 0;
                Assert.False(may && animal >= CreatureGazeBudget.Places);
            }
        }

        Assert.Equal(CreatureGazeBudget.Places, granted);
    }

    [Fact]
    public void AnAngryOne_ComesFirst_AndOneStepNearerDoesNotTakeAPlace()
    {
        var places = new CreatureGazeBudget();
        float[] distances = { 4f, 5f, 6f, 9f };
        Ask(places, 1, distances, angry: 3);
        bool[] may = Ask(places, 2, distances, angry: 3);
        Assert.True(may[3] && may[0] && may[1]);
        Assert.False(may[2]);

        distances[2] = 4.5f; // a step nearer than number 1, which is looking already
        Ask(places, 3, distances, angry: 3);
        may = Ask(places, 4, distances, angry: 3);
        Assert.True(may[1]);
        Assert.False(may[2]);
    }

    private static bool[] Ask(CreatureGazeBudget places, int frame, float[] distances, int angry)
    {
        var may = new bool[distances.Length];
        for (int i = 0; i < distances.Length; i++)
        {
            may[i] = places.Ask(frame, i, distances[i], angry: i == angry);
        }

        return may;
    }

    private static CreatureGazeInput Near(float yaw) => new() { Seen = true, Granted = true, Awake = true, YawDeg = yaw, Distance = 8f };

    private static CreatureGazeInput Away() => new() { Awake = true, Distance = 99f };

    private static void Run(CreatureAttention animal, float seconds, CreatureGazeInput you)
    {
        for (float t = 0f; t < seconds - 1e-4f; t += Frame)
        {
            animal.Step(Frame, you);
        }
    }
}
