// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using System.Numerics;
using BlocksBeyondTheStars.Client.FlightCockpit;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.FlightCockpit;

/// <summary>What the cockpit's displays say, its colours and how far it leans (#4676).</summary>
public sealed class CockpitDisplayTests
{
    private static CockpitReadout Readout(float speed = 12f, float throttle = 0.5f, float hull = 80f, float shield = 30f, float shieldMax = 60f,
        float boost = 3f, float boostMax = 3f, bool boosting = false, float pitch = 0f)
        => CockpitReadout.Of(speed, throttle, hull, 100f, shield, shieldMax, boost, boostMax, boosting, pitch);

    private static CockpitDisplayMesh Drawn(CockpitReadout now)
    {
        var mesh = new CockpitDisplayMesh();
        mesh.Draw(CockpitLayout.Build(new CockpitView(16f / 9f, 0.625f), CockpitPalette.For(CockpitPalette.FactoryGrey)).Slots, now);
        return mesh;
    }

    [Fact]
    public void TheReadout_CountsInWholeSteps()
    {
        var now = Readout(speed: 27.6f, throttle: -0.52f, hull: 0.4f, shield: 59.9f, boost: 1.5f, pitch: 13f);
        Assert.Equal(28, now.Speed);
        Assert.Equal(5, now.Throttle);
        Assert.Equal(1, now.Hull); // a last sliver is not nothing
        Assert.Equal(99, now.Shield); // and nearly full is not full
        Assert.Equal(50, now.Boost);
        Assert.Equal(12, now.Pitch);
        Assert.Equal(now, Readout(speed: 27.8f, throttle: 0.5f, hull: 0.6f, shield: 59.8f, boost: 1.51f, pitch: 12.4f)); // nothing to redraw
        Assert.NotEqual(now, Readout(speed: 29f, throttle: 0.5f, hull: 0.6f, shield: 59.8f, boost: 1.51f, pitch: 12.4f));
    }

    [Fact]
    public void WhatTheShipDoesNotHave_ShowsADash()
    {
        var now = Readout(shield: 0f, shieldMax: 0f, boostMax: 0f);
        Assert.Equal(CockpitReadout.None, now.Shield);
        Assert.Equal(CockpitReadout.None, now.Boost);
        Assert.NotEqual(CockpitReadout.None, Readout(shield: 0f).Shield); // a shield that is down is a 0
        Assert.NotEmpty(Drawn(now).Vertices);
    }

    [Fact]
    public void OddNumbers_NeverBreakAReadout()
    {
        var now = CockpitReadout.Of(float.NaN, float.NaN, float.NaN, float.NaN, float.NaN, 10f, float.PositiveInfinity, 3f, false, float.NaN);
        Assert.Equal(0, now.Speed);
        Assert.Equal(CockpitReadout.None, now.Hull);
        Assert.Equal(0, now.Shield);
        Assert.Equal(100, now.Boost);
        Assert.Equal(999, Readout(speed: 1e9f).Speed);
    }

    [Theory]
    [InlineData(25f, false)]
    [InlineData(24.9f, true)]
    [InlineData(0f, true)]
    public void BelowAQuarter_TheHullDisplayIsRed(float hull, bool red)
    {
        var now = Readout(hull: hull);
        Assert.Equal(red, now.HullLow);
        var mesh = Drawn(now);
        uint colour = 0xFF000000u | CockpitPalette.Red;
        Assert.Equal(red, mesh.Colours.Contains(colour));
    }

    [Fact]
    public void EveryQuad_LiesOnItsDisplay()
    {
        var layout = CockpitLayout.Build(new CockpitView(16f / 9f, 0.625f), CockpitPalette.For(CockpitPalette.FactoryGrey));
        var mesh = new CockpitDisplayMesh();
        foreach (var now in new[] { Readout(), Readout(speed: 999f, pitch: 90f), Readout(speed: 0f, hull: 100f, shieldMax: 0f, pitch: -90f) })
        {
            mesh.Draw(layout.Slots, now);
            Assert.Equal(0, mesh.Vertices.Count % 4);
            Assert.Equal(mesh.Vertices.Count, mesh.Colours.Count);
            Assert.True(mesh.Vertices.Count < 2000, $"{mesh.Vertices.Count}");
            Assert.All(mesh.Vertices, p => Assert.Contains(layout.Slots, s => On(s, p)));
        }
    }

