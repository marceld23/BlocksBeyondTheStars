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
/// The people of the school, the scrapyard and the fire station (#4682-#4684): the teacher, the scrap dealer and the
/// firefighter — their posts, texts and lines, what the two counters sell and buy, that the scrap counter is no money
/// source, and all of them in a real generation-63 city with its up to six children. The buildings are in
/// <see cref="TownLifeModuleTests"/>, the school day in <see cref="SchoolDayTests"/>.
/// </summary>
public sealed class TownLifePeopleTests : IDisposable
{
    private static readonly GameContent Content = TestContent.Shared;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_people_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly ITestOutputHelper _out;

    public TownLifePeopleTests(ITestOutputHelper output) => _out = output;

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

    // ---- the posts and their texts ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData(CityPosts.Teacher, "settler", "", CityPosts.SchoolFunction, CityPosts.TeacherLook, "npc_book")]
    [InlineData(CityPosts.ScrapDealer, "vendor", CityPosts.ScrapTheme, CityPosts.ScrapyardFunction, CityPosts.ScrapDealerLook, "npc_hammer")]
    [InlineData(CityPosts.Firefighter, "vendor", CityPosts.FireTheme, CityPosts.FireStationFunction, CityPosts.FirefighterLook, "")]
    public void ThePost_HasItsLookAndTool_AndItsTextsAndFiveLines_InEnglishAndGerman(string marker, string role, string theme, string function, string look, string held)
    {
        var post = CityPosts.ByMarker(marker)!;
        Assert.Equal((role, theme, function, look, held), (post.Role, post.Theme, post.Function, post.Look, post.HeldFor(7)));
        Assert.Equal(theme.Length > 0, post.Trades);

        var en = TestLocales.Load("en");
        var de = TestLocales.Load("de");
        var keys = new List<string> { post.NameKey, "ui.role_short." + function };
        if (theme.Length > 0)
        {
            keys.Add("ui.vendor.theme." + theme);
        }

        for (int turn = 0; turn < KeeperBanter.LineCount; turn++)
        {
            string key = KeeperBanter.TownLifeKeyFor(marker, turn);
            Assert.Equal($"npc.{marker}.line.{turn + 1}", key);
            keys.Add(key);
        }

        foreach (string key in keys)
        {
            Assert.True(en.ContainsKey(key) && de.ContainsKey(key), $"{key} is missing");
            Assert.True(en[key].Length <= 140 && de[key].Length <= 140, $"{key} is long for a speech bubble");
        }

        Assert.Equal($"npc.{marker}.line.1", KeeperBanter.TownLifeKeyFor(marker, KeeperBanter.LineCount)); // round again
        Assert.False(en.ContainsKey($"npc.{marker}.line.{KeeperBanter.LineCount + 1}"), "a sixth line would never be said");
        Assert.True(File.Exists(Path.Combine(TestPaths.RepoRoot(), "client", "Assets", "Resources", "icons", $"place_sign_{function}.png")), $"no door sign for {function}");
    }

    // ---- the counters ----------------------------------------------------------------------------------------------------

    [Fact]
    public void TheScrapDealer_SellsParts_AndBuysOnlyWhatIsBroken_AtTheReturnMachinesPrice()
    {
        var market = Content.Market;
        var counter = MarketCounters.Of(market, CityPosts.ScrapTheme)!;
        var salvage = market.Groups["salvage"];
        Assert.Equal(salvage.OrderBy(i => i, StringComparer.Ordinal), MarketCounters.BuyList(market, counter).OrderBy(i => i, StringComparer.Ordinal));
        Assert.All(counter.Sells, o => Assert.True(o.Exclusive && !salvage.Contains(o.Item), o.Item));

        // Nothing it pays for can be made, so scrap only comes in from the wild; and the machine in the shops pays the same.
        Assert.DoesNotContain(Content.Recipes.Values, r => r.Outputs.Any(o => salvage.Contains(o.Item)));
        Assert.All(salvage, i => Assert.Equal(MarketCounters.BuyShare(market, Content.MarketValues, "returns", i), MarketCounters.BuyShare(market, Content.MarketValues, CityPosts.ScrapTheme, i), 6));

        for (long day = 0; day < 12; day++)
        {
            Assert.InRange(counter.Sells.Count(o => MarketCounters.OfferedOnDay(CityPosts.ScrapTheme, o, day)), 11, counter.Sells.Count); // always a table full
        }
    }

