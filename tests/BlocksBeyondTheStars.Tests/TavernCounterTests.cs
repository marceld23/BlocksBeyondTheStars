// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The tavern's counter (#4591): "What is there to eat and drink?" in the innkeeper's talk opens the trade screen, the
/// purchase is settled at the counter <c>tavern</c> of the settlement and remembered by the innkeeper; the news still comes
/// first; the counter is closed while the innkeeper sleeps or is away from it; and an innkeeper of an older world — whose
/// person is not changed in any way — sells too.
/// </summary>
public sealed class TavernCounterTests
{
    private const string Village = "Testville";
    private static readonly GameContent Content = TestContent.Shared;

    private static Vector3f Counter(NpcLifeWorld w) => new(NpcLifeWorld.Cx + 1.5f, w.Feet, NpcLifeWorld.Cz + 0.5f);

    private static NpcLifeWorld World(string name, out int innkeeper)
    {
        var w = new NpcLifeWorld(Content, name, configure: c => c.Rules.PlanetEnemies = AlienActivity.Off);
        w.Server.RegisterTestSettlementForTest(Village,
            new Vector3i(NpcLifeWorld.Cx - 20, w.PadY, NpcLifeWorld.Cz - 20), new Vector3i(NpcLifeWorld.Cx + 20, w.PadY + 10, NpcLifeWorld.Cz + 20));
        w.Server.SetLocalDayFractionForTest(0.4, NpcLifeWorld.Cx);
        innkeeper = w.Server.SpawnVillagerForTest(Village, Counter(w), job: "innkeeper");
        w.Server.SetCreditsForTest(Me(w), 1000);
        w.Server.TalkToNpcForTest(Me(w), innkeeper); // #2601: the only villager's wish comes first …
        w.Server.ChooseDialogForTest(Me(w), 1);      // … "Maybe later"
        return w;
    }

    private static string Me(NpcLifeWorld w) => w.Player.State.PlayerId;

    private static NpcDialogState LastDialog(NpcLifeWorld w)
        => w.Transport.Sent.Where(s => s.Conn == w.Player.ConnectionId).Select(s => s.Msg).OfType<NpcDialogState>().Last();

    [Fact]
    public void TheTalk_OffersTheNewsFirst_ThenTheTrade()
    {
        var talk = Content.Dialogs.Single(d => d.Key == "innkeeper_news");
        Assert.Equal(new[] { "news", SvGameServer.TradeConsequence, string.Empty }, Assert.Single(talk.Nodes).Choices.Select(c => c.Consequence));
        foreach (string code in new[] { "en", "de" })
        {
            var texts = TestLocales.Load(code);
            foreach (string key in new[]
                     {
                         "dlg.innkeeper.c_trade", "dlg.innkeeper.r_trade", "dlg.innkeeper.r_closed", "srv.market.tavern_closed",
                         "ui.vendor.theme." + MarketCounters.TavernTheme,
                     })
            {
                Assert.True(texts.TryGetValue(key, out var text) && !string.IsNullOrWhiteSpace(text), $"{code}: {key}");
            }
        }
    }

    [Fact]
    public void TheMenu_IsFoodAndDrinkOnly_AndNeverTravelsWithTheMerchant()
    {
        var counter = MarketCounters.Of(Content.Market, MarketCounters.TavernTheme)!;
        Assert.Equal(new[] { "hearty_stew", "bread", "ham", "steak", "kids_punch", "berry_juice", "leaf_tea" }, counter.Sells.Select(o => o.Item));
        Assert.Empty(counter.Buys);
        Assert.All(counter.Sells, o =>
        {
            Assert.True(o.Exclusive, o.Item);
            Assert.True(Content.GetItem(o.Item)!.ConsumeHunger > 0f, o.Item);
            Assert.True(Content.MarketValues.Has(o.Item), o.Item + " has no value");
        });
    }

    [Fact]
    public void AskingForFood_OpensTheTavernsCounter_AndTheInnkeeperRemembersThePurchase()
    {
        using var w = World("tavern_trade", out int inn);
        w.Server.AddMarketVendorForTest(new Vector3f(NpcLifeWorld.Cx - 2.5f, w.Feet, NpcLifeWorld.Cz - 1.5f), "miners", Village); // nearer than the innkeeper
        w.Server.TalkToNpcForTest(Me(w), inn);
        Assert.Equal(("innkeeper_news", 0), w.Server.ActiveDialogForTest(Me(w)));
        w.Server.ChooseDialogForTest(Me(w), 1);

        var line = LastDialog(w);
        Assert.True(line.End);
        Assert.Equal((NpcDialogState.ActionTrade, inn), (line.Action, line.NpcId));

        var place = w.Server.MarketPlaceForTest(Me(w), inn);
        Assert.Equal((string.Empty, MarketCounters.TavernTheme), (place.Refusal, place.Theme));
        Assert.StartsWith("settle|", place.Key, StringComparison.Ordinal);

        string key = w.Server.NpcKeyOfNpcForTest(Me(w), inn)!;
        int before = w.Server.RelationshipValueForTest(Me(w), key);
        var steak = w.Server.MarketQuoteForTest(Me(w), inn).Offers.Single(o => o.Item == "steak");
        var bought = MarketTestWorld.BuyOn(w.Server, Me(w), inn, steak.Item, steak.Lot);
        Assert.True(bought.Success, bought.Reason);
        Assert.Equal(steak.Lot, w.Player.State.Inventory.CountOf("steak"));
        Assert.True(w.Server.RelationshipValueForTest(Me(w), key) > before, "the innkeeper remembers the purchase");
        Assert.True(w.Server.CreditsForTest(Me(w)) < 1000);
    }

