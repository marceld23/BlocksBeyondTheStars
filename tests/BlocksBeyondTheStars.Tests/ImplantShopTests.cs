// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The implant shop (terrain generation 61, #4619 — tools/gen_city_implant_shop_modules.py): the module by numbers (one front
/// door, the counter with the trader behind it, an armchair, the trader's bed, every spot reachable on foot and all of it
/// within the reach in which body parts can be changed), the seventh city kits (only a city draws it, about every second one,
/// at most one), the trader's counter, texts and lines, the shop as a place to change body parts — and the trader in a real
/// generation-61 city. Earth's district runs in <see cref="EarthCityBuildingsTests"/>, the untouched generation 60 in
/// <see cref="ImplantShopGenerationPinTests"/>.
/// </summary>
public sealed class ImplantShopTests : IDisposable
{
    private const string Family = "settlement_city_implant_shop";
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();
    private static readonly List<StructureTemplate> Shops = Pool.Where(t => t.Kit == Family).ToList();
    private static readonly string[] Goods = { "night_eyes_1", "eagle_eyes_1", "reflex_booster_1", "synth_muscles_1", "cyber_legs_1" };

    /// <summary>Every block the shop may use besides the material tokens: plain blocks, lamps, a plant, a seat and the bed.</summary>
    private static readonly HashSet<string> Plain = new(StringComparer.Ordinal)
    {
        "metal_panel", "strip_light_cyan", "light_white", "strip_light_warm", "glass", "flower_pot", "wood_planks_light", "wood_planks",
        "table_lamp", "floor_lamp", "aluminium_block", "cushion", "wood_crate", "steel_floor", "bed",
    };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_implant_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly ITestOutputHelper _out;

    public ImplantShopTests(ITestOutputHelper output) => _out = output;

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
    public void TheTwoModules_AreSmallCityBuildingsOfGeneration61_WithOneFrontDoor_TheTrader_AndAFreeDoorLane()
    {
        Assert.Equal(new[] { false, true }, Shops.Select(t => t.IsAlienStyle).OrderBy(a => a));
        foreach (var t in Shops)
        {
            Assert.Equal(StructureRoles.ImplantShop, t.Function);
            Assert.Equal(CityPosts.ImplantShopFunction, t.Function);
            Assert.True(StructureRoles.IsCityBuilding(t.Function));
            Assert.Equal(1, StructureRoles.Ring(t.Function)); // between the plaza and the edge, like the pharmacy
            Assert.Equal("city", t.Tier);
            Assert.Equal(WorldDescription.ImplantShopGeneration, t.MinTerrainGeneration);
            Assert.Equal((11, 11, 10), (t.Width, t.Height, t.Length));
            Assert.Empty(t.Rows); // expanded at load

            var entrance = Assert.Single(MarkersOf(t, SettlementPlanBuilder.EntranceMarker));
            Assert.Equal((1, 0), (entrance.Y, entrance.Z)); // the road side
            var front = Assert.Single(t.Cells, c => c.Kind == "marker" && RoomFurnisher.IsDoorMarker(c.Id) && c.Y == 1 && c.Z <= 3);
            Assert.Equal(entrance.X, front.X);
            Assert.Single(MarkersOf(t, CityPosts.CyborgTrader));
            foreach (string other in CityPosts.All.Select(p => p.Marker).Where(m => m != CityPosts.CyborgTrader).Concat(new[] { CityPosts.Clock, "room", "npc" }))
            {
                Assert.Empty(MarkersOf(t, other)); // furnished here; the trader is the one resident
            }

            var blocked = RoomFurnisher.BlockedDoorLanes(t);
            Assert.True(blocked.Count == 0, $"{t.Key}: a door lane is blocked at {string.Join(" ", blocked.Take(3))}");
        }
    }

