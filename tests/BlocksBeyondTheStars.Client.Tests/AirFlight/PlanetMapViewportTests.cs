// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4799: the window of the planet map on a world without an edge.</summary>
public sealed class PlanetMapViewportTests
{
    private const int Circ = 12000;
    private static readonly int Period = WorldConstants.LatitudePeriodFor(Circ);

    [Theory]
    [InlineData(120f)]
    [InlineData(360f)]
    [InlineData(1300f)]
    [InlineData(5000f)]
    [InlineData(12000f)]
    public void APlaceAndItsSpot_LeadToEachOther_AcrossBothSeams(float across)
    {
        var view = new PlanetMapViewport(Circ);
        foreach (var (cx, cz) in new[] { (3000f, 400f), (5f, 0f), (11995f, (Period / 2f) - 3f), (2f, (-Period / 2f) + 3f) })
        {
            view.Show(cx, cz, across);
            foreach (var (u, v) in new[] { (0.5f, 0.5f), (0.02f, 0.4f), (0.97f, 0.61f), (0.3f, 0.5f) })
            {
                view.ToWorld(u, v, out float x, out float z);
                Assert.InRange(x, 0f, Circ);
                Assert.InRange(z, -Period / 2f, Period / 2f);
                Assert.True(view.ToView(x, z, out float u2, out float v2), $"{u}/{v} at {across}");
                Assert.Equal(u, u2, 0.001f);
                Assert.Equal(v, v2, 0.001f);
            }
        }
    }

    [Theory]
    [InlineData(1.2f)]
    [InlineData(1f / 1.2f)]
    [InlineData(6f)]
    public void Zooming_KeepsThePlaceUnderThePointer(float factor)
    {
        var view = new PlanetMapViewport(Circ);
        view.Show(11900f, 2900f, 900f); // near both seams
        view.ToWorld(0.8f, 0.7f, out float x, out float z);
        view.Zoom(factor, 0.8f, 0.7f);
        Assert.True(view.ToView(x, z, out float u, out float v));
        Assert.Equal(0.8f, u, 0.001f);
        Assert.Equal(0.7f, v, 0.001f);
        Assert.Equal(900f / factor, view.BlocksAcross, 0.1f);
    }

    [Fact]
    public void TheZoom_EndsAt120Blocks_AndAtTheWholePlanet()
    {
        var view = new PlanetMapViewport(Circ);
        Assert.Equal(360f, view.BlocksAcross);
        view.Zoom(1000f, 0.5f, 0.5f);
        Assert.Equal(120f, view.BlocksAcross);
        view.Zoom(0.0001f, 0.9f, 0.1f);
        Assert.Equal(Circ, view.BlocksAcross);
        view.Zoom(0f, 0.5f, 0.5f);
        view.Zoom(float.NaN, 0.5f, 0.5f);
        Assert.Equal(Circ, view.BlocksAcross);
    }

    [Fact]
    public void TheWholePlanet_ShowsEveryPlaceOnce_WithBarsAboveAndBelow()
    {
        var view = new PlanetMapViewport(Circ);
        view.WholePlanet();
        Assert.Equal((float)Period / Circ, view.HeightShare, 0.0001f);
        Assert.Equal(0f, view.CentreZ);
        view.Pan(0f, 0.4f); // there is nothing further north
        Assert.Equal(0f, view.CentreZ);

        var (x, y, w, h) = view.PictureRect;
        Assert.Equal(0f, x, 0.0001f);
        Assert.Equal(0f, y, 0.0001f);
        Assert.Equal(1f, w, 0.0001f);
        Assert.Equal(1f, h, 0.0001f);

        float last = -1f;
        for (int px = 1; px < Circ; px += 500)
        {
            Assert.True(view.ToView(px, 0f, out float u, out _));
            Assert.True(u > last);
            last = u;
        }

        Assert.True(view.ToView(0f, (-Period / 2f) + 1f, out _, out float south));
        Assert.Equal(0.5f - (view.HeightShare / 2f), south, 0.001f);
        view.ToWorld(0.5f, 0.99f, out _, out float bar); // above the planet
        Assert.InRange(bar, (Period / 2f) - 1f, Period / 2f);
    }

    /// <summary>The picture's left edge is X 0 and its lower edge the southern seam: the same share has to come out both ways.</summary>
    [Fact]
    public void ThePicturesWindow_ShowsWhatTheMapSays()
    {
        var view = new PlanetMapViewport(Circ);
        view.Show(60f, -2900f, 2000f);
        var (x, y, w, h) = view.PictureRect;
        foreach (var (u, v) in new[] { (0f, 0f), (0.25f, 0.5f), (0.9f, 0.8f) })
        {
            view.ToWorld(u, v, out float wx, out float wz);
            Assert.Equal(wx / Circ, Share(x + (u * w)), 0.0005f);
            Assert.Equal((wz / Period) + 0.5f, Share(y + (v * h)), 0.0005f);
        }
    }

    [Fact]
    public void APlaceOutside_KeepsItsDirection_TheShortWayRound()
    {
        var view = new PlanetMapViewport(Circ);
        view.Show(100f, 0f, 400f);
        Assert.False(view.ToView(11000f, 0f, out float u, out float v));
        Assert.True(u < 0f, "1100 blocks to the west, not 10900 to the east");
        Assert.Equal(0.5f, v, 0.0001f);
    }

    [Fact]
    public void ASmallBody_IsShownWhole_AtTheMost()
    {
        var view = new PlanetMapViewport(800);
        view.Show(10f, 5f, 5000f);
        Assert.Equal(800f, view.BlocksAcross);
        Assert.InRange(view.HeightShare, 0.4f, 0.5f);
    }

    private static float Share(float value) => value - MathF.Floor(value);
}
