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
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.Tests.Helpers;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The city buildings in Earth's metropolises (#4220): three districts (tools/gen_earth_city_modules.py) carry the city
/// modules' Bürgerhaus with the clock tower, the pharmacy and the tuning garage; the kit <c>city_earth_2</c> draws each into
/// about half to three quarters of the nine cities; a world of generation 52 composes its metropolises from it, an older
/// world exactly as before (pinned); and on a real generation-52 Earth the mayor, the pharmacist and the mechanic stand at
/// their posts with a bed each, the clock and the door signs reach the client, the pharmacist sells, the garage's console
/// stands within the ship range of the landing field, and all of it comes back after a restart. The G.D.S. city composes as
/// before (pinned). #4480: a world of generation 57 composes from <c>city_earth_3</c>, which adds the police district
/// (tools/gen_city_police_modules.py) — the police officer in the old SPS armour behind its counter. #4592: a world of
/// generation 60 composes from <c>city_earth_4</c>, which adds the restaurant district (tools/gen_city_restaurant_modules.py).
/// #4619: a world of generation 61 composes from <c>city_earth_5</c>, which adds the implant shop's district
/// (tools/gen_city_implant_shop_modules.py).
/// </summary>
public sealed class EarthCityBuildingsTests : IDisposable
{
    private const string EarthBody = "sol-earth";
    private const string CivicSquare = "earth_civic_square_1";
    private const string Pharmacy = "earth_pharmacy_1";
    private const string Garage = "earth_garage_1";
    private static readonly string[] BuildingDistricts = { CivicSquare, Pharmacy, Garage };
    private const string Police = "earth_police_1"; // #4480: only in city_earth_3
    private const string Restaurant = "earth_restaurant_1"; // #4592: from city_earth_4 on
    private const string ImplantShop = "earth_implant_shop_1"; // #4619: only in city_earth_5
    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>Blocks that work for whoever stands beside them (StationPurposeKitTests' list, + the restaurant's kiosk).</summary>
    private static readonly HashSet<string> Working = new(StringComparer.Ordinal)
    {
        "workbench", "forge", "detoxifier", "matter_forge", "algae_tank", "campfire", "factory_terminal", "decontaminator",
        "bio_lab", "heal_tank", "clone_tank", "vending_machine", "base_core", "station_core", "ship_core", "order_kiosk",
        TuningGarage.ConsoleBlock,
    };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_earthcb_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly ITestOutputHelper _output;