    [Fact]
    public void TheCounter_TheBed_AndTheArmchair_AreReachableOnFoot_AndAPartCanBeChangedInTheWholeShop()
    {
        foreach (var t in Shops)
        {
            var blocks = BlocksOf(t);
            bool Solid(Vector3i c) => blocks.ContainsKey((c.X, c.Y, c.Z));
            bool Free(Vector3i c) => !Solid(c);
            bool Standable(Vector3i c) => c.X >= 0 && c.Z >= 0 && c.X < t.Width && c.Z < t.Length && c.Y > 0
                && Solid(new Vector3i(c.X, c.Y - 1, c.Z)) && Free(c) && Free(new Vector3i(c.X, c.Y + 1, c.Z));
            var entrance = Assert.Single(MarkersOf(t, SettlementPlanBuilder.EntranceMarker));
            var start = new Vector3i(entrance.X, 1, entrance.Z);
            Assert.True(Standable(start), $"{t.Key}: the entrance is blocked");
            bool Reach(Vector3i goal) => NpcGridPath.Find(start, goal, Standable, Free, null, new NpcGridPath.Limits(24, 24, 8000), out _) != null;

            var trader = Assert.Single(MarkersOf(t, CityPosts.CyborgTrader));
            var bed = Assert.Single(blocks.Values, c => ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.BedHead);
            Assert.Equal(FurnitureShapes.BedKey, bed.Id);
            Assert.True(Math.Abs(bed.X - trader.X) + Math.Abs(bed.Z - trader.Z) <= SvGameServer.CityPostBedReach, "the bed is the shop's own");
            Assert.True(Reach(new Vector3i(trader.X, trader.Y, trader.Z)), $"{t.Key}: the way behind the counter is blocked");
            Assert.True(Reach(new Vector3i(bed.X, bed.Y, bed.Z)), $"{t.Key}: the bed cannot be reached");
            Assert.Contains(new[] { trader.X - 1, trader.X, trader.X + 1 }, x =>
                blocks.TryGetValue((x, 1, trader.Z - 1), out var plank) && ShapeCode.ShapeOf(plank.Shape) == (int)BlockShape.Table);

            var chair = Assert.Single(blocks.Values, c => ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.Armchair);
            Assert.True(FurnitureShapes.TrySeatFacingYawDegrees(chair.Shape, out _));
            Assert.Equal((0, ShapeCode.UpPlusY), (ShapeCode.OrientationOf(chair.Shape), ShapeCode.UpFaceOf(chair.Shape))); // upright, looking at the street
            Assert.True(Reach(new Vector3i(chair.X - 1, 1, chair.Z)), $"{t.Key}: nobody gets to the armchair");

            // Every spot of the shop room, up to the armchair — but not the street in front of the next house.
            int partition = Assert.Single(MarkersOf(t, "door_slide"), d => d.Z > 3).Z;
            double Far(int x, int z) => Math.Sqrt(((x - trader.X) * (x - trader.X)) + ((z - trader.Z) * (z - trader.Z)));
            for (int x = 1; x < t.Width - 1; x++)
            {
                for (int z = 2; z < partition; z++)
                {
                    Assert.True(Far(x, z) <= BodyUpgradeSystem.ImplantShopReach, $"{t.Key}: too far to change a part at ({x},{z})");
                }
            }

            Assert.True(Far(t.Width + 3, trader.Z) > BodyUpgradeSystem.ImplantShopReach);
        }
    }

