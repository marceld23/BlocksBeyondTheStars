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
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A small world for the credit market's server tests (#4230–#4234): a started server with no settlements, players placed
/// off the ship in open air at <see cref="Spot"/>, vendors set down beside them, and the market intents sent through the
/// real dispatch (<see cref="Quote"/>, <see cref="Buy"/>, <see cref="Sell"/>) — the answers read back from the transport.
/// </summary>
internal sealed class MarketTestWorld : IDisposable
{
    /// <summary>Where the players stand: open sky, nothing around.</summary>
    public static readonly Vector3f Spot = new(100.5f, 200f, 100.5f);

    private static readonly GameContent SharedContent = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    private readonly string _root;
    private readonly bool _ownsRoot;

    public MarketTestWorld(string name = "market", string? root = null, GameContent? content = null)
    {
        _ownsRoot = root is null;
        _root = root ?? Path.Combine(Path.GetTempPath(), "bbts_market_" + Guid.NewGuid().ToString("N"));
        Content = content ?? SharedContent;
        Repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = 4243,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = true,
            PlaceSettlements = false,
            PlaceLodges = false,
        };
        Server = new SvGameServer(config, Content, Transport, Repo);
        Server.Start();
    }

    public GameContent Content { get; }

    public RecordingTransport Transport { get; } = new();

    public SqliteWorldRepository Repo { get; }

    public SvGameServer Server { get; }

    public string Root => _root;

    /// <summary>A player with an empty backpack and <paramref name="credits"/> in the wallet, standing at
    /// <see cref="Spot"/> off the ship.</summary>
    public PlayerSession Player(string name, int credits = 1000)
    {
        var p = Server.AddLocalPlayer(name);
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }

        p.State.AboardShip = false;
        p.State.Position = Spot;
        Server.SetCreditsForTest(p.State.PlayerId, credits);
        return p;
    }

    /// <summary>A vendor of <paramref name="theme"/> a step from <see cref="Spot"/>.</summary>
    public int Vendor(string theme, string job = "", float dx = 1f)
        => Server.AddMarketVendorForTest(new Vector3f(Spot.X + dx, Spot.Y, Spot.Z), theme, job: job);

    public int Credits(PlayerSession p) => Server.CreditsForTest(p.State.PlayerId);

    public void Give(PlayerSession p, string item, int count)
        => Assert.Equal(0, p.State.Inventory.Add(item, count, Content.MaxStackOf(item)));

    public int Holding(PlayerSession p, string item) => p.State.Inventory.CountOf(item);

    /// <summary>The counter's ledger place (key, purse kind).</summary>
    public (string Key, string Kind) Place(PlayerSession p, int vendorId = 0, string machine = "")
    {
        var place = Server.MarketPlaceForTest(p.State.PlayerId, vendorId, machine);
        Assert.Equal(string.Empty, place.Refusal);
        return (place.Key, place.Kind);
    }

    public MarketQuote Quote(PlayerSession p, int vendorId = 0, string machine = "")
    {
        Transport.Sent.Clear();
        p.Throttles.MsgBudget = 60.0; // a test sends faster than a hand: keep the flood gate open
        Server.HandlePayloadForTest(p.ConnectionId, NetCodec.Encode(new MarketQuoteIntent { VendorId = vendorId, MachineTheme = machine }));
        return Transport.To<MarketQuote>(p).Single();
    }

    public MarketTradeResult Buy(PlayerSession p, int vendorId, string item, int lot, int count = 1, string machine = "")
        => Trade(p, new MarketTradeIntent { VendorId = vendorId, MachineTheme = machine, Item = item, Lot = lot, Count = count });

    public MarketTradeResult Sell(PlayerSession p, int vendorId, string item, int count, string machine = "")
        => Trade(p, new MarketTradeIntent { VendorId = vendorId, MachineTheme = machine, Sell = true, Item = item, Count = count });

    public MarketTradeResult Trade(PlayerSession p, MarketTradeIntent intent)
    {
        Transport.Sent.Clear();
        p.Throttles.MsgBudget = 60.0;
        Server.HandlePayloadForTest(p.ConnectionId, NetCodec.Encode(intent));
        Assert.Single(Transport.To<MarketQuote>(p)); // every trade is answered with a fresh quote
        Assert.NotEmpty(Transport.To<InventoryUpdate>(p)); // … and the inventory (the wallet rides in it)
        return Transport.To<MarketTradeResult>(p).Single();
    }

    public void Dispose()
    {
        Repo.Dispose();
        if (!_ownsRoot)
        {
            return;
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

    // ---- for tests on a server of their own (the barter tests moved to credits, #4240) ----

    /// <summary>Buys <paramref name="count"/> lots of <paramref name="item"/> (lots of <paramref name="lot"/>) for
    /// <paramref name="playerId"/> on any server, through <c>MarketTradeForTest</c>.</summary>
    public static MarketTradeResult BuyOn(SvGameServer server, string playerId, int vendorId, string item, int lot, int count = 1, string machine = "")
        => server.MarketTradeForTest(playerId, new MarketTradeIntent { VendorId = vendorId, MachineTheme = machine, Item = item, Lot = lot, Count = count });

    /// <summary>Sells <paramref name="count"/> units of <paramref name="item"/> for <paramref name="playerId"/> on any
    /// server, through <c>MarketTradeForTest</c>.</summary>
    public static MarketTradeResult SellOn(SvGameServer server, string playerId, int vendorId, string item, int count, string machine = "")
        => server.MarketTradeForTest(playerId, new MarketTradeIntent { VendorId = vendorId, MachineTheme = machine, Sell = true, Item = item, Count = count });

    /// <summary>A quote's lots as (good, lot size), in its order.</summary>
    public static List<(string Item, int Lot)> Lots(MarketQuote quote) => quote.Offers.Select(o => (o.Item, o.Lot)).ToList();

    /// <summary>A counter's lots of the data (<c>MarketCounters.OffersFor</c>) as (good, lot size), in their order.</summary>
    public static List<(string Item, int Lot)> Lots(IEnumerable<(string Theme, MarketOffer Offer)> offers)
        => offers.Select(o => (o.Offer.Item, Math.Max(1, o.Offer.Count))).ToList();

    /// <summary>Records every <c>trade:*</c> event raised.</summary>
    public sealed class TradeEvents : IGameEventListener
    {
        public List<(string Player, string Key, string Arg, int Amount)> Seen { get; } = new();

        public void OnGameEvent(PlayerSession actor, string key, string arg, int amount) => Seen.Add((actor.State.Name, key, arg, amount));
    }
}
