// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>The credit market of <c>data/market.json</c> (epic #4243, docs/developer/ECONOMY.md): what goods are worth and
/// what every kind of vendor sells and buys.</summary>
public sealed partial class GameContent
{
    private MarketDefinition _market = new();
    private MarketValues? _marketValues;

    /// <summary>The market's data — an empty market (nothing has a value, no counter) when <c>data/market.json</c> is
    /// absent.</summary>
    public MarketDefinition Market => _market;

    /// <summary>What every good is worth in credits, worked out once from <see cref="Market"/>, the recipes and the tech
    /// tree (<see cref="Definitions.MarketValues"/>).</summary>
    public MarketValues MarketValues
        => _marketValues ??= MarketValues.Build(_market, _recipes.Values, _blueprints, GroupMembersOf);

    /// <summary>Installs the market (called by the content loader). Null lists and rows of a hand-edited file become empty
    /// ones; everything else is checked by <see cref="Validate"/>.</summary>
    public void SetMarket(MarketDefinition? market)
    {
        var m = market ?? new MarketDefinition();
        m.Rules ??= new MarketRules();
        m.TierFactors ??= new List<double>();
        m.Values ??= new Dictionary<string, double>();
        m.Free ??= new List<string>();
        m.NeverBought ??= new List<string>();
        m.Groups ??= new Dictionary<string, List<string>>();
        m.Counters ??= new Dictionary<string, MarketCounter>();
        m.Purses ??= new Dictionary<string, int>();
        foreach (string key in m.Groups.Keys.ToList())
        {
            m.Groups[key] ??= new List<string>();
        }

        foreach (string key in m.Counters.Keys.ToList())
        {
            var counter = m.Counters[key] ??= new MarketCounter();
            counter.Sells ??= new List<MarketOffer>();
            counter.Buys ??= new List<string>();
            counter.BlueprintKeys ??= new List<string>();
            counter.Sells.RemoveAll(o => o is null);
            foreach (var offer in counter.Sells)
            {
                offer.Item ??= string.Empty;
            }
        }

        _market = m;
        _marketValues = null;
    }

    /// <summary>The market's data: only real items, every traded good has a value, no shelf price below a lot's value, no
    /// counter that could be bought from and sold back to at a gain (with the full flower discount), sane rules.</summary>
    private void ValidateMarket(List<string> problems)
    {
        var rules = _market.Rules;
        if (rules.StartingCredits < 0 || rules.MissionStakeMax < 0 || rules.BlueprintPriceMin < 0)
        {
            problems.Add("Market rules: the starting balance, the mission stake cap and the blueprint floor must not be negative.");
        }

        if (rules.SpecialistShare <= 0 || rules.SpecialistShare > 1 || rules.GeneralShare <= 0 || rules.GeneralShare > rules.SpecialistShare
            || rules.SoughtShare < rules.SpecialistShare || rules.SoughtShare > 1)
        {
            problems.Add("Market rules: the shares must satisfy 0 < general <= specialist <= sought <= 1.");
        }

        if (rules.DayRateSwing < 0 || rules.DayRateSwing >= 0.5 || rules.RecoveryPerDay <= 0 || rules.RecoveryPerDay > 1
            || rules.StockFactorFull <= 0 || rules.StockFactorFull > 1 || rules.StockFactorLow < 1
            || rules.PurseShareOfSpending < 0 || rules.PurseShareOfSpending > 1 || rules.StockMin < 1 || rules.StockMax < rules.StockMin)
        {
            problems.Add("Market rules: a tunable is out of its range (swing 0..0.5, recovery 0..1, full factor 0..1, low factor >= 1, purse share 0..1, stock bounds).");
        }

        double before = 1.0;
        foreach (double factor in _market.TierFactors)
        {
            if (factor < before)
            {
                problems.Add($"Market tier factors must start at 1 or above and never fall ({factor} after {before}).");
            }

            before = factor;
        }

        foreach (var purse in _market.Purses)
        {
            if (purse.Value < 0)
            {
                problems.Add($"Market purse '{purse.Key}' is negative.");
            }
        }

        foreach (string problem in MarketCounters.Problems(_market, MarketValues, key => _items.ContainsKey(key), SuitEquipment.MaxTraderDiscount))
        {
            problems.Add("Market: " + problem + ".");
        }

        // #4446: a counter's own blueprints are real ones it can price (an unlock cost with a value) and nobody hides — but for
        // the counter that shows them all to the players its keeper told of them (#4927).
        foreach (var kv in _market.Counters)
        {
            foreach (string key in kv.Value.BlueprintKeys)
            {
                if (!_blueprints.TryGetValue(key, out var bp) || bp.UnlockCost.Count == 0 || MarketValues.Of(bp.UnlockCost) <= 0
                    || (!kv.Value.BlueprintsAll && !string.IsNullOrWhiteSpace(bp.HiddenUntil)))
                {
                    problems.Add($"Market: counter '{kv.Key}' sells the blueprint '{key}', which is unknown, hidden or has no priced unlock cost.");
                }
            }
        }
    }
}
