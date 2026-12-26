// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>How the finer micro-fauna holds itself (<see cref="CritterGait"/>) and how its lights shine (<see cref="CritterLamp"/>).</summary>
public sealed class CritterGaitTests
{
    private const float Frame = 1f / 60f;

    [Fact]
    public void AWalkersLegs_StepByTheGroundItCovers_AndStandWhenItStands()
    {
        var gait = default(CritterGait);
        const float length = 0.2f;
        gait.Walk(Frame, length * CritterGait.StrideLength * 0.1f, length);
        Assert.Equal(0.1f, gait.Step, 3);
        for (int i = 0; i < 30; i++)
        {
            gait.Walk(Frame, 0.003f, length);
        }

        Assert.Equal(1f, gait.Stride);
        float at = gait.Step;
        for (int i = 0; i < 30; i++)
        {
            gait.Walk(Frame, 0f, length);
        }

        Assert.Equal(at, gait.Step);
        Assert.Equal(0f, gait.Stride);
    }

    /// <summary>Whatever pushes a beetle along, a leg never takes half a stride in a picture: it would seem to run backwards.</summary>
    [Fact]
    public void NoLeg_GoesFasterThanTheEyeCanFollow()
    {
        var gait = default(CritterGait);
        gait.Walk(Frame, 5f, 0.1f);
        Assert.Equal(CritterGait.FastestStep * Frame, gait.Step, 4);
        Assert.True(gait.Step < 0.25f);
    }

