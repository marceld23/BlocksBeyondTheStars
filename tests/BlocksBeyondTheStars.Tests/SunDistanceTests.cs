// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4720: a world's day level follows its distance from the star.</summary>
public sealed class SunDistanceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_sundist_" + Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData(600, 1.10)]   // the closest a rolled planet comes
    [InlineData(670, 1.10)]   // the first orbit, Mercury
    [InlineData(1190, 1.04)]   // the second
    [InlineData(1710, 0.98)]
    [InlineData(2230, 0.92)]
    [InlineData(2750, 0.86)]
    [InlineData(3270, 0.80)]  // the sixth
    [InlineData(7850, 0.80)]  // Pluto: no dimmer than the sixth orbit
    [InlineData(0, 1.0)]      // the Guardian core stands where a star would be
    [InlineData(-5, 1.0)]
    [InlineData(double.NaN, 1.0)]
    [InlineData(double.PositiveInfinity, 1.0)]
    public void EveryOrbit_IsAStepDimmer(double distance, double level)
        => Assert.Equal(level, SunDistance.DayLevel(distance), 2);

    /// <summary>#4757: the orbits moved out, and the days stayed as bright as they were. The line runs between the first and the sixth
    /// orbit of the generator, and every rolled planet stands on the orbit of its number.</summary>
    [Fact]
    public void TheLine_RunsAlongTheOrbitsOfTheGenerator()
    {
        Assert.Equal(670f, UniverseGenerator.BaseOrbit);
        Assert.Equal(SunDistance.Near, UniverseGenerator.BaseOrbit);
        Assert.Equal(SunDistance.Far, UniverseGenerator.BaseOrbit + (5f * UniverseGenerator.OrbitStep));
        for (long seed = 1; seed <= 20; seed++)
        {
            foreach (var planet in new UniverseGenerator(seed, new WorldDescription(), TestContent.Shared).Generate().AllBodies().Where(b => b.Kind == CelestialKind.Planet))
            {
                int number = int.Parse(planet.Id[(planet.Id.LastIndexOf("-p", StringComparison.Ordinal) + 2)..], System.Globalization.CultureInfo.InvariantCulture);
                double orbit = Math.Sqrt((planet.SystemX * planet.SystemX) + (planet.SystemZ * planet.SystemZ));
                Assert.InRange(orbit, 599.9 + (520 * number), 740.1 + (520 * number));
                Assert.InRange(SunDistance.DayLevelOf(planet, _ => null, null), 1.10 - (0.06 * number) - 0.01, 1.10 - (0.06 * number) + 0.01);
            }
        }
    }

    [Theory]
    [InlineData("mercury", 1.10)]
    [InlineData("venus", 1.045)]
    [InlineData("earth", 0.987)]
    [InlineData("mars", 0.929)]
    [InlineData("jupiter", 0.80)]
    public void InSol_TheDaysAreAsBrightAsBefore(string id, double level)
    {
        var def = TestContent.Shared.FixedSystems.Single(s => s.Id == "sol");
        var body = FixedSystemBuilder.Build(def, StarSystemOrigin.Fixed, 0f, 0f, (_, name) => name).Bodies.Single(b => b.Id == "sol-" + id);
        Assert.Equal(level, SunDistance.DayLevelOf(body, _ => null, null), 0.002);
    }

    [Fact]
    public void AMoon_HasTheDayOfItsPlanet_AndAStationNone()
    {
        var planet = new CelestialBody { Id = "p", Kind = CelestialKind.Planet, SystemX = 0f, SystemZ = 3270f };
        var moon = new CelestialBody { Id = "m", Kind = CelestialKind.Moon, ParentId = "p", SystemX = 3f, SystemZ = 4f }; // rolled next to the star
        CelestialBody? Find(string id) => id == "p" ? planet : null;

        Assert.Equal(SunDistance.FarLevel, SunDistance.DayLevelOf(planet, Find, null), 3);
        Assert.Equal(SunDistance.FarLevel, SunDistance.DayLevelOf(moon, Find, null), 3);
        Assert.Equal(SunDistance.NearLevel, SunDistance.DayLevelOf(new CelestialBody { Id = "a", Kind = CelestialKind.AsteroidField, SystemX = 670f }, Find, null), 3);
        foreach (var kind in new[] { CelestialKind.SpaceStation, CelestialKind.Wreck, CelestialKind.DebrisField })
        {
            Assert.Equal(1f, SunDistance.DayLevelOf(new CelestialBody { Id = "s", Kind = kind, ParentId = "p", SystemX = 3270f }, Find, null));
        }

        Assert.Equal(1f, SunDistance.DayLevelOf(null, Find, null));
    }

    [Fact]
    public void TheStartPlanet_IsNeverDimmer_ButMayBeBrighter()
    {
        var far = new CelestialBody { Id = "p", Kind = CelestialKind.Planet, SystemX = 3270f };
        var near = new CelestialBody { Id = "p", Kind = CelestialKind.Planet, SystemX = 670f };
        Assert.Equal(1f, SunDistance.DayLevelOf(far, _ => null, "p"));
        Assert.Equal(SunDistance.NearLevel, SunDistance.DayLevelOf(near, _ => null, "p"), 3);
    }

    /// <summary>The server sets it with the star colour on every world it loads: the start world, and one travelled to.</summary>
    [Fact]
    public void EveryWorldTravelledTo_CarriesItsOwnLevel()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "sun"));
        var config = new ServerConfig { WorldName = "sun", Seed = 1, AutoSaveIntervalMinutes = 9999 }.Lean();
        var server = new SvGameServer(config, TestContent.Shared, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        Assert.True(server.DayLevel >= 1f, "the start planet is never dimmer");

        var pilot = server.AddLocalPlayer("Pilot");
        var target = server.Galaxy.AllBodies().First(b => b.Kind == CelestialKind.Planet && b.Id != pilot.CurrentLocationId
            && SunDistance.DayLevelOf(b, server.Galaxy.FindBody, null) < 0.95f);
        float expected = SunDistance.DayLevelOf(target, server.Galaxy.FindBody, server.StartBodyIdForTest);
        server.Ship.Modules.Add("jump_generator");
        server.Travel("Pilot", target.Id);

        Assert.Equal(target.Id, pilot.CurrentLocationId);
        Assert.Equal(expected, server.DayLevel);
        Assert.InRange(server.DayLevel, SunDistance.FarLevel, 0.95f);
    }

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }
}
