// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #2745: the travel screen's small system chart draws the REAL system, laid out like the flight chart (#623) — checked
/// against real generated systems: every dot on the chart, every orbit ring through its dot, every planet in the
/// direction the flight chart puts it and at its real distance unless its orbit could not be read there (#4726), moons (and stations over a planet) outside their planet's dot, and the same chart
/// for the same bodies.
/// </summary>
public sealed class SystemOrreryLayoutTests
{
    // Mirrors SystemMapWidget: a 380-unit square, a 10-unit rim, 12-unit dots (18 for the body you are on, ×1.5 for a gas
    // giant) and a 7-unit halo.
    private const float ChartHalf = (380f * 0.5f) - 10f;
    private const float HaloPad = 7f;
    private const float Tolerance = 0.05f;

    private static float DotRadius(NetBody b, string activeId)
        => (b.Id == activeId ? 18f : 12f) * (b.PlanetType == "gas_giant" ? 1.5f : 1f) * 0.5f;

    private static NetBody ToNet(CelestialBody b) => new()
    {
        Id = b.Id,
        Name = b.Name,
        Kind = b.Kind.ToString(),
        PlanetType = b.PlanetType,
        SystemX = b.SystemX,
        SystemY = b.SystemY,
        SystemZ = b.SystemZ,
        ParentId = b.ParentId,
    };

    /// <summary>Every generated system with a planet (classic, archetype-varied and belt sweeps, like
    /// <see cref="SystemChartLayoutTests"/>), with the first planet as the body you are on.</summary>
    private static IEnumerable<(NetBody[] Bodies, string ActiveId)> RealSystems(int runs = 20)
    {
        var content = TestContent.Shared;
        for (long run = 1; run <= runs * 3; run++)
        {
            long seed = ((run - 1) % runs) + 1;
            var desc = new WorldDescription { SystemVariance = run > runs, AsteroidBelts = run > runs * 2 };
            foreach (var system in new UniverseGenerator(seed, desc, content).Generate().Systems)
            {
                var home = system.Bodies.FirstOrDefault(b => b.Kind == CelestialKind.Planet);
                if (home is not null)
                {
                    yield return (system.Bodies.Select(ToNet).ToArray(), home.Id);
                }
            }
        }
    }

    private static OrreryLayout Lay(IReadOnlyList<NetBody> bodies, string activeId)
        => SystemOrreryLayout.Layout(bodies, ChartHalf, HaloPad, b => DotRadius(b, activeId), OrbitSpacing.TravelChart, b => DotRadius(b, ""));

    private static float Hypot(float x, float y) => MathF.Sqrt((x * x) + (y * y));

    [Fact]
    public void EveryDot_AndItsHalo_StaysOnTheChart()
    {
        int checkedDots = 0;
        foreach (var (bodies, active) in RealSystems())
        {
            var layout = Lay(bodies, active);
            Assert.Equal(bodies.Length, layout.Markers.Count);
            foreach (var m in layout.Markers)
            {
                float reach = Hypot(m.X, m.Y) + m.DotRadius + HaloPad;
                Assert.True(reach <= ChartHalf + Tolerance, $"{m.Id} reaches {reach} of the chart's {ChartHalf}");
                checkedDots++;
            }
        }

        Assert.True(checkedDots > 300, $"only {checkedDots} dots checked — the sweep is not covering enough");
    }

    [Fact]
    public void OrbitRings_PassThroughTheirDots_AndOnlyStarOrbitersGetOne()
    {
        int rings = 0;
        foreach (var (bodies, active) in RealSystems())
        {
            var layout = Lay(bodies, active);
            foreach (var m in layout.Markers)
            {
                var b = bodies[m.Index];
                if (m.RingRadius <= 0f)
                {
                    continue;
                }

                Assert.True(SystemOrreryLayout.OrbitsStar(b), $"{b.Id} ({b.Kind}) circles no star but got a ring");
                Assert.Equal(Hypot(m.X, m.Y), m.RingRadius, Tolerance);
                Assert.True(SystemChartLayout.ShowRing(m.RingRadius));
                rings++;
            }

            // A belt member is covered by its band, never a ring of its own.
            foreach (var belt in layout.Belts)
            {
                Assert.True(belt.Inner <= belt.Outer);
            }
        }

        Assert.True(rings > 200, $"only {rings} orbit rings exercised");
    }

