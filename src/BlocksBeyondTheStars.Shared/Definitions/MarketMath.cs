// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The price rules of the credit market — pure functions, so the server's trade and the client's preview of it work out
/// the very same numbers (docs/developer/ECONOMY.md).
/// <list type="bullet">
/// <item><b>Price = base × stock factor.</b> The caller folds the good's value, the counter's own factor and the day rate
/// (<see cref="DayRate"/>) into the <c>unitBase</c>; this class adds what the stock does.</item>
/// <item><b>Stock factor.</b> Every place keeps a stock level per good around a normal level: a full store (twice the
/// normal level) pays and charges <see cref="MarketRules.StockFactorFull"/>, a low one (half) <see cref="MarketRules.StockFactorLow"/>,
/// linear in between, capped beyond (<see cref="StockFactor"/>).</item>
/// <item><b>Bulk moves the price inside one trade.</b> Every unit is priced at the step it moves the stock across
/// (<see cref="StepFactor"/>): the step between level L and L + 1 has ONE factor for both directions. Buying <c>n</c> units
/// and selling them straight back therefore crosses the same steps, and because a vendor never pays more than it charges
/// (and what the player gets is rounded down, what the player pays is rounded to the nearest credit), the round trip never
/// pays.</item>
/// <item><b>Recovery.</b> Stock and purse drift back to normal by a fixed share of the gap per in-game day
/// (<see cref="Recover"/>) — worked out only when somebody looks, from the last level and the days passed.</item>
/// </list>
/// </summary>
public static class MarketMath
{
    /// <summary>The most lots one purchase may take. The server clamps every buy intent to it, and the trade screen's
    /// "Max" and preview stop there, so the sum it shows is the sum the server charges.</summary>
    public const int MaxLotsPerTrade = 64;

    /// <summary>The factor a stock at <paramref name="level"/> puts on the price, around the <paramref name="normal"/>
    /// level: 1 at normal, falling linearly to <paramref name="full"/> at twice normal and rising linearly to
    /// <paramref name="low"/> at half normal; capped beyond both ends. A place without a normal level (0 or less) has no
    /// stock effect.</summary>
    public static double StockFactor(double level, double normal, double full, double low)
    {
        if (normal <= 0)
        {
            return 1.0;
        }

        double ratio = level / normal;
        if (ratio >= 2.0)
        {
            return full;
        }

        if (ratio >= 1.0)
        {
            return 1.0 + (full - 1.0) * (ratio - 1.0);
        }

        if (ratio >= 0.5)
        {
            return 1.0 + (low - 1.0) * (1.0 - ratio) * 2.0;
        }

        return low;
    }

    /// <summary>The factor of the step between the stock levels <paramref name="lowerLevel"/> and
    /// <paramref name="lowerLevel"/> + 1 — read at the middle of the step, the same whether a unit is bought (the level
    /// falls across it) or sold (it rises across it).</summary>
    public static double StepFactor(double lowerLevel, double normal, MarketRules rules)
        => StockFactor(lowerLevel + 0.5, normal, rules.StockFactorFull, rules.StockFactorLow);

    /// <summary>What <paramref name="units"/> are worth when taken OUT of a stock at <paramref name="level"/>, before any
    /// discount and unrounded: each unit at the step it lowers the stock across. <paramref name="unitBase"/> is the price
    /// of one unit at a normal stock.</summary>
    public static double BuyRaw(double unitBase, double level, double normal, int units, MarketRules rules)
    {
        double sum = 0;
        for (int k = 1; k <= units; k++)
        {
            sum += unitBase * StepFactor(level - k, normal, rules);
        }

        return sum;
    }

    /// <summary>What the player pays for <paramref name="units"/> bought from a stock at <paramref name="level"/>:
    /// <see cref="BuyRaw"/> less the <paramref name="discount"/> (0..1, the flower discount), rounded to the nearest credit
    /// and never below 1.</summary>
    public static int BuyPrice(double unitBase, double level, double normal, int units, double discount, MarketRules rules)
    {
        if (units <= 0)
        {
            return 0;
        }

        double raw = BuyRaw(unitBase, level, normal, units, rules) * (1.0 - Clamp01(discount));
        return Math.Max(1, (int)Math.Round(raw, MidpointRounding.AwayFromZero));
    }

    /// <summary>What <paramref name="units"/> are worth when put INTO a stock at <paramref name="level"/>, unrounded: each
    /// unit at the step it raises the stock across. <paramref name="unitBase"/> is what the vendor pays for one unit at a
    /// normal stock (the value times its share).</summary>
    public static double SellRaw(double unitBase, double level, double normal, int units, MarketRules rules)
    {
        double sum = 0;
        for (int k = 0; k < units; k++)
        {
            sum += unitBase * StepFactor(level + k, normal, rules);
        }

        return sum;
    }