    [Fact]
    public void TheFirefighter_SellsWaterDrinksFirstAidAndTheCrewsFood_AndBuysNothing()
    {
        var counter = MarketCounters.Of(Content.Market, CityPosts.FireTheme)!;
        Assert.Empty(counter.Buys);
        Assert.False(counter.BuysAll);
        var goods = counter.Sells.Select(o => o.Item).ToHashSet(StringComparer.Ordinal);
        Assert.Subset(goods, new HashSet<string> { "water", "iced_tea", "medpack", "field_medkit", "helmet", "hearty_stew", "bread" });
        Assert.All(counter.Sells, o => Assert.True(o.Exclusive, o.Item));

        // Water is worth nothing, so only its shelf price makes it a good — and nobody pays for it.
        Assert.Equal(0, Content.MarketValues.Of("water"));
        Assert.Equal(8, MarketCounters.LotBase(counter.Sells.Single(o => o.Item == "water"), Content.MarketValues));
        Assert.All(Content.Market.Counters.Keys, theme => Assert.Equal(0, MarketCounters.BuyShare(Content.Market, Content.MarketValues, theme, "water")));
    }

    /// <summary>No money loop (#4683): neither carrying the dealer's goods to any other counter nor making anything out of them
    /// alone pays — with the largest discount up to the first blueprints, without one up to the third step of the tech tree
    /// (further up a made good is worth its work, as with the goods of every vendor).</summary>
    [Fact]
    public void TheScrapDealersGoods_AreNoMoneySource_StraightOrMadeIntoSomethingElse()
    {
        foreach (var (discount, depth) in new[] { ((double)SuitEquipment.MaxTraderDiscount, 1), (0.0, 3) })
        {
            var cost = CostsFromTheScrapyard(discount, depth);
            Assert.True(cost.Count > 25, $"only {cost.Count} goods can be made — the search is broken");
            foreach (var (item, paid) in cost)
            {
                double best = Content.Market.Counters.Keys.Max(t => MarketCounters.BuyShare(Content.Market, Content.MarketValues, t, item) * MarketCounters.PayFactor(MarketCounters.Of(Content.Market, t)))
                              * Content.MarketValues.Of(item);
                Assert.True(best <= paid + 1e-6, $"{item}: costs {paid:F1} out of the dealer's goods, sells at {best:F1} (discount {discount}, depth {depth})");
            }
        }
    }

    /// <summary>The cheapest way to every good that can be made from the dealer's goods alone (and free ingredients beside
    /// them), with blueprints of at most <paramref name="maxDepth"/> steps.</summary>
    private static Dictionary<string, double> CostsFromTheScrapyard(double discount, int maxDepth)
    {
        var counter = MarketCounters.Of(Content.Market, CityPosts.ScrapTheme)!;
        var cost = counter.Sells.ToDictionary(o => o.Item, o => MarketCounters.LotBase(o, Content.MarketValues) / o.Count * (1 - discount), StringComparer.Ordinal);
        for (bool changed = true; changed;)
        {
            changed = false;
            foreach (var r in Content.Recipes.Values)
            {
                if (r.Inputs.Count == 0 || r.Outputs.Count == 0 || MarketValues.BlueprintDepth(r.RequiredBlueprint, Content.Blueprints) > maxDepth
                    || r.Inputs.All(i => Content.Market.Free.Contains(i.Item)) || r.Inputs.Any(i => !cost.ContainsKey(i.Item) && !Content.Market.Free.Contains(i.Item)))
                {
                    continue;
                }

                double each = r.Inputs.Sum(i => cost.GetValueOrDefault(i.Item) * i.Count) / r.Outputs.Sum(o => o.Count);
                foreach (var o in r.Outputs.Where(o => !cost.TryGetValue(o.Item, out double known) || each < known - 1e-9))
                {
                    cost[o.Item] = each;
                    changed = true;
                }
            }
        }

        return cost;
    }

