// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The ship's own trade console (aboard): a small counter that sells a few ores and buys ore for credits (#4240 — before
/// the credits it bartered goods for goods through "market" recipes).
/// </summary>
public sealed class MarketTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public MarketTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_market_" + Guid.NewGuid().ToString("N"));
        _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    }

    private SvGameServer Started(out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, "market"));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig { WorldName = "market", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        return server;
    }

    [Fact]
    public void Console_SellsTitanium_AndBuysIron_WhenAboard()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Trader"); // aboard by default
            server.SetCreditsForTest("Trader", 1000);
            int titanium = p.State.Inventory.CountOf("titanium_ore");

            var bought = MarketTestWorld.BuyOn(server, "Trader", 0, "titanium_ore", 1);

            Assert.True(bought.Success, bought.Reason);
            Assert.Equal(titanium + 1, p.State.Inventory.CountOf("titanium_ore"));
            Assert.True(bought.Credits < 0);
            Assert.Equal(1000 + bought.Credits, server.CreditsForTest("Trader"));

            int iron = p.State.Inventory.CountOf("iron_ore");
            p.State.Inventory.Add("iron_ore", 5, 99);
            var sold = MarketTestWorld.SellOn(server, "Trader", 0, "iron_ore", 5);

            Assert.True(sold.Success, sold.Reason);
            Assert.Equal(5, sold.Units);
            Assert.True(sold.Credits > 0);
            Assert.Equal(iron, p.State.Inventory.CountOf("iron_ore"));
        }
    }

    /// <summary>#2987 (Lyxette: "Blei? Woher, wenn ich es nicht abbauen kann?"): lead is the gate to reactor fuel and so to
    /// the jump generator, but only four planet types and the miners' vendors carry it — the ship's own console sells it
    /// in every world.</summary>
    [Fact]
    public void Console_SellsLead_InEveryWorld()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Trader"); // aboard by default
            server.SetCreditsForTest("Trader", 1000);
            int lead = p.State.Inventory.CountOf("lead_ore");

            var bought = MarketTestWorld.BuyOn(server, "Trader", 0, "lead_ore", 1);

            Assert.True(bought.Success, bought.Reason);
            Assert.Equal(lead + 1, p.State.Inventory.CountOf("lead_ore"));
        }
    }

    [Fact]
    public void Console_RequiresBeingAboard()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Trader");
            p.State.AboardShip = false; // away from the trade console
            server.SetCreditsForTest("Trader", 1000);
            p.State.Inventory.Add("iron_ore", 5, 99);
            int iron = p.State.Inventory.CountOf("iron_ore");

            Assert.Equal("@need_station:market", MarketTestWorld.BuyOn(server, "Trader", 0, "titanium_ore", 1).Reason);
            Assert.Equal("@need_station:market", MarketTestWorld.SellOn(server, "Trader", 0, "iron_ore", 5).Reason);

            Assert.Equal(iron, p.State.Inventory.CountOf("iron_ore")); // nothing traded
            Assert.Equal(1000, server.CreditsForTest("Trader"));
        }
    }

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch { }
    }
}
