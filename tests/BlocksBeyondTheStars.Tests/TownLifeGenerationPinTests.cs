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
/// Generation 62 is untouched by the town life (#4681-#4684, terrain generation 63): the plans of the seventh city kits and of
/// the third town, village and hamlet kits, the whole cast of a real generation-62 world, and the metropolises of a
/// generation-62 Earth come out exactly as they did before the school, the scrapyard, the fire station and the family houses
/// were in the data. Every number here was taken from the code and the data without them.
/// </summary>
public sealed class TownLifeGenerationPinTests : IDisposable
{
    private const int Before = WorldDescription.TownLifeGeneration - 1;
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_townlifepin_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly ITestOutputHelper _out;

    public TownLifeGenerationPinTests(ITestOutputHelper output) => _out = output;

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
    [InlineData("city_grown_7", "city", 0x7F8F56E3EDAFD0DBUL)]
    [InlineData("city_grid_7", "city", 0x0CF293C6367E9A79UL)]
    [InlineData("town_grown_3", "town", 0xBF3132ABEEB963AEUL)]
    [InlineData("town_grid_3", "town", 0xF5D9152AD49C41D4UL)]
    [InlineData("village_grown_3", "village", 0xF6CB43C0248C6754UL)]
    [InlineData("hamlet_grid_3", "hamlet", 0x49CA6E8144BE191CUL)]
    public void APlanOfGeneration62_IsWhatItWasBeforeTheTownLife(string kit, string tier, ulong expected)
    {
        var text = new StringBuilder();
        for (long seed = 1; seed <= 6; seed++)
        {
            text.Append(SettlementPlanner.Plan(new SettlementPlanRequest
            {
                Tier = tier,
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
    /// order, of a real world whose start planet has a city. The repaired Guardian of a police station (#4741) is the one
    /// newcomer; it comes last, with an id and a generator of its own, so everybody else is who they were.</summary>
    [Fact]
    public void TheCastOfAGeneration62World_IsWhatItWasBeforeTheTownLife()
    {
        var server = Boot("cast_62", "meadowlands", 1, c => c.World.Settlements = Frequency.Frequent);
        try
        {
            Assert.Contains(server.SettlementInstancesForTest, s => s.Tier == "city" && !s.Ruined);
            var guardians = server.RepairedGuardiansForTest.Select(g => g.Id.ToString(CultureInfo.InvariantCulture) + "|").ToList();
            var lines = server.NpcFingerprintForTest().Where(l => !guardians.Exists(g => l.StartsWith(g, StringComparison.Ordinal))).ToList();
            string pin = $"{lines.Count}|{Fnv(string.Join("\n", lines)):X16}";
            _out.WriteLine("cast: " + pin + " tiers " + string.Join(",", server.SettlementInstancesForTest.Select(s => s.Tier)));
            Assert.Equal("161|01BD8D88270AFD9B", pin);
            Assert.Single(guardians);
        }
        finally
        {
            server.Stop();
        }
    }

    /// <summary>Every metropolis record: its kit, its district map and the module per district.</summary>
    [Fact]
    public void AGeneration62Earth_PlansItsMetropolisesExactlyAsBefore()
    {
        var server = Boot("earth_62", "rocky", 4242);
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
            Assert.All(cities, r => Assert.Equal(SvGameServer.EarthCityImplantShopKit, r.Kit));
            string plan = string.Join("\n", cities.Select(r => r.Index.ToString(CultureInfo.InvariantCulture) + "|" + r.Kit + "|" + r.KitLayout + "|"
                + string.Join(",", r.Composition ?? new List<string>())));
            _out.WriteLine($"earth: 0x{Fnv(plan):X16}UL");
            Assert.Equal(0xDAD6152AE3DD5DF9UL, Fnv(plan));
        }
        finally
        {
            server.Stop();
        }
    }
}