    [Fact]
    public void EveryPlanet_LiesInTheDirectionTheFlightChartPutsIt()
    {
        // The flight chart (SystemChartLayoutTests.Project) places a body other than the launch body at
        // (body − launch body) × FlightViewScale with the star at −launch body × FlightViewScale — relative to the star,
        // the body's own system position × FlightViewScale. This chart draws the same, only at its own scale.
        int planets = 0;
        foreach (var (bodies, active) in RealSystems())
        {
            var layout = Lay(bodies, active);
            foreach (var m in layout.Markers)
            {
                var b = bodies[m.Index];
                if (!SystemOrreryLayout.OrbitsStar(b) || b.Id == active)
                {
                    continue;
                }

                float fx = b.SystemX * SystemBodyLayout.FlightViewScale, fz = b.SystemZ * SystemBodyLayout.FlightViewScale;
                float flight = Hypot(fx, fz), here = Hypot(m.X, m.Y);
                Assert.Equal(fx / flight, m.X / here, 1e-3f);
                Assert.Equal(fz / flight, m.Y / here, 1e-3f); // +y on the chart = the system's +z, like the flight chart
                if (!layout.Spread)
                {
                    Assert.Equal(flight * layout.Scale, here, Tolerance); // the real distance, at the chart's scale
                }

                planets++;
            }
        }

        Assert.True(planets > 200, $"only {planets} planets checked");
    }

    /// <summary>The star orbiters at the real distances the chart showed before #4726, from the star outward, with their
    /// full-size dots. Taken from the bodies, not from what the layout made of them.</summary>
    private static List<(OrreryMarker Marker, float Real, float Dot)> Orbits(NetBody[] bodies, OrreryLayout layout)
    {
        float Size(OrreryMarker m) => DotRadius(bodies[m.Index], string.Empty);
        float pad = layout.Markers.Max(Size);
        foreach (var family in layout.Markers.Where(m => m.IsSatellite).GroupBy(m => m.HostId))
        {
            float widest = family.Max(Size), ring = Size(layout.Markers.First(m => m.Id == family.Key)) + widest + SystemOrreryLayout.SatelliteGap;
            float chord = (2f * widest) + SystemOrreryLayout.SatelliteGap;
            ring = family.Count() > 1 ? Math.Max(ring, chord / (2f * MathF.Sin(MathF.PI / family.Count()))) : ring;
            pad = Math.Max(pad, ring + widest);
        }

        var own = layout.Markers.Where(m => !m.IsSatellite).Select(m => bodies[m.Index]).ToArray();
        float scale = SystemChartLayout.FitScale(ChartHalf, own.Select(b => b.SystemX * SystemBodyLayout.FlightViewScale).ToArray(),
            own.Select(b => b.SystemZ * SystemBodyLayout.FlightViewScale).ToArray(), 0f, 0f, pad + HaloPad);
        return layout.Markers.Where(m => SystemOrreryLayout.OrbitsStar(bodies[m.Index]))
            .Select(m => (m, Hypot(bodies[m.Index].SystemX, bodies[m.Index].SystemZ) * SystemBodyLayout.FlightViewScale * scale, Size(m)))
            .OrderBy(p => p.Item2).ToList();
    }

    [Fact]
    public void AReadableSystem_KeepsItsRealDistances_AndAnyOther_ItsOrder_ClearOfTheStarAndOfItsNeighbours()
    {
        float star = OrbitSpacing.TravelChart.StarRadius;
        int kept = 0, spread = 0;
        foreach (var (bodies, _) in RealSystems())
        {
            var layout = Lay(bodies, string.Empty);
            var orbits = Orbits(bodies, layout);
            bool readable = orbits[0].Real >= star + orbits[0].Dot + OrbitSpacing.StarGap - 1e-3f;
            for (int i = 1; i < orbits.Count; i++)
            {
                // A belt counts as one orbit, with whatever circles inside its band.
                bool oneBelt = Enumerable.Range(0, layout.Belts.Count).Any(belt =>
                    orbits.Any(o => o.Marker.Belt == belt && o.Real <= orbits[i - 1].Real) && orbits.Any(o => o.Marker.Belt == belt && o.Real >= orbits[i].Real));
                readable &= oneBelt || orbits[i].Real - orbits[i - 1].Real >= Math.Max(orbits[i].Dot, orbits[i - 1].Dot) - 1e-3f;
            }

            Assert.True(readable != layout.Spread, $"{bodies[0].Id}: readable {readable}, spread {layout.Spread}");
            if (readable)
            {
                Assert.Equal(1f, layout.DotScale);
                Assert.All(orbits, o => Assert.Equal(o.Dot, o.Marker.DotRadius));
                Assert.All(orbits, o => Assert.Equal(o.Real, Hypot(o.Marker.X, o.Marker.Y), 1e-3f));
                kept++;
                continue;
            }

            spread++;
            float last = 0f;
            Assert.True(Hypot(orbits[0].Marker.X, orbits[0].Marker.Y) >= star + orbits[0].Marker.DotRadius + 1f);
            foreach (var (m, _, _) in orbits)
            {
                float r = Hypot(m.X, m.Y);
                Assert.True(r >= last - 1e-3f, $"{m.Id} lies inside its inner neighbour");
                last = r;
            }
        }

        // Most of the spread ones have their first planet's dot on the star, or an asteroid of an old world on a planet's orbit.
        Assert.InRange(kept, 250, 500);
        Assert.True(spread > 200, $"only {spread} spread systems exercised");
    }

