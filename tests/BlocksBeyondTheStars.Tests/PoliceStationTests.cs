// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The police station (terrain generation 57, #4480 — tools/gen_city_police_modules.py): the module by numbers (one front
/// door with two blue lights above it, the officer behind the counter, a holding cell behind iron bars, the officer's bed,
/// nothing that works), the fifth city kits (only a city draws it, about every second one, never a village), the police
/// officer's post, goods, texts and lines — and the officer in the world, who talks about the SPS and sells the police goods.
/// The share among the other city buildings and the baked signs run in <see cref="CityBuildingsPlanTests"/>, a settlement's
/// officer in <see cref="CityPostsTests"/>, Earth's police district in <see cref="EarthCityBuildingsTests"/>.
/// </summary>
public sealed class PoliceStationTests : IDisposable
{
    private const string Family = "settlement_city_police";
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();
    private static readonly List<StructureTemplate> Stations = Pool.Where(t => t.Kit == Family).ToList();

    /// <summary>Every block the station may use besides the material tokens: plain blocks, lamps, the bars, the bed.</summary>
    private static readonly HashSet<string> Plain = new(StringComparer.Ordinal)
    {
        "glass", "wood_planks", "wood_planks_light", "flower_pot", "crate", "wood_crate", "strip_light_warm", "light_blue",
        "light_white", "bed", "metal_panel", "steel_floor", "iron_block",
    };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_police_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly ITestOutputHelper _out;

    public PoliceStationTests(ITestOutputHelper output) => _out = output;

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

    private static Dictionary<(int, int, int), TemplateCell> BlocksOf(StructureTemplate t)
        => t.Cells.Where(c => c.Kind == "block").ToDictionary(c => (c.X, c.Y, c.Z));

    private static List<TemplateCell> MarkersOf(StructureTemplate t, string id) => t.Cells.Where(c => c.Kind == "marker" && c.Id == id).ToList();

    // ---- the module ----------------------------------------------------------------------------------------------------

    [Fact]
    public void TheTwoModules_AreCityBuildingsOfGeneration57_WithOneFrontDoor_TheOfficer_AndAFreeDoorLane()
    {
        Assert.Equal(new[] { false, true }, Stations.Select(t => t.IsAlienStyle).OrderBy(a => a));
        foreach (var t in Stations)
        {
            Assert.Equal(StructureRoles.Police, t.Function);
            Assert.Equal(CityPosts.PoliceFunction, t.Function);
            Assert.True(StructureRoles.IsCityBuilding(t.Function));
            Assert.Equal(1, StructureRoles.Ring(t.Function)); // between the plaza and the edge, like the pharmacy
            Assert.Equal("city", t.Tier);
            Assert.Equal(WorldDescription.PoliceStationGeneration, t.MinTerrainGeneration);
            Assert.Equal((13, 9, 11), (t.Width, t.Height, t.Length));
            Assert.Empty(t.Rows); // expanded at load

            var entrance = Assert.Single(MarkersOf(t, SettlementPlanBuilder.EntranceMarker));
            Assert.Equal((1, 0), (entrance.Y, entrance.Z)); // the road side
            var front = Assert.Single(t.Cells, c => c.Kind == "marker" && RoomFurnisher.IsDoorMarker(c.Id) && c.Y == 1 && c.Z <= 3);
            Assert.Equal(entrance.X, front.X);
            Assert.Single(MarkersOf(t, CityPosts.PoliceOfficer));
            foreach (string other in new[] { CityPosts.Mayor, CityPosts.Pharmacist, CityPosts.Mechanic, CityPosts.Clock, "room", "npc" })
            {
                Assert.Empty(MarkersOf(t, other)); // furnished here; the officer is the one resident
            }

            var blocked = RoomFurnisher.BlockedDoorLanes(t);
            Assert.True(blocked.Count == 0, $"{t.Key}: a door lane is blocked at {string.Join(" ", blocked.Take(3))}");
        }
    }