    [Fact]
    public void TheFront_ShowsABigRobotEye_AndTheShopUsesPlainBlocksOnly()
    {
        foreach (var t in Shops)
        {
            var blocks = BlocksOf(t);
            Assert.Equal("light_white", blocks[(5, 8, 1)].Id); // the pupil …
            foreach (var (x, y) in new[] { (4, 8), (6, 8), (5, 7), (5, 9) })
            {
                Assert.Equal("strip_light_cyan", blocks[(x, y, 1)].Id); // … the iris …
            }

            foreach (var (x, y) in new[] { (3, 8), (7, 8), (5, 6), (5, 10) })
            {
                Assert.Equal("metal_panel", blocks[(x, y, 1)].Id); // … in a metal ring
            }
        }

        foreach (var t in Shops.Append(Assert.Single(Pool, m => m.Key == "earth_implant_shop_1")))
        {
            foreach (var c in t.Cells.Where(c => c.Kind == "block"))
            {
                Assert.True(MaterialTokens.IsToken(c.Id) || Content.GetBlock(c.Id) is not null, $"{t.Key}: unknown block '{c.Id}'");
                Assert.False(c.Id is "heal_tank" or "clone_tank" or "workbench" or "bio_lab", $"{t.Key}: '{c.Id}' at ({c.X},{c.Y},{c.Z}) works");
                Assert.Null(TemplateDevices.DataFor(c));
                Assert.True(t.Kit != Family || MaterialTokens.IsToken(c.Id) || Plain.Contains(c.Id), $"{t.Key}: '{c.Id}' at ({c.X},{c.Y},{c.Z})");
            }
        }
    }

    // ---- the kits ------------------------------------------------------------------------------------------------------

    private static bool IsShop(KitEntry e) => SettlementPlanner.ModuleByKey(Pool, e.Module)?.FunctionOrRole == StructureRoles.ImplantShop;

    [Fact]
    public void TheSeventhCityKits_AreDrawnFromGeneration61_AreTheSixthPlusTheShop_AndNoOtherTierDrawsIt()
    {
        int now = WorldDescription.ImplantShopGeneration;
        string[] Keys(int generation) => Content.KitsFor(StructureKit.KindSettlement, "city", null, "meadowlands", generation)
            .Select(k => k.Key).OrderByDescending(k => k, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "city_grown_7", "city_grid_7" }, Keys(now));
        Assert.Equal(new[] { "city_grown_7", "city_grid_7" }, Keys(WorldDescription.TownLifeGeneration - 1)); // the eighth kits follow (#4682)
        Assert.Equal(new[] { "city_grown_6", "city_grid_6" }, Keys(now - 1));
        var before = Content.OutgrownKitsFor(StructureKit.KindSettlement, "city", null, "meadowlands", now).Select(k => k.Key).ToList();
        Assert.Contains("city_grown_6", before); // the rare draw from before still reaches them
        Assert.DoesNotContain("city_grown_7", before);

        foreach (string layout in new[] { "grown", "grid" })
        {
            var sixth = Content.KitByKey($"city_{layout}_6")!;
            var seventh = Content.KitByKey($"city_{layout}_7")!;
            Assert.Equal((now, WorldDescription.TownLifeGeneration - 1, now - 1), (seventh.MinTerrainGeneration, seventh.MaxTerrainGeneration, sixth.MaxTerrainGeneration));
            Assert.Equal((sixth.Extent, sixth.ModulesMin, sixth.ModulesMax, sixth.Layout), (seventh.Extent, seventh.ModulesMin, seventh.ModulesMax, seventh.Layout));
            string Entry(KitEntry e) => $"{e.Module}|{e.Min}|{e.Max}|{e.Required}|{e.Weight}";
            Assert.Equal(sixth.Entries.Select(Entry), seventh.Entries.Take(sixth.Entries.Count).Select(Entry));
            var added = seventh.Entries.Skip(sixth.Entries.Count).ToList();
            Assert.Equal(new[] { "city_implant_shop_1", "city_implant_shop_1_alien" }, added.Select(e => e.Module));
            Assert.All(added, e => Assert.True(e.Min == 0 && e.Max == 1 && !e.Required && IsShop(e), $"{e.Module} is no free draw"));
        }

