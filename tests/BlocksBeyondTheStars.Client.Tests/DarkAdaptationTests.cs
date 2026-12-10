// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #3265 (caves and nights far too bright): the eye adaptation's caps and rates (<see cref="EyeAdaptationRules"/>) and the
/// dark values the Sky publishes (<see cref="DarkLightRules"/>) — the dark floor and "Visibility in the dark", the models'
/// light in the world, the gentle home-base fill.
/// </summary>
public sealed class DarkAdaptationTests
{
    [Fact]
    public void TheDarkUnderground_EarnsOnlyTheUndergroundCap()
    {
        Assert.Equal(EyeAdaptationRules.UndergroundCapEv, EyeAdaptationRules.Target(0.03f, 0f, underground: true, day: 1f, 0f, false), 4);
        Assert.Equal(EyeAdaptationRules.UndergroundCapEvMax, EyeAdaptationRules.Target(0.03f, 0f, underground: true, day: 0f, 1f, false), 4);
    }

    [Fact]
    public void AMoonlessNightAboveGround_EarnsLessThanACave()
        => Assert.Equal(EyeAdaptationRules.OpenSkyCapEv, EyeAdaptationRules.Target(0.03f, 0f, underground: false, day: 0f, 1f, false), 4);

    [Fact]
    public void ForestOrRoofShadeByDay_KeepsTheFullBoost()
    {
        // A forest floor at noon is dark for the probe (the crowns close the 3×3 columns) but no cave: the boost it earned
        // before #3265 stays, so the canopy shade keeps its look.
        Assert.Equal(EyeAdaptationRules.DarkBoost(0.05f, 0f), EyeAdaptationRules.Target(0.05f, 0f, underground: false, day: 1f, 0f, false), 4);
        Assert.True(EyeAdaptationRules.Cap(false, 1f, 0f) > EyeAdaptationRules.Cap(true, 1f, 0f));
    }

    [Fact]
    public void DaylightAndALitRoom_EarnNothing()
    {
        Assert.Equal(0f, EyeAdaptationRules.Target(0.9f, 0f, false, 1f, 0f, false));
        Assert.Equal(0f, EyeAdaptationRules.Target(0.6f, 0f, false, 1f, 1f, false)); // a cabin's interior fill
    }

    [Fact]
    public void ALampLightingANearWall_EarnsLessThanTheDarkAroundIt()
    {
        float near = HeadlampRules.LampAdaptation(2f);
        float withLamp = EyeAdaptationRules.Target(0.03f, near, underground: true, day: 1f, 0f, false);
        Assert.True(withLamp > 0f && withLamp < EyeAdaptationRules.UndergroundCapEv, $"lamp-lit boost {withLamp}");
        Assert.Equal(EyeAdaptationRules.DarkBoost(HeadlampRules.AdaptationBrightness, 0f), withLamp, 5);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void ALampLostInABigCave_LeavesTheEyesTheWholeCap(float darkVisibility)
    {
        // 2026-12-10 cave report: the far wall 18 m away — the eyes get the dark's boost as without the lamp, and "Visibility
        // in the dark" still raises it.
        float cap = EyeAdaptationRules.Cap(underground: true, day: 0f, darkVisibility);
        Assert.Equal(cap, EyeAdaptationRules.Target(0.03f, HeadlampRules.LampAdaptation(17.8f), underground: true, day: 0f, darkVisibility, false), 4);
        Assert.Equal(cap, EyeAdaptationRules.Target(0.03f, HeadlampRules.LampAdaptation(float.PositiveInfinity), underground: true, day: 0f, darkVisibility, false), 4);
    }

    [Fact]
    public void ReducedEffects_HalveTheCeiling()
        => Assert.Equal(EyeAdaptationRules.MaxEv * 0.5f, EyeAdaptationRules.Target(0f, 0f, true, 0f, 1f, reducedEffects: true), 4);

    [Fact]
    public void TheEyes_AdaptToTheDarkInAboutFiveSeconds_AndSquintBackQuickly()
    {
        float target = EyeAdaptationRules.UndergroundCapEv;
        float ev = 0f;
        for (int frame = 0; frame < 60; frame++)
        {
            ev = EyeAdaptationRules.Step(ev, target, 1f / 60f, false);
        }

        Assert.Equal(EyeAdaptationRules.DarkRate, ev, 4); // one second in: a fifth of the way
        for (int frame = 0; frame < 4 * 60; frame++)
        {
            ev = EyeAdaptationRules.Step(ev, target, 1f / 60f, false);
        }

        Assert.Equal(target, ev, 4); // five seconds in: there

        ev = EyeAdaptationRules.Step(ev, 0f, 0.1f, false);
        Assert.Equal(target - EyeAdaptationRules.LightRate * 0.1f, ev, 4); // a tenth of a second back in the light: 0.25 EV gone
        Assert.Equal(0.14f, EyeAdaptationRules.Step(0f, 1f, 1f, reducedEffects: true), 4);
    }

    [Fact]
    public void TheDarkFloor_FollowsVisibilityInTheDark()
    {
        Assert.Equal(DarkLightRules.DarkFloorMin, DarkLightRules.DarkFloor(0f));
        Assert.Equal(DarkLightRules.DarkFloorMax, DarkLightRules.DarkFloor(1f), 5);
        Assert.Equal(DarkLightRules.DarkFloorMax, DarkLightRules.DarkFloor(7f), 5); // clamped
    }

    [Fact]
    public void TheModels_FollowTheWorldLight_AndDarkenInACave()
    {
        Assert.Equal(1f, DarkLightRules.ModelLight(DarkLightRules.NoonLuma, 1f, 0f, 0f), 4);        // noon outside: the studio look
        Assert.Equal(DarkLightRules.ModelDarkMin, DarkLightRules.ModelLight(0f, 1f, 0f, 0f), 4);    // a moonless night
        Assert.Equal(DarkLightRules.ModelCave, DarkLightRules.ModelLight(DarkLightRules.NoonLuma, 0f, 0f, 0f), 4); // a cave at noon
        Assert.Equal(DarkLightRules.ModelDarkMin, DarkLightRules.ModelLight(0f, 0f, 0f, 0f), 4);    // never brighter than the night outside
        Assert.Equal(1f, DarkLightRules.ModelLight(0f, 0f, 1f, 0f), 4);                             // aboard: the cabin fill
        Assert.Equal(DarkLightRules.ModelDarkMax, DarkLightRules.ModelLight(0f, 0f, 0f, 1f), 4);    // "Visibility in the dark" lifts it
    }

    [Fact]
    public void TheHomeBaseFill_IsGentlerThanACabin()
        => Assert.InRange(DarkLightRules.HomeBaseFill, 0.2f, 0.4f);
}