    [Fact]
    public void TheOfficerAndTheBed_AreReachableOnFoot_AndTheCellHasNoBed()
    {
        foreach (var t in Stations)
        {
            var blocks = BlocksOf(t);
            bool Solid(Vector3i c) => blocks.ContainsKey((c.X, c.Y, c.Z));
            bool Free(Vector3i c) => !Solid(c);
            bool Standable(Vector3i c) => c.X >= 0 && c.Z >= 0 && c.X < t.Width && c.Z < t.Length && c.Y > 0
                && Solid(new Vector3i(c.X, c.Y - 1, c.Z)) && Free(c) && Free(new Vector3i(c.X, c.Y + 1, c.Z));

            var heads = t.Cells.Where(c => c.Kind == "block" && c.Id == FurnitureShapes.BedKey && ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.BedHead).ToList();
            var bed = Assert.Single(heads); // the officer's, in the back room — none in the cell
            var officer = Assert.Single(MarkersOf(t, CityPosts.PoliceOfficer));
            Assert.True(Math.Abs(bed.X - officer.X) + Math.Abs(bed.Z - officer.Z) <= SvGameServer.CityPostBedReach, "the bed is the station's own");

            var door = t.Cells.First(c => c.Kind == "marker" && RoomFurnisher.IsDoorMarker(c.Id) && c.Y == 1 && c.Z <= 3);
            var start = new Vector3i(door.X, 1, door.Z + 1);
            Assert.True(Standable(start), $"{t.Key}: the cell inside the door is blocked");
            foreach (var goal in new[] { new Vector3i(officer.X, officer.Y, officer.Z), new Vector3i(bed.X, bed.Y, bed.Z) })
            {
                var path = NpcGridPath.Find(start, goal, Standable, Free, null, new NpcGridPath.Limits(24, 24, 8000), out _);
                Assert.True(path != null, $"{t.Key}: ({goal.X},{goal.Y},{goal.Z}) cannot be reached on foot");
            }

            // The officer stands behind the counter (a table in the row in front of the post).
            Assert.Contains(blocks.Values, c => c.Z == officer.Z - 1 && c.Y == 1 && Math.Abs(c.X - officer.X) <= 1 && ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.Table);
        }
    }

    [Fact]
    public void BlueLightsHangAboveTheFrontDoor_SeenFromTheStreet_AndTheCellHasIronBars()
    {
        foreach (var t in Stations)
        {
            var blocks = BlocksOf(t);
            var door = Assert.Single(MarkersOf(t, "door_slide"), d => d.Z <= 3);
            var blue = blocks.Values.Where(c => c.Id == "light_blue").ToList();
            Assert.All(blue, c => Assert.Equal(door.Z, c.Z)); // all on the front wall
            Assert.All(blue, c => Assert.True(c.Y > 3, "above the doorway"));
            Assert.All(blue, c => Assert.False(blocks.ContainsKey((c.X, c.Y, c.Z - 1)), $"{t.Key}: a blue light is hidden at ({c.X},{c.Y})"));
            Assert.True(blocks.TryGetValue((door.X, 4, door.Z), out var over) && over.Id == "light_blue", $"{t.Key}: no blue light right above the door");
            Assert.True(blocks.TryGetValue((door.X + 1, 4, door.Z), out var over2) && over2.Id == "light_blue");

            var bars = blocks.Values.Where(c => c.Id == "iron_block" && ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.Post).ToList();
            Assert.True(bars.Count >= 6, $"{t.Key}: {bars.Count} bars");
            Assert.Single(bars.Select(c => c.Z).Distinct()); // one row: the cell's front
            Assert.Contains(MarkersOf(t, "door_slide"), d => d.Z == bars[0].Z); // the cell has a door in its bars
        }
    }

    [Fact]
    public void TheStation_UsesNoBlockThatWorks_AndNoNewBlock()
    {
        foreach (var t in Stations)
        {
            foreach (var c in t.Cells.Where(c => c.Kind == "block"))
            {
                Assert.True(MaterialTokens.IsToken(c.Id) || Plain.Contains(c.Id), $"{t.Key}: '{c.Id}' at ({c.X},{c.Y},{c.Z})");
                Assert.True(MaterialTokens.IsToken(c.Id) || Content.GetBlock(c.Id) is not null, $"{t.Key}: unknown block '{c.Id}'");
                Assert.Null(TemplateDevices.DataFor(c));
            }
        }
    }