    public EarthCityBuildingsTests(ITestOutputHelper output) => _output = output;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var repo in _repos)
        {
            try { repo.Dispose(); } catch { /* best effort */ }
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    // ---- the three districts by numbers --------------------------------------------------------------------------------

    private static StructureTemplate District(string key) => Assert.Single(Content.SettlementTemplates, t => t.Key == key);

    private static List<TemplateCell> MarkersOf(StructureTemplate t, string id) => t.Cells.Where(c => c.Kind == "marker" && c.Id == id).ToList();

    private static List<TemplateCell> BlocksOf(StructureTemplate t, string id) => t.Cells.Where(c => c.Kind == "block" && c.Id == id).ToList();

    [Theory]
    [InlineData(CivicSquare, StructureRoles.CityGarden, CityPosts.Mayor, CityPosts.TownHallFunction)]
    [InlineData(Pharmacy, StructureRoles.CityHousing, CityPosts.Pharmacist, CityPosts.PharmacyFunction)]
    [InlineData(Garage, StructureRoles.CityTower, CityPosts.Mechanic, CityPosts.GarageFunction)]
    [InlineData(Police, StructureRoles.CityHousing, CityPosts.PoliceOfficer, CityPosts.PoliceFunction)]
    [InlineData(Restaurant, StructureRoles.CityHousing, CityPosts.Waiter, CityPosts.RestaurantFunction)]
    [InlineData(ImplantShop, StructureRoles.CityHousing, CityPosts.CyborgTrader, CityPosts.ImplantShopFunction)]
    public void EachDistrict_IsAnEarthDistrict_WithItsKeeper_ItsBed_AndADoorSign(string key, string function, string keeper, string signFn)
    {
        var t = District(key);
        Assert.Equal((32, 32), (t.Width, t.Length));
        Assert.InRange(t.Height, 1, MetropolisPlanner.Height - 1);
        Assert.Equal(StructureRoles.MetropolisTier, t.Tier);
        Assert.Equal(function, t.Function);
        Assert.Equal("city_earth", t.Kit);
        Assert.True(t.PinOnly);
        Assert.Equal(new[] { "sol_earth" }, t.PlanetTypes);
        Assert.Empty(t.Rows); // expanded at load

        foreach (string post in new[] { CityPosts.Mayor, CityPosts.Pharmacist, CityPosts.Mechanic, CityPosts.PoliceOfficer, CityPosts.Waiter, CityPosts.CyborgTrader, CityPosts.Teacher, CityPosts.ScrapDealer, CityPosts.Firefighter })
        {
            Assert.Equal(post == keeper ? 1 : 0, MarkersOf(t, post).Count);
        }

        Assert.Equal(key == CivicSquare ? 1 : 0, MarkersOf(t, CityPosts.Clock).Count);
        Assert.Empty(MarkersOf(t, "entrance")); // the rolled city's road side: no metropolis reads it

        // The building furnishes itself (no room marker of its own) and brings the keeper's bed as blocks: one bed head per
        // building — the pharmacy district's town houses are furnished by the composer (their rooms lie behind z 21).
        Assert.All(MarkersOf(t, "room"), r => Assert.True(key is Pharmacy or Police or Restaurant or ImplantShop && r.Z >= 22, $"{key}: a room marker at ({r.X},{r.Y},{r.Z})"));
        int beds = BlocksOf(t, FurnitureShapes.BedKey).Count(c => ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.BedHead);
        Assert.Equal(1, beds); // the keeper's (the clock tower has none)

        // One door sign, at the building's front door (a door marker's own cell, the floor row), on the street side (-Z).
        var sign = Assert.Single(MarkersOf(t, "sign"));
        Assert.Equal($"fn={signFn};side=0", sign.Config);
        Assert.Contains(t.Cells, c => c.Kind == "marker" && RoomFurnisher.IsDoorMarker(c.Id) && (c.X, c.Y, c.Z) == (sign.X, sign.Y, sign.Z));
        Assert.Equal(1, sign.Y);
    }

    [Fact]
    public void NoDistrict_UsesABlockThatWorks_ButTheGaragesOneConsole()
    {
        foreach (string key in BuildingDistricts.Append(Police).Append(Restaurant).Append(ImplantShop))
        {
            var t = District(key);
            Assert.True(t.Cells.Count(c => c.Kind == "block") > 500, $"{key}: expanded cells");
            foreach (var c in t.Cells.Where(c => c.Kind == "block"))
            {
                Assert.True(MaterialTokens.IsToken(c.Id) || Content.GetBlock(c.Id) is not null, $"{key}: unknown block '{c.Id}'");
                Assert.True(!Working.Contains(c.Id) || (key == Garage && c.Id == TuningGarage.ConsoleBlock), $"{key}: '{c.Id}' at ({c.X},{c.Y},{c.Z}) works");
                Assert.Null(TemplateDevices.DataFor(c));
            }
        }

        Assert.Single(BlocksOf(District(Garage), TuningGarage.ConsoleBlock));
    }

    [Fact]
    public void TheClockTowersHead_IsAClosedCube_WithADialOnEveryFlatFace_NothingInFront_AndNothingTallerAround()
    {
        var t = District(CivicSquare);
        var s = SettlementGenerator.FromTemplate(t, Content);
        var c = Assert.Single(MarkersOf(t, CityPosts.Clock));
        ushort dial = Content.GetBlock("travertine")!.NumericId.Value;
        for (int dx = -2; dx <= 2; dx++)
            for (int dy = -2; dy <= 2; dy++)
                for (int dz = -2; dz <= 2; dz++)
                {
                    bool shell = Math.Abs(dx) == 2 || Math.Abs(dy) == 2 || Math.Abs(dz) == 2;
                    ushort b = s.Get(c.X + dx, c.Y + dy, c.Z + dz);
                    Assert.True(shell ? b != 0 : b == 0, $"head cell ({dx},{dy},{dz}): {b}");
                    bool sideFace = (Math.Abs(dx) == 2 && Math.Abs(dz) < 2) || (Math.Abs(dz) == 2 && Math.Abs(dx) < 2);
                    if (sideFace && Math.Abs(dy) < 2)
                    {
                        Assert.Equal(dial, b); // the dial plate: the middle 3 x 3 of each side face
                    }
                }

        // In front of every face, out to the district's edge, the head's rows are free.
        foreach (var (ox, oz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            for (int d = 3; ; d++)
            {
                int x0 = c.X + (ox * d), z0 = c.Z + (oz * d);
                if (x0 < 0 || z0 < 0 || x0 >= s.Width || z0 >= s.Length)
                {
                    break;
                }

                for (int side = -2; side <= 2; side++)
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        Assert.Equal(0, s.Get(x0 + (oz * side), c.Y + dy, z0 + (ox * side)));
                    }
            }
        }

        // Nothing of the district outside the tower's own lot reaches the head's top row.
        for (int x = 0; x < s.Width; x++)
            for (int z = 0; z < s.Length; z++)
                for (int y = c.Y + 2; y < s.Height; y++)
                {
                    bool lot = Math.Abs(x - c.X) <= 3 && Math.Abs(z - c.Z) <= 3;
                    Assert.True(lot || s.Get(x, y, z) == 0, $"({x},{y},{z}) stands as tall as the clock's head");
                }
    }

    [Fact]
    public void ThePharmacysGreenCross_HangsOverItsDoor_SeenFromTheStreet()
    {
        var t = District(Pharmacy);
        var cross = BlocksOf(t, "light_green");
        Assert.Equal(12, cross.Count); // a plus in a square of four: arms two wide
        int z = Assert.Single(cross.Select(c => c.Z).Distinct()); // on the front wall
        Assert.Equal(4, cross.Max(c => c.X) - cross.Min(c => c.X) + 1);
        Assert.Equal(4, cross.Max(c => c.Y) - cross.Min(c => c.Y) + 1);
        var door = Assert.Single(MarkersOf(t, "sign"));
        Assert.Equal(z, door.Z);
        Assert.InRange(door.X, cross.Min(c => c.X), cross.Max(c => c.X));
        Assert.True(cross.Min(c => c.Y) > 3, "the cross hangs above the doorway");
        var solid = t.Cells.Where(c => c.Kind == "block").Select(c => (c.X, c.Y, c.Z)).ToHashSet();
        Assert.All(cross, c => Assert.True(Enumerable.Range(0, c.Z).All(fz => !solid.Contains((c.X, c.Y, fz))), $"the street sees ({c.X},{c.Y})"));
    }

    [Fact]
    public void TheGarage_HasItsConsoleFacingTheRoom_TheMechanicBeside_AndFourColoursOnTheRoof()
    {
        var t = District(Garage);
        var console = Assert.Single(BlocksOf(t, TuningGarage.ConsoleBlock));
        Assert.Equal(5 << 8, console.Shape); // its front looks out of -Z (CubeFacing's up-face field 5), into the hall
        var mechanic = Assert.Single(MarkersOf(t, CityPosts.Mechanic));
        Assert.Equal(1, Math.Abs(mechanic.X - console.X) + Math.Abs(mechanic.Z - console.Z));
        Assert.Equal(console.Y, mechanic.Y);

        var lights = t.Cells.Where(c => c.Kind == "block" && c.Id is "light_red" or "light_green" or "light_blue" or "light_white").ToList();
        Assert.Equal(4, lights.Select(c => c.Id).Distinct().Count());
        Assert.True(lights.Count >= 12, $"{lights.Count} roof lights");
        int roof = Assert.Single(lights.Select(c => c.Y).Distinct()); // one row along the roof's front edge
        Assert.True(roof > console.Y + 3, "on the roof");
        Assert.Single(lights.Select(c => c.Z).Distinct());
    }

    // ---- the kit and the generation ----------------------------------------------------------------------------------

    [Fact]
    public void TheBuildingsKit_IsTheFirstKit_PlusTheThreeDistricts_AsRandomDrawsOfAtMostOne()
    {
        var first = Content.KitByKey(SvGameServer.EarthCityKit)!;
        var kit = Content.KitByKey(SvGameServer.EarthCityBuildingsKit)!;
        Assert.True(kit.PinOnly);
        Assert.Equal(new[] { "sol_earth" }, kit.PlanetTypes);
        Assert.Equal((first.Kind, first.Tier, first.Grid, first.DistrictSize, first.Street), (kit.Kind, kit.Tier, kit.Grid, kit.DistrictSize, kit.Street));
        Assert.Equal(WorldDescription.CityBuildingsGeneration, kit.MinTerrainGeneration);
        Assert.DoesNotContain(Content.KitsFor(StructureKit.KindCity, null, new[] { "default" }, "sol_earth", 99), k => k.Key == kit.Key);

        string Entry(KitEntry e) => $"{e.Module}|{e.Min}|{e.Max}|{e.Required}|{e.Weight}";
        Assert.Equal(first.Entries.Select(Entry), kit.Entries.Take(first.Entries.Count).Select(Entry));
        var added = kit.Entries.Skip(first.Entries.Count).ToList();
        Assert.Equal(BuildingDistricts, added.Select(e => e.Module));
        Assert.All(added, e => Assert.Equal((0, 1, false), (e.Min, e.Max, e.Required)));
        Assert.All(added, e => Assert.InRange(e.Weight, 1, 9));
        Assert.DoesNotContain(first.Entries, e => BuildingDistricts.Contains(e.Module)); // the first kit is as it was
        Assert.Equal(14, first.Entries.Count);
    }

    [Fact]
    public void TheKit_FollowsTheWorldsTerrainGeneration()
    {
        Assert.Equal("city_earth_1", SvGameServer.EarthCityKitFor(0));
        Assert.Equal("city_earth_1", SvGameServer.EarthCityKitFor(WorldDescription.CityServicesGeneration));
        Assert.Equal("city_earth_2", SvGameServer.EarthCityKitFor(WorldDescription.CityBuildingsGeneration));
        Assert.Equal("city_earth_2", SvGameServer.EarthCityKitFor(WorldDescription.PoliceStationGeneration - 1));
        Assert.Equal("city_earth_3", SvGameServer.EarthCityKitFor(WorldDescription.PoliceStationGeneration)); // #4480
        Assert.Equal("city_earth_3", SvGameServer.EarthCityKitFor(WorldDescription.RestaurantGeneration - 1));
        Assert.Equal("city_earth_4", SvGameServer.EarthCityKitFor(WorldDescription.RestaurantGeneration)); // #4592
        Assert.Equal("city_earth_4", SvGameServer.EarthCityKitFor(WorldDescription.ImplantShopGeneration - 1));
        Assert.Equal("city_earth_5", SvGameServer.EarthCityKitFor(WorldDescription.ImplantShopGeneration)); // #4619
        Assert.Equal("city_earth_5", SvGameServer.EarthCityKitFor(WorldDescription.TownLifeGeneration - 1));
        Assert.Equal("city_earth_6", SvGameServer.EarthCityKitFor(WorldDescription.TownLifeGeneration)); // #4681
        Assert.Equal("city_earth_6", SvGameServer.EarthCityKitFor(WorldDescription.CurrentTerrainGeneration));
    }

    [Fact]
    public void ThePoliceKit_IsTheBuildingsKit_PlusThePoliceDistrict_AsARandomDrawOfAtMostOne()
    {
        var buildings = Content.KitByKey(SvGameServer.EarthCityBuildingsKit)!;
        var kit = Content.KitByKey(SvGameServer.EarthCityPoliceKit)!;
        Assert.True(kit.PinOnly);
        Assert.Equal(new[] { "sol_earth" }, kit.PlanetTypes);
        Assert.Equal(WorldDescription.PoliceStationGeneration, kit.MinTerrainGeneration);
        Assert.Equal((buildings.Kind, buildings.Tier, buildings.Grid, buildings.DistrictSize, buildings.Street), (kit.Kind, kit.Tier, kit.Grid, kit.DistrictSize, kit.Street));
        string Entry(KitEntry e) => $"{e.Module}|{e.Min}|{e.Max}|{e.Required}|{e.Weight}";
        Assert.Equal(buildings.Entries.Select(Entry), kit.Entries.Take(buildings.Entries.Count).Select(Entry));
        var added = Assert.Single(kit.Entries.Skip(buildings.Entries.Count));
        Assert.Equal((Police, 0, 1, false), (added.Module, added.Min, added.Max, added.Required));
        Assert.DoesNotContain(buildings.Entries, e => e.Module == Police); // the buildings kit is as it was
    }

    [Fact]
    public void TheRestaurantKit_IsThePoliceKit_PlusTheRestaurantDistrict_AsARandomDrawOfAtMostOne()
    {
        var police = Content.KitByKey(SvGameServer.EarthCityPoliceKit)!;
        var kit = Content.KitByKey(SvGameServer.EarthCityRestaurantKit)!;
        Assert.True(kit.PinOnly);
        Assert.Equal(new[] { "sol_earth" }, kit.PlanetTypes);
        Assert.Equal(WorldDescription.RestaurantGeneration, kit.MinTerrainGeneration);
        Assert.Equal((police.Kind, police.Tier, police.Grid, police.DistrictSize, police.Street), (kit.Kind, kit.Tier, kit.Grid, kit.DistrictSize, kit.Street));
        string Entry(KitEntry e) => $"{e.Module}|{e.Min}|{e.Max}|{e.Required}|{e.Weight}";
        Assert.Equal(police.Entries.Select(Entry), kit.Entries.Take(police.Entries.Count).Select(Entry));
        var added = Assert.Single(kit.Entries.Skip(police.Entries.Count));
        Assert.Equal((Restaurant, 0, 1, false), (added.Module, added.Min, added.Max, added.Required));
        Assert.DoesNotContain(police.Entries, e => e.Module == Restaurant); // the police kit is as it was
    }

    [Fact]
    public void TheImplantShopKit_IsTheRestaurantKit_PlusTheImplantShopDistrict_AsARandomDrawOfAtMostOne()
    {
        var restaurant = Content.KitByKey(SvGameServer.EarthCityRestaurantKit)!;
        var kit = Content.KitByKey(SvGameServer.EarthCityImplantShopKit)!;
        Assert.True(kit.PinOnly);
        Assert.Equal(new[] { "sol_earth" }, kit.PlanetTypes);
        Assert.Equal(WorldDescription.ImplantShopGeneration, kit.MinTerrainGeneration);
        Assert.Equal((restaurant.Kind, restaurant.Tier, restaurant.Grid, restaurant.DistrictSize, restaurant.Street), (kit.Kind, kit.Tier, kit.Grid, kit.DistrictSize, kit.Street));
        string Entry(KitEntry e) => $"{e.Module}|{e.Min}|{e.Max}|{e.Required}|{e.Weight}";
        Assert.Equal(restaurant.Entries.Select(Entry), kit.Entries.Take(restaurant.Entries.Count).Select(Entry));
        var added = Assert.Single(kit.Entries.Skip(restaurant.Entries.Count));
        Assert.Equal((ImplantShop, 0, 1, false), (added.Module, added.Min, added.Max, added.Required));
        Assert.DoesNotContain(restaurant.Entries, e => e.Module == ImplantShop); // the restaurant kit is as it was
    }

    // ---- real worlds ---------------------------------------------------------------------------------------------------

    private SvGameServer BootOnEarth(string world, int generation, long seed = 4242)
    {
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = seed,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            Rules = new GameRules { AdminCheats = true, AllowCheatsInSurvival = true },
        };
        config.World.TerrainGeneration = generation;
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var server = new SvGameServer(config, Content, new RecordingTransport(), repo);
        server.Start();
        if (!server.Galaxy.Systems.Any(s => s.Id == "sol"))
        {
            var admin = server.AddLocalPlayer("Ada");
            admin.State.Role = PlayerRole.WorldAdmin;
            server.HandleForTest(admin, new AdminCommandIntent { Command = "reveal_system", StringArg = "sol" });
        }

        _visitor = server.AddLocalPlayer("Visitor").State; // before the visit: a player joining later lands on the start world
        Assert.True(server.VisitBodyForTest(EarthBody));
        return server;
    }

    /// <summary>A customer for the pharmacist (joined before the visit to Earth).</summary>
    private PlayerState? _visitor;

    private void Restart(SvGameServer server)
    {
        server.Stop();
        _repos[^1].Dispose();
        _repos.RemoveAt(_repos.Count - 1);
    }

    /// <summary>FNV-1a, 64 bit, over UTF-8 text.</summary>
    private static ulong Fnv(string text)
    {
        ulong h = 14695981039346656037UL;
        foreach (byte b in Encoding.UTF8.GetBytes(text))
        {
            h = (h ^ b) * 1099511628211UL;
        }

        return h;
    }

    /// <summary>Every metropolis record of the world: its kit, its district map and the module per district (a metropolis never
    /// turns a module: the key and the cell are the whole plan).</summary>
    private static string PlannedDistricts(SvGameServer server)
    {
        var sb = new StringBuilder();
        foreach (var rec in MetroRecords(server))
        {
            sb.Append(rec.Index.ToString(CultureInfo.InvariantCulture)).Append('|').Append(rec.Kit).Append('|').Append(rec.KitLayout).Append('|')
                .Append(string.Join(",", rec.Composition ?? new List<string>())).Append('\n');
        }

        return sb.ToString();
    }

    private static List<StructurePlacementRecord> MetroRecords(SvGameServer server)
        => server.PlacementRecordsForTest.Where(r => r.Kind == "settlement" && r.Index >= SvGameServer.CityPlaceIndexBase
                                                     && r.Index < SvGameServer.CityPlaceIndexBase + 100).OrderBy(r => r.Index).ToList();

    [Fact]
    public void AGeneration51Earth_PlansItsMetropolisesExactlyAsBefore()
    {
        var server = BootOnEarth("earth_51", WorldDescription.CityServicesGeneration);
        string plan = PlannedDistricts(server);
        Assert.Equal(9, MetroRecords(server).Count);
        Assert.All(MetroRecords(server), r => Assert.Equal(SvGameServer.EarthCityKit, r.Kit));
        Assert.Equal(0x497579C0C6444C36UL, Fnv(plan)); // pinned from the code before #4220: kits, district maps, modules
    }

    /// <summary>A G.D.S. city composed from its kits (and from the old module roll): blocks (by key, so a block added to
    /// the content does not change the text), shapes and markers.</summary>
    private static string GdsCity(string? kitKey, long seed)
    {
        var pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();
        var kit = kitKey is null ? null : Content.KitByKey(kitKey)!;
        var composition = new List<string>();
        var s = kit is null
            ? CityGenerator.Generate(seed, Content, Array.Empty<CityGenerator.OpenZone>(), Content.SettlementModulesFor(new[] { "default" }, "gds_desert"),
                0.5, composition, null, terrainGeneration: 52)
            : CityGenerator.Generate(seed, Content, Array.Empty<CityGenerator.OpenZone>(), null, 0.0, composition, null, CityLayoutSpec.FromKit(kit), kit,
                pool, terrainGeneration: 52);
        var sb = new StringBuilder(string.Join(",", composition)).Append('\n');
        ulong h = 14695981039346656037UL;
        for (int x = 0; x < s.Width; x++)
            for (int y = 0; y < s.Height; y++)
                for (int z = 0; z < s.Length; z++)
                {
                    h = (h ^ BlockKeyHash(s.Get(x, y, z))) * 1099511628211UL;
                    h = (h ^ (ulong)(uint)s.GetShape(x, y, z)) * 1099511628211UL;
                    h = (h ^ (ulong)(uint)s.GetModifier(x, y, z).Tint) * 1099511628211UL;
                }

        sb.Append(h.ToString("X16", CultureInfo.InvariantCulture)).Append('\n');
        foreach (var m in s.Markers)
        {
            sb.Append(m.Type).Append('@').Append(m.LocalPos.X).Append(',').Append(m.LocalPos.Y).Append(',').Append(m.LocalPos.Z).Append(';');
        }

        return sb.ToString();
    }

    private static readonly Dictionary<ushort, ulong> BlockKeyHashes = new();

    /// <summary>A number for a block that does not move when the block set grows: the hash of its key (0 for air). The
    /// numeric ids follow the key order, so every block added to the content shifts them.</summary>
    private static ulong BlockKeyHash(ushort id)
    {
        if (id == BlockId.AirValue)
        {
            return 0UL;
        }

        lock (BlockKeyHashes)
        {
            if (!BlockKeyHashes.TryGetValue(id, out ulong h))
            {
                h = Fnv(Content.BlockById(new BlockId(id))?.Key ?? "?");
                BlockKeyHashes[id] = h;
            }

            return h;
        }
    }

    [Fact]
    public void TheGdsCity_ComposesExactlyAsBefore()
    {
        var hashes = new[] { ("city_gds_modular_1", 11L), ("city_gds_grown_1", 23L), (null, 5L) }
            .Select(c => Fnv(GdsCity(c.Item1, c.Item2)).ToString("X16", CultureInfo.InvariantCulture)).ToList();
        // The cities as the code before #4220 composed them. Re-pinned 2026-12-05 (#4259, #4260) without a change to the
        // cities: the hash ran over the numeric block ids, which three new blocks shifted; it now runs over the block keys
        // (BlockKeyHash). Checked on that change: with the ids mapped back to the old numbering the old pins
        // (EEA3F47DEEDB9D11, 3F1511A5025A249E, 5480085080DB60ED) still held.
        Assert.Equal(new[] { "6DB2A2A1663504C8", "BA7E67C9D373CE52", "B00CDC4E0518D0A7" }, hashes);
    }

    [Fact]
    public void AGeneration52Earth_DrawsTheBuildings_StaffsAndSignsThem_KeepsTheGarageInShipRange_AndReplaysThemAfterARestart()
    {
        var server = BootOnEarth("earth_52", WorldDescription.CityBuildingsGeneration);
        Assert.Equal(9, MetroRecords(server).Count);
        Assert.All(MetroRecords(server), r => Assert.Equal(SvGameServer.EarthCityBuildingsKit, r.Kit));
        AssertSharesAndShipRange(server);
        var present = AssertBuildingsWork(server);
        Assert.Equal(BuildingDistricts.OrderBy(k => k), present.OrderBy(k => k)); // this seed's nine cities hold all three
        string plan = PlannedDistricts(server);
        var people = server.CityPostResidentsForTest.Select(p => (p.Job, p.Name, p.Bed, p.PersonKey, p.Settlement)).ToList();
        Restart(server);

        var again = BootOnEarth("earth_52", WorldDescription.CityBuildingsGeneration);
        Assert.Equal(plan, PlannedDistricts(again));
        Assert.Equal(people, again.CityPostResidentsForTest.Select(p => (p.Job, p.Name, p.Bed, p.PersonKey, p.Settlement)).ToList());
        AssertBuildingsWork(again);
    }

    /// <summary>#4480: a world of generation 57 composes its metropolises from <c>city_earth_3</c>; the police district stands
    /// in about half of the nine cities over 200 world seeds; and on this seed's Earth every officer stands at the counter in
    /// the old SPS armour (look <c>sps_police</c>, never the sleeper's), holds one of the Guardian weapons, sells the police
    /// goods and sleeps in the station's back room.</summary>
    [Fact]
    public void AGeneration57Earth_DrawsThePoliceDistrict_AndStaffsItWithAnOfficerInTheOldArmour()
    {
        var server = BootOnEarth("earth_57", WorldDescription.PoliceStationGeneration);
        Assert.Equal(9, MetroRecords(server).Count);
        Assert.All(MetroRecords(server), r => Assert.Equal(SvGameServer.EarthCityPoliceKit, r.Kit));

        Assert.InRange(ShareOfCities(server, SvGameServer.EarthCityPoliceKit, Police), 0.35, 0.78);

        AssertBuildingsWork(server); // every post person at its post with a bed of its own building — the officers too
        var officers = server.CityPostResidentsForTest.Where(p => p.Job == CityPosts.PoliceOfficer).ToList();
        Assert.NotEmpty(officers); // this seed's nine cities hold the police district
        var looks = server.NpcFingerprintForTest().Select(l => l.Split('|')).ToDictionary(f => f[0], f => f[12]);
        foreach (var officer in officers)
        {
            Assert.Equal(CityPosts.PoliceOfficerLook, looks[officer.Id.ToString(CultureInfo.InvariantCulture)]);
            Assert.Contains(officer.Held, CityPosts.PoliceWeapons);
            Assert.Equal(CityPosts.PoliceTheme, officer.Theme);
        }

        // #4741: a repaired Guardian finds its place beside the counter in every one of these stations, too.
        server.SetPoliceNightForTest(1, 1);
        server.RespawnSettlementNpcsForTest(7);
        var stations = server.SettlementInstancesForTest.Where(s => !s.Ruined && s.Markers.Any(m => m.Type == CityPosts.PoliceOfficer)).Select(s => s.Name);
        Assert.Equal(stations.OrderBy(n => n, StringComparer.Ordinal), server.RepairedGuardiansForTest.Select(g => g.Settlement).OrderBy(n => n, StringComparer.Ordinal));
    }

    /// <summary>The share of the nine cities, over 200 world seeds, whose draw of <paramref name="kitKey"/> holds
    /// <paramref name="district"/> — and never more than one of it.</summary>
    private double ShareOfCities(SvGameServer server, string kitKey, string district)
    {
        const int Seeds = 200;
        var kit = Content.KitByKey(kitKey)!;
        var pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();
        int cities = Content.PlacesFor("sol_earth")!.OfKind(PlaceListKinds.City).Count();
        int hits = 0;
        for (long seed = 1; seed <= Seeds; seed++)
        {
            for (int city = 0; city < cities; city++)
            {
                var (layout, placeSeed, _) = server.MetroLayoutForTest(city, seed);
                int n = CityGenerator.AssignKitDistricts(layout, kit, pool, placeSeed).Count(k => k == district);
                Assert.True(n <= 1, $"seed {seed}, city {city}: {n} × {district}");
                hits += n;
            }
        }

        double share = hits / (double)(cities * Seeds);
        _output.WriteLine($"{district}: {share * 100:F1} % of the cities");
        return share;
    }

    /// <summary>#4592, #4593: a world of generation 60 composes its metropolises from <c>city_earth_4</c>; the restaurant
    /// district stands in about half of the nine cities; and on this seed's Earth every waiter stands behind the counter in
    /// the waiter's look, sells the menu and sleeps in the restaurant's back room.</summary>
    [Fact]
    public void AGeneration60Earth_DrawsTheRestaurantDistrict_AndStaffsItWithAWaiter()
    {
        var server = BootOnEarth("earth_60", WorldDescription.RestaurantGeneration);
        Assert.Equal(9, MetroRecords(server).Count);
        Assert.All(MetroRecords(server), r => Assert.Equal(SvGameServer.EarthCityRestaurantKit, r.Kit));
        Assert.InRange(ShareOfCities(server, SvGameServer.EarthCityRestaurantKit, Restaurant), 0.35, 0.78);

        AssertBuildingsWork(server); // every post person at its post with a bed of its own building — the waiters too
        var waiters = server.CityPostResidentsForTest.Where(p => p.Job == CityPosts.Waiter).ToList();
        Assert.NotEmpty(waiters); // this seed's nine cities hold the restaurant district
        var looks = server.NpcFingerprintForTest().Select(l => l.Split('|')).ToDictionary(f => f[0], f => f[12]);
        Assert.All(waiters, w => Assert.Equal((CityPosts.WaiterLook, CityPosts.RestaurantTheme),
            (looks[w.Id.ToString(CultureInfo.InvariantCulture)], w.Theme)));
    }

    /// <summary>#4619: a world of generation 61 composes its metropolises from <c>city_earth_5</c>; the implant shop's district
    /// stands in about half of the nine cities; and on this seed's Earth every cyborg trader stands behind the counter in the
    /// cyborg's look, sells the cyber parts and sleeps in the shop's back room — and the shop is a place to change parts.</summary>
    [Fact]
    public void AGeneration61Earth_DrawsTheImplantShopDistrict_AndStaffsItWithACyborgTrader()
    {
        var server = BootOnEarth("earth_61", WorldDescription.ImplantShopGeneration);
        Assert.Equal(9, MetroRecords(server).Count);
        Assert.All(MetroRecords(server), r => Assert.Equal(SvGameServer.EarthCityImplantShopKit, r.Kit));
        Assert.InRange(ShareOfCities(server, SvGameServer.EarthCityImplantShopKit, ImplantShop), 0.35, 0.78);

        AssertBuildingsWork(server); // every post person at its post with a bed of its own building — the traders too
        var traders = server.CityPostResidentsForTest.Where(p => p.Job == CityPosts.CyborgTrader).ToList();
        Assert.NotEmpty(traders); // this seed's nine cities hold the implant shop's district
        var looks = server.NpcFingerprintForTest().Select(l => l.Split('|')).ToDictionary(f => f[0], f => f[12]);
        Assert.All(traders, t => Assert.Equal((CityPosts.CyborgLook, CityPosts.ImplantShopTheme),
            (looks[t.Id.ToString(CultureInfo.InvariantCulture)], t.Theme)));

        _visitor!.AboardShip = false;
        _visitor.Position = traders[0].Work;
        Assert.Contains(BodyUpgrades.ChangePlace, server.StationsInReachForTest(_visitor.PlayerId).Available);
    }

    /// <summary>The tuning console's cell in the garage district (district-local).</summary>
    private static (int X, int Z) ConsoleInGarage()
    {
        var console = Assert.Single(BlocksOf(District(Garage), TuningGarage.ConsoleBlock));
        return (console.X, console.Z);
    }

    /// <summary>The horizontal distance from the console of a garage district at (gx, gz) to the city's landing field (its
    /// pad in the middle of the plaza district, where a visiting ship parks).</summary>
    private static double ConsoleToPad(CityLayoutSpec spec, int gx, int gz)
    {
        var (cx, cz) = ConsoleInGarage();
        var (ox, oz) = spec.DistrictOrigin(gx, gz);
        var (px, pz) = spec.PlazaCentre;
        return Math.Sqrt(Math.Pow(px - (ox + cx + 0.5), 2) + Math.Pow(pz - (oz + cz + 0.5), 2));
    }

    /// <summary>Over 200 world seeds: each district stands in about half to three quarters of the nine cities, and no cell the
    /// garage can land on (a tower district) lies beyond the garage's ship range from the landing field. The plan is laid on
    /// this world's ground with each seed's place seed, the districts drawn as the composer draws them.</summary>
    private void AssertSharesAndShipRange(SvGameServer server)
    {
        const int Seeds = 200;
        var kit = Content.KitByKey(SvGameServer.EarthCityBuildingsKit)!;
        var pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();
        var cities = Content.PlacesFor("sol_earth")!.OfKind(PlaceListKinds.City).Select(p => p.Key).ToList();
        var hits = new int[cities.Count, BuildingDistricts.Length];
        var far = new double[cities.Count];
        for (long seed = 1; seed <= Seeds; seed++)
        {
            for (int city = 0; city < cities.Count; city++)
            {
                var (layout, placeSeed, kitKey) = server.MetroLayoutForTest(city, seed);
                Assert.Equal(kit.Key, kitKey);
                var assigned = CityGenerator.AssignKitDistricts(layout, kit, pool, placeSeed);
                for (int d = 0; d < assigned.Length; d++)
                {
                    if (layout.RoleMap[d % layout.Grid][d / layout.Grid] == 'T')
                    {
                        far[city] = Math.Max(far[city], ConsoleToPad(layout, d / layout.Grid, d % layout.Grid));
                    }
                }

                for (int k = 0; k < BuildingDistricts.Length; k++)
                {
                    hits[city, k] += assigned.Contains(BuildingDistricts[k]) ? 1 : 0;
                }
            }
        }

        for (int city = 0; city < cities.Count; city++)
        {
            _output.WriteLine($"{cities[city]}: " + string.Join(", ", BuildingDistricts.Select((b, k) => $"{b} {hits[city, k] * 100.0 / Seeds:F1} %"))
                              + $"; farthest tower district's console {far[city]:F0} blocks from the pad");
            Assert.True(far[city] <= TuningGarage.ShipRange, $"{cities[city]}: a garage could stand {far[city]:F0} blocks from the pad");
        }

        for (int k = 0; k < BuildingDistricts.Length; k++)
        {
            double share = Enumerable.Range(0, cities.Count).Sum(c => hits[c, k]) / (double)(cities.Count * Seeds);
            _output.WriteLine($"{BuildingDistricts[k]}: {share * 100:F1} % of the cities");
            Assert.InRange(share, 0.5, 0.78);
        }
    }

    /// <summary>Every city's districts as the stamp built them; returns the building districts found in the world.</summary>
    private HashSet<string> AssertBuildingsWork(SvGameServer server)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        var settlements = server.SettlementInstancesForTest;
        var places = server.PlaceListForTest().Places;
        var metros = server.MetropolisesForTest;
        Assert.Equal(9, metros.Count);
        foreach (var metro in metros)
        {
            var rec = Assert.Single(MetroRecords(server), r => r.Index == metro.Index);
            var markers = Assert.Single(settlements, s => s.Name == metro.Name).Markers;
            var place = Assert.Single(places, p => p.Name == metro.Name);
            _output.WriteLine($"{metro.Name}: place kind '{place.Kind}', tier '{place.Tier}', {place.Points.Length} points, {place.Signs.Length} signs, "
                              + $"districts {string.Join(" ", BuildingDistricts.Where(b => rec.Composition!.Contains(b)))}");
            Assert.Equal(PlaceKinds.Settlement, place.Kind);
            Assert.Equal(CityGenerator.Tier, place.Tier);
            AssertPosts(server, _visitor!, metro, markers);
            AssertClocksAndSigns(metro, markers, place);
            for (int d = 0; d < rec.Composition!.Count; d++)
            {
                if (BuildingDistricts.Contains(rec.Composition[d]))
                {
                    present.Add(rec.Composition[d]);
                }

                if (rec.Composition[d] == Garage)
                {
                    AssertGarage(metro.Layout, metro.Spec, d / metro.Spec.Grid, d % metro.Spec.Grid);
                }
            }
        }

        return present;
    }

    /// <summary>One person per post marker of the city, at the post; the pharmacist sells the doctor's goods. Every post
    /// person sleeps in the bed of its own building: that bed is set aside before the city's own people take theirs
    /// (<c>GameServer.ReserveCityPostBeds</c>), so a metropolis with fewer beds than its cap of 80 (Paris of this seed) still
    /// houses its keepers, and nobody else sleeps in a keeper's bed.</summary>
    private void AssertPosts(
        SvGameServer server, PlayerState visitor,
        (int Index, string Name, string NameKey, Vector3i Min, SettlementStructure Layout, CityLayoutSpec Spec) metro,
        IReadOnlyList<(string Type, Vector3f Pos)> markers)
    {
        var posts = markers.Where(m => CityPosts.IsPost(m.Type)).ToList();
        var people = server.CityPostResidentsForTest.Where(p => p.Settlement == metro.Name).ToList();
        Assert.Equal(posts.Select(p => p.Type).OrderBy(t => t), people.Select(p => p.Job).OrderBy(t => t));
        var beds = BedsOf(metro, markers);
        var taken = TakenBeds(server, metro.Name);
        _output.WriteLine($"  {beds.Count} beds, {taken.Count} taken; post people with a bed: {people.Count(p => p.Bed != null)} of {people.Count}");
        foreach (var person in people)
        {
            var post = CityPosts.ByJob(person.Job)!;
            Assert.Equal((post.NameKey, post.Role), (person.NameKey, person.Role));
            Assert.True(post.HeldChoices.Count > 0 ? post.HeldChoices.Contains(person.Held) : post.Held == person.Held, $"{person.Job} holds '{person.Held}'");
            Assert.True(person.Bed != null, $"{metro.Name}: the {person.Job} has no bed");
            var bed = person.Bed!.Value;
            Assert.Contains((bed.X, bed.Y, bed.Z), beds); // a bed of this city …
            double dx = bed.X + 0.5 - person.Work.X, dz = bed.Z + 0.5 - person.Work.Z;
            Assert.True(Math.Sqrt(dx * dx + dz * dz) <= SvGameServer.CityPostBedReach + 1, $"{metro.Name}: the {person.Job}'s bed lies {Math.Sqrt(dx * dx + dz * dz):F1} blocks from the post"); // … in the keeper's own building
            Assert.Contains(posts, p => p.Type == person.Job && p.Pos.X == person.Work.X && p.Pos.Z == person.Work.Z);
            if (post.Trades)
            {
                Assert.Equal(post.Theme, person.Theme);
                // A customer at the counter is served the post's goods (the visitor stands on Earth for the look).
                string home = visitor.CurrentLocationId;
                visitor.CurrentLocationId = EarthBody;
                visitor.Position = new Vector3f(person.Work.X + 1f, person.Work.Y, person.Work.Z);
                var place = server.MarketPlaceForTest(visitor.PlayerId, person.Id);
                visitor.CurrentLocationId = home;
                Assert.Equal((string.Empty, post.Theme), (place.Refusal, place.Theme));
            }
        }
    }

    /// <summary>The city's beds as the residents' spawn counts them: every bed head of the composed city, no guest bed.</summary>
    private static HashSet<(int, int, int)> BedsOf(
        (int Index, string Name, string NameKey, Vector3i Min, SettlementStructure Layout, CityLayoutSpec Spec) metro,
        IReadOnlyList<(string Type, Vector3f Pos)> markers)
    {
        ushort bed = Content.GetBlock(SvGameServer.BedBlock)!.NumericId.Value;
        var guest = markers.Where(m => m.Type == SettlementGenerator.GuestBedMarker).Select(m => m.Pos.ToBlock()).Select(c => (c.X, c.Y, c.Z)).ToHashSet();
        var s = metro.Layout;
        var beds = new HashSet<(int, int, int)>();
        for (int x = 0; x < s.Width; x++)
            for (int y = 0; y < s.Height; y++)
                for (int z = 0; z < s.Length; z++)
                {
                    var cell = (metro.Min.X + x, metro.Min.Y + y, metro.Min.Z + z);
                    if (s.Get(x, y, z) == bed && ShapeCode.ShapeOf(s.GetShape(x, y, z)) != (int)BlockShape.BedFoot && !guest.Contains(cell))
                    {
                        beds.Add(cell);
                    }
                }

        return beds;
    }

    /// <summary>The beds the people of a city sleep in (grown-ups and children), from the NPC fingerprint (bed = field 19).</summary>
    private static HashSet<(int, int, int)> TakenBeds(SvGameServer server, string city)
        => server.NpcFingerprintForTest().Select(line => line.Split('|'))
            .Where(f => f[1] == city && f[19] != "-")
            .Select(f => f[19].Split(',').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray())
            .Select(v => (v[0], v[1], v[2])).ToHashSet();

    /// <summary>The clock points lead the place's points at the markers' cells (never cut by the cap); every door sign of the
    /// city's districts is in the place's signs.</summary>
    private static void AssertClocksAndSigns(
        (int Index, string Name, string NameKey, Vector3i Min, SettlementStructure Layout, CityLayoutSpec Spec) metro,
        IReadOnlyList<(string Type, Vector3f Pos)> markers, NetPlace place)
    {
        var clocks = markers.Where(m => m.Type == CityPosts.Clock).Select(m => m.Pos.ToBlock()).Select(c => (c.X, c.Y, c.Z)).ToList();
        Assert.Equal(clocks, place.Points.Take(clocks.Count).Select(p => (p.X, p.Y, p.Z)));
        Assert.Equal(clocks.Count, place.Points.Count(p => p.Kind == PlacePointKinds.Clock));

        var signs = metro.Layout.Markers.Where(m => m.Type == "sign")
            .Select(m => (metro.Min.X + m.LocalPos.X, metro.Min.Y + m.LocalPos.Y, metro.Min.Z + m.LocalPos.Z, MarkerSettings.Parse(m.Data).Get("fn"))).ToList();
        Assert.Equal(signs.OrderBy(s => s), place.Signs.Select(s => (s.X, s.Y, s.Z, s.Fn)).OrderBy(s => s));
        Assert.All(place.Signs, s => Assert.Equal(0, s.Side));
    }

    /// <summary>The garage district's console stands in the composed city, within the ship range of the landing field.</summary>
    private void AssertGarage(SettlementStructure city, CityLayoutSpec spec, int gx, int gz)
    {
        var (cx, cz) = ConsoleInGarage();
        var (ox, oz) = spec.DistrictOrigin(gx, gz);
        ushort console = Content.GetBlock(TuningGarage.ConsoleBlock)!.NumericId.Value;
        Assert.Equal(console, city.Get(ox + cx, 1, oz + cz));
        double distance = ConsoleToPad(spec, gx, gz);
        _output.WriteLine($"  garage at district {gx},{gz}: console {distance:F0} blocks from the pad");
        Assert.True(distance <= TuningGarage.ShipRange);
    }
}
