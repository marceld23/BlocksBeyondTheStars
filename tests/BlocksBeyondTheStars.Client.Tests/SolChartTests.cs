// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4726: Sol itself on the travel chart and in the cockpit hologram. Real distances put Mercury on the star, Venus right behind
/// it, Vesta's ring on Ceres' and the Earth's Moon on Venus' orbit; the dots took their colour from the type's name.
/// </summary>
public sealed class SolChartTests
{
    private static readonly string[] SunOrder =
        { "mercury", "venus", "earth", "mars", "vesta", "ceres", "jupiter", "saturn", "uranus", "neptune", "pluto" };

    private static readonly NetBody[] Sol = FixedSystemBuilder
        .Build(TestContent.Shared.FixedSystems.Single(f => f.Id == "sol"), StarSystemOrigin.Fixed, 0f, 0f, (_, name) => name)
        .Bodies.Select(b => new NetBody
        {
            Id = b.Id,
            Name = b.Name,
            Kind = b.Kind.ToString(),
            PlanetType = b.PlanetType,
            SystemX = b.SystemX,
            SystemZ = b.SystemZ,
            ParentId = b.ParentId,
            OrbitPeriodDays = b.OrbitPeriodDays,
            VisibleDiameter = b.Fixed!.VisibleDiameter,
            Circumference = b.Fixed.Circumference,
        }).ToArray();

    /// <summary>Both charts, seen from space, from three planets and from the Moon.</summary>
    public static TheoryData<bool, string> Views()
    {
        var data = new TheoryData<bool, string>();
        foreach (string at in new[] { "", "sol-mercury", "sol-earth", "sol-moon", "sol-jupiter" })
        {
            data.Add(false, at);
            data.Add(true, at);
        }

        return data;
    }

    // The travel chart mirrors SystemMapWidget: a 380-unit square, a 10-unit rim, 12-unit dots (18 for the body you are on, half
    // again as big for a giant), a 7-unit halo.
    private static OrreryLayout Lay(bool hologram, string at)
        => hologram
            ? SystemOrreryLayout.Layout(Sol, HoloSystemMap.ChartHalf, HoloSystemMap.MarkerPad, b => HoloSystemMap.DotRadius(b, at),
                HoloSystemMap.Spacing, b => HoloSystemMap.DotRadius(b, null))
            : SystemOrreryLayout.Layout(Sol, 180f, 7f, b => TravelDot(b, at), OrbitSpacing.TravelChart, b => TravelDot(b, string.Empty));

    private static float TravelDot(NetBody b, string at) => (b.Id == at ? 9f : 6f) * (BodySize.LooksGiant(b) ? 1.5f : 1f);

    private static float FromStar(OrreryMarker m) => MathF.Sqrt((m.X * m.X) + (m.Y * m.Y));

    private static float Apart(OrreryMarker a, OrreryMarker b)
        => MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

    [Theory]
    [MemberData(nameof(Views))]
    public void EveryPlanetStandsClearOfTheStarAndOfItsNeighbours_InTheRealOrder_WithItsRing(bool hologram, string at)
    {
        var layout = Lay(hologram, at);
        float star = hologram ? HoloSystemMap.StarRadius : OrbitSpacing.TravelChart.StarRadius;
        float half = hologram ? HoloSystemMap.ChartHalf : 180f;
        var by = layout.Markers.ToDictionary(m => m.Id);
        var planets = SunOrder.Select(id => by["sol-" + id]).ToArray();

        Assert.True(FromStar(planets[0]) >= star + planets[0].DotRadius + 1f, $"Mercury at {FromStar(planets[0])}");
        for (int i = 0; i < planets.Length; i++)
        {
            var body = Sol[planets[i].Index];
            float r = FromStar(planets[i]), real = MathF.Sqrt((body.SystemX * body.SystemX) + (body.SystemZ * body.SystemZ));
            Assert.Equal(r, planets[i].RingRadius, 0.01f);
            Assert.Equal(body.SystemX / real, planets[i].X / r, 1e-3f); // the real direction
            Assert.Equal(body.SystemZ / real, planets[i].Y / r, 1e-3f);
            Assert.True(r + planets[i].DotRadius <= half, $"{body.Name} reaches {r + planets[i].DotRadius} of {half}");
            if (i == 0)
            {
                continue;
            }

            // The two could stand in one line from the star and still not touch, unless one of them is highlighted.
            float gap = r - FromStar(planets[i - 1]);
            bool marked = body.Id == at || planets[i - 1].Id == at;
            float need = marked ? Math.Max(planets[i].DotRadius, planets[i - 1].DotRadius) : planets[i].DotRadius + planets[i - 1].DotRadius;
            Assert.True(gap >= need, $"{body.Name} is {gap} outside {planets[i - 1].Id}, needs {need}");
        }

        Assert.True(layout.Spread);
        Assert.True(planets.Min(p => p.DotRadius) >= (hologram ? 1.5f : 4f), "the dots got too small to see");
    }