    // ---- the kits ------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheFifthCityKits_AreDrawnFromGeneration57_AreTheFourthPlusThePoliceStation_AndNoVillageDrawsIt()
    {
        int now = WorldDescription.PoliceStationGeneration;
        string[] Keys(string tier, int generation) => Content.KitsFor(StructureKit.KindSettlement, tier, null, "meadowlands", generation)
            .Select(k => k.Key).OrderByDescending(k => k, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "city_grown_5", "city_grid_5" }, Keys("city", now));
        Assert.Equal(new[] { "city_grown_5", "city_grid_5" }, Keys("city", WorldDescription.RestaurantGeneration - 1)); // #4592: the sixth kits follow
        Assert.Equal(new[] { "city_grown_4", "city_grid_4" }, Keys("city", now - 1));
        var before = Content.OutgrownKitsFor(StructureKit.KindSettlement, "city", null, "meadowlands", now).Select(k => k.Key).ToList();
        Assert.Contains("city_grown_4", before); // the rare draw from before still reaches them
        Assert.DoesNotContain("city_grown_5", before);

        bool IsPolice(KitEntry e) => SettlementPlanner.ModuleByKey(Pool, e.Module)?.FunctionOrRole == StructureRoles.Police;
        foreach (string layout in new[] { "grown", "grid" })
        {
            var fourth = Content.KitByKey($"city_{layout}_4")!;
            var fifth = Content.KitByKey($"city_{layout}_5")!;
            Assert.Equal(now, fifth.MinTerrainGeneration);
            Assert.Equal(WorldDescription.RestaurantGeneration - 1, fifth.MaxTerrainGeneration); // #4592: the sixth kits follow
            Assert.Equal(now - 1, fourth.MaxTerrainGeneration);
            Assert.Equal((fourth.Extent, fourth.ModulesMin, fourth.ModulesMax, fourth.Layout), (fifth.Extent, fifth.ModulesMin, fifth.ModulesMax, fifth.Layout));
            string Entry(KitEntry e) => $"{e.Module}|{e.Min}|{e.Max}|{e.Required}|{e.Weight}";
            Assert.Equal(fourth.Entries.Select(Entry), fifth.Entries.Take(fourth.Entries.Count).Select(Entry));
            var police = fifth.Entries.Skip(fourth.Entries.Count).ToList();
            Assert.Equal(new[] { "city_police_1", "city_police_1_alien" }, police.Select(e => e.Module));
            Assert.All(police, e => Assert.True(e.Min == 0 && e.Max == 1 && !e.Required && IsPolice(e), $"{e.Module} is no free draw"));
        }

