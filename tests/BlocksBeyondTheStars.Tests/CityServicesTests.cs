// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;
using SvSession = BlocksBeyondTheStars.GameServer.PlayerSession;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The city services of a supermarket hall (#4194–#4198): the three trade machines sell their theme's trades without a vendor
/// (<see cref="MarketStock.MachineInReach"/>), the arcade machine holds one game per cell (<see cref="ArcadeMachines"/>) and banks
/// its stars like a data cube's game, and the parcel station opens the player's own locker (<see cref="ParcelLockers"/>) at
/// every station of the world — kept with the player, never with the block, and never a crate.
/// </summary>
public sealed class CityServicesTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    private static readonly string[] Machines = { "vending_machine", "return_machine", "poster_machine", "arcade_machine", "parcel_station" };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_cityservices_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    private SvGameServer NewServer(string world = "city")
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 77,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false, // no vendor anywhere near: a machine is the only trader
            PlaceLodges = false,
        };
        var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    /// <summary>A player high up in the air (empty cells around), off the ship, with exactly the given stacks.</summary>
    private static SvSession Player(SvGameServer server, string name, Vector3f at, params (string Item, int Count)[] items)
    {
        var p = server.AddLocalPlayer(name);
        p.State.AboardShip = false;
        p.State.Position = at;
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }

        foreach (var (item, count) in items)
        {
            Assert.Equal(0, p.State.Inventory.Add(item, count, Content.MaxStackOf(item)));
        }

        return p;
    }

    private static void Put(SvGameServer server, int x, int y, int z, string block)
        => server.World.SetBlock(new Vector3i(x, y, z), Content.GetBlock(block)!.NumericId);

    private static List<string> CatalogueKeys()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestPaths.DataDir(), "minigames", "catalog.json")));
        return doc.RootElement.GetProperty("games").EnumerateArray().Select(g => g.GetProperty("key").GetString()!).ToList();
    }

    // ---------------- content ----------------

    [Fact]
    public void TheFiveMachines_AreMachineBlocks_WithAnItemThatPlacesThemAgain_AndTheirNames()
    {
        var en = TestLocales.Load("en");
        var de = TestLocales.Load("de");
        foreach (string key in Machines)
        {
            var block = Content.GetBlock(key)!;
            Assert.Equal("machine", block.Category);
            Assert.Equal("picture", block.TileKind);
            Assert.Equal("toward", block.Facing);
            Assert.Contains(block.Drops, d => d.Item == key && d.Count == 1);
            Assert.Equal(key, Content.GetItem(key)!.PlacesBlock);
            foreach (string loc in new[] { $"block.{key}.name", $"item.{key}.name", $"item.{key}.desc" })
            {
                Assert.True(en.ContainsKey(loc), $"en lacks {loc}");
                Assert.True(de.ContainsKey(loc), $"de lacks {loc}");
            }
        }

        Assert.Equal("grocer", Content.GetBlock("vending_machine")!.TradeTheme);
        Assert.Equal("returns", Content.GetBlock("return_machine")!.TradeTheme);
        Assert.Equal("posters", Content.GetBlock("poster_machine")!.TradeTheme);
        Assert.Null(Content.GetBlock("arcade_machine")!.TradeTheme);
        Assert.Null(Content.GetBlock("parcel_station")!.TradeTheme);
        Assert.False(Content.GetBlock("shop_counter")!.TradeTheme is { Length: > 0 }); // a vendor's post is no machine
    }

    [Fact]
    public void TheMachineThemes_HaveTrades_AndTheirHeaderLines_AndTheMerchantNeverCarriesThem()
    {
        var en = TestLocales.Load("en");
        var de = TestLocales.Load("de");
        var themes = MarketStock.Themes(Content.Recipes.Values);
        foreach (string theme in new[] { "grocer", "returns", "posters" })
        {
            Assert.Contains(theme, themes);
            Assert.NotEmpty(MarketStock.MachineListFor(Content.Recipes.Values, theme, 0));
            Assert.True(en.ContainsKey("ui.vendor.theme." + theme) && de.ContainsKey("ui.vendor.theme." + theme), theme);
        }

        Assert.InRange(Content.Recipes.Values.Count(r => r.MarketTheme == "returns"), 5, 7);
        Assert.InRange(Content.Recipes.Values.Count(r => r.MarketTheme == "posters"), 2, 3);
        Assert.Contains(Content.Recipes.Values, r => r.MarketTheme == "grocer" && r.Outputs.Any(o => o.Item == "parcel_station"));

        var machineOnly = Content.Recipes.Values.Where(r => r.MarketTheme is "returns" or "posters" || r.Outputs.Any(o => o.Item == "parcel_station"));
        Assert.All(machineOnly, r => Assert.True(r.MarketExclusive, r.Key + " must not travel with the merchant"));
        for (long day = 0; day < 40; day++)
        {
            Assert.DoesNotContain(MarketStock.MixedOffers(Content.Recipes.Values, day), r => r.MarketTheme is "returns" or "posters");
        }
    }

    [Fact]
    public void TheReturnMachine_TakesJunk_ForCommonBasicMaterialsOnly()
    {
        var common = new HashSet<string> { "iron_ore", "copper_ore", "carbon", "silicate", "stone", "sand", "plant_fiber" };
        foreach (var r in Content.Recipes.Values.Where(r => r.MarketTheme == "returns"))
        {
            Assert.All(r.Outputs, o => Assert.Contains(o.Item, common));
            Assert.All(r.Inputs, i => Assert.NotNull(Content.GetItem(i.Item)));
        }
    }

    [Fact]
    public void ThePosterMachine_IsNeverCheaperThanTheHandRecipe_NotEvenAtTheFullFlowerDiscount()
    {
        var hand = Content.Recipes["poster"];
        Assert.Equal(CraftingStation.Hand, hand.Station);
        int handPosters = hand.Outputs.Single(o => o.Item == "poster").Count;
        foreach (var r in Content.Recipes.Values.Where(r => r.MarketTheme == "posters"))
        {
            Assert.Equal("poster", Assert.Single(r.Outputs).Item);
            int posters = r.Outputs[0].Count;
            var paid = MarketPricing.Inputs(r, SuitEquipment.MaxTraderDiscount);
            foreach (var need in hand.Inputs)
            {
                // The same goods as the hand recipe: per poster at least as many of each.
                if (paid.FirstOrDefault(p => p.Item == need.Item) is { } same)
                {
                    Assert.True(same.Count * (double)handPosters >= need.Count * (double)posters,
                        $"{r.Key}: {same.Count} {need.Item} for {posters} posters is cheaper than by hand");
                }
            }
        }
    }

    // ---------------- the trade gate (#4194–#4196) ----------------

    [Fact]
    public void AVendingMachine_SellsTheGrocersGoods_WithoutAVendor()
    {
        var server = NewServer();
        var p = Player(server, "Shopper", new Vector3f(0.5f, 200, 0.5f), ("iron_ore", 4));
        Put(server, 2, 200, 0, "vending_machine");

        Assert.True(server.TradeMachineServesForTest("Shopper", "market_grocer_berries"));
        server.Craft("Shopper", "market_grocer_berries");

        Assert.Equal(6, p.State.Inventory.CountOf("berries"));
        Assert.Equal(2, p.State.Inventory.CountOf("iron_ore"));
    }

    [Fact]
    public void AMachineOfAnotherTheme_OrNoMachine_OrOneOutOfReach_RefusesTheTrade()
    {
        var server = NewServer();
        var p = Player(server, "Shopper", new Vector3f(0.5f, 200, 0.5f), ("iron_ore", 4));

        server.Craft("Shopper", "market_grocer_berries"); // nothing around
        Assert.Equal(0, p.State.Inventory.CountOf("berries"));

        Put(server, 1, 200, 0, "return_machine"); // the wrong theme
        server.Craft("Shopper", "market_grocer_berries");
        Assert.Equal(0, p.State.Inventory.CountOf("berries"));

        Put(server, 0, 200, 5, "vending_machine"); // five cells off: beyond the reach of three
        Assert.False(server.TradeMachineServesForTest("Shopper", "market_grocer_berries"));
        server.Craft("Shopper", "market_grocer_berries");
        Assert.Equal(0, p.State.Inventory.CountOf("berries"));
        Assert.Equal(4, p.State.Inventory.CountOf("iron_ore"));
    }

    [Fact]
    public void AMachine_NeverSellsTheThemelessSwaps_OrAnotherThemesGoods()
    {
        var server = NewServer();
        var p = Player(server, "Shopper", new Vector3f(0.5f, 200, 0.5f), ("iron_ore", 10), ("scrap_pile", 4));
        Put(server, 1, 200, 0, "vending_machine");

        server.Craft("Shopper", "market_iron_to_titanium"); // themeless: a vendor's swap, not the machine's
        Assert.Equal(0, p.State.Inventory.CountOf("titanium_ore"));
        server.Craft("Shopper", "market_returns_scrap_pile"); // the return machine's deal
        Assert.Equal(4, p.State.Inventory.CountOf("scrap_pile"));

        Put(server, -1, 200, 0, "return_machine");
        server.Craft("Shopper", "market_returns_scrap_pile");
        Assert.Equal(0, p.State.Inventory.CountOf("scrap_pile"));
        Assert.Equal(13, p.State.Inventory.CountOf("iron_ore"));
    }

    [Fact]
    public void TheMachineReach_IsTheServersBox_RoundTheSeam()
    {
        Assert.True(MarketStock.MachineInReach(0.5, 200.2, 0.5, 3, 202, -3, 0));
        Assert.False(MarketStock.MachineInReach(0.5, 200.2, 0.5, 4, 200, 0, 0));
        Assert.False(MarketStock.MachineInReach(0.5, 200.2, 0.5, 0, 203, 0, 0));
        Assert.True(MarketStock.MachineInReach(1023.5, 64, 0.5, 1, 64, 0, 1024)); // across the longitude seam
        Assert.False(MarketStock.MachineInReach(1023.5, 64, 0.5, 1, 64, 0, 0));
    }

    // ---------------- the arcade machine (#4197) ----------------

    [Fact]
    public void TheArcadeMapping_IsStable_UsesOnlyCatalogueGames_AndGivesNeighboursDifferentGames()
    {
        var keys = CatalogueKeys();
        Assert.True(keys.Count > 12, "five in a row along Z need more than twelve games");
        var shuffled = keys.AsEnumerable().Reverse().ToList();
        for (int x = -40; x <= 40; x += 7)
        {
            for (int z = -30; z <= 30; z += 5)
            {
                for (int y = 60; y <= 66; y += 3)
                {
                    string game = ArcadeMachines.GameFor(x, y, z, keys);
                    Assert.Contains(game, keys);
                    Assert.Equal(game, ArcadeMachines.GameFor(x, y, z, shuffled)); // the order the keys come in does not matter
                    Assert.Equal(5, Enumerable.Range(0, 5).Select(i => ArcadeMachines.GameFor(x + i, y, z, keys)).Distinct().Count());
                    Assert.Equal(5, Enumerable.Range(0, 5).Select(i => ArcadeMachines.GameFor(x, y, z + i, keys)).Distinct().Count());
                }
            }
        }

        Assert.Equal(ArcadeMachines.GameFor(3, 64, 7, keys), ArcadeMachines.GameForSceneCell(3 + 1024, 64, 7, 1024, keys));
        Assert.Equal(string.Empty, ArcadeMachines.GameFor(0, 0, 0, Array.Empty<string>()));
    }

    [Fact]
    public void AGameAtTheMachine_BanksItsStars_WithoutItsDataCube()
    {
        var server = NewServer();
        var p = Player(server, "Gamer", new Vector3f(0.5f, 200, 0.5f));
        Put(server, 1, 200, 0, ArcadeMachines.BlockKey);
        string game = ArcadeMachines.GameFor(1, 200, 0, CatalogueKeys());
        Assert.DoesNotContain(game, p.State.UnlockedGames);
        int kp = p.State.KnowledgePoints;

        server.ReportMinigameResultForTest("Gamer", game, rating: 2);

        Assert.Contains($"arcade:{game}:star:1", p.State.Milestones);
        Assert.Contains($"arcade:{game}:star:2", p.State.Milestones);
        Assert.True(p.State.KnowledgePoints > kp);
        int after = p.State.KnowledgePoints;
        server.ReportMinigameResultForTest("Gamer", game, rating: 2); // once per player and game
        Assert.Equal(after, p.State.KnowledgePoints);
    }

    // ---------------- the parcel station (#4198) ----------------

    [Fact]
    public void ThingsPutIn_AtOneStation_AreTakenOut_AtAnother()
    {
        var server = NewServer();
        var p = Player(server, "Courier", new Vector3f(0.5f, 200, 0.5f), ("berries", 9), ("stone", 30));
        Put(server, 1, 200, 0, ParcelLockers.BlockKey);
        Put(server, 60, 200, 0, ParcelLockers.BlockKey);
        string a = ParcelLockers.IdFor(1, 200, 0);
        string b = ParcelLockers.IdFor(60, 200, 0);

        Assert.True(server.MoveContainerItem("Courier", a, "berries", toContainer: true, all: true));
        server.DepositToContainer("Courier", a); // "store all materials": the stone (a block) goes too
        Assert.Equal(0, p.State.Inventory.CountOf("berries"));
        Assert.Equal(0, p.State.Inventory.CountOf("stone"));
        Assert.Equal(9, p.State.ParcelLocker.CountOf("berries"));
        Assert.Equal(30, p.State.ParcelLocker.CountOf("stone"));

        Assert.False(server.MoveContainerItem("Courier", b, "berries", toContainer: false, all: true)); // B is far away
        p.State.Position = new Vector3f(60.5f, 200, 0.5f);
        Assert.False(server.MoveContainerItem("Courier", a, "berries", toContainer: false, all: true)); // now A is
        Assert.True(server.MoveContainerItem("Courier", b, "berries", toContainer: false, all: true));
        server.LootContainer("Courier", b); // take everything out
        Assert.Equal(9, p.State.Inventory.CountOf("berries"));
        Assert.Equal(30, p.State.Inventory.CountOf("stone"));
        Assert.Equal(0, p.State.ParcelLocker.CountOf("stone"));
    }

    [Fact]
    public void TwoPlayers_AtOneStation_EachSeeTheirOwnLocker()
    {
        var server = NewServer();
        var anna = Player(server, "Anna", new Vector3f(0.5f, 200, 0.5f), ("berries", 5));
        var ben = Player(server, "Ben", new Vector3f(1.5f, 200, 1.5f));
        Put(server, 1, 200, 0, ParcelLockers.BlockKey);
        string id = ParcelLockers.IdFor(1, 200, 0);

        Assert.True(server.MoveContainerItem("Anna", id, "berries", toContainer: true, all: true));
        Assert.False(server.MoveContainerItem("Ben", id, "berries", toContainer: false, all: true));
        Assert.Equal(0, ben.State.Inventory.CountOf("berries"));
        Assert.Equal(0, ben.State.ParcelLocker.CountOf("berries"));
        Assert.Equal(5, anna.State.ParcelLocker.CountOf("berries"));
    }

    [Fact]
    public void TheLocker_HasTwelveSlots_AndNeedsAStationAtTheCell()
    {
        var server = NewServer();
        string[] kinds = { "stone", "sand", "dirt", "iron_ore", "copper_ore", "carbon", "silicate", "berries", "plant_fiber", "bone", "scrap_pile", "basalt", "glass" };
        var p = Player(server, "Hoarder", new Vector3f(0.5f, 200, 0.5f), kinds.Select(k => (k, 1)).ToArray());
        string id = ParcelLockers.IdFor(1, 200, 0);

        Assert.False(server.MoveContainerItem("Hoarder", id, "stone", toContainer: true, all: false)); // no station there yet
        Put(server, 1, 200, 0, ParcelLockers.BlockKey);
        foreach (string k in kinds.Take(ParcelLockers.Slots))
        {
            Assert.True(server.MoveContainerItem("Hoarder", id, k, toContainer: true, all: false), k);
        }

        Assert.False(server.MoveContainerItem("Hoarder", id, kinds[^1], toContainer: true, all: false)); // the thirteenth kind
        Assert.Equal(1, p.State.Inventory.CountOf(kinds[^1]));
        Assert.Equal(ParcelLockers.Slots, p.State.ParcelLocker.Slots.Count(s => s is { IsEmpty: false }));
    }

    [Fact]
    public void MiningTheStation_KeepsTheLocker_AndAStationIsNoCrate()
    {
        var server = NewServer();
        var p = Player(server, "Miner", new Vector3f(0.5f, 200, 0.5f), ("basic_drill", 1), ("berries", 4), ("parcel_station", 1));
        int containers = server.Containers.Count;
        server.PlaceBlock("Miner", 1, 200, 0, ParcelLockers.BlockKey);
        Assert.Equal(ParcelLockers.BlockKey, Content.BlockById(server.World.GetBlock(new Vector3i(1, 200, 0)))?.Key);
        Assert.Equal(containers, server.Containers.Count); // no container registered: nothing for the Crystal Net, sensors or blasts to see

        Assert.True(server.MoveContainerItem("Miner", ParcelLockers.IdFor(1, 200, 0), "berries", toContainer: true, all: true));
        Assert.DoesNotContain(server.Containers, c => ParcelLockers.IsLockerId(c.Id) || c.Items.Any(s => s.Item == "berries"));

        server.MineBlock("Miner", 1, 200, 0);
        Assert.True(server.World.GetBlock(new Vector3i(1, 200, 0)).IsAir);
        Assert.Equal(1, p.State.Inventory.CountOf("parcel_station")); // the station drops itself …
        Assert.Equal(0, p.State.Inventory.CountOf("berries"));        // … and nothing of the locker
        Assert.Equal(4, p.State.ParcelLocker.CountOf("berries"));     // which still holds everything

        server.PlaceBlock("Miner", 1, 200, 0, ParcelLockers.BlockKey);
        Assert.True(server.MoveContainerItem("Miner", ParcelLockers.IdFor(1, 200, 0), "berries", toContainer: false, all: true));
        Assert.Equal(4, p.State.Inventory.CountOf("berries"));
    }

    [Fact]
    public void TheLocker_RidesWithThePlayerRecord_ThroughASaveAndALoad()
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "locker"));
        _repos.Add(repo);
        repo.Initialize();
        var player = new PlayerState { PlayerId = "Keeper", Name = "Keeper" };
        player.ParcelLocker.Add("berries", 7, 99);
        player.ParcelLocker.SetSlot(5, new ItemStack("stone", 40));

        repo.SavePlayer(player);
        var loaded = repo.LoadPlayer("Keeper")!;

        Assert.Equal(ParcelLockers.Slots, loaded.ParcelLocker.SlotCount);
        Assert.Equal(7, loaded.ParcelLocker.CountOf("berries"));
        Assert.Equal("stone", loaded.ParcelLocker.Slots[5]!.Item);
        Assert.Equal(40, loaded.ParcelLocker.Slots[5]!.Count);
    }

    [Fact]
    public void ALockerId_NamesTheStationsCell()
    {
        Assert.Equal("parcel:1,-2,300", ParcelLockers.IdFor(1, -2, 300));
        Assert.True(ParcelLockers.TryParseId("parcel:-5,64,17", out int x, out int y, out int z));
        Assert.Equal((-5, 64, 17), (x, y, z));
        Assert.False(ParcelLockers.TryParseId("crate_123", out _, out _, out _));
        Assert.False(ParcelLockers.TryParseId("parcel:1,2", out _, out _, out _));
        Assert.Equal(ParcelLockers.IdFor(3, 64, 7), ParcelLockers.IdForSceneCell(3 - 1024, 64, 7, 1024));
    }

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            repo.Dispose();
        }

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
            // a locked file on Windows — the temp folder is cleaned up later
        }
    }
}
