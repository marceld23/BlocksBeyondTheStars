// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
/// The town life in real generation-63 worlds (#4681-#4684): children live in every planned settlement that stands, and
/// Earth's metropolises compose from <c>city_earth_6</c> — children's beds beside the notice house and the inn of every one, a school, a scrapyard and a
/// fire station in about half, the older districts about as often as before. The plans are in <see cref="TownLifePlanTests"/>.
/// </summary>
public sealed class TownLifeWorldTests : IDisposable
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_townlife_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly ITestOutputHelper _out;

    public TownLifeWorldTests(ITestOutputHelper output) => _out = output;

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
        config.World.TerrainGeneration = WorldDescription.TownLifeGeneration;
        configure?.Invoke(config);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var server = new SvGameServer(config, Content, new RecordingTransport(), repo);
        server.Start();
        return server;
    }

    /// <summary>The children per settlement (the fingerprint's settlement and look).</summary>
    private static Dictionary<string, int> Children(SvGameServer server)
        => server.NpcFingerprintForTest().Select(l => l.Split('|')).Where(f => f[12] == SvGameServer.ChildLook)
            .GroupBy(f => f[1]).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

    [Fact]
    public void EveryPlannedSettlementOfANewWorld_HasChildrenLivingInIt()
    {
        var server = Boot("kids", "meadowlands", 1, c => c.World.Settlements = Frequency.Frequent);
        try
        {
            var planned = server.PlacementRecordsForTest.Where(r => r.Kind == "settlement" && r.Plan.Length > 0).Select(r => r.Name).ToHashSet(StringComparer.Ordinal);
            var places = server.SettlementInstancesForTest.Where(s => !s.Ruined && planned.Contains(s.Name)).ToList();
            Assert.Contains(places, s => s.Tier == "city"); // this seed's world holds one
            var children = Children(server);
            foreach (var s in places)
            {
                int beds = s.Markers.Count(m => m.Type == SettlementPlanBaker.ChildMarker);
                _out.WriteLine($"{s.Name} ({s.Tier}): {beds} children's beds, {children.GetValueOrDefault(s.Name)} children");
                Assert.True(children.GetValueOrDefault(s.Name) > 0, $"{s.Name} ({s.Tier}) has no children");
            }
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public void AGeneration63Earth_HasFamiliesInEveryMetropolis_AndTheTownLifeInAboutHalf()
    {
        var server = Boot("earth_63", "rocky", 4242);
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
            var children = Children(server);
            foreach (var r in cities)
            {
                Assert.Equal(SvGameServer.EarthCityTownLifeKit, r.Kit);
                Assert.Single(r.Composition!, k => k == "earth_notice_house_2");
                Assert.Single(r.Composition!, k => k == "earth_inn_2");
                int beds = Assert.Single(server.SettlementInstancesForTest, s => s.Name == r.Name).Markers.Count(m => m.Type == SettlementPlanBaker.ChildMarker);
                _out.WriteLine($"{r.Name}: {beds} children's beds, {children.GetValueOrDefault(r.Name)} children; "
                    + string.Join(" ", r.Composition!.Where(k => k is "earth_school_1" or "earth_scrapyard_1" or "earth_fire_station_1")));
                Assert.True(beds >= 6, $"{r.Name}: {beds} children's beds");
                Assert.True(children.GetValueOrDefault(r.Name) > 0, $"{r.Name} has no children");
            }

            AssertShares(server);
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public void TheTownLifeKitOfEarth_IsTheOneBefore_WithFamilies_AndThreeRandomDistrictsMore()
    {
        var before = Content.KitByKey(SvGameServer.EarthCityImplantShopKit)!;
        var kit = Content.KitByKey(SvGameServer.EarthCityTownLifeKit)!;
        Assert.True(kit.PinOnly);
        Assert.Equal(new[] { "sol_earth" }, kit.PlanetTypes);
        Assert.Equal(WorldDescription.TownLifeGeneration, kit.MinTerrainGeneration);
        Assert.Equal((before.Kind, before.Tier, before.Grid, before.DistrictSize, before.Street), (kit.Kind, kit.Tier, kit.Grid, kit.DistrictSize, kit.Street));
        string Entry(KitEntry e) => $"{e.Module}|{e.Min}|{e.Max}|{e.Required}";
        Assert.Equal(before.Entries.Select(Entry).Select(e => e.Replace("earth_notice_house_1", "earth_notice_house_2", StringComparison.Ordinal)
            .Replace("earth_inn_1", "earth_inn_2", StringComparison.Ordinal)), kit.Entries.Take(before.Entries.Count).Select(Entry));
        Assert.Equal(new[] { "earth_school_1|0|1|False", "earth_scrapyard_1|0|1|False", "earth_fire_station_1|0|1|False" },
            kit.Entries.Skip(before.Entries.Count).Select(Entry));

        // The buildings stand in their districts with a door sign, a keeper's post and no block that works.
        foreach (var (key, function, keeper) in new[]
        {
            ("earth_school_1", CityPosts.SchoolFunction, CityPosts.Teacher),
            ("earth_scrapyard_1", CityPosts.ScrapyardFunction, CityPosts.ScrapDealer),
            ("earth_fire_station_1", CityPosts.FireStationFunction, CityPosts.Firefighter),
        })
        {
            var t = Assert.Single(Pool, m => m.Key == key);
            Assert.Single(t.Cells, c => c.Kind == "marker" && c.Id == keeper);
            Assert.Single(t.Cells, c => c.Kind == "marker" && c.Id == "sign" && c.Config == $"fn={function};side=0");
            Assert.Equal(4, FamilyHouses.ChildBeds(t)); // two family houses behind it
        }
    }

    /// <summary>Over 200 world seeds times the nine cities: the share of the cities per district, before and now, never more than
    /// one of a city building.</summary>
    private void AssertShares(SvGameServer server)
    {
        var before = SharesOf(server, SvGameServer.EarthCityImplantShopKit);
        var now = SharesOf(server, SvGameServer.EarthCityTownLifeKit);
        foreach (var (district, share) in now.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            _out.WriteLine($"{district}: {share:P1} (before {before.GetValueOrDefault(district):P1})");
        }

        Assert.Equal((1.0, 1.0), (Math.Round(now["earth_notice_house_2"], 6), Math.Round(now["earth_inn_2"], 6)));
        Assert.InRange(now["earth_school_1"], 0.45, 0.75);
        Assert.InRange(now["earth_fire_station_1"], 0.35, 0.65);
        Assert.InRange(now["earth_scrapyard_1"], 0.35, 0.65);
        foreach (string older in new[] { "earth_civic_square_1", "earth_pharmacy_1", "earth_garage_1", "earth_police_1", "earth_restaurant_1", "earth_implant_shop_1" })
        {
            Assert.True(now[older] >= before[older] - 0.03, $"{older}: {before[older]:P1} -> {now[older]:P1}");
        }
    }

    private static Dictionary<string, double> SharesOf(SvGameServer server, string kitKey)
    {
        const int Seeds = 200;
        var kit = Content.KitByKey(kitKey)!;
        int cities = Content.PlacesFor("sol_earth")!.OfKind(PlaceListKinds.City).Count();
        var hits = new Dictionary<string, double>(StringComparer.Ordinal);
        for (long seed = 1; seed <= Seeds; seed++)
        {
            for (int city = 0; city < cities; city++)
            {
                var (layout, placeSeed, _) = server.MetroLayoutForTest(city, seed);
                foreach (var g in CityGenerator.AssignKitDistricts(layout, kit, Pool, placeSeed).Where(k => k.Length > 0).GroupBy(k => k))
                {
                    int max = Assert.Single(kit.Entries, e => e.Module == g.Key).Max;
                    Assert.True(g.Count() <= max, $"seed {seed}, city {city}: {g.Count()} x {g.Key}");
                    hits[g.Key] = hits.GetValueOrDefault(g.Key) + (1.0 / (cities * Seeds));
                }
            }
        }

        return hits;
    }
}
