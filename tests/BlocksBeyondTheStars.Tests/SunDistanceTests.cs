// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4720: a world's day level follows its distance from the star.</summary>
public sealed class SunDistanceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_sundist_" + Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData(350, 1.10)]   // the closest a rolled planet comes
    [InlineData(420, 1.10)]   // the first orbit, Mercury
    [InlineData(940, 1.04)]   // the second
    [InlineData(1460, 0.98)]
    [InlineData(1980, 0.92)]
    [InlineData(2500, 0.86)]
    [InlineData(3020, 0.80)]  // the sixth
    [InlineData(7600, 0.80)]  // Pluto: no dimmer than the sixth orbit
    [InlineData(0, 1.0)]      // the Guardian core stands where a star would be
    [InlineData(-5, 1.0)]
    [InlineData(double.NaN, 1.0)]
    [InlineData(double.PositiveInfinity, 1.0)]
    public void EveryOrbit_IsAStepDimmer(double distance, double level)
        => Assert.Equal(level, SunDistance.DayLevel(distance), 2);

    [Fact]
    public void AMoon_HasTheDayOfItsPlanet_AndAStationNone()
    {
        var planet = new CelestialBody { Id = "p", Kind = CelestialKind.Planet, SystemX = 0f, SystemZ = 3020f };
        var moon = new CelestialBody { Id = "m", Kind = CelestialKind.Moon, ParentId = "p", SystemX = 3f, SystemZ = 4f }; // rolled next to the star
        CelestialBody? Find(string id) => id == "p" ? planet : null;

        Assert.Equal(SunDistance.FarLevel, SunDistance.DayLevelOf(planet, Find, null), 3);
        Assert.Equal(SunDistance.FarLevel, SunDistance.DayLevelOf(moon, Find, null), 3);
        Assert.Equal(SunDistance.NearLevel, SunDistance.DayLevelOf(new CelestialBody { Id = "a", Kind = CelestialKind.AsteroidField, SystemX = 420f }, Find, null), 3);
        foreach (var kind in new[] { CelestialKind.SpaceStation, CelestialKind.Wreck, CelestialKind.DebrisField })
        {
            Assert.Equal(1f, SunDistance.DayLevelOf(new CelestialBody { Id = "s", Kind = kind, ParentId = "p", SystemX = 3020f }, Find, null));
        }

        Assert.Equal(1f, SunDistance.DayLevelOf(null, Find, null));
    }

    [Fact]
    public void TheStartPlanet_IsNeverDimmer_ButMayBeBrighter()
    {
        var far = new CelestialBody { Id = "p", Kind = CelestialKind.Planet, SystemX = 3020f };
        var near = new CelestialBody { Id = "p", Kind = CelestialKind.Planet, SystemX = 420f };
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
