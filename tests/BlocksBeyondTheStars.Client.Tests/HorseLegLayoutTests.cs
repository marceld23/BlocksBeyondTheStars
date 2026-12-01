// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The school club's horses (#4123, #4124): the leg layout the client builds them on keeps a real quadruped's footfalls on
/// the two pairs — and the Fünfbeinpferd's fifth leg walks as a middle row that never breaks them — and the sparks around
/// the Glitzerpferd follow the graphics tiers.
/// </summary>
public sealed class HorseLegLayoutTests
{
    private static HorseLegLayout.Slot Leg(int legs, int row, int side, float x)
        => HorseLegLayout.For(legs).Single(s => s.Row == row && s.Side == side && s.X == x);

    private static float Phase(Gait gait, HorseLegLayout.Slot s) => CreatureGait.PhaseOffset(gait, s.Side, s.Row, s.Rows);

    [Fact]
    public void FourLegs_AreTheReindeersTwoPairs()
    {
        var legs = HorseLegLayout.For(4);

        Assert.Equal(4, legs.Count);
        Assert.All(legs, s => Assert.Equal(2, s.Rows));
        Assert.All(legs, s => Assert.NotEqual(0f, s.X));
        Assert.All(legs, s => Assert.Equal(s.Row == 0 ? 1 : -1, s.KneeSign)); // fore legs fold back, hind legs forward
    }

    [Fact]
    public void FiveLegs_AddOneLegAloneUnderTheMiddleOfTheBelly()
    {
        var legs = HorseLegLayout.For(5);

        Assert.Equal(5, legs.Count);
        var centre = Assert.Single(legs, s => s.X == 0f);
        Assert.Equal(0.5f, centre.Z);
        Assert.Equal(1, centre.Row);
        Assert.Equal(3, centre.Rows);
        Assert.Equal(0, centre.Side);
        // The foot planner pitches the body from the front row and the rear row only: the centre leg is neither.
        Assert.NotEqual(0, centre.Row);
        Assert.NotEqual(centre.Rows - 1, centre.Row);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void Trot_KeepsTheDiagonalPairs(int count)
    {
        var lf = Leg(count, 0, 0, -1f);
        var rf = Leg(count, 0, 1, 1f);
        var lh = Leg(count, 1, 0, -1f);
        var rh = Leg(count, 1, 1, 1f);

        Assert.Equal(Phase(Gait.Trot, lf), Phase(Gait.Trot, rh));
        Assert.Equal(Phase(Gait.Trot, rf), Phase(Gait.Trot, lh));
        Assert.NotEqual(Phase(Gait.Trot, lf), Phase(Gait.Trot, lh)); // a trot, not a pace
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void Bound_MovesTheFrontPairAgainstTheHindPair(int count)
    {
        var lf = Leg(count, 0, 0, -1f);
        var rf = Leg(count, 0, 1, 1f);
        var lh = Leg(count, 1, 0, -1f);
        var rh = Leg(count, 1, 1, 1f);

        Assert.Equal(Phase(Gait.Bound, lf), Phase(Gait.Bound, rf));
        Assert.Equal(Phase(Gait.Bound, lh), Phase(Gait.Bound, rh));
        Assert.NotEqual(Phase(Gait.Bound, lf), Phase(Gait.Bound, lh));
    }

    [Fact]
    public void Walk_PutsTheCentreLegBetweenTheLeftHindAndTheLeftFrontFoot()
    {
        var lf = Leg(5, 0, 0, -1f);
        var lh = Leg(5, 1, 0, -1f);
        var centre = Leg(5, 1, 0, 0f);

        float walk = Phase(Gait.Walk, centre);
        Assert.True(walk > Phase(Gait.Walk, lh) && walk < Phase(Gait.Walk, lf), $"centre walks at {walk}");
        // Its own beat: no other foot of the five lands with it.
        Assert.All(HorseLegLayout.For(5).Where(s => s.X != 0f), s => Assert.NotEqual(walk, Phase(Gait.Walk, s)));
    }

    [Fact]
    public void FiveLegs_StillWalkTrotAndBound()
    {
        // The gait table reads the leg count: five legs are a quadruped's gaits, never the insect patterns.
        Assert.Equal(Gait.Walk, CreatureGait.Select(MotionClass.Walker, 5, false, 0.1f));
        Assert.Equal(Gait.Trot, CreatureGait.Select(MotionClass.Walker, 5, false, 0.5f));
        Assert.Equal(Gait.Bound, CreatureGait.Select(MotionClass.Walker, 5, false, 0.95f));
    }

    [Theory]
    [InlineData(3, true, false, CreatureSparkleBudget.High)]
    [InlineData(2, true, false, 9)]
    [InlineData(1, true, false, 6)]
    [InlineData(0, true, false, CreatureSparkleBudget.Potato)]
    [InlineData(3, false, false, CreatureSparkleBudget.Potato)] // the browser: like Potato on every preset
    [InlineData(1, false, false, CreatureSparkleBudget.Potato)]
    [InlineData(3, true, true, CreatureSparkleBudget.Potato)]   // Reduced effects
    public void Sparkles_FollowTheGraphicsTiers(int preset, bool desktop, bool reduced, int expected)
        => Assert.Equal(expected, CreatureSparkleBudget.Count(preset, desktop, reduced));
}
