// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What a counter buys, in words (#4250) — the line at the top of the trade screen's Sell side ("Buys: ores, metals"),
    /// so a player learns what to bring even while they carry nothing the counter takes. Worked out from the market data the
    /// client loads anyway (<see cref="MarketDefinition"/>: the counter's buy list with its <c>@groups</c>, and whether it buys
    /// almost everything), so it needs no wire. Unity-free, tested headless.
    /// </summary>
    public sealed class MarketBuysSummary
    {
        /// <summary>The most names the line lists before it ends in "…".</summary>
        public const int MaxNames = 6;

        /// <summary>The locale key prefix of a group's name: <c>ui.market.group.&lt;group&gt;</c>.</summary>
        public const string GroupKeyPrefix = "ui.market.group.";

        /// <summary>"Buys: {0}".</summary>
        public const string LineKey = "ui.market.buys_line";

        /// <summary>"Buys: {0} — and almost anything else for {pct} % of its value".</summary>
        public const string LineAndAllKey = "ui.market.buys_line_all";

        /// <summary>"Buys almost anything, for {pct} % of its value".</summary>
        public const string AnythingKey = "ui.market.buys_anything";

        /// <summary>The groups of the buy list, in its order (names without the <c>@</c>).</summary>
        public List<string> Groups { get; } = new List<string>();

        /// <summary>The single goods of the buy list, in its order.</summary>
        public List<string> Items { get; } = new List<string>();

        /// <summary>The counter buys everything else with a value too, at the general share (the general trader, the
        /// travelling merchant).</summary>
        public bool AlmostEverything { get; private set; }

        /// <summary>The share of its value the counter pays for "everything else", in whole percent.</summary>
        public int GeneralPercent { get; private set; }

        /// <summary>What a counter of <paramref name="theme"/> buys, or null when it buys nothing (a counter that only sells, a
        /// theme without data) or the quote is free (creative mode sells nothing).</summary>
        public static MarketBuysSummary? Of(MarketDefinition? market, string? theme, bool free = false)
        {
            if (market == null || free || string.IsNullOrEmpty(theme))
            {
                return null;
            }

            var summary = new MarketBuysSummary
            {
                GeneralPercent = (int)Math.Round(market.Rules.GeneralShare * 100, MidpointRounding.AwayFromZero),
            };
            if (MarketStock.IsMixed(theme))
            {
                summary.AlmostEverything = true;
                return summary;
            }

            if (MarketCounters.Of(market, theme) is not { } counter)
            {
                return null;
            }

            foreach (string entry in counter.Buys)
            {
                if (entry.StartsWith("@", StringComparison.Ordinal))
                {
                    summary.Groups.Add(entry.Substring(1));
                }
                else
                {
                    summary.Items.Add(entry);
                }
            }

            summary.AlmostEverything = counter.BuysAll;
            return summary.Groups.Count + summary.Items.Count > 0 || summary.AlmostEverything ? summary : null;
        }

        /// <summary>The summary of the quote's counter (its <see cref="MarketQuote.Theme"/>), or null — also for a quote with a
        /// refusal and for a free one.</summary>
        public static MarketBuysSummary? Of(MarketDefinition? market, MarketQuote? quote)
            => quote == null || !string.IsNullOrEmpty(quote.Refusal) ? null : Of(market, quote.Theme, quote.Free);

        /// <summary>The line in the player's language: the groups' names (<see cref="GroupKeyPrefix"/>), then the single goods'
        /// names (<paramref name="itemName"/>), at most <see cref="MaxNames"/> of them and "…" after; "and almost anything else"
        /// for a counter that buys everything.</summary>
        public string Line(Func<string, string> localize, Func<string, string> itemName)
        {
            var names = new List<string>(MaxNames + 1);
            foreach (string group in Groups)
            {
                names.Add(localize(GroupKeyPrefix + group));
            }

            foreach (string item in Items)
            {
                names.Add(itemName(item));
            }

            string pct = GeneralPercent.ToString(CultureInfo.InvariantCulture);
            if (names.Count == 0)
            {
                return localize(AnythingKey).Replace("{pct}", pct);
            }

            string list = names.Count > MaxNames
                ? string.Join(", ", names.GetRange(0, MaxNames)) + ", …"
                : string.Join(", ", names);
            return AlmostEverything
                ? localize(LineAndAllKey).Replace("{0}", list).Replace("{pct}", pct)
                : localize(LineKey).Replace("{0}", list);
        }
    }
}