    [Fact]
    public void TheCounter_IsClosed_WhileTheInnkeeperSleeps_AndAwayFromIt()
    {
        using var w = World("tavern_closed", out int inn);
        Assert.Equal(string.Empty, w.Server.MarketPlaceForTest(Me(w), inn).Refusal);

        // Away from the counter, with the player beside: closed, and the talk says so without opening the screen.
        var away = new Vector3f(NpcLifeWorld.Cx + 10.5f, w.Feet, NpcLifeWorld.Cz + 0.5f);
        w.Server.MoveNpcForTest(inn, away);
        w.Player.State.Position = new Vector3f(away.X + 1f, away.Y, away.Z);
        Assert.Equal("@srv.market.tavern_closed", w.Server.MarketPlaceForTest(Me(w), inn).Refusal);
        w.Server.TalkToNpcForTest(Me(w), inn);
        w.Server.ChooseDialogForTest(Me(w), 1);
        Assert.Equal(string.Empty, LastDialog(w).Action);
        Assert.Contains("The counter is closed right now.", LastDialog(w).Text, StringComparison.Ordinal);
        Assert.False(MarketTestWorld.BuyOn(w.Server, Me(w), inn, "steak", 1).Success);

        // Back at the counter in the evening: open. At night: closed.
        w.Server.MoveNpcForTest(inn, Counter(w));
        w.Player.State.Position = new Vector3f(NpcLifeWorld.Cx + 0.5f, w.Feet, NpcLifeWorld.Cz + 0.5f);
        w.Server.SetLocalDayFractionForTest(0.72, NpcLifeWorld.Cx);
        w.Server.TickForTest(2.0);
        Assert.Equal(string.Empty, w.Server.MarketPlaceForTest(Me(w), inn).Refusal);
        w.Server.SetLocalDayFractionForTest(0.95, NpcLifeWorld.Cx);
        for (int i = 0; i < 10; i++)
        {
            w.Server.TickForTest(1.0);
        }

        Assert.Equal("@srv.market.tavern_closed", w.Server.MarketPlaceForTest(Me(w), inn).Refusal);
    }

    [Fact]
    public void OnlyTheInnkeeperInReach_HasACounter()
    {
        using var w = World("tavern_reach", out int inn);
        int gardener = w.Server.SpawnVillagerForTest(Village, new Vector3f(NpcLifeWorld.Cx - 0.5f, w.Feet, NpcLifeWorld.Cz + 1.5f), job: "gardener");
        Assert.NotEqual(string.Empty, w.Server.MarketPlaceForTest(Me(w), gardener).Refusal);
        w.Player.State.Position = new Vector3f(NpcLifeWorld.Cx - 12.5f, w.Feet, NpcLifeWorld.Cz + 0.5f);
        Assert.Equal("@need_station:market", w.Server.MarketPlaceForTest(Me(w), inn).Refusal);
    }

    /// <summary>A real settlement of terrain generation 51: its innkeeper — cast exactly as before (CityPostsTests pins the
    /// whole cast of this world) — sells at the counter by day.</summary>
    [Fact]
    public void AnInnkeeperOfAnOlderWorld_Sells()
    {
        string root = Path.Combine(Path.GetTempPath(), "bbts_tavern_" + Guid.NewGuid().ToString("N"));
        using var repo = new SqliteWorldRepository(new SaveGamePaths(root, "old"));
        var config = new ServerConfig
        {
            WorldName = "old",
            Seed = 12,
            StartPlanet = "meadowlands",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            LandmarkChance = 0.0,
        };
        config.World.TerrainGeneration = WorldDescription.CityServicesGeneration;
        config.World.Settlements = Frequency.Frequent;
        var server = new SvGameServer(config, Content, new RecordingTransport(), repo);
        server.Start();
        try
        {
            var guest = server.AddLocalPlayer("Guest").State;
            guest.AboardShip = false;
            var inn = server.NpcFingerprintForTest().Select(l => l.Split('|')).First(f => f[3] == "innkeeper");
            Assert.Equal("settler", inn[2]); // still a resident, no vendor
            int id = int.Parse(inn[0], CultureInfo.InvariantCulture);
            var at = server.NpcSnapshots.Single(n => n.Id == id).Pos;
            guest.Position = new Vector3f(at.X + 1f, at.Y, at.Z);
            server.SetLocalDayFractionForTest(0.4, at.X);
            server.SetCreditsForTest("Guest", 500);

            var place = server.MarketPlaceForTest("Guest", id);
            Assert.Equal((string.Empty, MarketCounters.TavernTheme), (place.Refusal, place.Theme));
            var stew = server.MarketQuoteForTest("Guest", id).Offers.Single(o => o.Item == "hearty_stew");
            Assert.True(MarketTestWorld.BuyOn(server, "Guest", id, stew.Item, stew.Lot).Success);
        }
        finally
        {
            server.Stop();
            repo.Dispose();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(root, recursive: true); } catch (IOException) { /* best effort */ }
        }
    }
}
