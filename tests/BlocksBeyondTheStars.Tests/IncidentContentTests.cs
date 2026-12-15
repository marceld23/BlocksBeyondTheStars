// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4152 — <c>data/incidents.json</c>: the fourteen mini events of the epic's table with their place, weight, lifetime and
/// knowledge; every item they name exists (the content validation); and the validation turns away what a hand-edited file
/// could get wrong.
/// </summary>
public sealed class IncidentContentTests
{
    /// <summary>The epic's table: key, where, weight, lifetime (s), knowledge.</summary>
    public static TheoryData<string, string, int, int, int> Table() => new()
    {
        { "ship_fault", "flight", 3, 600, 2 },
        { "lost_cargo", "flight", 2, 600, 2 },
        { "trader_breakdown", "flight", 2, 480, 2 },
        { "stowaway", "flight", 2, 1800, 3 },
        { "tumbli_crash", "planet", 3, 1500, 3 },
        { "sps_probe", "planet", 2, 1200, 4 },
        { "bottle_post", "planet", 2, 1200, 2 },
        { "unknown_signal", "planet", 2, 900, 2 },
        { "lost_young", "planet", 2, 1200, 3 },
        { "ml11_visit", "planet", 1, 1500, 3 }, // #4406: the two alien visitors are rare (weight 1)
        { "zorby_hide", "planet", 1, 1200, 3 },
        { "kite_tree", "village", 2, 900, 1 },
        { "starfall", "village", 1, 150, 1 },
        { "vega_hiccup", "any", 2, 180, 1 },
        { "base_glitch", "base", 2, 600, 2 },
        { "lost_luggage", "station", 2, 600, 1 },
    };

    [Theory]
    [MemberData(nameof(Table))]
    public void EveryRowOfTheTable_IsInTheData(string key, string where, int weight, int lifetime, int knowledge)
    {
        var def = IncidentTestWorld.Content.FindIncident(key);

        Assert.NotNull(def);
        Assert.Equal((where, weight, lifetime, knowledge), (def!.Where, def.Weight, def.LifetimeSeconds, def.Knowledge));
    }

    [Fact]
    public void TheData_HoldsExactlyTheTable_AndNamesOnlyRealItems()
    {
        var content = IncidentTestWorld.Content; // loading validated it: an unknown item would have failed the load
        Assert.Equal(Table().Select(r => (string)r[0]).OrderBy(k => k), content.Incidents.Select(d => d.Key).OrderBy(k => k));

        var items = content.Incidents.SelectMany(d => d.Reward.Concat(d.Goods).Concat(d.Gifts.SelectMany(g => g)).Concat(d.Needs.SelectMany(n => n.Items)));
        Assert.All(items, a => Assert.NotNull(content.GetItem(a.Item)));
        Assert.True(content.FindIncident("tumbli_crash")!.Needs.Count >= 5);
        Assert.Equal(4, content.FindIncident("tumbli_crash")!.Gifts.Count);
    }

    [Fact]
    public void TheValidation_TurnsAwayABrokenFile()
    {
        var content = TestContent.Fresh();
        content.SetIncidents(new List<IncidentDefinition>
        {
            new() { Key = "twice" },
            new() { Key = "twice" },
            new() { Key = "nowhere", Where = "moon_base" },
            new() { Key = "weightless", Weight = 0 },
            new() { Key = "greedy", Knowledge = 9 },
            new() { Key = "fake_item", Reward = { new ItemAmount("no_such_item", 1) } },
            new() { Key = "wish_for_magic", Needs = { new IncidentNeedSet { Items = { new ItemAmount("stone", 1) }, Requires = "magic" } } },
        });

        var ex = Assert.Throws<ContentValidationException>(() => content.Validate());
        string all = string.Join("\n", ex.Problems);
        foreach (string expected in new[] { "'twice' is defined twice", "'nowhere' has an unknown place", "'weightless' needs a weight",
                     "'greedy' pays 9 knowledge", "no_such_item", "requires something unknown: 'magic'" })
        {
            Assert.Contains(expected, all);
        }
    }
}
