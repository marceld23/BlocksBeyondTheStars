// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Generation 59 is untouched by the restaurant (#4592, terrain generation 60): the city plans of the fifth kits, the whole
/// cast of a real generation-59 world with a city, and the metropolises of a generation-59 Earth come out exactly as they
/// did before the restaurant's modules and kits were in the data. Every number here was taken from the data without them.
/// </summary>
public sealed class RestaurantGenerationPinTests : IDisposable
{
    private const int Before = WorldDescription.LandscapeCharacterGeneration;
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_restpin_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly ITestOutputHelper _out;

    public RestaurantGenerationPinTests(ITestOutputHelper output) => _out = output;

    public void Dispose()
    {
        _repos.ForEach(r => r.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    /// <summary>An integer-only hill (no trigonometry: a pinned hash must not hang on a platform's last float bit).</summary>
    private static int Steps(int x, int z) => 64 + (((x * 7) + (z * 3)) / 11 % 5) - (((x + (2 * z)) / 17) % 3);

    /// <summary>FNV-1a, 64 bit, over UTF-8 text.</summary>
    private static ulong Fnv(string text)
    {
        ulong h = 14695981039346656037UL;
        foreach (byte b in Encoding.UTF8.GetBytes(text))
        {
            h = unchecked((h ^ b) * 1099511628211UL);
        }

        return h;
    }

    [Theory]
    [InlineData("city_grown_5", 0x3C2F722E75DDC221UL)]
    [InlineData("city_grid_5", 0x11F87A9153BF0163UL)]
    public void ACityPlanOfGeneration59_IsWhatItWasBeforeTheRestaurant(string kit, ulong expected)
    {
        var text = new StringBuilder();
        for (long seed = 1; seed <= 6; seed++)
        {
            text.Append(SettlementPlanner.Plan(new SettlementPlanRequest
            {
                Tier = "city",
                Seed = seed * 7919,
                Kit = Content.KitByKey(kit)!,
                Pool = Pool,
                Ground = Steps,
                WaterSide = (int)(seed % 5) - 1,
                Revision = SettlementPlan.RevisionFor(Before),
            }).Serialize()).Append('\n');
        }

        ulong now = Fnv(text.ToString());
        _out.WriteLine($"{kit}: 0x{now:X16}UL");
        Assert.Equal(expected, now);
    }

    private SvGameServer Boot(string world, string planet, long seed, Action<ServerConfig>? configure = null)
    {
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = seed,
            StartPlanet = planet,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            LandmarkChance = 0.0,
            Rules = new GameRules { AdminCheats = true, AllowCheatsInSurvival = true },
        };
        config.World.TerrainGeneration = Before;
        configure?.Invoke(config);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var server = new SvGameServer(config, Content, new RecordingTransport(), repo);
        server.Start();
        return server;
    }

    /// <summary>Every NPC's id, place, role, job, theme, nameplate, name, prop, look, spots, bed, seat and keys, in spawn
    /// order, of a real world whose start planet has a city.</summary>
    [Fact]
    public void TheCastOfAGeneration59City_IsWhatItWasBeforeTheRestaurant()
    {
        var server = Boot("cast_59", "meadowlands", 1, c => c.World.Settlements = Frequency.Frequent);
        try
        {
            Assert.Contains(server.SettlementInstancesForTest, s => s.Tier == "city" && !s.Ruined);
            var lines = server.NpcFingerprintForTest();
            string pin = $"{lines.Count}|{Fnv(string.Join("\n", lines)):X16}";
            _out.WriteLine("cast: " + pin + " tiers " + string.Join(",", server.SettlementInstancesForTest.Select(s => s.Tier)));
            Assert.Equal("158|0F95003C8DD1F318", pin);
        }
        finally
        {
            server.Stop();
        }
    }

    /// <summary>Every metropolis record: its kit, its district map and the module per district.</summary>
    [Fact]
    public void AGeneration59Earth_PlansItsMetropolisesExactlyAsBefore()
    {
        var server = Boot("earth_59", "rocky", 4242);
        try
        {
            if (!server.Galaxy.Systems.Any(s => s.Id == "sol"))
            {
                var admin = server.AddLocalPlayer("Ada");
                admin.State.Role = PlayerRole.WorldAdmin;
                server.HandleForTest(admin, new AdminCommandIntent { Command = "reveal_system", StringArg = "sol" });
            }

            Assert.True(server.VisitBodyForTest("sol-earth"));
            var cities = server.PlacementRecordsForTest.Where(r => r.Kind == "settlement" && r.Index >= SvGameServer.CityPlaceIndexBase
                                                                   && r.Index < SvGameServer.CityPlaceIndexBase + 100).OrderBy(r => r.Index).ToList();
            Assert.Equal(9, cities.Count);
            Assert.All(cities, r => Assert.Equal(SvGameServer.EarthCityPoliceKit, r.Kit));
            string plan = string.Join("\n", cities.Select(r => r.Index.ToString(CultureInfo.InvariantCulture) + "|" + r.Kit + "|" + r.KitLayout + "|"
                + string.Join(",", r.Composition ?? new List<string>())));
            _out.WriteLine($"earth: 0x{Fnv(plan):X16}UL");
            Assert.Equal(0xB4986DA3AB318BEFUL, Fnv(plan));
        }
        finally
        {
            server.Stop();
        }
    }
}
