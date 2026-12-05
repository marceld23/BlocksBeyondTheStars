// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4250 — the trade screen names what a counter buys ("Buys: Ores, Metals") before the player carries any of it: from
/// the market data the client loads, every group with a name in both mandatory languages, "and almost anything else" for
/// the general trader, nothing for a counter that only sells, in creative mode or on a refused quote.
/// </summary>
public sealed class MarketBuysSummaryTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());

    private static MarketDefinition Market => Content.Market;

    private static string Key(string key) => "<" + key + ">";

    private static string Item(string item) => "[" + item + "]";

    [Fact]
    public void TheMiners_BuyOresAndMetals()
    {
        var summary = MarketBuysSummary.Of(Market, "miners");
        Assert.NotNull(summary);
        Assert.Equal(new[] { "ores", "metals" }, summary!.Groups);
        Assert.Empty(summary.Items);
        Assert.False(summary.AlmostEverything);
        Assert.Equal("<ui.market.buys_line>", summary.Line(Key, Item)); // the template, the list put in below
        Assert.Equal("Buys: <ui.market.group.ores>, <ui.market.group.metals>",
            summary.Line(k => k == MarketBuysSummary.LineKey ? "Buys: {0}" : Key(k), Item));
    }

    [Fact]
    public void TheGeneralTrader_AndTheMerchant_BuyAlmostAnything_AtTheGeneralShare()
    {
        var traders = MarketBuysSummary.Of(Market, "traders");
        Assert.NotNull(traders);
        Assert.True(traders!.AlmostEverything);
        Assert.Equal(new[] { "valuables" }, traders.Groups);
        Assert.Equal((int)System.Math.Round(Market.Rules.GeneralShare * 100), traders.GeneralPercent);
        Assert.Equal("<ui.market.group.valuables> + " + traders.GeneralPercent,
            traders.Line(k => k == MarketBuysSummary.LineAndAllKey ? "{0} + {pct}" : Key(k), Item));

        var merchant = MarketBuysSummary.Of(Market, MarketStock.MixedTheme);
        Assert.NotNull(merchant);
        Assert.True(merchant!.AlmostEverything);
        Assert.Equal("anything " + merchant.GeneralPercent, merchant.Line(k => k == MarketBuysSummary.AnythingKey ? "anything {pct}" : Key(k), Item));
    }

    [Fact]
    public void ALongList_EndsInAnEllipsis_AndSingleGoodsUseTheirItemNames()
    {
        var tamer = MarketBuysSummary.Of(Market, "tamer");
        Assert.NotNull(tamer);
        Assert.Equal(new[] { "baits" }, tamer!.Groups);
        Assert.Contains("wool", tamer.Items);
        string tamerLine = tamer.Line(k => k == MarketBuysSummary.LineKey ? "{0}" : Key(k), Item);
        Assert.StartsWith("<ui.market.group.baits>, [wool]", tamerLine);

        var gatherers = MarketBuysSummary.Of(Market, "gatherers");
        Assert.NotNull(gatherers);
        Assert.True(gatherers!.Items.Count > MarketBuysSummary.MaxNames);
        string line = gatherers.Line(k => k == MarketBuysSummary.LineKey ? "{0}" : Key(k), Item);
        Assert.EndsWith(", …", line);
        Assert.Equal(MarketBuysSummary.MaxNames, line.Split(", ").Length - 1);
    }

    [Fact]
    public void NoLine_ForACounterThatOnlySells_InCreativeMode_OrOnARefusal()
    {
        Assert.Null(MarketBuysSummary.Of(Market, "blocks"));
        Assert.Null(MarketBuysSummary.Of(Market, "posters"));
        Assert.Null(MarketBuysSummary.Of(Market, "no_such_theme"));
        Assert.Null(MarketBuysSummary.Of(Market, string.Empty));
        Assert.Null(MarketBuysSummary.Of(null, "miners"));
        Assert.Null(MarketBuysSummary.Of(Market, "miners", free: true));

        Assert.NotNull(MarketBuysSummary.Of(Market, new MarketQuote { Theme = "miners" }));
        Assert.Null(MarketBuysSummary.Of(Market, new MarketQuote { Theme = "miners", Free = true }));
        Assert.Null(MarketBuysSummary.Of(Market, new MarketQuote { Theme = "miners", Refusal = "@srv.craft.shop_only" }));
        Assert.Null(MarketBuysSummary.Of(Market, (MarketQuote?)null));
        Assert.NotNull(MarketBuysSummary.Of(Market, new MarketQuote { Theme = "returns" })); // the return machine buys scrap
    }

    /// <summary>Every group a buy list names has its name in English and German, and the line keys exist.</summary>
    [Fact]
    public void EveryBuyGroup_HasANameInBothMandatoryLanguages()
    {
        foreach (string locale in new[] { "en", "de" })
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", locale + ".json")));
            var root = doc.RootElement;
            foreach (string key in new[] { MarketBuysSummary.LineKey, MarketBuysSummary.LineAndAllKey, MarketBuysSummary.AnythingKey })
            {
                Assert.True(root.TryGetProperty(key, out _), $"{locale}: {key}");
            }

            foreach (var counter in Market.Counters.Values)
            {
                foreach (string entry in counter.Buys.Where(e => e.StartsWith('@')))
                {
                    string key = MarketBuysSummary.GroupKeyPrefix + entry.Substring(1);
                    Assert.True(root.TryGetProperty(key, out var value) && value.GetString()!.Length > 0, $"{locale}: {key}");
                }
            }
        }
    }
}