    [Fact]
    public void PickingAnotherBody_NeverRelaysTheChart()
    {
        // Where the player is, and any body picked in the list on top of it. Only the room for the bigger dot at the rim may
        // change, which moves every orbit a little.
        foreach (var (bodies, active) in RealSystems())
        {
            var rest = Lay(bodies, string.Empty);
            var hosts = rest.Markers.Select(m => m.HostId).ToArray();
            foreach (string picked in bodies.Select(b => b.Id))
            {
                foreach (string at in new[] { string.Empty, active })
                {
                    var layout = SystemOrreryLayout.Layout(bodies, ChartHalf, HaloPad,
                        b => Math.Max(DotRadius(b, at), DotRadius(b, string.Empty) * (b.Id == picked ? 16f / 12f : 1f)), OrbitSpacing.TravelChart, b => DotRadius(b, string.Empty));
                    Assert.Equal(rest.Spread, layout.Spread);
                    Assert.Equal(rest.DotScale, layout.DotScale);
                    Assert.Equal(hosts, layout.Markers.Select(m => m.HostId));
                    for (int i = 0; i < rest.Markers.Count; i++)
                    {
                        float moved = Hypot(rest.Markers[i].X - layout.Markers[i].X, rest.Markers[i].Y - layout.Markers[i].Y);
                        Assert.True(rest.Markers[i].IsSatellite || moved < 7f, $"{rest.Markers[i].Id} moves {moved} when {picked} is picked");
                    }
                }
            }
        }
    }

    [Fact]
    public void ACrowdedChart_MovesABeltAsOneBand_AndLeavesAStationBetweenTheSameOrbits()
    {
        var bodies = new[]
        {
            new NetBody { Id = "p1", Kind = "Planet", SystemX = 300f },
            new NetBody { Id = "p2", Kind = "Planet", SystemZ = 380f },
            new NetBody { Id = "a1", Kind = "AsteroidField", SystemX = -600f },
            new NetBody { Id = "a2", Kind = "AsteroidField", SystemZ = -640f },
            new NetBody { Id = "a3", Kind = "AsteroidField", SystemX = 700f },
            new NetBody { Id = "st", Kind = "SpaceStation", SystemX = -1500f, SystemZ = -1500f },
            new NetBody { Id = "p3", Kind = "Planet", SystemX = -7000f },
        };
        var layout = Lay(bodies, string.Empty);
        var at = layout.Markers.ToDictionary(m => m.Id, m => Hypot(m.X, m.Y));
        float s = layout.Scale * SystemBodyLayout.FlightViewScale;

        Assert.True(layout.Spread);
        var belt = Assert.Single(layout.Belts);
        Assert.Equal(100f * s, belt.Outer - belt.Inner, 0.01f);
        Assert.Equal(belt.Inner, at["a1"], 0.01f);
        Assert.Equal(belt.Inner + (40f * s), at["a2"], 0.01f);
        Assert.Equal(belt.Outer, at["a3"], 0.01f);
        Assert.True(at["p1"] < at["p2"] && at["p2"] < belt.Inner && belt.Outer < at["st"] && at["st"] < at["p3"]);
        Assert.Equal(7000f * s, at["p3"], 0.01f); // the outer edge stays
    }

    [Fact]
    public void ABodyExactlyOnTheStar_StaysThere()
    {
        // The Guardian finale's world stands on the star's own point.
        var layout = Lay(new[] { new NetBody { Id = "core", Kind = "Planet" } }, "core");
        Assert.Equal(0f, Hypot(layout.Markers[0].X, layout.Markers[0].Y));
        Assert.False(layout.Spread);
    }

    [Fact]
    public void FarTooManyOrbits_StillKeepTheirOrderInsideTheChart()
    {
        var bodies = Enumerable.Range(0, 60)
            .Select(i => new NetBody { Id = $"p{i:00}", Kind = "Planet", SystemX = 1000f + (i * 5f) }).ToArray();
        var layout = Lay(bodies, string.Empty);
        for (int i = 1; i < bodies.Length; i++)
        {
            Assert.True(layout.Markers[i].X > layout.Markers[i - 1].X);
        }

        Assert.True(layout.Markers[^1].X + layout.Markers[^1].DotRadius <= ChartHalf);
    }

