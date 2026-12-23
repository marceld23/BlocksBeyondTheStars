// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4549/#4556: the running server's side of the landscape character — the start planet, what a body is told to be before
/// anybody lands, and that the loaded world is exactly that.</summary>
public sealed class LandscapeServerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_landscape_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private SvGameServer NewServer(string name, int generation, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig { WorldName = name, Seed = 11, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        config.World.TerrainGeneration = generation;
        var server = new SvGameServer(config, TestContent.Shared, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    [Fact]
    public void TheStartPlanet_IsAverage_AndItsGroundIsWhatTheMapSays()
    {
        var server = NewServer("start", WorldDescription.CurrentTerrainGeneration, out var repo);
        using (repo)
        {
            var told = server.LandscapeForTest(server.ActiveLocationId);
            Assert.NotEqual(LandscapeKind.None, told);
            Assert.Equal(LandscapeLevel.Average, LandscapeKinds.LevelOf(told));
            Assert.Equal(told, server.World.Generator.LandscapeOf(server.World.Planet));
            Assert.True(server.World.Generator.OnStartBody);
        }
    }

    [Fact]
    public void TheGalaxy_HoldsCalmAverageAndExcitingWorlds_AndStationsHaveNone()
    {
        var server = NewServer("galaxy", WorldDescription.CurrentTerrainGeneration, out var repo);
        using (repo)
        {
            var bodies = server.Galaxy.Systems.SelectMany(s => s.Bodies).ToList();
            var kinds = bodies.Where(b => b.Kind == CelestialKind.Planet).Select(b => server.LandscapeForTest(b.Id)).Where(k => k != LandscapeKind.None).ToList();
            foreach (var level in Enum.GetValues<LandscapeLevel>())
            {
                Assert.Contains(kinds, k => LandscapeKinds.LevelOf(k) == level);
            }

            Assert.All(bodies.Where(b => b.Kind is CelestialKind.SpaceStation or CelestialKind.AsteroidField),
                b => Assert.Equal(LandscapeKind.None, server.LandscapeForTest(b.Id)));
        }
    }

    [Fact]
    public void TheOverviewCard_NamesTheLandscape_AndAnOlderSaveKeepsItsWords()
    {
        foreach (int generation in new[] { WorldDescription.CurrentTerrainGeneration, WorldDescription.LandscapeCharacterGeneration - 1 })
        {
            var server = NewServer("card" + generation, generation, out var repo);
            using (repo)
            {
                var body = server.Galaxy.Systems.SelectMany(s => s.Bodies).First(b => b.Kind == CelestialKind.Planet
                    && TestContent.Shared.GetPlanet(b.PlanetType ?? string.Empty) is { Landscapes.Count: > 0, SandSeaShare: 0.0 });
                string terrain = server.BodyOverviewForTest(body.Id).Single(r => r.Topic == "terrain").ValueKey;
                Assert.Equal(generation >= WorldDescription.LandscapeCharacterGeneration
                    ? LandscapeKinds.NameKeyOf(server.LandscapeForTest(body.Id)) : terrain, terrain);
                Assert.Equal(generation >= WorldDescription.LandscapeCharacterGeneration, terrain.StartsWith("landscape.", StringComparison.Ordinal));
            }
        }
    }
}
