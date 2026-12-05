// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The credit market on the server (epic #4243, docs/developer/ECONOMY.md): a counter's quote, buying and selling. The
/// server works out every price from the shared rules (<see cref="MarketCounters"/>, <see cref="MarketMath"/>) and the
/// place's stock and purse (<see cref="MarketLedger"/>); nothing a client sends carries a price.
/// <list type="bullet">
/// <item><b>The quote</b> (<see cref="HandleMarketQuote"/>): the counter's purse, today's lots with what the next lot costs
/// this player (the flower discount in), what is left, and the goods of the player it buys with today's pay — plus the
/// good it seeks today and its blueprint on offer, if any.</item>
/// <item><b>A trade</b> (<see cref="HandleMarketTrade"/>, GameServerMarketTrade.cs) is answered with the inventory update
/// (the wallet rides in it), the result and a fresh quote.</item>
/// <item><b>Creative mode</b> (no material cost): every price is 0; buying is free and moves neither stock nor purse;
/// selling is refused — it would pay nothing. The quote says so (<see cref="MarketQuote.Free"/>, #4248) and lists no
/// goods to sell and no trend, so the screen neither blocks a free lot nor offers a sale the server refuses.</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The trade machine theme that BUYS (the return machine, from its small purse). Every other machine only
    /// sells — the vending machine, the order kiosk and the poster machine take no goods in.</summary>
    internal const string ReturnsMachineTheme = "returns";

    /// <summary>One counter as one player sees it during one request.</summary>
    private sealed class MarketView
    {
        public MarketPlace Place { get; init; } = new();

        /// <summary>The counter's data (null for the travelling merchant's mix and for a theme without one).</summary>
        public MarketCounter? Counter { get; init; }

        public long Day { get; init; }

        /// <summary>The flower discount (0..1) on what the player pays.</summary>
        public double Discount { get; init; }

        /// <summary>Creative mode: nothing costs anything, nothing moves.</summary>
        public bool Free { get; init; }

        /// <summary>Whether the counter takes goods in at all.</summary>
        public bool Buys { get; init; }

        /// <summary>Today's lots (with each lot's home theme).</summary>
        public List<(string Theme, MarketOffer Offer)> Offers { get; init; } = new();

        /// <summary>The goods the place seeks today (#4251: the pick from the whole buy list, then the everyday one), or none.</summary>
        public List<string> Sought { get; init; } = new();

        /// <summary>Whether the place seeks <paramref name="item"/> today.</summary>
        public bool Seeks(string item) => Sought.Contains(item);
    }

    /// <summary>"Show me this counter" — answered with a <see cref="MarketQuote"/>.</summary>
    private void HandleMarketQuote(PlayerSession session, MarketQuoteIntent intent)
        => Send(session, BuildMarketQuote(session, intent.VendorId, intent.MachineTheme ?? string.Empty));

    /// <summary>The quote of the counter <paramref name="vendorId"/> / <paramref name="machineTheme"/> for this player:
    /// the refusal and empty lists when it does not serve them.</summary>
    private MarketQuote BuildMarketQuote(PlayerSession session, int vendorId, string machineTheme)
    {
        var quote = new MarketQuote { VendorId = vendorId, MachineTheme = machineTheme, Day = MarketDay };
        if (ResolveMarketPlace(session, vendorId, machineTheme, out string refusal) is not { } place)
        {
            quote.Refusal = refusal;
            return quote;
        }

        var view = MarketViewOf(session, place);
        quote.Theme = place.Theme;
        quote.Free = view.Free;
        quote.PurseMax = MarketPurses.Of(_content.Market, place.Kind);
        quote.Purse = (int)Math.Floor(MarketPurse(place.Key, place.Kind) + 1e-9);
        foreach (var (lotTheme, offer) in view.Offers)
        {
            quote.Offers.Add(MarketOfferLineOf(view, lotTheme, offer));
        }

        foreach (string item in MarketBuyCandidates(session.State, view))
        {
            if (MarketBuyLineOf(view, item) is { } line)
            {
                quote.Buys.Add(line);
            }
        }

        if (MarketBlueprintLineOf(session, view) is { } blueprint)
        {
            quote.Blueprints.Add(blueprint);
        }

        return quote;
    }

    /// <summary>The counter as <paramref name="session"/> sees it today: its lots, its sought good, the player's discount
    /// (pushed to the client when it was stale) and whether creative mode makes everything free.</summary>
    private MarketView MarketViewOf(PlayerSession session, MarketPlace place)
    {
        var market = _content.Market;
        long day = MarketDay;
        var (percent, from) = TraderDiscountFor(session);
        PushTraderDiscount(session, percent, from);
        bool mixed = MarketStock.IsMixed(place.Theme);
        return new MarketView
        {
            Place = place,
            Counter = MarketCounters.Of(market, place.Theme),
            Day = day,
            Discount = MarketPricing.FromPercent(percent),
            Free = !Rules.CraftingCostsMaterialsFor(session.State.ModeOverride),
            Buys = !place.Machine || string.Equals(place.Theme, ReturnsMachineTheme, StringComparison.OrdinalIgnoreCase),
            Offers = MarketCounters.OffersFor(market, place.Theme, day),
            Sought = mixed ? new List<string>() : MarketCounters.SoughtGoods(market, _content.MarketValues, place.Theme, _meta.Seed, place.Key, day),
        };
    }

    /// <summary>One lot of the quote: what the next lot costs this player and without the discount, what is left, the
    /// trend of today's rate (none in creative mode — a free lot is neither dear nor cheap), and the curve numbers the
    /// screen previews larger amounts with.</summary>
    private MarketOfferLine MarketOfferLineOf(MarketView view, string lotTheme, MarketOffer offer)
    {
        var rules = _content.Market.Rules;
        int lot = Math.Max(1, offer.Count);
        double normal = MarketNormal(view, offer.Item);
        double level = MarketLevel(view.Place.Key, offer.Item, normal);
        double dayRate = MarketDayRate(view, offer.Item);
        double unitBase = MarketCounters.ChargeUnitBase(_content.Market, _content.MarketValues, lotTheme, offer, dayRate);
        return new MarketOfferLine
        {
            Item = offer.Item,
            Lot = lot,
            UnitBase = unitBase,
            Level = level,
            Normal = normal,
            Left = (int)Math.Floor((level + 1e-9) / lot),
            Price = view.Free ? 0 : MarketMath.BuyPrice(unitBase, level, normal, lot, view.Discount, rules),
            FullPrice = view.Free ? 0 : MarketMath.BuyPrice(unitBase, level, normal, lot, 0, rules),
            Trend = view.Free ? 0 : MarketMath.Trend(dayRate * MarketMath.StepFactor(level - 1, normal, rules)),
        };
    }

    /// <summary>One good the counter buys from the player, or null when it takes none of it: what the next unit pays,
    /// the trend, whether it is today's sought good, and the curve numbers.</summary>
    private MarketBuyLine? MarketBuyLineOf(MarketView view, string item)
    {
        double unitBase = MarketPayBase(view, item);
        if (unitBase <= 0)
        {
            return null;
        }

        var rules = _content.Market.Rules;
        double normal = MarketNormal(view, item);
        double level = MarketLevel(view.Place.Key, item, normal);
        double dayRate = MarketDayRate(view, item);
        return new MarketBuyLine
        {
            Item = item,
            UnitBase = unitBase,
            Level = level,
            Normal = normal,
            Price = view.Free ? 0 : MarketMath.SellPayout(unitBase, level, normal, 1, rules),
            Trend = MarketMath.Trend(dayRate * MarketMath.StepFactor(level, normal, rules)),
            Sought = view.Seeks(item),
        };
    }

    /// <summary>The goods a buy list is shown for: today's sought goods first (#4251: two), then every distinct plain good of the
    /// backpack (and the hold, aboard) in key order. Equipped pieces and individual variants are never offered. None at
    /// all for a counter that takes nothing in, and none in creative mode (#4248) — every sale is refused there, so the
    /// quote offers none.</summary>
    private List<string> MarketBuyCandidates(PlayerState p, MarketView view)
    {
        var list = new List<string>();
        if (!view.Buys || view.Free)
        {
            return list;
        }

        var items = new SortedSet<string>(StringComparer.Ordinal);
        AddPlainGoods(items, p.Inventory);
        if (p.AboardShip)
        {
            AddPlainGoods(items, _ship.Cargo);
        }

        foreach (string sought in view.Sought)
        {
            list.Add(sought);
            items.Remove(sought);
        }

        list.AddRange(items);
        return list;
    }

    private static void AddPlainGoods(SortedSet<string> items, Inventory inventory)
    {
        foreach (var stack in inventory.Slots)
        {
            if (stack is { IsEmpty: false } s && IsPlainGood(s.Item))
            {
                items.Add(s.Item);
            }
        }
    }

    /// <summary>A plain good: a key without any modifier (no dye, shape, paint, bio change or carried record).</summary>
    private static bool IsPlainGood(string? item) => !string.IsNullOrEmpty(item) && !ItemKey.HasModifier(item!);

    /// <summary>The normal stock of <paramref name="item"/> at the counter: the counter's own rule; for the travelling
    /// merchant the home counter of today's lot of that good (a good it does not sell: the plain budget rule).</summary>
    private double MarketNormal(MarketView view, string item)
    {
        var counter = view.Counter;
        if (MarketStock.IsMixed(view.Place.Theme))
        {
            var home = view.Offers.FirstOrDefault(o => o.Offer.Item == item).Theme;
            counter = MarketCounters.Of(_content.Market, home);
        }

        return MarketCounters.NormalStock(_content.Market, _content.MarketValues, counter, item);
    }

    /// <summary>Today's rate of <paramref name="item"/> at the counter's place.</summary>
    private double MarketDayRate(MarketView view, string item)
    {
        var rules = _content.Market.Rules;
        return MarketMath.DayRate(_meta.Seed, view.Place.Key, item, view.Day, rules.DayRateSwing, rules.DayRateKnotDays);
    }

    /// <summary>What the counter pays for one unit of <paramref name="item"/> at a normal stock today (0: it takes none).</summary>
    private double MarketPayBase(MarketView view, string item)
        => !view.Buys || !IsPlainGood(item) ? 0
            : MarketCounters.PayUnitBase(_content.Market, _content.MarketValues, view.Place.Theme, item, view.Seeks(item), MarketDayRate(view, item));

    // ---------------- Test seams ----------------

    /// <summary>Test seam (#4251): the world seed the market's daily picks hash.</summary>
    internal long MarketSeedForTest => _meta.Seed;

    /// <summary>Test seam (#4231): the quote a player would get for a counter, built with their world under the cursor.</summary>
    internal MarketQuote MarketQuoteForTest(string playerId, int vendorId = 0, string machineTheme = "")
    {
        var session = FindSessionByPlayerId(playerId) ?? throw new InvalidOperationException("no player " + playerId);
        Serve(session);
        return BuildMarketQuote(session, vendorId, machineTheme);
    }
}