    [Fact]
    public void Moons_SitOutsideTheirPlanetsDot_AndNeverOnEachOther()
    {
        int moons = 0;
        foreach (var (bodies, active) in RealSystems())
        {
            var layout = Lay(bodies, active);
            var byId = layout.Markers.ToDictionary(m => m.Id);
            foreach (var m in layout.Markers)
            {
                var b = bodies[m.Index];
                if (b.Kind == "Moon")
                {
                    Assert.Equal(b.ParentId, m.HostId); // a moon is drawn beside its own planet
                    moons++;
                }

                if (!m.IsSatellite)
                {
                    continue;
                }

                var host = byId[m.HostId];
                float apart = Hypot(m.X - host.X, m.Y - host.Y);
                Assert.True(apart >= host.DotRadius + m.DotRadius + (SystemOrreryLayout.SatelliteGap * layout.DotScale) - Tolerance,
                    $"{m.Id} sits {apart} from {host.Id} — inside or touching its dot");

                foreach (var other in layout.Markers.Where(o => o.HostId == m.HostId && string.CompareOrdinal(o.Id, m.Id) > 0))
                {
                    float gap = Hypot(m.X - other.X, m.Y - other.Y);
                    Assert.True(gap >= m.DotRadius + other.DotRadius - Tolerance, $"{m.Id} and {other.Id} overlap ({gap})");
                }
            }
        }

        Assert.True(moons > 100, $"only {moons} moons checked");
    }

    [Fact]
    public void TheSameBodies_GiveTheSameChart_InAnyOrder()
    {
        foreach (var (bodies, active) in RealSystems(5))
        {
            var first = Lay(bodies, active);
            var again = Lay(bodies.Select(b => ToNetCopy(b)).ToArray(), active);
            var reversed = Lay(bodies.AsEnumerable().Reverse().ToArray(), active);
            var byId = reversed.Markers.ToDictionary(m => m.Id);
            Assert.Equal(first.Scale, again.Scale);
            Assert.Equal(first.Scale, reversed.Scale);
            for (int i = 0; i < first.Markers.Count; i++)
            {
                var m = first.Markers[i];
                Assert.Equal(m.X, again.Markers[i].X);
                Assert.Equal(m.Y, again.Markers[i].Y);
                Assert.Equal(m.X, byId[m.Id].X, 1e-4f);
                Assert.Equal(m.Y, byId[m.Id].Y, 1e-4f);
                Assert.Equal(m.HostId, byId[m.Id].HostId);
            }
        }
    }

    private static NetBody ToNetCopy(NetBody b) => new()
    {
        Id = b.Id,
        Name = b.Name,
        Kind = b.Kind,
        PlanetType = b.PlanetType,
        SystemX = b.SystemX,
        SystemZ = b.SystemZ,
        ParentId = b.ParentId,
    };

    [Fact]
    public void AStationOverAPlanet_HangsBesideIt_AFarOneKeepsItsOwnPlace_AndABeltIsOneBand()
    {
        var bodies = new[]
        {
            new NetBody { Id = "p1", Kind = "Planet", PlanetType = "rocky", SystemX = 3000f },
            new NetBody { Id = "p1-st", Kind = "SpaceStation", SystemX = 3000f, SystemZ = 400f },         // its dot touches the planet's, highlighted or not
            new NetBody { Id = "far-st", Kind = "SpaceStation", SystemX = -1500f, SystemZ = -1500f },     // nobody near
            new NetBody { Id = "a1", Kind = "AsteroidField", SystemZ = 5000f },
            new NetBody { Id = "a2", Kind = "AsteroidField", SystemX = 5000f * 0.6f, SystemZ = -5000f * 0.8f },
            new NetBody { Id = "a3", Kind = "AsteroidField", SystemX = -5100f },
        };

        var layout = Lay(bodies, "p1");
        var byId = layout.Markers.ToDictionary(m => m.Id);

        Assert.Equal("p1", byId["p1-st"].HostId);
        Assert.Equal(string.Empty, byId["far-st"].HostId);
        float s = layout.Scale * SystemBodyLayout.FlightViewScale;
        Assert.Equal(-1500f * s, byId["far-st"].X, Tolerance);
        Assert.Equal(-1500f * s, byId["far-st"].Y, Tolerance);

        var belt = Assert.Single(layout.Belts);
        Assert.Equal(5000f * s, belt.Inner, 0.5f);
        Assert.Equal(5100f * s, belt.Outer, 0.5f);
        Assert.All(new[] { "a1", "a2", "a3" }, id => Assert.Equal(0f, byId[id].RingRadius));
        Assert.True(byId["p1"].RingRadius > 0f);
    }
}
