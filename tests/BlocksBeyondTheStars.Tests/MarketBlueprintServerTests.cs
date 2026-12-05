// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Blueprints for credits (#4234): the sage has one on offer every few days (a stable function of the place and the day),
/// picked from the researchable blueprints that are never hidden; buying it needs the knowledge and the prerequisites but
/// no materials, costs the shared blueprint price, and does not take it off the shelf for the next customer.
/// </summary>
public sealed class MarketBlueprintServerTests : IDisposable
{
    private readonly MarketTestWorld _w = new();

    /// <summary>The blueprint the counter shows on each of the days 0..<paramref name="days"/>-1 (null: none).</summary>
    private List<MarketBlueprintLine?> OfferByDay(PlayerSession p, int vendor, int days)
    {
        var offers = new List<MarketBlueprintLine?>();
        for (int day = 0; day < days; day++)
        {
            _w.Server.SetSystemTimeDaysForTest(day + 0.5);
            offers.Add(_w.Quote(p, vendor).Blueprints.SingleOrDefault());
        }

        return offers;
    }

    private void Ready(PlayerSession p, BlueprintDefinition bp)
    {
        p.State.KnowledgePoints = Math.Max(p.State.KnowledgePoints, bp.KnowledgeCost);
        foreach (string pre in bp.Prerequisites)
        {
            p.State.UnlockedBlueprints.Add(pre);
        }
    }

    [Fact]
    public void TheCandidates_AreTheResearchableBlueprintsWithAValuedCost_NeverHidden_InKeyOrder()
    {
        var keys = _w.Server.MarketBlueprintCandidatesForTest();
        Assert.NotEmpty(keys);
        Assert.Equal(keys.OrderBy(k => k, StringComparer.Ordinal), keys);
        foreach (var bp in _w.Content.Blueprints.Values)
        {
            bool expected = bp.UnlockCost.Count > 0 && _w.Content.MarketValues.Of(bp.UnlockCost) > 0 && string.IsNullOrWhiteSpace(bp.HiddenUntil);
            Assert.True(expected == keys.Contains(bp.Key), bp.Key);
        }
    }

    [Fact]
    public void TheSage_OffersOneBlueprint_OnEveryThirdDay_StablyPerDay()
    {
        var p = _w.Player("Ann");
        int sage = _w.Vendor("sage");
        int every = _w.Content.Market.Rules.BlueprintOfferEveryDays;

        var offers = OfferByDay(p, sage, every * 10);

        Assert.Equal(10, offers.Count(o => o is not null));
        for (int day = every; day < offers.Count; day++)
        {
            Assert.Equal(offers[day - every] is null, offers[day] is null); // the same days of the cycle
        }

        Assert.Equal(offers.Select(o => o?.Blueprint), OfferByDay(p, sage, every * 10).Select(o => o?.Blueprint)); // stable
        Assert.True(offers.Where(o => o is not null).Select(o => o!.Blueprint).Distinct().Count() > 1, "the pick changes with the day");

        int miners = _w.Vendor("miners", dx: -1f);
        Assert.All(OfferByDay(p, miners, every * 3), o => Assert.Null(o)); // a counter without blueprints never has one
    }

    [Fact]
    public void Buying_UnlocksTheBlueprint_ForCredits_WithoutMaterials_AndTheOfferStaysForTheNext()
    {
        var ann = _w.Player("Ann");
        var ben = _w.Player("Ben");
        int sage = _w.Vendor("sage");
        var line = OfferByDay(ann, sage, 3 * _w.Content.Market.Rules.BlueprintOfferEveryDays).Last(o => o is not null)!;
        var bp = _w.Content.GetBlueprint(line.Blueprint)!;
        _w.Server.SetSystemTimeDaysForTest(OfferDay(ann, sage, line.Blueprint) + 0.5);
        Ready(ann, bp);
        _w.Server.SetCreditsForTest(ann.State.PlayerId, line.Price);
        var quoted = _w.Quote(ann, sage).Blueprints.Single();
        Assert.Equal(string.Empty, quoted.Refusal);
        int expected = Math.Max(1, (int)Math.Round((double)MarketCounters.BlueprintPrice(_w.Content.Market, _w.Content.MarketValues, bp), MidpointRounding.AwayFromZero));
        Assert.Equal(expected, quoted.Price);

        var result = _w.Trade(ann, new MarketTradeIntent { VendorId = sage, Blueprint = bp.Key });

        Assert.True(result.Success, result.Reason);
        Assert.Equal(-quoted.Price, result.Credits);
        Assert.Contains(bp.Key, ann.State.UnlockedBlueprints);
        Assert.Equal(0, _w.Credits(ann));
        Assert.Equal("@srv.unlock.already", _w.Quote(ann, sage).Blueprints.Single().Refusal);
        Assert.Equal(bp.Key, _w.Quote(ben, sage).Blueprints.Single().Blueprint); // not taken off the shelf
    }