        foreach (var kit in Content.StructureKits.Where(k => k.Kind == StructureKit.KindSettlement && k.Tier != "city"))
        {
            Assert.DoesNotContain(kit.Entries, IsShop);
        }
    }

    /// <summary>About every second city of the seventh kits holds an implant shop (160 seeds per kit), never two.</summary>
    [Theory]
    [InlineData("city_grown_7")]
    [InlineData("city_grid_7")]
    public void AboutHalfTheCities_HaveAnImplantShop_AtMostOne(string kit)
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
            int n = plan.Lots.Count(l => l.Function == StructureRoles.ImplantShop);
            Assert.True(n <= 1, $"{kit} seed {seed}: {n} implant shops");
            stands += n;
        }

        double share = stands / (double)Seeds;
        _out.WriteLine($"{kit}: an implant shop in {share:P1} of the cities");
        Assert.InRange(share, 0.38, 0.62);
    }

    // ---- the post, the counter and the texts -----------------------------------------------------------------------------

    [Fact]
    public void TheTrader_SellsTheTierOneCyberPartsOnly_OneOrTwoADay_AtTheOrdinaryValue()
    {
        var post = CityPosts.ByMarker(CityPosts.CyborgTrader)!;
        Assert.Equal(("cyborg_trader", "vendor", "implant_shop", "implant_shop", "cyborg"), (post.Marker, post.Role, post.Theme, post.Function, post.Look));
        Assert.True(post.Trades);
        Assert.Equal(CityPosts.CyborgTraderNameKey, post.NameKey);
        Assert.Equal(string.Empty, post.HeldFor(7));

        var counter = MarketCounters.Of(Content.Market, CityPosts.ImplantShopTheme)!;
        Assert.Empty(counter.Buys);
        Assert.Equal(Goods.OrderBy(i => i, StringComparer.Ordinal), counter.Sells.Select(o => o.Item).OrderBy(i => i, StringComparer.Ordinal));
        Assert.Equal(Goods.OrderBy(i => i, StringComparer.Ordinal), Content.Items.Values
            .Where(i => i.Body is { Tier: 1, Kind: BodyPartDefinition.Cyber }).Select(i => i.Key).OrderBy(i => i, StringComparer.Ordinal)); // all there are, no bionic one, no tier II
        Assert.All(counter.Sells, o => Assert.True(o.Exclusive && o.Stock == 1 && o.Price == 0, o.Item)); // never with the travelling merchant; no price of its own
        Assert.Equal(1.0, counter.PriceFactor * Content.Market.Rules.StockFactorLow, 2); // a part costs about its value: one on the shelf is always the last one

        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        for (long day = 0; day < 30; day++)
        {
            var today = counter.Sells.Where(o => MarketCounters.OfferedOnDay(CityPosts.ImplantShopTheme, o, day)).Select(o => o.Item).ToList();
            Assert.InRange(today.Count, 1, 2);
            today.ForEach(i => seen[i] = seen.GetValueOrDefault(i) + 1);
        }

        Assert.All(Goods, i => Assert.Equal(10, seen[i])); // every third day, each in turn
    }

    [Fact]
    public void TheShopAndTheTrader_HaveTheirTexts_AndFiveLines_InEnglishAndGerman()
    {
        var en = TestLocales.Load("en");
        var de = TestLocales.Load("de");
        foreach (string key in new[] { CityPosts.CyborgTraderNameKey, "ui.role_short.implant_shop", "ui.vendor.theme.implant_shop" })
        {
            Assert.True(en.ContainsKey(key) && de.ContainsKey(key), $"{key} is missing");
        }

        for (int turn = 0; turn < KeeperBanter.LineCount; turn++)
        {
            string key = KeeperBanter.CyborgTraderKeyFor(turn);
            Assert.Equal($"npc.cyborg_trader.line.{turn + 1}", key);
            Assert.True(en.ContainsKey(key) && de.ContainsKey(key), $"{key} is missing");
            Assert.True(en[key].Length <= 140 && de[key].Length <= 140, $"{key} is long for a speech bubble");
        }

        Assert.Equal("npc.cyborg_trader.line.1", KeeperBanter.CyborgTraderKeyFor(KeeperBanter.LineCount)); // round again
        Assert.False(en.ContainsKey($"npc.cyborg_trader.line.{KeeperBanter.LineCount + 1}"), "a sixth line would never be said");

        // Every text that lists the places names the shop by its own word.
        foreach (string key in new[] { "srv.body.need_heal_tank", "ui.body.away", "ui.body.why_away" })
        {
            Assert.Contains("implant shop", en[key], StringComparison.Ordinal);
            Assert.Contains(de["ui.role_short.implant_shop"], de[key], StringComparison.Ordinal);
        }
    }

    // ---- in the world --------------------------------------------------------------------------------------------------

    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Player) Start(string name, string? planet = null, long seed = 4619)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var transport = new RecordingTransport();
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = planet != null,
            PlaceLodges = false,
            PlaceLandmarks = false,
        };
        if (planet != null)
        {
            config.StartPlanet = planet;
            config.World.TerrainGeneration = WorldDescription.ImplantShopGeneration;
            config.World.Settlements = Frequency.Frequent;
        }

        var server = new SvGameServer(config, Content, transport, repo);
        server.Start();
        var player = server.AddLocalPlayer("Guest");
        player.State.AboardShip = false;
        player.State.Position = new Vector3f(0.5f, 200, 0.5f);
        return (server, transport, player);
    }

    private static int SlotOf(PlayerState p, string item)
        => Enumerable.Range(0, p.Inventory.SlotCount).First(i => p.Inventory.Slots[i] is { IsEmpty: false } s && s.Item == item);

    /// <summary>Every Talk carries one of the trader's own lines, in turn; the counter charges the ordinary value for one of
    /// each part of the day, without any research — and the last one sold is gone until its next turn.</summary>
    [Fact]
    public void TheTrader_Talks_AndSellsOneOfEachPartOfTheDay_WithoutResearch()
    {
        var (server, transport, player) = Start("cyborg_talk");
        int trader = server.AddCityPostResidentForTest(new Vector3f(1.7f, 200, 0.5f), CityPosts.CyborgTrader);
        string me = player.State.PlayerId;
        var en = TestLocales.Load("en");
        try
        {
            for (int talk = 0; talk < KeeperBanter.LineCount + 1; talk++)
            {
                server.TalkToNpcForTest(me, trader);
                var greetings = transport.Sent.Where(s => s.Conn == player.ConnectionId).Select(s => s.Msg).OfType<NpcGreeting>()
                    .Where(g => g.NpcId == trader).ToList();
                Assert.Equal(talk + 1, greetings.Count); // one line a talk, never two
                Assert.Equal(en[KeeperBanter.CyborgTraderKeyFor(talk)], greetings.Last().Text);
                Assert.Null(server.ActiveDialogForTest(me)); // no favour chain of the ordinary vendors
            }

            Assert.DoesNotContain(BodyUpgrades.BaseBlueprint, player.State.UnlockedBlueprints);
            var prices = new SortedDictionary<string, int>(StringComparer.Ordinal);
            for (int day = 0; day < 3; day++)
            {
                server.SetSystemTimeDaysForTest(day + 0.25);
                server.SetCreditsForTest(me, 100_000);
                var quote = server.MarketQuoteForTest(me, trader);
                Assert.Equal((string.Empty, CityPosts.ImplantShopTheme), (quote.Refusal, quote.Theme));
                Assert.InRange(quote.Offers.Count, 1, 2);
                Assert.Empty(quote.Blueprints); // the part, never the knowledge
                foreach (var offer in quote.Offers)
                {
                    Assert.Equal(1, offer.Lot);
                    int credits = server.CreditsForTest(me);
                    var bought = server.MarketTradeForTest(me, new MarketTradeIntent { VendorId = trader, Item = offer.Item, Lot = 1 });
                    Assert.True(bought.Success, bought.Reason);
                    prices[offer.Item] = credits - server.CreditsForTest(me);
                    Assert.Equal(offer.Price, prices[offer.Item]);
                    Assert.Equal(offer.FullPrice, offer.Price); // no discount …
                    double value = Content.MarketValues.Of(offer.Item); // … the counter's factor takes back what a shelf of one adds …
                    Assert.InRange(prices[offer.Item] / value, 0.99 * (1 - Content.Market.Rules.DayRateSwing), 1.01 * (1 + Content.Market.Rules.DayRateSwing)); // … and the day rate stays
                    _out.WriteLine($"{offer.Item}: {prices[offer.Item]} credits on day {day} (value {Content.MarketValues.Of(offer.Item):F0})");
                    Assert.Equal(1, player.State.Inventory.CountOf(offer.Item));
                    var again = server.MarketTradeForTest(me, new MarketTradeIntent { VendorId = trader, Item = offer.Item, Lot = 1 });
                    Assert.False(again.Success); // one of each in stock
                }
            }

            Assert.Equal(Goods.OrderBy(i => i, StringComparer.Ordinal), prices.Keys);
            Assert.DoesNotContain(BodyUpgrades.BaseBlueprint, player.State.UnlockedBlueprints); // buying teaches nothing
        }
        finally
        {
            server.Stop();
        }
    }

    /// <summary>The shop is a place to change body parts, for a player who researched nothing: a part goes in and out within
    /// reach of the trader's post and nowhere else, and the server's word for the client's page comes and goes with it.</summary>
    [Fact]
    public void ABodyPart_GoesInAndOut_InTheShop_AndIsRefusedAwayFromIt()
    {
        var (server, transport, player) = Start("cyborg_change");
        var p = player.State;
        try
        {
            var shop = new Vector3f(1.7f, 200, 0.5f);
            server.AddCityPostResidentForTest(shop, CityPosts.CyborgTrader);
            server.AddCityPostResidentForTest(new Vector3f(60.5f, 200, 0.5f), CityPosts.Pharmacist);
            int legs = (int)EquipSlot.BodyLegs;
            p.Inventory.Add("cyber_legs_1", 1, 1);

            void At(float x) => p.Position = new Vector3f(x, 200, 0.5f);
            bool Offered() => server.StationsInReachForTest(p.PlayerId).Available.Contains(BodyUpgrades.ChangePlace);
            int Installed() => p.Equipment.CountOf("cyber_legs_1");

            foreach (float away in new[] { 1.7f + BodyUpgradeSystem.ImplantShopReach + 0.5f, 60.5f }) // the street; another keeper's post
            {
                At(away);
                Assert.False(Offered());
                server.EquipItemForTest("Guest", SlotOf(p, "cyber_legs_1"));
                Assert.Equal(0, Installed());
                Assert.Equal(1, p.Inventory.CountOf("cyber_legs_1")); // nothing lost
            }

            At(1.7f + BodyUpgradeSystem.ImplantShopReach - 0.5f);
            Assert.False(server.NearHealTankForTest(p.PlayerId)); // the shop itself, no tank
            Assert.True(Offered());
            server.EquipItemForTest("Guest", SlotOf(p, "cyber_legs_1"));
            Assert.Equal("cyber_legs_1", p.Equipment.Slots[legs]!.Item);

            At(60.5f);
            server.UnequipItemForTest("Guest", legs);
            Assert.Equal(1, Installed()); // it stays in on the road
            At(2f);
            server.UnequipItemForTest("Guest", legs);
            Assert.Equal((0, 1), (Installed(), p.Inventory.CountOf("cyber_legs_1")));
        }
        finally
        {
            server.Stop();
        }
    }

    /// <summary>A generation-61 world whose start planet has a city with an implant shop (found by a seed search over the
    /// generated worlds; a change of the city kits may ask for another seed).</summary>
    private const string CityPlanet = "meadowlands";
    private const long CitySeed = 1;

    /// <summary>End to end: the trader of a real city lives in the shop's back room, stands behind the counter by day in the
    /// cyborg's look, sells, and lets a guest change a part in the armchair — and is the same person after a restart.</summary>
    [Fact]
    public void TheTraderOfARealCity_LivesInTheShop_StandsAtTheCounter_Sells_AndStaysAfterARestart()
    {
        var (server, _, player) = Start("city61", CityPlanet, CitySeed);
        string me = player.State.PlayerId;
        (string Name, Vector3i? Bed, string PersonKey, string Settlement) before;
        try
        {
            var homes = server.SettlementInstancesForTest.Where(s => !s.Ruined && s.Markers.Any(m => m.Type == CityPosts.CyborgTrader)).ToList();
            Assert.NotEmpty(homes);
            Assert.All(homes, s => Assert.Equal("city", s.Tier));
            Assert.All(homes, s => Assert.Single(s.Markers, m => m.Type == CityPosts.CyborgTrader)); // at most one per city
            var city = homes[0];
            var post = city.Markers.Single(m => m.Type == CityPosts.CyborgTrader).Pos;

            var trader = Assert.Single(server.CityPostResidentsForTest, p => p.Job == CityPosts.CyborgTrader && p.Settlement == city.Name);
            Assert.Equal((post.X, post.Z), (trader.Work.X, trader.Work.Z));
            Assert.NotNull(trader.Bed);
            Assert.True(Math.Abs(trader.Bed!.Value.X - post.X) + Math.Abs(trader.Bed.Value.Z - post.Z) <= 13, "the bed is the shop's own");
            var line = server.NpcFingerprintForTest().Select(l => l.Split('|')).Single(f => f[0] == trader.Id.ToString(CultureInfo.InvariantCulture));
            Assert.Equal(CityPosts.CyborgLook, line[12]);

            player.State.Position = new Vector3f(trader.Work.X + 1f, trader.Work.Y, trader.Work.Z);
            server.SetLocalDayFractionForTest(0.4, trader.Work.X);
            for (int i = 0; i < 5; i++)
            {
                server.TickForTest(1.0);
            }

            var at = server.NpcSnapshots.Single(n => n.Id == trader.Id).Pos;
            Assert.True(Math.Abs(at.X - post.X) + Math.Abs(at.Z - post.Z) <= 4f, $"by day the trader stands at the counter, not at ({at.X},{at.Z})");
            server.SetCreditsForTest(me, 100_000);
            var quote = server.MarketQuoteForTest(me, trader.Id);
            Assert.Equal((string.Empty, CityPosts.ImplantShopTheme), (quote.Refusal, quote.Theme));
            string part = quote.Offers[0].Item;
            Assert.True(MarketTestWorld.BuyOn(server, me, trader.Id, part, 1).Success);
            Assert.Contains(BodyUpgrades.ChangePlace, server.StationsInReachForTest(me).Available);
            server.EquipItemForTest("Guest", SlotOf(player.State, part));
            Assert.Equal(1, player.State.Equipment.CountOf(part)); // bought and installed at the counter
            before = (trader.Name, trader.Bed, trader.PersonKey, trader.Settlement);
        }
        finally
        {
            server.Stop();
            _repos[^1].Dispose();
            _repos.RemoveAt(_repos.Count - 1);
        }

        var (again, _, _) = Start("city61", CityPlanet, CitySeed);
        try
        {
            var trader = Assert.Single(again.CityPostResidentsForTest, p => p.Job == CityPosts.CyborgTrader && p.Settlement == before.Settlement);
            Assert.Equal(before, (trader.Name, trader.Bed, trader.PersonKey, trader.Settlement));
        }
        finally
        {
            again.Stop();
        }
    }
}