    [Theory]
    [MemberData(nameof(Views))]
    public void EveryMoonStandsBesideItsOwnPlanet_AndOnNoOtherOrbit(bool hologram, string at)
    {
        var layout = Lay(hologram, at);
        float star = hologram ? HoloSystemMap.StarRadius : OrbitSpacing.TravelChart.StarRadius;
        var planets = layout.Markers.Where(m => !m.IsSatellite).ToArray();
        var moons = layout.Markers.Where(m => m.IsSatellite).ToArray();
        Assert.Equal(10, moons.Length);
        foreach (var moon in moons)
        {
            var host = planets.Single(p => p.Id == moon.HostId);
            Assert.Equal(Sol[moon.Index].ParentId, host.Id);
            float apart = Apart(moon, host);
            Assert.True(apart > host.DotRadius + moon.DotRadius, $"{moon.Id} touches {host.Id}");
            Assert.All(planets.Where(p => p.Id != host.Id), p =>
            {
                Assert.True(apart < Apart(moon, p), $"{moon.Id} stands nearer to {p.Id} than to {host.Id}");
                Assert.True(Math.Abs(FromStar(moon) - FromStar(p)) > moon.DotRadius * 0.4f, $"{moon.Id} stands on the orbit of {p.Id}");
            });
            Assert.True(FromStar(moon) > star + moon.DotRadius, $"{moon.Id} stands on the star");
            Assert.True(moon.Id == at || moon.DotRadius < planets.Min(p => p.Id == at || p.Id == "sol-vesta" || p.Id == "sol-ceres" ? 99f : p.DotRadius),
                $"{moon.Id} is as big as a planet");
        }
    }

    [Fact]
    public void WhileTheHologramTravels_NoTwoPlanetsOfSolEverTouch()
    {
        var map = HoloSystemMap.Build(Sol, null);
        var at = new (float X, float Y)[map.Bodies.Count];
        for (float t = 0f; t < 600f; t += 0.5f)
        {
            for (int k = 0; k < at.Length; k++)
            {
                map.PositionAt(k, t, out at[k].X, out at[k].Y);
            }

            for (int a = 0; a < at.Length; a++)
            {
                for (int b = a + 1; b < at.Length; b++)
                {
                    if (map.Bodies[a].Host < 0 && map.Bodies[b].Host < 0)
                    {
                        float dx = at[a].X - at[b].X, dy = at[a].Y - at[b].Y;
                        Assert.True(MathF.Sqrt((dx * dx) + (dy * dy)) > map.Bodies[a].DotRadius + map.Bodies[b].DotRadius,
                            $"{map.Bodies[a].Id} and {map.Bodies[b].Id} touch at second {t}");
                    }
                }
            }
        }
    }

    [Fact]
    public void PickingAnotherBody_MovesNoPlanetOfSolVisibly()
    {
        var rest = Lay(false, string.Empty);
        foreach (var picked in Sol)
        {
            var layout = Lay(false, picked.Id);
            for (int i = 0; i < rest.Markers.Count; i++)
            {
                if (!rest.Markers[i].IsSatellite)
                {
                    Assert.True(Apart(rest.Markers[i], layout.Markers[i]) < 4.5f, $"{rest.Markers[i].Id} jumps when {picked.Id} is picked");
                }
            }
        }
    }

    [Fact]
    public void SolsBodiesHaveTheirRealColours()
    {
        static (int R, int G, int B) Of(string id)
        {
            Assert.True(BodyChartColours.TryGet("sol_" + id, out int rgb), $"no colour for {id}");
            return (rgb >> 16, (rgb >> 8) & 255, rgb & 255);
        }

        Assert.All(Sol, b => Of(b.PlanetType!["sol_".Length..]));

        var earth = Of("earth");
        Assert.True(earth.B > earth.G + 60 && earth.G > earth.R + 40, $"Earth is not blue: {earth}");
        var neptune = Of("neptune");
        Assert.True(neptune.B > neptune.R + 100 && neptune.B > neptune.G + 100, $"Neptune is not deep blue: {neptune}");
        var mars = Of("mars");
        Assert.True(mars.R > mars.G + 80 && mars.R > mars.B + 80, $"Mars is not red: {mars}");
        foreach (string grey in new[] { "mercury", "moon", "vesta", "ceres", "charon" })
        {
            var c = Of(grey);
            Assert.True(Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) <= 24, $"{grey} is not grey: {c}");
        }

        // A world wrapped in cloud shows its clouds in the flight view; the chart shows the same colour.
        foreach (string id in new[] { "venus", "jupiter", "saturn", "titan", "uranus", "neptune" })
        {
            Assert.True(BodyChartColours.TryGet("sol_" + id, out int rgb));
            Assert.Equal(TestContent.Shared.GetPlanet("sol_" + id)!.CloudColor, rgb);
        }

        Assert.False(BodyChartColours.TryGet("rocky", out _)); // rolled types keep the charts' rules
        Assert.False(BodyChartColours.TryGet(null, out _));
    }
}