    [Fact]
    public void TheRefusals_NameTheReason_InOrder_AndChangeNothing()
    {
        var p = _w.Player("Ann", credits: 0);
        int sage = _w.Vendor("sage");
        var all = OfferByDay(p, sage, 60).Where(o => o is not null).Select(o => _w.Content.GetBlueprint(o!.Blueprint)!).ToList();
        var bp = all.FirstOrDefault(b => b.Prerequisites.Count > 0 && b.KnowledgeCost > 0) ?? all.First(b => b.KnowledgeCost > 0);
        _w.Server.SetSystemTimeDaysForTest(OfferDay(p, sage, bp.Key) + 0.5);
        p.State.KnowledgePoints = bp.KnowledgeCost - 1;

        Assert.Equal("@srv.unlock.knowledge", Buy(p, sage, bp.Key).Reason);
        p.State.KnowledgePoints = bp.KnowledgeCost;
        if (bp.Prerequisites.Count > 0)
        {
            Assert.Equal("@srv.unlock.prerequisite", Buy(p, sage, bp.Key).Reason);
            Ready(p, bp);
        }

        Assert.Equal("@srv.market.no_credits", Buy(p, sage, bp.Key).Reason);
        Assert.Equal("@srv.market.no_credits", _w.Quote(p, sage).Blueprints.Single().Refusal);
        Assert.DoesNotContain(bp.Key, p.State.UnlockedBlueprints);

        string other = _w.Server.MarketBlueprintCandidatesForTest().First(k => k != bp.Key);
        Assert.Equal("@srv.market.not_offered", Buy(p, sage, other).Reason);

        p.State.UnlockedBlueprints.Add(bp.Key);
        Assert.Equal("@srv.unlock.already", Buy(p, sage, bp.Key).Reason);
    }

    [Fact]
    public void TheNormalResearch_IsUnchanged_ItStillTakesTheMaterials()
    {
        var p = _w.Player("Ann");
        p.State.AboardShip = true;
        var bp = _w.Content.Blueprints.Values.OrderBy(b => b.Key, StringComparer.Ordinal)
            .First(b => b.Prerequisites.Count == 0 && b.UnlockCost.Count > 0 && string.IsNullOrWhiteSpace(b.HiddenUntil));
        p.State.KnowledgePoints = bp.KnowledgeCost;
        _w.Transport.Sent.Clear();

        _w.Server.HandlePayloadForTest(p.ConnectionId, NetCodec.Encode(new UnlockBlueprintIntent { BlueprintKey = bp.Key }));

        Assert.DoesNotContain(bp.Key, p.State.UnlockedBlueprints); // an empty backpack: no materials, no blueprint
        Assert.NotEmpty(_w.Transport.To<ActionRejected>(p));
    }

    private MarketTradeResult Buy(PlayerSession p, int vendor, string blueprint)
        => _w.Trade(p, new MarketTradeIntent { VendorId = vendor, Blueprint = blueprint });

    /// <summary>A day (0..59) on which the counter offers <paramref name="blueprint"/>.</summary>
    private int OfferDay(PlayerSession p, int vendor, string blueprint)
    {
        var offers = OfferByDay(p, vendor, 60);
        return offers.FindIndex(o => o?.Blueprint == blueprint);
    }

    public void Dispose() => _w.Dispose();
}
