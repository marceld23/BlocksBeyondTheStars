// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using System.Text;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a buy row of the trade screen can do right now.</summary>
    public enum MarketBuyState
    {
        /// <summary>In stock and affordable: the Buy button works.</summary>
        CanBuy = 0,

        /// <summary>No lot left today.</summary>
        SoldOut,

        /// <summary>The wallet does not cover one lot.</summary>
        CannotAfford,
    }

    /// <summary>What a sell row of the trade screen can do right now.</summary>
    public enum MarketSellState
    {
        /// <summary>The player holds the good and the purse pays for at least one piece.</summary>
        CanSell = 0,

        /// <summary>The player holds none (the sought good shown as a hint row).</summary>
        NotHeld,

        /// <summary>The purse cannot pay for a single piece.</summary>
        PurseEmpty,
    }

    /// <summary>The sell row's quantity buttons.</summary>
    public enum MarketSellChoice
    {
        /// <summary>One piece.</summary>
        One = 0,

        /// <summary>Ten pieces (or fewer, when fewer are possible).</summary>
        Ten,

        /// <summary>Everything the player holds that the purse can pay for.</summary>
        All,
    }

    /// <summary>
    /// The credit trade screen's logic (#4235), Unity-free: what a row costs or pays for a quantity, what a row can do, the
    /// quantity steps, the trend marks and when the screen asks for a fresh quote. Every number comes from the server's quote
    /// (<see cref="MarketQuote"/>) and the shared price rules (<see cref="MarketMath"/>), so a previewed sum is exactly what
    /// the server will settle — the server still decides every trade. A free quote (<see cref="MarketQuote.Free"/>, creative
    /// mode, #4248) costs nothing for any quantity: its lots are never "not affordable", and it sells nothing.
    /// </summary>
    public static class MarketScreen
    {
        /// <summary>Seconds between two quote requests while the screen is open — other players move the same stock and
        /// purse. A quote this old is stale.</summary>
        public const double AskInterval = 3.0;

        /// <summary>The most lots one purchase previews: the server's own cap (<see cref="MarketMath.MaxLotsPerTrade"/>) —
        /// it was 99 here against the server's 64, so a "Max" above 64 showed a sum the server never charged.</summary>
        public const int MaxLotsPerTrade = MarketMath.MaxLotsPerTrade;

        /// <summary>The sell row's middle quantity button.</summary>
        public const int TenPieces = 10;

        /// <summary>Locale key of the buy-row mark "cheap today".</summary>
        public const string CheapTodayKey = "ui.market.cheap_today";

        /// <summary>Locale key of the buy-row mark "dear today".</summary>
        public const string DearTodayKey = "ui.market.dear_today";

        /// <summary>Locale key of the sell-row mark "pays well today".</summary>
        public const string PaysWellKey = "ui.market.pays_well";

        /// <summary>Locale key of the sell-row mark "pays little today".</summary>
        public const string PaysLittleKey = "ui.market.pays_little";

        /// <summary>Locale key of the sell-row mark "sought today".</summary>
        public const string SoughtKey = "ui.market.sought";

        /// <summary>Locale key of the empty Sell list at a counter that buys, but nothing the player holds.</summary>
        public const string NothingToSellKey = "ui.market.nothing_to_sell";

        /// <summary>Locale key of the empty Sell list at a counter that only sells.</summary>
        public const string BuysNothingKey = "ui.market.buys_nothing";

        /// <summary>Locale key of the empty Sell list in creative mode — the text of the server's own refusal of a sale
        /// there (<c>@srv.market.creative</c>).</summary>
        public const string CreativeSellsNothingKey = "srv.market.creative";

        /// <summary>Whether <paramref name="quote"/> answers the counter the screen is bound to (the vendor id and the machine
        /// theme echoed) — a quote of another counter (a screen re-bound meanwhile) is ignored.</summary>
        public static bool BelongsTo(MarketQuote? quote, int vendorId, string? machineTheme)
            => quote != null && quote.VendorId == vendorId
               && string.Equals(quote.MachineTheme ?? string.Empty, machineTheme ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        /// <summary>Whether a quote received at <paramref name="receivedAt"/> (seconds) is stale at <paramref name="now"/>: none
        /// yet, worked out for another market day than <paramref name="currentDay"/>, or older than <see cref="AskInterval"/>.</summary>
        public static bool IsStale(MarketQuote? quote, long currentDay, double receivedAt, double now)
            => quote == null || quote.Day != currentDay || now - receivedAt >= AskInterval;

        /// <summary>Whether the screen asks again now: the quote is stale and the last request is at least
        /// <see cref="AskInterval"/> ago (so a server that never answers is not flooded).</summary>
        public static bool ShouldAsk(MarketQuote? quote, long currentDay, double receivedAt, double lastAsked, double now)
            => now - lastAsked >= AskInterval && IsStale(quote, currentDay, receivedAt, now);

        /// <summary>Whether the header shows the vendor's purse: not for a counter that only sells and has nothing to pay
        /// (a vending machine), and not on a free quote (creative mode: nothing is sold there, so no purse pays).</summary>
        public static bool ShowPurse(MarketQuote? quote)
            => quote != null && !quote.Free && (quote.PurseMax > 0 || quote.Buys.Count > 0);

        /// <summary>The locale key of the line an empty Sell list shows: creative mode sells nothing
        /// (<see cref="CreativeSellsNothingKey"/>), a counter with a purse buys nothing the player holds
        /// (<see cref="NothingToSellKey"/>), any other counter only sells (<see cref="BuysNothingKey"/>).</summary>
        public static string EmptySellKey(MarketQuote? quote)
        {
            if (quote != null && quote.Free)
            {
                return CreativeSellsNothingKey;
            }

            return ShowPurse(quote) ? NothingToSellKey : BuysNothingKey;
        }

        /// <summary>The flower discount as the fraction the price rules take (0..0.25 from whole percent).</summary>
        public static double Discount(int percent) => Math.Max(0, Math.Min(100, percent)) / 100.0;

        /// <summary>What <paramref name="lots"/> lots of a buy row cost this player — exactly what the server will settle:
        /// <see cref="MarketMath.BuyPrice"/> over <paramref name="lots"/> × <see cref="MarketOfferLine.Lot"/> units; nothing
        /// on a <paramref name="free"/> quote (<see cref="MarketQuote.Free"/>).</summary>
        public static int BuyTotal(MarketOfferLine line, int lots, double discount, MarketRules rules, bool free = false)
            => lots <= 0 || free ? 0 : MarketMath.BuyPrice(line.UnitBase, line.Level, line.Normal, lots * Math.Max(1, line.Lot), discount, rules);

        /// <summary>The same lots without the flower discount — struck out beside the reduced sum.</summary>
        public static int BuyFullTotal(MarketOfferLine line, int lots, MarketRules rules, bool free = false)
            => BuyTotal(line, lots, 0, rules, free);

        /// <summary>The most lots the player can buy at once: in stock (<see cref="MarketOfferLine.Left"/>), at most
        /// <see cref="MaxLotsPerTrade"/>, and covered by <paramref name="credits"/> — on a <paramref name="free"/> quote the
        /// wallet does not limit it. Walks the units once — the same sum, in the same order, as
        /// <see cref="MarketMath.BuyRaw"/> — instead of pricing every count from the start.</summary>
        public static int MaxLotsAffordable(MarketOfferLine line, int credits, double discount, MarketRules rules, bool free = false)
        {
            int cap = Math.Min(line.Left, MaxLotsPerTrade);
            if (free)
            {
                return Math.Max(0, cap);
            }

            int lot = Math.Max(1, line.Lot);
            double keep = 1.0 - Clamp01(discount);
            double raw = 0;
            int best = 0;
            for (int n = 1; n <= cap; n++)
            {
                for (int k = (n - 1) * lot + 1; k <= n * lot; k++)
                {
                    raw += line.UnitBase * MarketMath.StepFactor(line.Level - k, line.Normal, rules);
                }

                int price = Math.Max(1, (int)Math.Round(raw * keep, MidpointRounding.AwayFromZero));
                if (price > credits)
                {
                    break;
                }

                best = n;
            }

            return best;
        }

        /// <summary>What a buy row can do: sold out, not affordable (one lot costs more than the wallet), or buy. A lot of a
        /// <paramref name="free"/> quote is never "not affordable".</summary>
        public static MarketBuyState BuyState(MarketOfferLine line, int credits, double discount, MarketRules rules, bool free = false)
        {
            if (line.Left <= 0)
            {
                return MarketBuyState.SoldOut;
            }

            return BuyTotal(line, 1, discount, rules, free) > credits ? MarketBuyState.CannotAfford : MarketBuyState.CanBuy;
        }

        /// <summary>A chosen count clamped to 1..<paramref name="max"/> (1 when nothing is possible, so the row still reads
        /// one lot's price).</summary>
        public static int Clamp(int count, int max) => max < 1 ? 1 : Math.Max(1, Math.Min(count, max));

        /// <summary>The − / + buttons: <paramref name="current"/> moved by <paramref name="delta"/>, clamped (see
        /// <see cref="Clamp"/>).</summary>
        public static int Step(int current, int delta, int max) => Clamp(current + delta, max);

        /// <summary>How many plain <paramref name="item"/> the player holds in the backpack and the ship's hold (the hold only
        /// when the client knows it — aboard) — exact keys only.</summary>
        public static int Held(NetItemStack[]? personal, NetItemStack[]? cargo, string item)
            => CountIn(personal, item) + CountIn(cargo, item);

        /// <summary>What <paramref name="units"/> pieces of a sell row pay — exactly what the server will settle
        /// (<see cref="MarketMath.SellPayout"/>).</summary>
        public static int SellPayout(MarketBuyLine line, int units, MarketRules rules)
            => MarketMath.SellPayout(line.UnitBase, line.Level, line.Normal, units, rules);

        /// <summary>How many of the <paramref name="held"/> pieces the counter's purse can pay for
        /// (<see cref="MarketMath.UnitsPayable"/>).</summary>
        public static int UnitsPayable(MarketQuote quote, MarketBuyLine line, int held, MarketRules rules)
            => MarketMath.UnitsPayable(quote.Purse, line.UnitBase, line.Level, line.Normal, held, rules);

        /// <summary>The "all" quantity of a sell row: what the player holds, as far as the purse pays for it.</summary>
        public static int SellAll(MarketQuote quote, MarketBuyLine line, int held, MarketRules rules)
            => Math.Min(Math.Max(0, held), UnitsPayable(quote, line, held, rules));

        /// <summary>Whether the purse covers only part of what the player holds — the row then says how many the vendor can
        /// take (<see cref="SellAll"/>).</summary>
        public static bool PurseCoversPart(MarketQuote quote, MarketBuyLine line, int held, MarketRules rules)
            => held > 0 && SellAll(quote, line, held, rules) < held;

        /// <summary>What a sell row can do: nothing held, a purse that cannot pay for one piece, or sell.</summary>
        public static MarketSellState SellState(MarketQuote quote, MarketBuyLine line, int held, MarketRules rules)
        {
            if (held <= 0)
            {
                return MarketSellState.NotHeld;
            }

            return SellAll(quote, line, held, rules) <= 0 ? MarketSellState.PurseEmpty : MarketSellState.CanSell;
        }

        /// <summary>The quantity a sell button picks: one, ten or all — never more than <paramref name="all"/> (the
        /// <see cref="SellAll"/> of the row), at least 1.</summary>
        public static int SellQuantity(MarketSellChoice choice, int all)
        {
            int wanted = choice switch
            {
                MarketSellChoice.One => 1,
                MarketSellChoice.Ten => TenPieces,
                _ => all,
            };
            return Clamp(wanted, all);
        }

        /// <summary>The quiet mark of a buy row: "cheap today" (trend -1), "dear today" (+1), or none (empty).</summary>
        public static string BuyMarkKey(MarketOfferLine line)
            => line.Trend < 0 ? CheapTodayKey : line.Trend > 0 ? DearTodayKey : string.Empty;

        /// <summary>The mark of a sell row: "sought" first (the place pays the full value), else "pays well today" (+1),
        /// "pays little today" (-1), or none (empty).</summary>
        public static string SellMarkKey(MarketBuyLine line)
        {
            if (line.Sought)
            {
                return SoughtKey;
            }

            return line.Trend > 0 ? PaysWellKey : line.Trend < 0 ? PaysLittleKey : string.Empty;
        }

        /// <summary>A fingerprint of everything a quote shows — the screen rebuilds its rows only when it changes, so the
        /// refresh every few seconds does not tear down the rows (and the pad's focus) for nothing.</summary>
        public static string Signature(MarketQuote? quote)
        {
            if (quote == null)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            sb.Append(quote.Theme).Append('|').Append(quote.Refusal).Append('|').Append(Num(quote.Day)).Append('|')
                .Append(Num(quote.Purse)).Append('|').Append(Num(quote.PurseMax)).Append('|').Append(quote.Free ? '1' : '0');
            foreach (var o in quote.Offers)
            {
                sb.Append("|o:").Append(o.Item).Append(',').Append(Num(o.Lot)).Append(',').Append(Num(o.Price)).Append(',')
                    .Append(Num(o.FullPrice)).Append(',').Append(Num(o.Left)).Append(',').Append(Num(o.Trend)).Append(',')
                    .Append(o.Level.ToString("R", CultureInfo.InvariantCulture));
            }

            foreach (var b in quote.Buys)
            {
                sb.Append("|b:").Append(b.Item).Append(',').Append(Num(b.Price)).Append(',').Append(Num(b.Trend)).Append(',')
                    .Append(b.Sought ? '1' : '0').Append(',').Append(b.Level.ToString("R", CultureInfo.InvariantCulture));
            }

            foreach (var p in quote.Blueprints)
            {
                sb.Append("|p:").Append(p.Blueprint).Append(',').Append(Num(p.Price)).Append(',').Append(p.Refusal);
            }

            return sb.ToString();
        }

        private static string Num(long n) => n.ToString(CultureInfo.InvariantCulture);

        private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        private static int CountIn(NetItemStack[]? stacks, string item)
        {
            int n = 0;
            if (stacks == null)
            {
                return n;
            }

            foreach (var s in stacks)
            {
                if (s != null && s.Item == item)
                {
                    n += s.Count;
                }
            }

            return n;
        }
    }
}
