// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// What a counter has on offer and what it takes (docs/developer/ECONOMY.md) — the rules over
/// <see cref="MarketDefinition.Counters"/> that the server's trade and its quote both call:
/// <list type="bullet">
/// <item><b>Assortment.</b> A counter of a theme sells that theme's lots; a rotating lot only on its days
/// (<see cref="OfferedOnDay"/>). The travelling merchant's theme is <see cref="MarketStock.MixedTheme"/>: one lot from each
/// of <see cref="MarketStock.MixedThemeCount"/> themes, picked afresh every in-game day (<see cref="MixedOffers"/>), never
/// an <see cref="MarketOffer.Exclusive"/> one.</item>
/// <item><b>Buying.</b> A counter pays its trade's goods at the specialist share, the general trader everything else that
/// has a value at the general share, nobody the goods of <see cref="MarketDefinition.NeverBought"/>
/// (<see cref="BuyShare"/>). Two goods a day are sought and paid at full value — one from the whole buy list, one
/// everyday good from its cheaper half (#4251) — never one the counter sells itself (<see cref="SoughtGoods"/>).</item>
/// <item><b>Stock.</b> A good's normal stock is a budget divided by its value, within bounds, unless the lot names one
/// (<see cref="NormalStock"/>).</item>
/// </list>
/// </summary>
public static class MarketCounters
{
    /// <summary>The theme of the ship's own trade console (aboard, no vendor).</summary>
    public const string ConsoleTheme = "console";

    /// <summary>#4591: the counter of a settlement's tavern — the innkeeper is no vendor, so the theme is the counter's alone.</summary>
    public const string TavernTheme = "tavern";

    /// <summary>#4927: the counter of the woken technician in the sunken ruins — plans only.</summary>
    public const string AquarisTheme = "aquaris";

    /// <summary>The counter of <paramref name="theme"/>, or null when the data has none (a vendor with nothing to sell).</summary>
    public static MarketCounter? Of(MarketDefinition market, string? theme)
        => !string.IsNullOrEmpty(theme) && market.Counters.TryGetValue(theme!, out var counter) ? counter : null;

    /// <summary>Whether <paramref name="offer"/> of <paramref name="theme"/> is in stock on <paramref name="day"/>: always
    /// without a rotation, else on one day slot in <see cref="MarketOffer.Rotation"/>, fixed by the theme, the good and the
    /// lot size (FNV-1a — stable across runtimes).</summary>
    public static bool OfferedOnDay(string theme, MarketOffer offer, long day)
    {
        if (offer.Rotation <= 1)
        {
            return true;
        }

        long slot = (day + Hash(theme + ":" + offer.Item + ":" + offer.Count)) % offer.Rotation;
        return (slot < 0 ? slot + offer.Rotation : slot) == 0;
    }

    /// <summary>The lots a counter of <paramref name="theme"/> has in stock on <paramref name="day"/>, in the data's
    /// order; the mixed stock for the travelling merchant.</summary>
    public static List<(string Theme, MarketOffer Offer)> OffersFor(MarketDefinition market, string? theme, long day)
    {
        if (MarketStock.IsMixed(theme))
        {
            return MixedOffers(market, day);
        }

        var rows = new List<(string, MarketOffer)>();
        if (Of(market, theme) is { } counter)
        {
            foreach (var offer in counter.Sells)
            {
                if (OfferedOnDay(theme!, offer, day))
                {
                    rows.Add((theme!, offer));
                }
            }
        }

        return rows;
    }

    /// <summary>The mixed stock of <paramref name="day"/>: <see cref="MarketStock.MixedThemeCount"/> themes drawn from the
    /// themes that have a travelling lot in stock, and from each one of those lots — both draws a stable hash of the day,
    /// so every player meets the same mix.</summary>
    public static List<(string Theme, MarketOffer Offer)> MixedOffers(MarketDefinition market, long day)
    {
        var byTheme = new SortedDictionary<string, List<MarketOffer>>(StringComparer.Ordinal);
        foreach (var kv in market.Counters)
        {
            if (kv.Key == ConsoleTheme)
            {
                continue;
            }

            var travelling = kv.Value.Sells.Where(o => !o.Exclusive && OfferedOnDay(kv.Key, o, day)).ToList();
            if (travelling.Count > 0)
            {
                byTheme[kv.Key] = travelling;
            }
        }

        var themes = new List<string>(byTheme.Keys);
        themes.Sort((a, b) =>
        {
            int c = Hash(day + ":" + a + ":theme").CompareTo(Hash(day + ":" + b + ":theme"));
            return c != 0 ? c : string.CompareOrdinal(a, b);
        });

        var picks = new List<(string, MarketOffer)>();
        for (int i = 0; i < themes.Count && i < MarketStock.MixedThemeCount; i++)
        {
            var offers = byTheme[themes[i]];
            picks.Add((themes[i], offers[(int)(Hash(day + ":" + themes[i] + ":offer") % (uint)offers.Count)]));
        }

        return picks;
    }