        // Never in a village (or a hamlet or a town): no kit of theirs, of any generation, names a police station.
        foreach (var kit in Content.StructureKits.Where(k => k.Kind == StructureKit.KindSettlement && k.Tier != "city"))
        {
            Assert.DoesNotContain(kit.Entries, IsPolice);
        }
    }

    /// <summary>About every second city of the fifth kits holds a police station (160 seeds per kit), never two, and a
    /// village planned in a world of generation 57 holds none.</summary>
    [Theory]
    [InlineData("city_grown_5")]
    [InlineData("city_grid_5")]
    public void AboutHalfTheCities_HaveAPoliceStation(string kit)
    {
        const int Seeds = 160;
        int stands = 0;
        for (long seed = 1; seed <= Seeds; seed++)
        {
            var plan = SettlementPlanner.Plan(new SettlementPlanRequest
            {
                Tier = "city",
                Seed = seed,
                Kit = Content.KitByKey(kit)!,
                Pool = Pool,
                Ground = SettlementPlannerTests.Hills,
                WaterSide = (int)(seed % 5) - 1,
            });
            int n = plan.Lots.Count(l => l.Function == StructureRoles.Police);
            Assert.True(n <= 1, $"{kit} seed {seed}: {n} police stations");
            stands += n;
        }

        double share = stands / (double)Seeds;
        _out.WriteLine($"{kit}: a police station in {share:P1} of the cities");
        Assert.InRange(share, 0.38, 0.62);
    }

    [Fact]
    public void AVillageOfGeneration57_IsPlannedWithoutAPoliceStation()
    {
        foreach (var kit in Content.KitsFor(StructureKit.KindSettlement, "village", null, "meadowlands", WorldDescription.PoliceStationGeneration))
        {
            for (long seed = 1; seed <= 20; seed++)
            {
                var plan = SettlementPlanner.Plan(new SettlementPlanRequest
                {
                    Tier = "village",
                    Seed = seed,
                    Kit = kit,
                    Pool = Pool,
                    Ground = SettlementPlannerTests.Hills,
                    WaterSide = -1,
                });
                Assert.DoesNotContain(plan.Lots, l => l.Function == StructureRoles.Police);
            }
        }
    }

    // ---- the post, the goods and the texts ------------------------------------------------------------------------------

    [Fact]
    public void TheOfficer_IsAVendorOfThePoliceGoods_InTheOldArmour_WithOneGuardianWeapon()
    {
        var post = CityPosts.ByMarker(CityPosts.PoliceOfficer)!;
        Assert.Equal(("vendor", CityPosts.PoliceTheme, CityPosts.PoliceFunction), (post.Role, post.Theme, post.Function));
        Assert.True(post.Trades);
        Assert.Equal(CityPosts.PoliceOfficerNameKey, post.NameKey);
        Assert.Equal("sps_police", post.Look);
        Assert.NotEqual("sps_guard", post.Look); // never the story's sleeper
        Assert.Equal(CityPosts.PoliceWeapons, post.HeldChoices);
        Assert.Equal(new[] { "guardian_sword", "guardian_spear", "guardian_laser" }, CityPosts.PoliceWeapons);
        Assert.All(CityPosts.PoliceWeapons, w => Assert.NotNull(Content.GetItem(w)));
        Assert.Equal(CityPosts.PoliceWeapons.OrderBy(w => w), Enumerable.Range(0, 30).Select(post.HeldFor).Distinct().OrderBy(w => w));
        Assert.Equal(post.HeldFor(7), post.HeldFor(7));
        Assert.Equal("npc_medkit", CityPosts.ByMarker(CityPosts.Pharmacist)!.HeldFor(7)); // a post without choices keeps its prop

        var counter = MarketCounters.Of(Content.Market, CityPosts.PoliceTheme)!;
        var sold = counter.Sells.Select(o => o.Item).ToList();
        foreach (string item in new[] { "binoculars", "thermal_binoculars", "shock_gloves", "shock_cuffs", "gauss_pistol", "laser_pistol" })
        {
            Assert.Contains(item, sold);
        }

        Assert.DoesNotContain(sold, i => i is "plasma_blaster" or "atom_blaster" or "plasma_sword" || i.StartsWith("guardian_", StringComparison.Ordinal)); // nothing too strong
        var values = Content.MarketValues;
        Assert.True(MarketCounters.BuyShare(Content.Market, values, CityPosts.PoliceTheme, "laser_pistol") > 0); // buys weapons
        Assert.True(MarketCounters.BuyShare(Content.Market, values, CityPosts.PoliceTheme, "helmet") > 0); // and armour
    }

    [Fact]
    public void TheStationAndTheOfficer_HaveTheirTexts_AndFiveLinesAboutTheSps_InEnglishAndGerman()
    {
        var en = TestLocales.Load("en");
        var de = TestLocales.Load("de");
        foreach (string key in new[] { CityPosts.PoliceOfficerNameKey, "ui.role_short.police", "ui.vendor.theme.police", "npc.activity.trading" })
        {
            Assert.True(en.ContainsKey(key) && de.ContainsKey(key), $"{key} is missing");
        }

        Assert.Equal("Police officer", en[CityPosts.PoliceOfficerNameKey]);
        Assert.Equal("Polizist", de[CityPosts.PoliceOfficerNameKey]);
        Assert.Equal("Police station", en["ui.role_short.police"]);
        Assert.Equal("Polizeiwache", de["ui.role_short.police"]);
        for (int turn = 0; turn < KeeperBanter.LineCount; turn++)
        {
            string key = KeeperBanter.OfficerKeyFor(turn);
            Assert.Equal($"npc.police_officer.line.{turn + 1}", key);
            Assert.True(en.ContainsKey(key) && de.ContainsKey(key), $"{key} is missing");
            Assert.True(en[key].Length <= 140, $"{key} is long for a speech bubble");
        }

        Assert.Equal("npc.police_officer.line.1", KeeperBanter.OfficerKeyFor(KeeperBanter.LineCount)); // round again
        Assert.False(en.ContainsKey($"npc.police_officer.line.{KeeperBanter.LineCount + 1}"), "a sixth line would never be said");
        Assert.Contains(Enumerable.Range(0, KeeperBanter.LineCount), t => en[KeeperBanter.OfficerKeyFor(t)].Contains("SPS", StringComparison.Ordinal));
    }

    // ---- in the world --------------------------------------------------------------------------------------------------

    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Player) Start(string name)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var transport = new RecordingTransport();
        var server = new SvGameServer(new ServerConfig
        {
            WorldName = name,
            Seed = 4480,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceLodges = false,
            PlaceLandmarks = false,
        }, Content, transport, repo);
        server.Start();
        var player = server.AddLocalPlayer("Visitor");
        player.State.AboardShip = false;
        player.State.Position = new Vector3f(0.5f, 200, 0.5f);
        return (server, transport, player);
    }

    /// <summary>Every Talk carries one of the officer's own lines, in turn, with a nod — beside the vendor's own talk — the
    /// officer sells the police goods, and nothing that finds the story's sleeper by his look finds the officer.</summary>
    [Fact]
    public void TheOfficer_TellsWhoTheyAre_OnEveryTalk_SellsThePoliceGoods_AndIsNeverTheSleeper()
    {
        var (server, transport, player) = Start("police_talk");
        int officer = server.AddCityPostResidentForTest(new Vector3f(1.7f, 200, 0.5f), CityPosts.PoliceOfficer, heldPick: 1);
        string me = player.State.PlayerId;
        var en = TestLocales.Load("en");
        try
        {
            Assert.Equal(CityPosts.PoliceOfficer, Assert.Single(server.CityPostResidentsForTest).Job);
            Assert.Equal("guardian_spear", Assert.Single(server.CityPostResidentsForTest).Held);
            Assert.DoesNotContain(officer, server.SleeperNpcIdsForTest());

            for (int talk = 0; talk < KeeperBanter.LineCount + 1; talk++)
            {
                server.TalkToNpcForTest(me, officer);
                var greetings = transport.Sent.Where(s => s.Conn == player.ConnectionId).Select(s => s.Msg).OfType<NpcGreeting>()
                    .Where(g => g.NpcId == officer).ToList();
                Assert.Equal(talk + 1, greetings.Count); // one line a talk, never two
                Assert.Equal(en[KeeperBanter.OfficerKeyFor(talk)], greetings.Last().Text);
                Assert.Equal(NpcGestures.Nod, greetings.Last().Gesture);
                Assert.Equal("police_officer", server.ActiveDialogForTest(me)?.Key); // #4501: his own talk, never the vendor's favour chain
            }

            server.SetCreditsForTest(me, 5000);
            var quote = server.MarketQuoteForTest(me, officer);
            Assert.Equal((string.Empty, CityPosts.PoliceTheme), (quote.Refusal, quote.Theme));
            var binoculars = quote.Offers.Single(o => o.Item == "binoculars");
            var bought = server.MarketTradeForTest(me, new MarketTradeIntent { VendorId = officer, Item = binoculars.Item, Lot = binoculars.Lot });
            Assert.True(bought.Success, bought.Reason);
            Assert.Equal(1, player.State.Inventory.CountOf("binoculars"));
        }
        finally
        {
            server.Stop();
        }
    }
}
