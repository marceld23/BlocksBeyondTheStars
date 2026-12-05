// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Credits in the player-to-player trade (#4237): an offer is capped at the wallet, both sides see both offers, changing
/// one voids both confirmations, and on commit the credits move together with the items — or nothing moves. A wallet that
/// shrank since the offer fails the trade as a whole; a cancelled trade leaves both wallets alone. A trade of credits
/// alone (no items on either side) is allowed, as a trade of knowledge alone always was.
/// </summary>
public sealed class TradeCreditsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_tradecr_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch
        {
            // best-effort temp cleanup
        }
    }

    private SvGameServer Started(string world, RecordingTransport t, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 1,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
        };
        var server = new SvGameServer(config, _content, t, repo);
        server.Start();
        return server;
    }

    /// <summary>Alice (10 iron ore, 300 Cr) and Bob (5 carbon, 100 Cr) side by side, in an open trade.</summary>
    private static (PlayerSession A, PlayerSession B) OpenTrade(SvGameServer server)
    {
        var a = server.AddLocalPlayer("Alice");
        var b = server.AddLocalPlayer("Bob");
        a.State.AboardShip = false;
        b.State.AboardShip = false;
        a.State.Position = new Vector3f(0, 64, 0);
        b.State.Position = new Vector3f(1, 64, 0);
        a.State.Inventory.Add("iron_ore", 10, 99);
        b.State.Inventory.Add("carbon", 5, 99);
        server.SetCreditsForTest("Alice", 300);
        server.SetCreditsForTest("Bob", 100);
        server.RequestTrade("Alice", "Bob");
        server.RespondTrade("Bob", true);
        Assert.NotNull(server.ActiveTrade("Alice"));
        return (a, b);
    }

    private static TradeUpdate LastUpdate(RecordingTransport t, PlayerSession who) => t.To<TradeUpdate>(who)[^1];

    [Fact]
    public void AnOffer_IsShownToBothSides_AndCappedAtTheWallet()
    {
        var t = new RecordingTransport();
        var server = Started("offer", t, out var repo);
        using (repo)
        {
            var (a, b) = OpenTrade(server);

            server.SetTradeCredits("Alice", 120);
            Assert.Equal(120, server.ActiveTrade("Alice")!.CreditsA);
            var mine = LastUpdate(t, a);
            var theirs = LastUpdate(t, b);
            Assert.Equal(120, mine.MyCreditsOffered);
            Assert.Equal(300, mine.MyCredits);
            Assert.Equal(120, theirs.TheirCreditsOffered);
            Assert.Equal(0, theirs.MyCreditsOffered);
            Assert.Equal(100, theirs.MyCredits);

            server.SetTradeCredits("Bob", 5000); // more than the wallet
            Assert.Equal(100, server.ActiveTrade("Alice")!.CreditsB);

            server.SetTradeCredits("Bob", -40); // never negative
            Assert.Equal(0, server.ActiveTrade("Alice")!.CreditsB);

            Assert.Equal(300, server.CreditsForTest("Alice")); // offering moves nothing
            Assert.Equal(100, server.CreditsForTest("Bob"));
            server.Stop();
        }
    }

    [Fact]
    public void ChangingTheCredits_VoidsBothConfirmations()
    {
        var server = Started("change", new RecordingTransport(), out var repo);
        using (repo)
        {
            OpenTrade(server);
            server.SetTradeOffer("Alice", new[] { new ItemAmount("iron_ore", 2) });
            server.ConfirmTrade("Alice");
            Assert.True(server.ActiveTrade("Alice")!.ConfirmA);

            server.SetTradeCredits("Bob", 30);

            var trade = server.ActiveTrade("Alice")!;
            Assert.False(trade.ConfirmA);
            Assert.False(trade.ConfirmB);
            server.Stop();
        }
    }

    [Fact]
    public void Confirming_MovesTheCredits_TogetherWithTheItems()
    {
        var server = Started("confirm", new RecordingTransport(), out var repo);
        using (repo)
        {
            var (a, b) = OpenTrade(server);
            server.SetTradeOffer("Bob", new[] { new ItemAmount("carbon", 3) }); // items one way …
            server.SetTradeCredits("Alice", 80);                                // … credits the other
            server.ConfirmTrade("Alice");
            server.ConfirmTrade("Bob");

            Assert.Null(server.ActiveTrade("Alice"));
            Assert.Equal(220, server.CreditsForTest("Alice"));
            Assert.Equal(180, server.CreditsForTest("Bob"));
            Assert.Equal(3, a.State.Inventory.CountOf("carbon"));
            Assert.Equal(2, b.State.Inventory.CountOf("carbon"));
            server.Stop();
        }
    }

    [Fact]
    public void BothSidesOfferCredits_EachGetsTheOther()
    {
        var server = Started("mutual", new RecordingTransport(), out var repo);
        using (repo)
        {
            OpenTrade(server);
            server.SetTradeCredits("Alice", 300); // all of it
            server.SetTradeCredits("Bob", 40);
            server.ConfirmTrade("Alice");
            server.ConfirmTrade("Bob");

            Assert.Equal(40, server.CreditsForTest("Alice"));
            Assert.Equal(360, server.CreditsForTest("Bob"));
            server.Stop();
        }
    }

    /// <summary>No items on either side: today's trade lets an empty item offer through (a trade of knowledge alone works
    /// the same way), so a gift of credits alone is a trade too.</summary>
    [Fact]
    public void ACreditsOnlyTrade_Completes()
    {
        var t = new RecordingTransport();
        var server = Started("creditsonly", t, out var repo);
        using (repo)
        {
            var (a, _) = OpenTrade(server);
            server.SetTradeCredits("Alice", 50);
            server.ConfirmTrade("Alice");
            server.ConfirmTrade("Bob");

            Assert.Null(server.ActiveTrade("Alice"));
            Assert.Equal(250, server.CreditsForTest("Alice"));
            Assert.Equal(150, server.CreditsForTest("Bob"));
            Assert.True(t.To<TradeClosed>(a)[^1].Completed);
            Assert.Equal(250, t.To<InventoryUpdate>(a)[^1].Credits); // the wallet reaches the client at once
            server.Stop();
        }
    }

    /// <summary>A wallet that shrank after the offer (spent at a vendor) fails the trade as a whole — the way a trade fails
    /// today when the offered items are gone: nothing moves, items included, and the trade closes with a reason.</summary>
    [Fact]
    public void AWalletThatShrank_FailsTheTradeAsAWhole()
    {
        var t = new RecordingTransport();
        var server = Started("shrank", t, out var repo);
        using (repo)
        {
            var (a, b) = OpenTrade(server);
            server.SetTradeOffer("Alice", new[] { new ItemAmount("iron_ore", 4) });
            server.SetTradeOffer("Bob", new[] { new ItemAmount("carbon", 2) });
            server.SetTradeCredits("Alice", 200);
            server.ConfirmTrade("Alice");
            server.SetCreditsForTest("Alice", 150); // spent meanwhile
            server.ConfirmTrade("Bob");

            Assert.Null(server.ActiveTrade("Alice"));
            var closed = t.To<TradeClosed>(a)[^1];
            Assert.False(closed.Completed);
            Assert.Equal("@srv.trade.credits_gone", closed.Reason);
            Assert.Equal(150, server.CreditsForTest("Alice"));
            Assert.Equal(100, server.CreditsForTest("Bob"));
            Assert.Equal(10, a.State.Inventory.CountOf("iron_ore")); // the items stayed too
            Assert.Equal(5, b.State.Inventory.CountOf("carbon"));
            Assert.Equal(0, a.State.Inventory.CountOf("carbon"));
            server.Stop();
        }
    }

    [Fact]
    public void ACancelledTrade_LeavesBothWalletsAlone()
    {
        var server = Started("cancel", new RecordingTransport(), out var repo);
        using (repo)
        {
            OpenTrade(server);
            server.SetTradeCredits("Alice", 120);
            server.SetTradeCredits("Bob", 60);
            server.ConfirmTrade("Alice");

            server.CancelTrade("Bob");

            Assert.Null(server.ActiveTrade("Alice"));
            Assert.Equal(300, server.CreditsForTest("Alice"));
            Assert.Equal(100, server.CreditsForTest("Bob"));
            server.Stop();
        }
    }

    [Fact]
    public void APartnerWhoLeaves_LeavesBothWalletsAlone()
    {
        var server = Started("leave", new RecordingTransport(), out var repo);
        using (repo)
        {
            OpenTrade(server);
            server.SetTradeCredits("Alice", 120);
            server.ConfirmTrade("Alice");

            server.DisconnectLocalPlayerForTest("Bob");

            Assert.Null(server.ActiveTrade("Alice"));
            Assert.Equal(300, server.CreditsForTest("Alice"));
            Assert.Equal(100, repo.LoadPlayer("Bob")!.Credits);
            server.Stop();
        }
    }
}