    /// <summary>The shelf price of one lot at a normal stock and an even day, before the counter's own factor: the lot's
    /// <see cref="MarketOffer.Price"/>, or the good's value times the lot size.</summary>
    public static double LotBase(MarketOffer offer, MarketValues values)
        => offer.Price > 0 ? offer.Price : values.Of(offer.Item) * Math.Max(1, offer.Count);

    /// <summary>Every good a counter's buy list names, groups expanded.</summary>
    public static HashSet<string> BuyList(MarketDefinition market, MarketCounter counter)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (string entry in counter.Buys)
        {
            if (entry.StartsWith("@", StringComparison.Ordinal))
            {
                if (market.Groups.TryGetValue(entry.Substring(1), out var members))
                {
                    set.UnionWith(members);
                }
            }
            else
            {
                set.Add(entry);
            }
        }

        return set;
    }

    /// <summary>The share of its value a counter of <paramref name="theme"/> pays for <paramref name="item"/> on an
    /// ordinary day, or 0 when it does not buy it: nothing without a value and nothing of
    /// <see cref="MarketDefinition.NeverBought"/>; the goods of its buy list at the counter's (or the rules') specialist
    /// share; with <see cref="MarketCounter.BuysAll"/> everything else at the general share. The mixed stock's merchant is
    /// a general trader.</summary>
    public static double BuyShare(MarketDefinition market, MarketValues values, string? theme, string item)
    {
        if (!values.Has(item) || market.NeverBought.Contains(item))
        {
            return 0;
        }

        if (MarketStock.IsMixed(theme))
        {
            return market.Rules.GeneralShare;
        }

        if (Of(market, theme) is not { } counter)
        {
            return 0;
        }

        if (BuyList(market, counter).Contains(item))
        {
            return counter.Share > 0 ? counter.Share : market.Rules.SpecialistShare;
        }

        return counter.BuysAll ? market.Rules.GeneralShare : 0;
    }

    /// <summary>The good a place seeks on <paramref name="day"/> and pays at the sought share, or "" when it seeks none: a
    /// stable pick (world seed, place, day) from the counter's buy list WITHOUT anything the counter sells — a sought
    /// good can never be bought at the place that seeks it.</summary>
    public static string SoughtGood(MarketDefinition market, MarketValues values, string? theme, long seed, string place, long day)
    {
        if (Of(market, theme) is not { } counter)
        {
            return string.Empty;
        }

        var sold = new HashSet<string>(counter.Sells.Select(o => o.Item), StringComparer.Ordinal);
        var candidates = BuyList(market, counter)
            .Where(i => values.Has(i) && !sold.Contains(i) && !market.NeverBought.Contains(i))
            .OrderBy(i => i, StringComparer.Ordinal)
            .ToList();
        int pick = MarketMath.Pick(seed, place, "sought", day, candidates.Count);
        return pick < 0 ? string.Empty : candidates[pick];
    }

    /// <summary>#4251: the EVERYDAY good a place seeks on <paramref name="day"/> beside <see cref="SoughtGood"/>, or "": a
    /// stable pick (world seed, place, day) from the cheaper half, by value, of what the counter buys — for a counter that
    /// buys almost everything (<see cref="MarketCounter.BuysAll"/>) from its buy list plus every hand-valued found good —
    /// never one the counter sells, never terrain or a free good, never <paramref name="besides"/> (the other sought good).
    /// The cheaper half is what most players carry: at the miners salt, sulfur or silicate, at the general trader berries
    /// or wood, where the other pick is often a rare find.</summary>
    public static string EverydaySoughtGood(MarketDefinition market, MarketValues values, string? theme, long seed, string place, long day,
        string besides)
    {
        if (Of(market, theme) is not { } counter)
        {
            return string.Empty;
        }

        var sold = new HashSet<string>(counter.Sells.Select(o => o.Item), StringComparer.Ordinal);
        var pool = BuyList(market, counter);
        if (counter.BuysAll)
        {
            pool.UnionWith(market.Values.Keys);
        }

        var cheap = pool
            .Where(i => values.Has(i) && !sold.Contains(i) && !market.NeverBought.Contains(i) && !market.Free.Contains(i))
            .OrderBy(i => values.Of(i))
            .ThenBy(i => i, StringComparer.Ordinal)
            .ToList();
        cheap = cheap.Take((cheap.Count + 1) / 2).Where(i => i != besides).ToList();
        int pick = MarketMath.Pick(seed, place, "sought_everyday", day, cheap.Count);
        return pick < 0 ? string.Empty : cheap[pick];
    }

    /// <summary>The goods a place seeks on <paramref name="day"/> (#4251): <see cref="SoughtGood"/> and
    /// <see cref="EverydaySoughtGood"/>, in that order — none, one or two distinct goods.</summary>
    public static List<string> SoughtGoods(MarketDefinition market, MarketValues values, string? theme, long seed, string place, long day)
    {
        var goods = new List<string>(2);
        string sought = SoughtGood(market, values, theme, seed, place, day);
        if (sought.Length > 0)
        {
            goods.Add(sought);
        }

        string everyday = EverydaySoughtGood(market, values, theme, seed, place, day, sought);
        if (everyday.Length > 0)
        {
            goods.Add(everyday);
        }

        return goods;
    }

    /// <summary>The normal stock of <paramref name="item"/> at a counter, in units: the lot's own
    /// <see cref="MarketOffer.Stock"/> when the counter sells it and names one, else the rules' budget divided by the
    /// good's value — at least the minimum (and three lots of the largest lot the counter sells of it), at most the
    /// maximum — times the counter's <see cref="MarketCounter.StockFactor"/>.</summary>
    public static double NormalStock(MarketDefinition market, MarketValues values, MarketCounter? counter, string item)
    {
        int lot = 0;
        if (counter is not null)
        {
            foreach (var offer in counter.Sells)
            {
                if (offer.Item != item)
                {
                    continue;
                }

                if (offer.Stock > 0)
                {
                    return offer.Stock * Math.Max(0.01, counter.StockFactor);
                }

                lot = Math.Max(lot, Math.Max(1, offer.Count));
            }
        }

        double value = values.Of(item);
        var rules = market.Rules;
        double byBudget = value > 0 ? Math.Round(rules.StockBudget / value, MidpointRounding.AwayFromZero) : rules.StockMin;
        double normal = Math.Min(rules.StockMax, Math.Max(Math.Max(rules.StockMin, 3 * lot), byBudget));
        return normal * Math.Max(0.01, counter?.StockFactor ?? 1.0);
    }

    /// <summary>The factor on what a counter PAYS: never above 1 (<see cref="MarketCounter.PriceFactor"/>).</summary>
    public static double PayFactor(MarketCounter? counter) => Math.Min(1.0, counter?.PriceFactor ?? 1.0);

    /// <summary>What a counter of <paramref name="theme"/> CHARGES for one unit of <paramref name="offer"/> at a normal stock
    /// on a day with <paramref name="dayRate"/>: the lot's shelf price per unit times the counter's own factor (the lot's
    /// home counter for the travelling merchant's mix) times the day rate. With the stock level it is the
    /// <c>unitBase</c> of <see cref="MarketMath.BuyPrice"/>.</summary>
    public static double ChargeUnitBase(MarketDefinition market, MarketValues values, string? theme, MarketOffer offer, double dayRate)
        => LotBase(offer, values) / Math.Max(1, offer.Count) * Math.Max(0.0, Of(market, theme)?.PriceFactor ?? 1.0) * dayRate;

    /// <summary>What a counter of <paramref name="theme"/> PAYS for one unit of <paramref name="item"/> at a normal stock on
    /// a day with <paramref name="dayRate"/>: the good's value times the share (<see cref="BuyShare"/>, or the sought
    /// share for the good the place seeks today) times <see cref="PayFactor"/> times the day rate; 0 when the counter
    /// does not buy it. With the stock level it is the <c>unitBase</c> of <see cref="MarketMath.SellPayout"/>.</summary>
    public static double PayUnitBase(MarketDefinition market, MarketValues values, string? theme, string item, bool sought, double dayRate)
    {
        double share = BuyShare(market, values, theme, item);
        if (share <= 0)
        {
            return 0;
        }

        if (sought)
        {
            share = Math.Max(share, market.Rules.SoughtShare);
        }

        return values.Of(item) * share * PayFactor(Of(market, theme)) * dayRate;
    }

    /// <summary>The price of a blueprint that is for sale: the rules' factor times the value of its unlock materials,
    /// as a readable price (<see cref="MarketValues.Nice"/>), at least the rules' floor. Buying replaces only the
    /// materials — the knowledge threshold and the prerequisites still apply.</summary>
    public static int BlueprintPrice(MarketDefinition market, MarketValues values, BlueprintDefinition blueprint)
    {
        double worth = values.Of(blueprint.UnlockCost) * market.Rules.BlueprintPriceFactor;
        return Math.Max(market.Rules.BlueprintPriceMin, (int)Math.Round(MarketValues.Nice(worth), MidpointRounding.AwayFromZero));
    }

    /// <summary>Problems in the data, for the content check and the tests: an unknown or unvalued item, an unknown group,
    /// a shelf price below the lot's value, a counter that could be bought from and sold back to at a gain with the full
    /// discount <paramref name="maxDiscount"/>. Empty when the data is sound.</summary>
    public static List<string> Problems(MarketDefinition market, MarketValues values, Func<string, bool> itemExists, double maxDiscount)
    {
        var problems = new List<string>();
        foreach (string key in market.Values.Keys.Concat(market.Free).Concat(market.NeverBought))
        {
            if (!itemExists(key))
            {
                problems.Add($"unknown item '{key}'");
            }
        }

        foreach (var group in market.Groups)
        {
            foreach (string key in group.Value)
            {
                if (!itemExists(key))
                {
                    problems.Add($"group '{group.Key}': unknown item '{key}'");
                }
                else if (!values.Has(key))
                {
                    problems.Add($"group '{group.Key}': '{key}' has no value");
                }
            }
        }

        foreach (var kv in market.Counters)
        {
            CounterProblems(market, values, kv.Key, kv.Value, itemExists, maxDiscount, problems);
        }

        return problems;
    }

    /// <summary>The problems of one counter (see <see cref="Problems"/>).</summary>
    private static void CounterProblems(
        MarketDefinition market,
        MarketValues values,
        string theme,
        MarketCounter counter,
        Func<string, bool> itemExists,
        double maxDiscount,
        List<string> problems)
    {
        foreach (string entry in counter.Buys)
        {
            if (entry.StartsWith("@", StringComparison.Ordinal) ? !market.Groups.ContainsKey(entry.Substring(1)) : !values.Has(entry))
            {
                problems.Add($"counter '{theme}': buys '{entry}', which is no group and has no value");
            }
        }

        foreach (var offer in counter.Sells)
        {
            // A free good (water, #4684) has no value, so nobody buys it — a counter may still sell it at a shelf price of its own.
            bool freeOnTheShelf = offer.Price > 0 && market.Free.Contains(offer.Item);
            if (!itemExists(offer.Item) || !(values.Has(offer.Item) || freeOnTheShelf))
            {
                problems.Add($"counter '{theme}': sells '{offer.Item}', which is unknown or has no value");
                continue;
            }

            double worth = values.Of(offer.Item) * Math.Max(1, offer.Count);
            if (offer.Price > 0 && offer.Price < worth - 0.5)
            {
                problems.Add($"counter '{theme}': '{offer.Item}' x{offer.Count} is priced {offer.Price}, below its value {worth}");
            }

            // Bought with the full discount and sold straight back: must never pay.
            double paid = (1.0 - maxDiscount) * LotBase(offer, values) * counter.PriceFactor;
            double got = BuyShare(market, values, theme, offer.Item) * worth * PayFactor(counter);
            if (got > paid + 1e-9)
            {
                problems.Add($"counter '{theme}': '{offer.Item}' can be bought for {paid:0.##} and sold back for {got:0.##}");
            }
        }
    }

    private static uint Hash(string text)
    {
        uint hash = 2166136261;
        foreach (char c in text)
        {
            hash = unchecked((hash ^ c) * 16777619);
        }

        hash ^= hash >> 16;
        hash = unchecked(hash * 0x7feb352d);
        hash ^= hash >> 15;
        return hash;
    }
}
