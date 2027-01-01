// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Buying from and selling to a counter for credits (#4231, #4232). The server validates everything itself — the counter,
/// the lot on today's offer, the stock, the wallet, the room in the backpack, the goods the player holds, the purse — and
/// clamps every number of the intent. A refused trade changes nothing; its <see cref="MarketTradeResult.Reason"/> says why
/// (a <c>@srv.market.…</c> token, or the barter's token where the rule is the barter's).
/// <list type="bullet">
/// <item><b>Buying</b> lowers the stock by the units, and <see cref="MarketRules.PurseShareOfSpending"/> of the price flows
/// into the purse (never past its maximum). The flower discount lowers what the player pays.</item>
/// <item><b>Selling</b> takes only plain goods the counter buys and pays from the purse: a low purse takes as many units as
/// it can pay for and the rest stays with the player. The stock rises, the purse falls by the payout. The discount never
/// raises what a vendor pays.</item>
/// <item><b>Afterwards</b> a trade with a person is remembered by that person (<see cref="RecordVendorTrade"/>), and
/// off the ship <see cref="GameEventKeys.TradeBarter"/> is raised with the good's key and the units — the tutorial's
/// trade step waits for it.</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The most lots one purchase may take (shared with the trade screen).</summary>
    internal const int MarketMaxLots = MarketMath.MaxLotsPerTrade;

    /// <summary>The most units one sale may offer.</summary>
    internal const int MarketMaxSellUnits = 9999;

    /// <summary>Buy from or sell to a counter — answered with a <see cref="MarketTradeResult"/>, an inventory update and a
    /// fresh <see cref="MarketQuote"/>.</summary>
    private void HandleMarketTrade(PlayerSession session, MarketTradeIntent intent)
    {
        var result = RunMarketTrade(session, intent);
        SendInventory(session);
        Send(session, result);
        Send(session, BuildMarketQuote(session, intent.VendorId, intent.MachineTheme ?? string.Empty));
        FlushMarketLedger(force: false);
    }

    private MarketTradeResult RunMarketTrade(PlayerSession session, MarketTradeIntent intent)
    {
        string machineTheme = intent.MachineTheme ?? string.Empty;
        if (ResolveMarketPlace(session, intent.VendorId, machineTheme, out string refusal) is not { } place)
        {
            return new MarketTradeResult { Sell = intent.Sell, Item = intent.Item ?? string.Empty, Reason = refusal };
        }

        var view = MarketViewOf(session, place);
        if (!string.IsNullOrEmpty(intent.Blueprint))
        {
            return BuyMarketBlueprint(session, view, intent.Blueprint);
        }

        return intent.Sell ? SellToMarket(session, view, intent.Item ?? string.Empty, intent.Count)
            : BuyFromMarket(session, view, intent.Item ?? string.Empty, intent.Lot, intent.Count);
    }

    // ---------------- buying ----------------

    private MarketTradeResult BuyFromMarket(PlayerSession session, MarketView view, string item, int lotSize, int count)
    {
        var fail = new MarketTradeResult { Item = item };
        int lots = Math.Clamp(count, 1, MarketMaxLots);
        if (!IsPlainGood(item) || _content.GetItem(item) is null)
        {
            fail.Reason = "@srv.market.unknown_item";
            return fail;
        }

        var offer = view.Offers.FirstOrDefault(o => o.Offer.Item == item && Math.Max(1, o.Offer.Count) == lotSize);
        if (offer.Offer is null)
        {
            fail.Reason = SellsTheLotSomeDay(view, item, lotSize) ? "@srv.craft.not_today" : "@srv.market.not_offered";
            return fail;
        }

        int units = lots * Math.Max(1, offer.Offer.Count);
        double normal = MarketNormal(view, item);
        double level = MarketLevel(view.Place.Key, item, normal);
        if (Math.Floor(level + 1e-9) < units)
        {
            fail.Reason = level + 1e-9 < Math.Max(1, offer.Offer.Count) ? "@srv.market.sold_out" : "@srv.market.not_enough_stock";
            return fail;
        }

        double unitBase = MarketCounters.ChargeUnitBase(_content.Market, _content.MarketValues, offer.Theme, offer.Offer, MarketDayRate(view, item));
        int price = view.Free ? 0 : MarketMath.BuyPrice(unitBase, level, normal, units, view.Discount, _content.Market.Rules);
        var pool = new MaterialPool(_content, session.State, _ship);
        if (!pool.CanFit(new[] { new ItemAmount(item, units) }))
        {
            fail.Reason = "@inventory_full";
            return fail;
        }

        if (!TrySpendCredits(session.State, price))
        {
            fail.Reason = "@srv.market.no_credits";
            return fail;
        }

        pool.Add(item, units);
        if (!view.Free)
        {
            SetMarketLevel(view.Place.Key, item, level - units, normal);
            double purse = MarketPurse(view.Place.Key, view.Place.Kind);
            SetMarketPurse(view.Place.Key, view.Place.Kind, purse + price * _content.Market.Rules.PurseShareOfSpending);
        }

        WarnIfPoolOverflowed(session, pool);
        OnMarketTraded(session, view.Place, item, units, sold: false);
        return new MarketTradeResult { Success = true, Item = item, Units = units, Credits = -price };
    }

    /// <summary>Whether the counter sells this lot on some day (a rotating lot out of stock today: "not today").</summary>
    private bool SellsTheLotSomeDay(MarketView view, string item, int lotSize)
        => view.Counter is { } counter && counter.Sells.Any(o => o.Item == item && Math.Max(1, o.Count) == lotSize);

    // ---------------- selling ----------------

    private MarketTradeResult SellToMarket(PlayerSession session, MarketView view, string item, int count)
    {
        var fail = new MarketTradeResult { Sell = true, Item = item };
        if (SellRefusal(view, item) is { } refusal)
        {
            fail.Reason = refusal;
            return fail;
        }

        var p = session.State;
        int held = HeldPlain(p, item);
        int wanted = Math.Min(Math.Clamp(count, 1, MarketMaxSellUnits), held);
        if (wanted <= 0)
        {
            fail.Reason = "@srv.market.not_held";
            return fail;
        }

        var rules = _content.Market.Rules;
        double unitBase = MarketPayBase(view, item);
        double normal = MarketNormal(view, item);
        double level = MarketLevel(view.Place.Key, item, normal);
        double purse = MarketPurse(view.Place.Key, view.Place.Kind);
        int units = MarketMath.UnitsPayable((int)Math.Floor(purse + 1e-9), unitBase, level, normal, wanted, rules);
        if (units <= 0)
        {
            fail.Reason = purse < 1 ? "@srv.market.purse_empty" : "@srv.market.purse_low";
            return fail;
        }

        int payout = MarketMath.SellPayout(unitBase, level, normal, units, rules);
        if (payout <= 0)
        {
            fail.Reason = "@srv.market.too_little";
            return fail;
        }

        TakePlain(p, item, units);
        GrantCredits(p, payout);
        SetMarketLevel(view.Place.Key, item, level + units, normal);
        SetMarketPurse(view.Place.Key, view.Place.Kind, purse - payout);
        OnMarketTraded(session, view.Place, item, units, sold: true);
        return new MarketTradeResult
        {
            Success = true,
            Sell = true,
            Item = item,
            Units = units,
            Credits = payout,
            Reason = units < wanted ? "@srv.market.partial" : string.Empty,
        };
    }

    /// <summary>Why the counter does not take <paramref name="item"/> at all, or null: an individual piece, an unknown good,
    /// creative mode (it would pay nothing), terrain, a good without a value, a counter that does not buy it.</summary>
    private string? SellRefusal(MarketView view, string item)
    {
        if (!string.IsNullOrEmpty(item) && ItemKey.HasModifier(item))
        {
            return "@srv.market.individual";
        }

        if (!IsPlainGood(item) || _content.GetItem(item) is null)
        {
            return "@srv.market.unknown_item";
        }

        if (view.Free)
        {
            return "@srv.market.creative";
        }

        if (_content.Market.NeverBought.Contains(item))
        {
            return "@srv.market.never_bought";
        }

        if (!_content.MarketValues.Has(item))
        {
            return "@srv.market.no_value";
        }

        return MarketPayBase(view, item) > 0 ? null : "@srv.market.not_bought";
    }

    /// <summary>How many plain pieces of <paramref name="item"/> the player can sell: the backpack and, aboard, the hold —
    /// never the worn gear.</summary>
    private int HeldPlain(PlayerState p, string item)
        => p.Inventory.CountOf(item) + (p.AboardShip ? _ship.Cargo.CountOf(item) : 0);

    /// <summary>Takes <paramref name="count"/> plain pieces of <paramref name="item"/>: the backpack first, then (aboard)
    /// the hold. The caller has checked <see cref="HeldPlain"/>.</summary>
    private void TakePlain(PlayerState p, string item, int count)
    {
        int fromPack = Math.Min(count, p.Inventory.CountOf(item));
        if (fromPack > 0)
        {
            p.Inventory.Remove(item, fromPack);
        }

        if (count > fromPack && p.AboardShip)
        {
            _ship.Cargo.Remove(item, count - fromPack);
        }
    }

    // ---------------- afterwards ----------------

    /// <summary>A trade happened: every purchase and sale raises its market event (#4240 — the ship's console included,
    /// the tutorial's titanium step waits for a purchase there); off the ship a person remembers it (as the barter did —
    /// never a machine) and the tutorial's trade event is raised with the good (or blueprint) and the units.</summary>
    private void OnMarketTraded(PlayerSession session, MarketPlace place, string item, int units, bool sold)
    {
        RaiseGameEvent(session, sold ? GameEventKeys.MarketSold : GameEventKeys.MarketBought, item, Math.Max(1, units));
        if (session.State.AboardShip)
        {
            return; // the ship's own console: nobody to remember it, and the barter raised no event there either
        }

        if (!place.Machine)
        {
            if (!RecordTavernTrade(session, place) && !IsAquarisPlace(place)) // #4591: the innkeeper remembers a purchase at the tavern; #4927: the technician keeps no list
            {
                RecordVendorTrade(session.State);
            }

            SendNpcStandings(session); // #1118: the vendor's nameplate stage may just have risen
        }

        RaiseGameEvent(session, GameEventKeys.TradeBarter, item, Math.Max(1, units));
    }

    // ---------------- Test seams ----------------

    /// <summary>Test seam (#4240): a market trade run as the dispatch runs it (the player's world under the cursor, the
    /// inventory sent afterwards) — for tests whose server has no recording transport to read the answer from.</summary>
    internal MarketTradeResult MarketTradeForTest(string playerId, MarketTradeIntent intent)
    {
        var session = FindSessionByPlayerId(playerId) ?? throw new InvalidOperationException("no player " + playerId);
        Serve(session);
        var result = RunMarketTrade(session, intent);
        SendInventory(session);
        FlushMarketLedger(force: false);
        return result;
    }
}