    // ---- in the world ----------------------------------------------------------------------------------------------------

    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Player) Start(string name, string? planet = null, long seed = 4682)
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
            config.World.TerrainGeneration = WorldDescription.TownLifeGeneration;
            config.World.Settlements = Frequency.Frequent;
        }

        var server = new SvGameServer(config, Content, transport, repo);
        server.Start();
        server.SetSickShareForTest(0); // the test counts the children in class (SickDayTests has the ill ones)
        var player = server.AddLocalPlayer("Guest");
        player.State.AboardShip = false;
        player.State.Position = new Vector3f(0.5f, 200, 0.5f);
        return (server, transport, player);
    }

    [Theory]
    [InlineData(CityPosts.Teacher)]
    [InlineData(CityPosts.ScrapDealer)]
    [InlineData(CityPosts.Firefighter)]
    public void TheKeeper_SaysItsOwnLinesInTurn_OneATalk(string marker)
    {
        var (server, transport, player) = Start("talk_" + marker);
        try
        {
            int keeper = server.AddCityPostResidentForTest(new Vector3f(1.7f, 200, 0.5f), marker);
            string me = player.State.PlayerId;
            var en = TestLocales.Load("en");
            for (int talk = 0; talk < KeeperBanter.LineCount + 1; talk++)
            {
                server.TalkToNpcForTest(me, keeper);
                var greetings = transport.Sent.Where(s => s.Conn == player.ConnectionId).Select(s => s.Msg).OfType<NpcGreeting>()
                    .Where(g => g.NpcId == keeper).ToList();
                Assert.Equal(talk + 1, greetings.Count);
                Assert.Equal(en[KeeperBanter.TownLifeKeyFor(marker, talk)], greetings.Last().Text);
                Assert.Equal(marker == CityPosts.Teacher, server.ActiveDialogForTest(me) is not null); // the teacher talks like every resident; the two vendors have no favour chain
            }
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public void TheTwoCounters_Trade_TheScrapDealerPaysForScrap_TheFirefighterSellsWater_TheTeacherNeither()
    {
        var (server, _, player) = Start("counters");
        try
        {
            string me = player.State.PlayerId;
            int dealer = server.AddCityPostResidentForTest(new Vector3f(1.7f, 200, 0.5f), CityPosts.ScrapDealer);
            int crew = server.AddCityPostResidentForTest(new Vector3f(0.5f, 200, 1.7f), CityPosts.Firefighter);
            int teacher = server.AddCityPostResidentForTest(new Vector3f(-0.7f, 200, 0.5f), CityPosts.Teacher);
            server.SetCreditsForTest(me, 1000);

            var quote = server.MarketQuoteForTest(me, dealer);
            Assert.Equal((string.Empty, CityPosts.ScrapTheme), (quote.Refusal, quote.Theme));
            Assert.Empty(quote.Blueprints);
            Assert.Contains(quote.Offers, o => o.Item == "metal_panel" && o.Lot == 8);

            player.State.Inventory.Add("scrap_metal", 5, 64);
            player.State.Inventory.Add("iron_ore", 5, 64);
            var sold = server.MarketTradeForTest(me, new MarketTradeIntent { VendorId = dealer, Sell = true, Item = "scrap_metal", Count = 5 });
            Assert.True(sold.Success, sold.Reason);
            Assert.True(server.CreditsForTest(me) > 1000);
            Assert.Equal(0, player.State.Inventory.CountOf("scrap_metal"));
            Assert.False(server.MarketTradeForTest(me, new MarketTradeIntent { VendorId = dealer, Sell = true, Item = "iron_ore", Count = 5 }).Success); // ore is no scrap

            int before = server.CreditsForTest(me);
            Assert.Equal(CityPosts.FireTheme, server.MarketQuoteForTest(me, crew).Theme);
            int had = player.State.Inventory.CountOf("water");
            var water = server.MarketTradeForTest(me, new MarketTradeIntent { VendorId = crew, Item = "water", Lot = 8 });
            Assert.True(water.Success, water.Reason);
            Assert.Equal(had + 8, player.State.Inventory.CountOf("water"));
            Assert.InRange(before - server.CreditsForTest(me), 5, 12);
            Assert.False(server.MarketTradeForTest(me, new MarketTradeIntent { VendorId = crew, Sell = true, Item = "water", Count = 8 }).Success);

            Assert.NotEqual(string.Empty, server.MarketQuoteForTest(me, teacher).Refusal);
        }
        finally
        {
            server.Stop();
        }
    }

    /// <summary>A generation-63 world whose start planet has a city with a school, a fire station and a scrapyard with its dealer
    /// (found by a seed search over the generated worlds; a change of the city kits may ask for another seed).</summary>
    private const string CityPlanet = "meadowlands";
    private const long CitySeed = 3;

    private static readonly string[] Keepers = { CityPosts.Teacher, CityPosts.ScrapDealer, CityPosts.Firefighter };

    /// <summary>End to end: every marker has its one keeper with a bed of the house, a city with a school has up to six children,
    /// they go to school in the morning — and after a restart they are the same people.</summary>
    [Fact]
    public void InARealCity_TheKeepersLiveInTheirHouses_TheChildrenGoToSchool_AndARestartChangesNobody()
    {
        List<(string Settlement, string Job, string Name, Vector3i? Bed, string Key)> before;
        List<string> childrenBefore;
        var (server, _, player) = Start("city63", CityPlanet, CitySeed);
        try
        {
            before = KeepersOf(server);
            foreach (string job in Keepers)
            {
                int markers = server.SettlementInstancesForTest.Where(s => !s.Ruined).Sum(s => s.Markers.Count(m => m.Type == job));
                _out.WriteLine($"{job}: {markers} markers, {before.Count(k => k.Job == job)} keepers");
                Assert.Equal(markers, before.Count(k => k.Job == job));
            }

            Assert.Contains(before, k => k.Job == CityPosts.Teacher); // this seed's world holds a school
            foreach (var k in server.CityPostResidentsForTest.Where(k => Keepers.Contains(k.Job)))
            {
                Assert.NotNull(k.Bed);
                var home = server.SettlementInstancesForTest.First(s => s.Name == k.Settlement).Markers;
                Assert.DoesNotContain(home, m => m.Type == SettlementPlanBaker.ChildMarker && m.Pos.ToBlock().Y == k.Bed!.Value.Y
                    && Math.Abs(m.Pos.X - k.Bed.Value.X - 0.5f) + Math.Abs(m.Pos.Z - k.Bed.Value.Z - 0.5f) < 1.1f); // no child's bed; its own lot: TownLifePlanTests
            }

            childrenBefore = AssertChildren(server);
            AssertTheyGoToSchool(server, player);
            AssertTheIllStayAtHome(server, player);
        }
        finally
        {
            server.Stop();
            _repos[^1].Dispose();
            _repos.RemoveAt(_repos.Count - 1);
        }

        var (again, _, _) = Start("city63", CityPlanet, CitySeed);
        try
        {
            Assert.Equal(before, KeepersOf(again));
            Assert.Equal(childrenBefore, AssertChildren(again));
        }
        finally
        {
            again.Stop();
        }
    }

    private static List<(string Settlement, string Job, string Name, Vector3i? Bed, string Key)> KeepersOf(SvGameServer server)
        => server.CityPostResidentsForTest.Where(k => Keepers.Contains(k.Job)).Select(k => (k.Settlement, k.Job, k.Name, k.Bed, k.PersonKey))
            .OrderBy(k => k.Settlement, StringComparer.Ordinal).ThenBy(k => k.Job, StringComparer.Ordinal).ToList();

    /// <summary>The children per settlement (as "settlement|name"), checked against the cap: up to six with a school, else the
    /// two or three of the tier.</summary>
    private List<string> AssertChildren(SvGameServer server)
    {
        var children = server.NpcFingerprintForTest().Select(l => l.Split('|')).Where(f => f[12] == SvGameServer.ChildLook).ToLookup(f => f[1], StringComparer.Ordinal);
        foreach (var s in server.SettlementInstancesForTest.Where(s => !s.Ruined))
        {
            bool school = s.Markers.Any(m => m.Type == SettlementPlanBaker.PupilMarker);
            int beds = s.Markers.Count(m => m.Type == SettlementPlanBaker.ChildMarker), cap = school ? 6 : SvGameServer.ChildCap(s.Tier);
            _out.WriteLine($"{s.Name} ({s.Tier}{(school ? ", school" : string.Empty)}): {beds} children's beds, {children[s.Name].Count()} children");
            Assert.Equal(cap, server.ChildCapForTest(s.Name));
            Assert.InRange(children[s.Name].Count(), 0, Math.Min(beds, cap));
            Assert.True(!school || children[s.Name].Count() >= Math.Min(beds, 4), $"{s.Name}: {children[s.Name].Count()} children with a school and {beds} beds");
        }

        return children.SelectMany(g => g).Select(f => f[1] + "|" + f[6]).OrderBy(c => c, StringComparer.Ordinal).ToList();
    }

    /// <summary>A morning in the city: most of the children who live near enough sit in class before noon, and nobody stands
    /// inside a wall for it.</summary>
    private void AssertTheyGoToSchool(SvGameServer server, PlayerSession player)
    {
        foreach (var city in server.SettlementInstancesForTest.Where(s => !s.Ruined && s.Markers.Any(m => m.Type == SettlementPlanBaker.PupilMarker)).ToList())
        {
            AssertAMorning(server, player, city);
        }
    }

    /// <summary>A morning on which every child has a cold: they stay at home, on the chairs that really stand in their rooms or
    /// in bed, and the class is empty.</summary>
    private void AssertTheIllStayAtHome(SvGameServer server, PlayerSession player)
    {
        var city = server.SettlementInstancesForTest.First(s => !s.Ruined && s.Markers.Any(m => m.Type == SettlementPlanBaker.PupilMarker));
        var place = city.Markers.First(m => m.Type == SettlementPlanBaker.PupilMarker).Pos;
        var children = server.ChildrenForTest.Where(c => c.Settlement == city.Name).ToList();
        bool Settled(int id) => server.NpcRoutineForTest(id) is { Pose: not 0, Activity: SickDaySystem.ActivityKey };
        void Tick(int ticks, Func<bool> until)
        {
            for (int i = 0; i < ticks && !until(); i++)
            {
                server.SetLocalDayFractionForTest(0.40, place.X);
                player.State.Health = player.State.Oxygen = player.State.Hunger = 100f;
                server.TickForTest(0.25);
            }
        }

        // The player comes from far away: the people are in reach before their rooms are loaded.
        player.State.Position = new Vector3f(place.X + 400f, place.Y + 40f, place.Z);
        Tick(240, () => children.All(c => !server.World.IsChunkLoaded(WorldConstants.WorldToChunk(c.Bed!.Value))));
        Assert.All(children, c => Assert.False(server.World.IsChunkLoaded(WorldConstants.WorldToChunk(c.Bed!.Value))));
        server.SetSickShareForTest(1, chairShare: 1);
        player.State.Position = new Vector3f(place.X, place.Y, place.Z);
        Tick(1200, () => children.All(c => Settled(c.Id)));

        int onChairs = 0;
        foreach (var c in children)
        {
            var at = server.NpcRoutineForTest(c.Id);
            _out.WriteLine($"ill child {c.Id}: pose {at.Pose}, {at.Activity}, at {at.Pos}, bed {c.Bed}");
            Assert.True(Settled(c.Id), $"child {c.Id} is not at home in bed or on a chair");
            Assert.False(server.SchoolChildForTest(c.Id).HasPlace);
            Assert.InRange(Math.Abs(at.Pos.X - c.Bed!.Value.X) + Math.Abs(at.Pos.Z - c.Bed.Value.Z), 0, 13);
            onChairs += at.Pose == 1 ? 1 : 0;
        }

        _out.WriteLine($"{onChairs} of {children.Count} ill children sit on a chair");
        Assert.True(onChairs > 0, "a city's homes have chairs, and everybody was drawn for one");
        server.SetSickShareForTest(0);
    }

    private void AssertAMorning(SvGameServer server, PlayerSession player, (string Name, string Tier, bool Ruined, IReadOnlyList<(string Type, Vector3f Pos)> Markers) city)
    {
        var place = city.Markers.First(m => m.Type == SettlementPlanBaker.PupilMarker).Pos;
        var ids = server.NpcFingerprintForTest().Select(l => l.Split('|')).Where(f => f[12] == SvGameServer.ChildLook && f[1] == city.Name)
            .Select(f => int.Parse(f[0], CultureInfo.InvariantCulture)).ToList();
        player.State.Position = new Vector3f(place.X, place.Y, place.Z);
        var sat = new HashSet<int>();
        for (int i = 0; i < 1000 && sat.Count < ids.Count; i++)
        {
            server.SetLocalDayFractionForTest(0.28 + Math.Min(0.21, i * 0.25 / 600.0), place.X); // the clock of a real morning
            player.State.Health = player.State.Oxygen = player.State.Hunger = 100f;
            server.TickForTest(0.25);
            sat.UnionWith(ids.Where(c => server.NpcRoutineForTest(c) is { Pose: 1, Activity: "npc.activity.in_class" }));
        }

        foreach (int c in ids)
        {
            var at = server.NpcRoutineForTest(c);
            var school = server.SchoolChildForTest(c);
            _out.WriteLine($"child {c}: at {at.Pos}, {at.Activity}, in class {school.InClass}, failed {school.Failed}, {Math.Abs(at.Pos.X - place.X) + Math.Abs(at.Pos.Z - place.Z):F0} blocks from the school");
        }

        _out.WriteLine($"{city.Name} ({city.Tier}): {sat.Count} of {ids.Count} children sat in class");
        Assert.True(sat.Count * 2 > ids.Count, $"only {sat.Count} of {ids.Count} children came to school");
    }
}