    [Fact]
    public void WhileTheWorldIsHeld_NothingMoves()
    {
        var gait = new CritterGait { Step = 0.3f, Stride = 0.7f, Bank = 0.2f, Pitch = 0.1f, Held = 0.4f, Tall = 1f };
        uint before = gait.Pack(1f);
        gait.Walk(0f, 0f, 0.2f);
        gait.Fly(0f, 1f, 0f, 3f, true);
        gait.Hop(0f, true, 2f, 0f);
        Assert.Equal(before, gait.Pack(1f));
        Assert.Equal(0.2f, gait.Bank);
        Assert.Equal(0.1f, gait.Pitch);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void AFlier_LeansIntoItsCurve_AndComesUpright(float side)
    {
        var gait = default(CritterGait);
        float heading = 3.1f; // across the seam of the circle
        for (int i = 0; i < 60; i++)
        {
            heading += side * 1.5f * Frame;
            gait.Fly(Frame, heading > MathF.PI ? heading - (2f * MathF.PI) : heading, 0f, 0f, false);
            Assert.InRange(Math.Abs(gait.Bank), 0f, CritterGait.SteepestBank);
        }

        Assert.True(gait.Bank * side > 0.3f, $"a curve at a lean of {gait.Bank:0.00}");
        for (int i = 0; i < 60; i++)
        {
            gait.Fly(Frame, heading, 0f, 0f, false);
        }

        Assert.Equal(0f, gait.Bank);
    }

    [Fact]
    public void AWallThatTurnsItAbout_IsNoCurve()
    {
        var gait = default(CritterGait);
        gait.Fly(Frame, 0f, 0f, 0f, false);
        gait.Fly(Frame, MathF.PI * 0.9f, 0f, 0f, false);
        Assert.Equal(0f, gait.Bank);
    }

    [Fact]
    public void OnlyWhatGlides_HoldsItsWings_AndOnlyNowAndThen()
    {
        int held = Enumerable.Range(0, 6000).Count(i => CritterGait.Glides(i * 0.1f));
        Assert.InRange(held / 6000f, 0.05f, 0.35f);
        float when = Enumerable.Range(0, 6000).Select(i => i * 0.1f).First(CritterGait.Glides);
        CritterGait moth = default, bee = default;
        for (int i = 0; i < 30; i++)
        {
            moth.Fly(Frame, 0f, 0f, when, true);
            bee.Fly(Frame, 0f, 0f, when, false);
        }

        Assert.Equal(1f, moth.Held);
        Assert.Equal(0f, bee.Held);
    }

    [Fact]
    public void AHopper_StretchesInTheLeap_SquashesAsItLands_AndSitsAgain()
    {
        var gait = default(CritterGait);
        gait.Hop(Frame, false, 0f, 9f);
        Assert.Equal(1f, gait.Tall);
        for (int i = 0; i < 12; i++)
        {
            gait.Hop(Frame, true, 3f, 0f);
        }

        Assert.True(gait.Tall > 1.05f && gait.Held > 0.9f);
        float least = 1f, sitting = 0f;
        for (int i = 0; i < 60; i++)
        {
            gait.Hop(Frame, false, 0f, sitting += Frame);
            least = Math.Min(least, gait.Tall);
        }

        Assert.InRange(least, 0.74f, 0.96f);
        Assert.Equal(1f, gait.Tall, 3);
        Assert.Equal(0f, gait.Held);
    }

    [Fact]
    public void TheNumberForTheShader_HoldsEveryPartInItsPlace()
    {
        uint n = new CritterGait { Step = 0.5f, Stride = 1f, Held = 1f }.Pack(1f);
        Assert.Equal(511u, n & 1023u);
        Assert.Equal(63u, (n >> 10) & 63u);
        Assert.Equal(255u, (n >> 16) & 255u);
        Assert.Equal(127u, n >> 24);
        Assert.Equal(CritterGait.Rest, default(CritterGait).Pack(1f));

        uint most = new CritterGait { Step = 3.999f, Stride = 7f, Held = 7f }.Pack(9f);
        Assert.Equal(255u, most >> 24);
        Assert.Equal(63u, (most >> 10) & 63u);
        Assert.Equal(0u, new CritterGait { Stride = -1f, Held = -1f }.Pack(-1f));
    }

    /// <summary>The six lights and the honey orb have a lamp, and nothing else has.</summary>
    [Fact]
    public void EveryLight_HasALamp_AndNoOther()
    {
        foreach (var kind in MicroFaunaKinds.All)
        {
            var lamp = CritterLamp.Of(kind.Key);
            Assert.Equal(kind.Build is CritterBuild.None or CritterBuild.Orb, lamp.Lit);
            if (lamp.Lit)
            {
                Assert.True(kind.Glow, kind.Key);
                Assert.InRange(lamp.Radius, 0.1f, 0.5f);
                Assert.InRange(lamp.Strength, 0.05f, 0.25f); // more is a milky disc with a rim to see
                Assert.InRange(lamp.Heart, 0f, 0.35f);
            }
        }
    }

    [Fact]
    public void ALamp_KeepsItsOwnTime_AndStandsStillWithoutFlashes()
    {
        foreach (string kind in MicroFaunaKinds.All.Select(k => k.Key))
        {
            for (float t = 0f; t < 60f; t += 0.05f)
            {
                Assert.InRange(CritterLamp.Level(kind, t, false), 0.1f, 1.401f);
                Assert.Equal(1f, CritterLamp.Level(kind, t, true));
            }
        }

        // The firefly flashes and rests; the wisp only breathes.
        var fly = Enumerable.Range(0, 290).Select(i => CritterLamp.Level("firefly", i * 0.01f, false)).ToList();
        Assert.True(fly.Max() > 1.3f && fly.Min() < 0.2f);
        Assert.True(fly.Count(l => l < 0.5f) > fly.Count / 3, "no dark rest between two flashes");
        Assert.True(Enumerable.Range(0, 900).Min(i => CritterLamp.Level("wisp", i * 0.01f, false)) > 0.8f);
    }

    [Fact]
    public void TheAir_IsAVeilToNoEye_AndAPointFromAfar()
    {
        Assert.Equal((0f, 0f), CritterLamp.From(0.4f, 0.2f, 0.3f));
        var near = CritterLamp.From(2f, 0.2f, 0.3f);
        Assert.Equal(0.2f, near.Strength, 4);
        Assert.Equal(0.3f, near.Heart, 4);
        var before = CritterLamp.From(0.5f, 0.2f, 0.3f);
        for (float d = 0.6f; d < 40f; d += 0.1f)
        {
            var now = CritterLamp.From(d, 0.2f, 0.3f);
            Assert.True(now.Strength >= before.Strength && now.Heart >= before.Heart);
            before = now;
        }

        Assert.True(before.Strength > 0.4f && before.Heart > 0.7f);
    }

    [Fact]
    public void ByDay_ASmallLightIsCalm()
    {
        Assert.Equal(1f, CritterLamp.InDaylight(0f));
        Assert.Equal(0.25f, CritterLamp.InDaylight(1f), 4);
        Assert.Equal(0.25f, CritterLamp.InDaylight(5f), 4);
        var night = CritterLamp.Air(0.4f, 0.9f, 0.5f, 0f);
        Assert.True(night.G > night.B && night.B > night.R);
        Assert.InRange(night.G, 1f, 2f);
        Assert.InRange(night.R / night.G, 0f, 0.4f / 0.9f); // deeper than the tint: what lies behind keeps its colour
    }
}
