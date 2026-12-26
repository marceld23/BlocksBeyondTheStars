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
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The restaurant (terrain generation 60, #4592, #4593 — tools/gen_city_restaurant_modules.py): the module by numbers (one
/// front door, tables with real seats, the waiter behind the counter, a kitchen that is scenery only, the waiter's bed, every
/// spot reachable on foot), the sixth city kits (only a city draws it, about every second one, at most one), the waiter's
/// post, menu, texts and lines — and the waiter in the world, in a real generation-60 city too. The share among the other city
/// buildings and the baked signs run in <see cref="CityBuildingsPlanTests"/>, Earth's restaurant district in
/// <see cref="EarthCityBuildingsTests"/>, the untouched generation 59 in <see cref="RestaurantGenerationPinTests"/>.
/// </summary>
public sealed class RestaurantTests : IDisposable
{
    private const string Family = "settlement_city_restaurant";
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();
    private static readonly List<StructureTemplate> Restaurants = Pool.Where(t => t.Kit == Family).ToList();

    /// <summary>Every block the restaurant may use besides the material tokens: plain blocks, lamps, plants, the bed — and
    /// kitchen furniture that does nothing.</summary>
    private static readonly HashSet<string> Plain = new(StringComparer.Ordinal)
    {
        "glass", "travertine", "wood_planks", "wood_planks_light", "wood_planks_mahogany", "iron_block", "metal_panel", "bricks",
        "blackened_sandstone", "light_white", "strip_light_warm", "lantern", "table_lamp", "flower_pot", "crate", "wood_crate",
        "fridge", "sink", "bed",
    };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_restaurant_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly ITestOutputHelper _out;

    public RestaurantTests(ITestOutputHelper output) => _out = output;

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

    private static List<TemplateCell> ShapesOf(StructureTemplate t, BlockShape shape)
        => t.Cells.Where(c => c.Kind == "block" && ShapeCode.ShapeOf(c.Shape) == (int)shape).ToList();

    // ---- the module ----------------------------------------------------------------------------------------------------

    [Fact]
    public void TheTwoModules_AreCityBuildingsOfGeneration60_WithOneFrontDoor_TheWaiter_AndAFreeDoorLane()
    {
        Assert.Equal(new[] { false, true }, Restaurants.Select(t => t.IsAlienStyle).OrderBy(a => a));
        foreach (var t in Restaurants)
        {
            Assert.Equal(StructureRoles.Restaurant, t.Function);
            Assert.Equal(CityPosts.RestaurantFunction, t.Function);
            Assert.True(StructureRoles.IsCityBuilding(t.Function));
            Assert.Equal(1, StructureRoles.Ring(t.Function)); // between the plaza and the edge, like the pharmacy
            Assert.Equal("city", t.Tier);
            Assert.Equal(WorldDescription.RestaurantGeneration, t.MinTerrainGeneration);
            Assert.Equal((15, 9, 13), (t.Width, t.Height, t.Length));
            Assert.Empty(t.Rows); // expanded at load

            var entrance = Assert.Single(MarkersOf(t, SettlementPlanBuilder.EntranceMarker));
            Assert.Equal((1, 0), (entrance.Y, entrance.Z)); // the road side
            var front = Assert.Single(t.Cells, c => c.Kind == "marker" && RoomFurnisher.IsDoorMarker(c.Id) && c.Y == 1 && c.Z <= 3);
            Assert.Equal(entrance.X, front.X);
            Assert.Single(MarkersOf(t, CityPosts.Waiter));
            foreach (string other in new[] { CityPosts.Mayor, CityPosts.Pharmacist, CityPosts.Mechanic, CityPosts.PoliceOfficer, CityPosts.Clock, "room", "npc", "tavern" })
            {
                Assert.Empty(MarkersOf(t, other)); // furnished here; the waiter is the one resident
            }

            var blocked = RoomFurnisher.BlockedDoorLanes(t);
            Assert.True(blocked.Count == 0, $"{t.Key}: a door lane is blocked at {string.Join(" ", blocked.Take(3))}");
        }
    }

    [Fact]
    public void TheWaiter_TheBed_AndEverySeat_AreReachableOnFoot_FromTheStreet()
    {
        foreach (var t in Restaurants)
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

            var waiter = Assert.Single(MarkersOf(t, CityPosts.Waiter));
            var bed = Assert.Single(ShapesOf(t, BlockShape.BedHead));
            Assert.Equal(FurnitureShapes.BedKey, bed.Id);
            Assert.True(Math.Abs(bed.X - waiter.X) + Math.Abs(bed.Z - waiter.Z) <= SvGameServer.CityPostBedReach, "the bed is the restaurant's own");
            Assert.True(Reach(new Vector3i(waiter.X, waiter.Y, waiter.Z)), $"{t.Key}: the way behind the counter is blocked");
            Assert.True(Reach(new Vector3i(bed.X, bed.Y, bed.Z)), $"{t.Key}: the bed cannot be reached");

            // Real seats: a chair stands on a table's side with its back away from it, and a guest can walk up to it.
            var chairs = ShapesOf(t, BlockShape.Chair);
            Assert.Equal(13, chairs.Count);
            Assert.Equal(4, chairs.Count(c => c.Z < 2)); // the terrace's two tables
            foreach (var chair in chairs)
            {
                Assert.True(FurnitureShapes.IsSeat(ShapeCode.ShapeOf(chair.Shape)));
                int toTable = ShapeCode.OrientationOf(chair.Shape) == 1 ? 1 : -1; // yaw 1: west of its table, yaw 3: east of it
                Assert.True(blocks.TryGetValue((chair.X + toTable, 1, chair.Z), out var table) && ShapeCode.ShapeOf(table.Shape) == (int)BlockShape.Table,
                    $"{t.Key}: the chair at ({chair.X},{chair.Z}) looks away from its table");
                var beside = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Select(o => new Vector3i(chair.X + o.Item1, 1, chair.Z + o.Item2));
                Assert.True(beside.Any(c => Standable(c) && (c == start || Reach(c))), $"{t.Key}: nobody gets to the chair at ({chair.X},{chair.Z})");
            }

            // The waiter stands behind the counter (a row of tables right in front of the post).
            foreach (int x in new[] { waiter.X - 1, waiter.X, waiter.X + 1 })
            {
                Assert.True(blocks.TryGetValue((x, 1, waiter.Z - 1), out var plank) && ShapeCode.ShapeOf(plank.Shape) == (int)BlockShape.Table);
            }
        }
    }

    [Fact]
    public void TheFront_HasAnAwning_DisplayWindows_Lanterns_AndThePlate()
    {
        foreach (var t in Restaurants)
        {
            var blocks = BlocksOf(t);
            int wall = Assert.Single(MarkersOf(t, "door_slide"), d => d.Z <= 3).Z;
            var awning = Enumerable.Range(0, t.Width).Select(x => blocks.TryGetValue((x, 4, wall - 1), out var c) ? c : null).ToList();
            Assert.All(awning, c => Assert.True(c != null && ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.Slab, $"{t.Key}: a gap in the awning"));
            Assert.Equal(2, awning.Select(c => c!.Id).Distinct().Count()); // striped
            Assert.True(blocks.Values.Count(c => c.Z == wall && c.Id == "glass") >= 20, $"{t.Key}: display windows");
            Assert.Equal(2, blocks.Values.Count(c => c.Z < wall && c.Id == "lantern"));
            Assert.True(blocks.Values.Count(c => c.Id == "flower_pot") >= 6, $"{t.Key}: plants");
            Assert.True(blocks.Values.Count(c => c.Z == wall && c.Y > 5 && c.Id is "light_white" or "strip_light_warm") >= 9, $"{t.Key}: the lit plate");
            Assert.DoesNotContain(blocks.Values, c => c.Id == "light_blue"); // the police station's sign, not ours
        }
    }

    [Fact]
    public void TheRestaurant_UsesNoBlockThatWorks_AndNoNewBlock()
    {
        foreach (var t in Restaurants.Append(Assert.Single(Pool, m => m.Key == "earth_restaurant_1")))
        {
            foreach (var c in t.Cells.Where(c => c.Kind == "block"))
            {
                Assert.True(MaterialTokens.IsToken(c.Id) || Content.GetBlock(c.Id) is not null, $"{t.Key}: unknown block '{c.Id}'");
                Assert.False(c.Id is "stove" or "campfire" or "workbench" or "vending_machine", $"{t.Key}: '{c.Id}' at ({c.X},{c.Y},{c.Z}) works");
                Assert.Null(TemplateDevices.DataFor(c));
                Assert.True(t.Kit != Family || MaterialTokens.IsToken(c.Id) || Plain.Contains(c.Id), $"{t.Key}: '{c.Id}' at ({c.X},{c.Y},{c.Z})");
            }
        }
    }

    // ---- the kits ------------------------------------------------------------------------------------------------------

    private static bool IsRestaurant(KitEntry e) => SettlementPlanner.ModuleByKey(Pool, e.Module)?.FunctionOrRole == StructureRoles.Restaurant;

    [Fact]
    public void TheSixthCityKits_AreDrawnFromGeneration60_AreTheFifthPlusTheRestaurant_AndNoOtherTierDrawsIt()
    {
        int now = WorldDescription.RestaurantGeneration;
        string[] Keys(int generation) => Content.KitsFor(StructureKit.KindSettlement, "city", null, "meadowlands", generation)
            .Select(k => k.Key).OrderByDescending(k => k, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "city_grown_6", "city_grid_6" }, Keys(now));
        Assert.Equal(new[] { "city_grown_6", "city_grid_6" }, Keys(WorldDescription.ImplantShopGeneration - 1)); // #4619: the seventh kits follow
        Assert.Equal(new[] { "city_grown_5", "city_grid_5" }, Keys(now - 1));
        var before = Content.OutgrownKitsFor(StructureKit.KindSettlement, "city", null, "meadowlands", now).Select(k => k.Key).ToList();
        Assert.Contains("city_grown_5", before); // the rare draw from before still reaches them
        Assert.DoesNotContain("city_grown_6", before);

        foreach (string layout in new[] { "grown", "grid" })
        {
            var fifth = Content.KitByKey($"city_{layout}_5")!;
            var sixth = Content.KitByKey($"city_{layout}_6")!;
            Assert.Equal((now, WorldDescription.ImplantShopGeneration - 1, now - 1), (sixth.MinTerrainGeneration, sixth.MaxTerrainGeneration, fifth.MaxTerrainGeneration));
            Assert.Equal((fifth.Extent, fifth.ModulesMin, fifth.ModulesMax, fifth.Layout), (sixth.Extent, sixth.ModulesMin, sixth.ModulesMax, sixth.Layout));
            string Entry(KitEntry e) => $"{e.Module}|{e.Min}|{e.Max}|{e.Required}|{e.Weight}";
            Assert.Equal(fifth.Entries.Select(Entry), sixth.Entries.Take(fifth.Entries.Count).Select(Entry));
            var added = sixth.Entries.Skip(fifth.Entries.Count).ToList();
            Assert.Equal(new[] { "city_restaurant_1", "city_restaurant_1_alien" }, added.Select(e => e.Module));
            Assert.All(added, e => Assert.True(e.Min == 0 && e.Max == 1 && !e.Required && IsRestaurant(e), $"{e.Module} is no free draw"));
        }

        // Never in a town, a village or a hamlet: no kit of theirs, of any generation, names a restaurant.
        foreach (var kit in Content.StructureKits.Where(k => k.Kind == StructureKit.KindSettlement && k.Tier != "city"))
        {
            Assert.DoesNotContain(kit.Entries, IsRestaurant);
        }
    }

    private static SettlementPlan PlanOf(string tier, StructureKit kit, long seed)
        => SettlementPlanner.Plan(new SettlementPlanRequest
        {
            Tier = tier,
            Seed = seed,
            Kit = kit,
            Pool = Pool,
            Ground = SettlementPlannerTests.Hills,
            WaterSide = (int)(seed % 5) - 1,
        });

    /// <summary>About every second city of the sixth kits holds a restaurant (160 seeds per kit), never two.</summary>
    [Theory]
    [InlineData("city_grown_6")]
    [InlineData("city_grid_6")]
    public void AboutHalfTheCities_HaveARestaurant_AtMostOne(string kit)
    {
        const int Seeds = 160;
        int stands = 0;
        for (long seed = 1; seed <= Seeds; seed++)
        {
            int n = PlanOf("city", Content.KitByKey(kit)!, seed).Lots.Count(l => l.Function == StructureRoles.Restaurant);
            Assert.True(n <= 1, $"{kit} seed {seed}: {n} restaurants");
            stands += n;
        }

        double share = stands / (double)Seeds;
        _out.WriteLine($"{kit}: a restaurant in {share:P1} of the cities");
        Assert.InRange(share, 0.38, 0.62);
    }

    [Theory]
    [InlineData("hamlet")]
    [InlineData("village")]
    [InlineData("town")]
    public void ASmallerPlaceOfGeneration60_IsPlannedWithoutARestaurant(string tier)
    {
        var kits = Content.KitsFor(StructureKit.KindSettlement, tier, null, "meadowlands", WorldDescription.RestaurantGeneration);
        Assert.NotEmpty(kits);
        foreach (var kit in kits)
        {
            for (long seed = 1; seed <= 12; seed++)
            {
                Assert.DoesNotContain(PlanOf(tier, kit, seed).Lots, l => l.Function == StructureRoles.Restaurant);
            }
        }
    }

    // ---- the post, the menu and the texts --------------------------------------------------------------------------------

    private static readonly string[] Menu =
    {
        "steak_plate", "roast_plate", "steak", "roast_beef", "roast_poultry", "ham",
        "vegetable_plate", "veggie_burger", "tomato_noodles", "mushroom_skewer", "algae_soup", "pancake", "kids_punch", "star_lemonade", "comet_cola", "nebula_smoothie",
    };

    [Fact]
    public void TheWaiter_IsAVendorOfTheMenu_InSmartClothes()
    {
        var post = CityPosts.ByMarker(CityPosts.Waiter)!;
        Assert.Equal(("waiter", "vendor", "restaurant", "restaurant"), (post.Marker, post.Role, post.Theme, post.Function));
        Assert.True(post.Trades);
        Assert.Equal("npc.role.waiter", post.NameKey);
        Assert.Equal(CityPosts.WaiterNameKey, post.NameKey);
        Assert.Equal("waiter", post.Look);
        Assert.Equal(string.Empty, post.HeldFor(7));

        var counter = MarketCounters.Of(Content.Market, CityPosts.RestaurantTheme)!;
        Assert.Equal(Menu.OrderBy(i => i, StringComparer.Ordinal), counter.Sells.Select(o => o.Item).OrderBy(i => i, StringComparer.Ordinal));
        Assert.All(counter.Sells, o => Assert.True(o.Exclusive, o.Item)); // never with the travelling merchant
        Assert.Empty(counter.Buys);
    }

    [Fact]
    public void TheRestaurantAndTheWaiter_HaveTheirTexts_AndFiveLinesAboutTheFood_InEnglishAndGerman()
    {
        var en = TestLocales.Load("en");
        var de = TestLocales.Load("de");
        foreach (string key in new[] { CityPosts.WaiterNameKey, "ui.role_short.restaurant", "ui.vendor.theme.restaurant", "npc.activity.trading" })
        {
            Assert.True(en.ContainsKey(key) && de.ContainsKey(key), $"{key} is missing");
        }

        Assert.Equal(("Waiter", "Kellner"), (en[CityPosts.WaiterNameKey], de[CityPosts.WaiterNameKey]));
        for (int turn = 0; turn < KeeperBanter.LineCount; turn++)
        {
            string key = KeeperBanter.WaiterKeyFor(turn);
            Assert.Equal($"npc.waiter.line.{turn + 1}", key);
            Assert.True(en.ContainsKey(key) && de.ContainsKey(key), $"{key} is missing");
            Assert.True(en[key].Length <= 140 && de[key].Length <= 140, $"{key} is long for a speech bubble");
        }

        Assert.Equal("npc.waiter.line.1", KeeperBanter.WaiterKeyFor(KeeperBanter.LineCount)); // round again
        Assert.False(en.ContainsKey($"npc.waiter.line.{KeeperBanter.LineCount + 1}"), "a sixth line would never be said");
    }

    // ---- in the world --------------------------------------------------------------------------------------------------

    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Player) Start(string name, string? planet = null, long seed = 4593)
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
            config.World.TerrainGeneration = WorldDescription.RestaurantGeneration;
            config.World.Settlements = Frequency.Frequent;
        }

        var server = new SvGameServer(config, Content, transport, repo);
        server.Start();
        var player = server.AddLocalPlayer("Guest");
        player.State.AboardShip = false;
        player.State.Position = new Vector3f(0.5f, 200, 0.5f);
        return (server, transport, player);
    }

    /// <summary>Every Talk carries one of the waiter's own lines, in turn, with a nod, and the menu is for sale.</summary>
    [Fact]
    public void TheWaiter_TalksAboutTheFood_OnEveryTalk_AndSellsTheMenu()
    {
        var (server, transport, player) = Start("waiter_talk");
        int waiter = server.AddCityPostResidentForTest(new Vector3f(1.7f, 200, 0.5f), CityPosts.Waiter);
        string me = player.State.PlayerId;
        var en = TestLocales.Load("en");
        try
        {
            Assert.Equal(CityPosts.Waiter, Assert.Single(server.CityPostResidentsForTest).Job);
            for (int talk = 0; talk < KeeperBanter.LineCount + 1; talk++)
            {
                server.TalkToNpcForTest(me, waiter);
                var greetings = transport.Sent.Where(s => s.Conn == player.ConnectionId).Select(s => s.Msg).OfType<NpcGreeting>()
                    .Where(g => g.NpcId == waiter).ToList();
                Assert.Equal(talk + 1, greetings.Count); // one line a talk, never two
                Assert.Equal(en[KeeperBanter.WaiterKeyFor(talk)], greetings.Last().Text);
                Assert.Equal(NpcGestures.Nod, greetings.Last().Gesture);
                Assert.Null(server.ActiveDialogForTest(me)); // no favour chain of the ordinary vendors
            }

            server.SetCreditsForTest(me, 5000);
            var quote = server.MarketQuoteForTest(me, waiter);
            Assert.Equal((string.Empty, CityPosts.RestaurantTheme), (quote.Refusal, quote.Theme));
            Assert.Equal(Menu.OrderBy(i => i, StringComparer.Ordinal), quote.Offers.Select(o => o.Item).OrderBy(i => i, StringComparer.Ordinal));
            var plate = quote.Offers.Single(o => o.Item == "steak_plate");
            var bought = server.MarketTradeForTest(me, new MarketTradeIntent { VendorId = waiter, Item = plate.Item, Lot = plate.Lot });
            Assert.True(bought.Success, bought.Reason);
            Assert.Equal(plate.Lot, player.State.Inventory.CountOf("steak_plate"));
        }
        finally
        {
            server.Stop();
        }
    }

    /// <summary>A generation-60 world whose start planet has a city with a restaurant (found by a seed search over the
    /// generated worlds; a change of the city kits may ask for another seed).</summary>
    private const string CityPlanet = "meadowlands";
    private const long CitySeed = 1;

    /// <summary>End to end: the restaurant of a real city has its door sign, its waiter lives in the back room and stands
    /// behind the counter by day in the waiter's look, sells to a guest there — and is the same person after a restart.</summary>
    [Fact]
    public void TheWaiterOfARealCity_LivesInTheRestaurant_StandsAtTheCounter_Sells_AndStaysAfterARestart()
    {
        var (server, _, player) = Start("city60", CityPlanet, CitySeed);
        string me = player.State.PlayerId;
        (string Name, Vector3i? Bed, string PersonKey, string Settlement) before;
        try
        {
            var homes = server.SettlementInstancesForTest.Where(s => !s.Ruined && s.Markers.Any(m => m.Type == CityPosts.Waiter)).ToList();
            Assert.NotEmpty(homes);
            Assert.All(homes, s => Assert.Equal("city", s.Tier));
            Assert.All(homes, s => Assert.Single(s.Markers, m => m.Type == CityPosts.Waiter)); // at most one per city
            var city = homes[0];
            var post = city.Markers.Single(m => m.Type == CityPosts.Waiter).Pos;

            var waiter = Assert.Single(server.CityPostResidentsForTest, p => p.Job == CityPosts.Waiter && p.Settlement == city.Name);
            Assert.Equal((post.X, post.Z), (waiter.Work.X, waiter.Work.Z));
            Assert.NotNull(waiter.Bed);
            Assert.True(Math.Abs(waiter.Bed!.Value.X - post.X) + Math.Abs(waiter.Bed.Value.Z - post.Z) <= 13, "the bed is the restaurant's own");
            var line = server.NpcFingerprintForTest().Select(l => l.Split('|')).Single(f => f[0] == waiter.Id.ToString(CultureInfo.InvariantCulture));
            Assert.Equal(CityPosts.WaiterLook, line[12]);

            player.State.Position = new Vector3f(waiter.Work.X + 1f, waiter.Work.Y, waiter.Work.Z);
            server.SetLocalDayFractionForTest(0.4, waiter.Work.X);
            for (int i = 0; i < 5; i++)
            {
                server.TickForTest(1.0);
            }

            var at = server.NpcSnapshots.Single(n => n.Id == waiter.Id).Pos;
            Assert.True(Math.Abs(at.X - post.X) + Math.Abs(at.Z - post.Z) <= 4f, $"by day the waiter stands at the counter, not at ({at.X},{at.Z})");
            server.SetCreditsForTest(me, 5000);
            var quote = server.MarketQuoteForTest(me, waiter.Id);
            Assert.Equal((string.Empty, CityPosts.RestaurantTheme), (quote.Refusal, quote.Theme));
            Assert.True(MarketTestWorld.BuyOn(server, me, waiter.Id, "comet_cola", quote.Offers.Single(o => o.Item == "comet_cola").Lot).Success);
            before = (waiter.Name, waiter.Bed, waiter.PersonKey, waiter.Settlement);
        }
        finally
        {
            server.Stop();
            _repos[^1].Dispose();
            _repos.RemoveAt(_repos.Count - 1);
        }

        var (again, _, _) = Start("city60", CityPlanet, CitySeed);
        try
        {
            var waiter = Assert.Single(again.CityPostResidentsForTest, p => p.Job == CityPosts.Waiter && p.Settlement == before.Settlement);
            Assert.Equal(before, (waiter.Name, waiter.Bed, waiter.PersonKey, waiter.Settlement));
        }
        finally
        {
            again.Stop();
        }
    }
}
