// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4849: snow settles and thaws by the sun of the place, like the snowfall the sky shows there. The world is tuned so
/// that a storm rains at noon and snows at midnight.</summary>
public sealed class LocalSnowTests
{
    private const string Planet = "varied";
    private const int Y = 200;

    private static NpcLifeWorld World(string name)
    {
        double mean;
        using (var probe = Open(name, 0))
        {
            probe.Server.SetLocalDayFractionForTest(0.25, 0f); // neither the day's nor the night's share
            mean = probe.Server.ReferenceTemperatureForTest(0, 0);
        }

        return Open(name, 1.0 - mean);
    }

    private static NpcLifeWorld Open(string name, double warmer)
    {
        var content = TestContent.Fresh();
        content.GetPlanet(Planet)!.BaseTemperature += warmer;
        var w = new NpcLifeWorld(content, name, padHalf: 2, configure: c => c.StartPlanet = Planet);
        w.Server.SeasonsOffForTest = true;
        w.Server.SetWeatherForTest("storm");
        return w;
    }

    private static void Ground(NpcLifeWorld w, int cx)
    {
        for (int dx = -10; dx <= 10; dx++)
            for (int dz = -10; dz <= 10; dz++)
            {
                w.Server.World.SetBlock(new Vector3i(cx + dx, Y, dz), w.Block("stone"));
            }
    }

    private static void Passes(NpcLifeWorld w, int count)
    {
        for (int i = 0; i < count; i++)
        {
            w.Server.WeatherDepositPassForTest();
        }
    }

    [Fact]
    public void Snow_SettlesWhereItIsMidnight_AndThawsWhereItIsNoon()
    {
        using var w = World("snow_local");
        int here = NpcLifeWorld.Cx, there = here + (w.Server.World.Circumference / 2);
        Ground(w, here);
        Ground(w, there);

        foreach (var (noon, midnight) in new[] { (here, there), (there, here) })
        {
            w.Server.SetLocalDayFractionForTest(0.5, noon);
            Assert.False(w.Server.SnowFallsAtForTest(noon, 0));
            Assert.True(w.Server.SnowFallsAtForTest(midnight, 0));

            w.Player.State.Position = new Vector3f(noon + 0.5f, Y + 1, 0.5f);
            Passes(w, 10);
            Assert.DoesNotContain(w.Server.WeatherDepositCellsForTest, c => System.Math.Abs(c.X - noon) <= 10);

            w.Player.State.Position = new Vector3f(midnight + 0.5f, Y + 1, 0.5f);
            Passes(w, 10);
            Assert.Contains(w.Server.WeatherDepositCellsForTest, c => System.Math.Abs(c.X - midnight) <= 10 && c.Y == Y + 1);

            // The clock of the next round turns this place to noon: its drifts thaw then. Here and now they stay.
            var drifts = w.Server.WeatherDepositCellsForTest.ToList();
            w.Player.State.Position = new Vector3f(noon + 0.5f, Y + 1, 0.5f);
            Passes(w, 40);
            Assert.Equal(drifts.Count, w.Server.WeatherDepositCellsForTest.Count);

            w.Server.SetLocalDayFractionForTest(0.5, midnight);
            w.Player.State.AboardShip = true; // nobody out here: only the thaw runs
            Passes(w, 23 + (drifts.Count / 8) + 1);
            Assert.Empty(w.Server.WeatherDepositCellsForTest);
            w.Player.State.AboardShip = false;
        }
    }

    [Fact]
    public void WhereItFreezesAgain_TheRestOfTheSnowStays()
    {
        using var w = World("snow_refreeze");
        w.Player.State.AboardShip = true;
        for (int i = 0; i < 12; i++)
        {
            w.Server.World.SetBlock(new Vector3i(40 + i, Y, 0), w.Block("stone"));
            w.Server.DepositWeatherSnowForTest(40 + i, Y + 1, 0);
        }

        w.Server.SetLocalDayFractionForTest(0.5, 40);
        Passes(w, 23); // 45 warm seconds, two a pass; eight drifts go in one
        Assert.Equal(4, w.Server.WeatherDepositCellsForTest.Count);
        w.Server.SetLocalDayFractionForTest(0.0, 40);
        Passes(w, 5);
        Assert.Equal(4, w.Server.WeatherDepositCellsForTest.Count);
        w.Server.SetLocalDayFractionForTest(0.5, 40);
        Passes(w, 1);
        Assert.Empty(w.Server.WeatherDepositCellsForTest);
    }

    [Fact]
    public void TheSnowOnTheGround_AsksTheSameSunAsTheThermometer()
    {
        using var w = World("snow_hud");
        float x = w.Server.World.Circumference * 0.4f;
        float Shown(double local)
        {
            w.Server.SetLocalDayFractionForTest(local, x);
            w.Player.State.AboardShip = false;
            w.Player.State.Position = new Vector3f(x, Y, 0f);
            w.Player.Hazards.AmbientTemperatureReadAt = double.NegativeInfinity;
            return w.Server.AmbientTemperatureForTest(w.Player) - w.Server.ReferenceTemperatureForTest(x, 0);
        }

        // The place lies high, so it is colder there — by the same amount at any hour.
        float atNoon = Shown(0.5);
        Assert.All(new[] { 0.0, 0.2, 0.7, 0.9 }, t => Assert.InRange(Shown(t) - atNoon, -1f, 1f));
    }
}