    [Fact]
    public void TheDigits_StayApartFromTheirIcon()
    {
        // On every window shape the leftmost of three digits starts right of the icon, which ends at a quarter of 2 units.
        foreach (float aspect in new[] { 0.6f, 1f, 4f / 3f, 16f / 9f, 21f / 9f })
        {
            foreach (var slot in CockpitLayout.Build(new CockpitView(aspect, 0.3516f * Math.Min(aspect, 16f / 9f)), CockpitPalette.For(0)).Slots)
            {
                float wide = slot.Width / slot.Height, u = Math.Min(1f, wide / 2f);
                Assert.True(wide - (1.26f * u) > 0.5f * u, $"{slot.Kind} at {aspect}: {wide}");
            }
        }
    }

    private static bool On(CockpitSlot slot, Vector3 p)
    {
        const float hair = 1e-4f;
        float x = p.X / p.Z, v = p.Y / p.Z;
        return x > slot.X0 - hair && x < slot.X1 + hair && v > slot.V0 - hair && v < slot.V1 + hair;
    }

    [Fact]
    public void AnUnpaintedShip_GetsSteel_AndAPaintedOneItsColour_NeverAGlaringFrame()
    {
        Assert.Equal(CockpitPalette.Steel, CockpitPalette.For(CockpitPalette.FactoryGrey).Frame);
        Assert.Equal(CockpitPalette.Cyan, CockpitPalette.For(CockpitPalette.FactoryGrey).Accent);
        foreach (int paint in new[] { 0xFFFFFF, 0xFFE000, 0xC02020, 0x101010, 0x000000, 0x2040FF })
        {
            var look = CockpitPalette.For(paint);
            Assert.InRange(CockpitPalette.Luma(look.Frame), 0.04f, 0.40f);
            Assert.True(CockpitPalette.Luma(look.FrameDark) < CockpitPalette.Luma(look.Frame));
        }

        int red = CockpitPalette.For(0xC02020).Frame;
        Assert.True((red >> 16) > ((red >> 8) & 255) * 3); // still red
    }

    [Fact]
    public void TheCockpit_ReadsInTheDark_AndTheStarOnlyAdds()
    {
        var up = Vector3.UnitY;
        Assert.InRange(CockpitPalette.Shade(up, Vector3.Zero), 0.7f, 1f);
        Assert.InRange(CockpitPalette.Shade(up, -Vector3.UnitY), 0.55f, 1f); // turned away from the star
        Assert.True(CockpitPalette.Shade(up, Vector3.UnitY) > CockpitPalette.Shade(up, -Vector3.UnitY) + 0.3f);
    }

    [Fact]
    public void TheLean_StaysWithinItsLimits_ComesBack_AndStandsStillOnRequest()
    {
        var lean = new CockpitLean();
        var view = new CockpitView(16f / 9f, 0.625f);
        for (int i = 0; i < 300; i++)
        {
            lean.Step(1f / 60f, 5000f, 5000f, 9f, view, still: false);
            Assert.InRange(Math.Abs(lean.X), 0f, CockpitLean.MaxX);
            Assert.InRange(Math.Abs(lean.Y), 0f, CockpitLean.MaxY);
            Assert.InRange(Math.Abs(lean.Z), 0f, CockpitLean.MaxZ);
            Assert.InRange(Math.Abs(lean.Roll), 0f, CockpitLean.MaxRoll);
        }

        Assert.True(lean.X < -0.9f * CockpitLean.MaxX); // it hangs back in a turn to the right
        Assert.True(lean.Z < 0f); // and comes closer under thrust
        for (int i = 0; i < 300; i++)
        {
            lean.Step(1f / 60f, 0f, 0f, 0f, view, still: false);
        }

        Assert.True(Math.Abs(lean.X) < 1e-3f && Math.Abs(lean.Roll) < 1e-2f);
        lean.Step(1f / 60f, 90f, 90f, 1f, view, still: false);
        lean.Step(1f / 60f, 90f, 90f, 1f, view, still: true);
        Assert.Equal((0f, 0f, 0f, 0f), (lean.X, lean.Y, lean.Z, lean.Roll));
        lean.Step(1f / 60f, float.NaN, 0f, 0f, view, still: false);
        Assert.False(float.IsNaN(lean.X));
    }
}