    /// <summary>What the player gets for <paramref name="units"/> sold into a stock at <paramref name="level"/>:
    /// <see cref="SellRaw"/> rounded DOWN to whole credits (a tiny tolerance keeps 6.999999 from reading as 6).</summary>
    public static int SellPayout(double unitBase, double level, double normal, int units, MarketRules rules)
        => units <= 0 ? 0 : (int)Math.Floor(SellRaw(unitBase, level, normal, units, rules) + 1e-9);

    /// <summary>The most units (at most <paramref name="units"/>) a purse of <paramref name="purse"/> credits can pay for:
    /// the largest count whose <see cref="SellPayout"/> the purse covers. 0 when it cannot pay for one that is worth
    /// anything.</summary>
    public static int UnitsPayable(int purse, double unitBase, double level, double normal, int units, MarketRules rules)
    {
        if (units <= 0 || purse <= 0)
        {
            return 0;
        }

        // The payout only grows with the count, so walk up while the purse covers it (a trade is at most one stack).
        double sum = 0;
        int best = 0;
        for (int k = 0; k < units; k++)
        {
            sum += unitBase * StepFactor(level + k, normal, rules);
            if ((int)Math.Floor(sum + 1e-9) > purse)
            {
                break;
            }

            best = k + 1;
        }

        return best;
    }

    /// <summary>Where a value that stood at <paramref name="level"/> stands after <paramref name="days"/> in-game days of
    /// drifting back to <paramref name="normal"/>: every day closes <paramref name="ratePerDay"/> of the remaining gap.
    /// Used for stock levels and for purses alike.</summary>
    public static double Recover(double level, double normal, double days, double ratePerDay)
    {
        if (days <= 0)
        {
            return level;
        }

        double keep = Math.Pow(1.0 - Clamp01(ratePerDay), days);
        return normal + (level - normal) * keep;
    }

    /// <summary>The day rate of a good at a place: 1 ± <paramref name="swing"/>, wandering slowly — a stable hash of the
    /// world seed, the place and the good gives one target every <paramref name="knotDays"/> days, and the days between
    /// two targets move in a straight line from one to the next. A pure function of its arguments, so it is the same for
    /// every player and nothing is stored. (FNV-1a, never <c>string.GetHashCode</c>, which differs per process.)</summary>
    public static double DayRate(long seed, string place, string item, long day, double swing, int knotDays)
    {
        if (swing <= 0)
        {
            return 1.0;
        }

        int span = Math.Max(1, knotDays);
        long knot = FloorDiv(day, span);
        double t = (double)(day - knot * span) / span;
        double a = Signed(Hash(seed, place, item, knot));
        double b = Signed(Hash(seed, place, item, knot + 1));
        return 1.0 + swing * (a + (b - a) * t);
    }

    /// <summary>A stable pick out of <paramref name="count"/> for a place and a day and a purpose (the sought good, the
    /// blueprint on offer): 0..count-1, or -1 for an empty choice.</summary>
    public static int Pick(long seed, string place, string purpose, long day, int count)
        => count <= 0 ? -1 : (int)(Hash(seed, place, purpose, day) % (uint)count);

    /// <summary>The trend mark of a price against its normal: +1 at or above <paramref name="band"/> over normal, -1 at or
    /// below it under normal, else 0. The screen turns it into "dear / cheap today" on a buy row and "pays well / pays
    /// little" on a sell row.</summary>
    public static int Trend(double factor, double band = 0.08)
        => factor >= 1.0 + band ? 1 : factor <= 1.0 - band ? -1 : 0;

    private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

    private static long FloorDiv(long a, long b)
    {
        long q = a / b;
        return (a % b != 0 && (a < 0) != (b < 0)) ? q - 1 : q;
    }

    /// <summary>Maps a hash onto -1..1.</summary>
    private static double Signed(uint hash) => hash / (double)uint.MaxValue * 2.0 - 1.0;

    private static uint Hash(long seed, string place, string item, long number)
    {
        uint hash = 2166136261;
        string text = seed.ToString(CultureInfo.InvariantCulture) + "|" + place + "|" + item + "|"
                      + number.ToString(CultureInfo.InvariantCulture);
        foreach (char c in text)
        {
            hash = unchecked((hash ^ c) * 16777619);
        }

        // A final avalanche so neighbouring days and places spread across the whole range.
        hash ^= hash >> 16;
        hash = unchecked(hash * 0x7feb352d);
        hash ^= hash >> 15;
        hash = unchecked(hash * 0x846ca68b);
        hash ^= hash >> 16;
        return hash;
    }
}
