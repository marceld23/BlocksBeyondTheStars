// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The tutorial's trade step after the barter (#4240): step <c>c1.2</c> of the workshop course waits for
/// <see cref="GameEventKeys.MarketBought"/> with <c>titanium_ore</c>, two units — two titanium ore bought for credits at the
/// ship's trade console, through the real market intents. Every purchase and sale at any counter raises its market event
/// (<c>market:bought</c> / <c>market:sold</c>); <see cref="GameEventKeys.TradeBarter"/> is raised only off the ship — the
/// console aboard raises none, a vendor on the ground raises both.
/// </summary>
public sealed class TutorialTradeStepTests : IDisposable
{
    private const string T = SvGameServer.OfficialTutorialPackId;

    /// <summary>Open air off the ship, where a vendor is set down beside the player.</summary>
    private static readonly Vector3f Outside = new(100.5f, 200f, 100.5f);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_tutorial_trade_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    private readonly List<SqliteWorldRepository> _repos = new();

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

    /// <summary>A world with free flight and no world story (as the building-course tests use).</summary>
    private (SvGameServer Server, RecordingTransport Transport) World(string world)
    {
        var transport = new RecordingTransport();
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
        };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.StoryId = StoryRegistry.NoneStoryId;
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return (server, transport);
    }

    /// <summary>A local player past the basic training, so the workshop course can be started.</summary>
    private static PlayerSession LocalPastTraining(SvGameServer server, string name)
    {
        var p = server.AddLocalPlayer(name);
        server.TickStoryPacksForTest(p);
        server.SkipTutorialForTest(p);
        Assert.Contains(StoryPackKeys.Done(T), p.State.Milestones);
        return p;
    }

    private static void Deliver(SvGameServer server, PlayerSession who, object message)
        => server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(message));

    private static bool Done(PlayerSession p, string step) => p.State.Milestones.Contains(StoryPackKeys.StepDone(T, step));

    /// <summary>Sends a market trade through the real dispatch and returns the server's answer to it.</summary>
    private static MarketTradeResult Trade(SvGameServer server, RecordingTransport transport, PlayerSession p, MarketTradeIntent intent)
    {
        int before = transport.To<MarketTradeResult>(p).Count;
        p.Throttles.MsgBudget = 60.0; // a test sends faster than a hand: keep the flood gate open
        Deliver(server, p, intent);
        var answers = transport.To<MarketTradeResult>(p);
        Assert.Equal(before + 1, answers.Count);
        return answers[^1];
    }

    private static MarketTradeResult Buy(SvGameServer server, RecordingTransport transport, PlayerSession p, string item, int lot, int vendorId = 0)
        => Trade(server, transport, p, new MarketTradeIntent { VendorId = vendorId, Item = item, Lot = lot });

    private static MarketTradeResult Sell(SvGameServer server, RecordingTransport transport, PlayerSession p, string item, int count, int vendorId = 0)
        => Trade(server, transport, p, new MarketTradeIntent { VendorId = vendorId, Sell = true, Item = item, Count = count });

    [Fact]
    public void TheTitaniumStep_IsTheShipsConsole_TwoTitaniumOreBoughtForCredits()
    {
        var step = _content.Stories[T].Chapters.SelectMany(c => c.Steps).Single(s => s.Id == "c1.2");
        Assert.Equal((GameEventKeys.MarketBought, "titanium_ore", 2), (step.Objective.Event, step.Objective.Arg, step.Objective.Required));

        var (server, transport) = World("c12_console");
        var p = LocalPastTraining(server, "Smith");
        string id = p.State.PlayerId;
        Deliver(server, p, new StoryPackIntent { PackId = T, Action = StoryPackActions.StartChapter, ChapterId = "c1" });
        Assert.Equal("c1.2", server.ChipStepForTest(p, T));
        Assert.True(p.State.AboardShip);
        server.SetCreditsForTest(id, 1000);

        // A sale and a purchase of another good do not count.
        p.State.Inventory.Add("titanium_ore", 2, 999);
        Assert.True(Sell(server, transport, p, "titanium_ore", 2).Success);
        Assert.Equal(0, p.State.Inventory.CountOf("titanium_ore"));
        Assert.True(Buy(server, transport, p, "iron_ore", 4).Success);
        Assert.False(Done(p, "c1.2"));
        int wallet = server.CreditsForTest(id);

        var first = Buy(server, transport, p, "titanium_ore", 1);
        Assert.True(first.Success, first.Reason);
        Assert.False(Done(p, "c1.2"));
        var second = Buy(server, transport, p, "titanium_ore", 1);
        Assert.True(second.Success, second.Reason);
        Assert.True(Done(p, "c1.2"));

        Assert.Equal(2, p.State.Inventory.CountOf("titanium_ore"));
        Assert.True(first.Credits < 0 && second.Credits < 0, "titanium ore costs credits");
        Assert.Equal(wallet + first.Credits + second.Credits, server.CreditsForTest(id));
        Assert.Equal(server.CreditsForTest(id), transport.To<InventoryUpdate>(p).Last().Credits);
    }

    [Fact]
    public void TheConsoleAboard_RaisesTheMarketEvents_ButNoBarter_AVendorOffTheShipRaisesBoth()
    {
        var (server, transport) = World("c12_events");
        var events = new RecordingGameEventListener();
        server.AddGameEventListener("*", events);
        var p = LocalPastTraining(server, "Trader");
        string id = p.State.PlayerId;
        server.SetCreditsForTest(id, 1000);

        // Aboard, at the ship's own console.
        Assert.True(p.State.AboardShip);
        Assert.True(Buy(server, transport, p, "titanium_ore", 1).Success);
        p.State.Inventory.Add("iron_ore", 3, 999);
        Assert.True(Sell(server, transport, p, "iron_ore", 3).Success);
        Assert.Equal(new[] { (id, "titanium_ore", 1) }, events.Of(GameEventKeys.MarketBought).Select(e => (e.Player, e.Arg, e.Amount)));
        Assert.Equal(new[] { (id, "iron_ore", 3) }, events.Of(GameEventKeys.MarketSold).Select(e => (e.Player, e.Arg, e.Amount)));
        Assert.Empty(events.Of(GameEventKeys.TradeBarter));

        // Off the ship, at a trader on the ground.
        p.State.AboardShip = false;
        p.State.Position = Outside;
        int vendor = server.AddMarketVendorForTest(new Vector3f(Outside.X + 1f, Outside.Y, Outside.Z), "traders");
        events.Events.Clear();
        var bought = Buy(server, transport, p, "titanium_ore", 1, vendor);
        Assert.True(bought.Success, bought.Reason);
        Assert.Equal(new[] { (id, "titanium_ore", 1) }, events.Of(GameEventKeys.MarketBought).Select(e => (e.Player, e.Arg, e.Amount)));
        Assert.Equal(new[] { (id, "titanium_ore", 1) }, events.Of(GameEventKeys.TradeBarter).Select(e => (e.Player, e.Arg, e.Amount)));

        p.State.Inventory.Add("gold_ingot", 1, 999); // a valuable: the general trader's specialty
        events.Events.Clear();
        var sold = Sell(server, transport, p, "gold_ingot", 1, vendor);
        Assert.True(sold.Success, sold.Reason);
        Assert.Equal(new[] { (id, "gold_ingot", 1) }, events.Of(GameEventKeys.MarketSold).Select(e => (e.Player, e.Arg, e.Amount)));
        Assert.Equal(new[] { (id, "gold_ingot", 1) }, events.Of(GameEventKeys.TradeBarter).Select(e => (e.Player, e.Arg, e.Amount)));
        Assert.Empty(events.Of(GameEventKeys.MarketBought));
    }
}
