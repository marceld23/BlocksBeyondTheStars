// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// What every good is worth in credits (docs/developer/ECONOMY.md) — worked out once from the data, the same on the
/// server and the client:
/// <list type="bullet">
/// <item><b>Found, grown and looted goods</b> carry the hand-set value of <see cref="MarketDefinition.Values"/>.</item>
/// <item><b>Crafted goods follow the tech tree.</b> A crafted good is worth its ingredients times the factor of its
/// recipe's tier — the depth of the recipe's blueprint in the tech tree (<see cref="MarketDefinition.TierFactors"/>: no
/// blueprint, a first blueprint, one that needs another, …). The CHEAPEST recipe counts. So complexity makes a good
/// dearer in steps that compound along the chain, building it yourself pays off more the higher the tier, and no recipe
/// ever multiplies value beyond its own tier factor.</item>
/// <item><b>Not everything has a value.</b> A good that is neither listed nor craftable from valued goods is not traded
/// at all — story items and keepsakes cannot be sold by accident. The matter forge's conversions never give a good its
/// value, and a good made of free ingredients only (water) gets none from them.</item>
/// </list>
/// </summary>
public sealed class MarketValues
{
    private readonly Dictionary<string, double> _values;
    private readonly Dictionary<string, int> _tiers;

    private MarketValues(Dictionary<string, double> values, Dictionary<string, int> tiers)
    {
        _values = values;
        _tiers = tiers;
    }

    /// <summary>An empty table: nothing has a value (content without a market file).</summary>
    public static MarketValues Empty { get; } = new(new Dictionary<string, double>(StringComparer.Ordinal), new Dictionary<string, int>(StringComparer.Ordinal));

    /// <summary>Every valued good and its value, for tests and tools.</summary>
    public IReadOnlyDictionary<string, double> All => _values;

    /// <summary>The value of one unit of <paramref name="item"/> in credits, or 0 when it has none (not traded).</summary>
    public double Of(string item) => _values.TryGetValue(item, out double v) ? v : 0;

    /// <summary>Whether <paramref name="item"/> is traded at all.</summary>
    public bool Has(string item) => _values.ContainsKey(item);

    /// <summary>The tier of the recipe a crafted good's value comes from (0 = no blueprint), or -1 for a hand-set value
    /// or a good without one.</summary>
    public int TierOf(string item) => _tiers.TryGetValue(item, out int t) ? t : -1;

    /// <summary>The value of a list of goods (a blueprint's unlock materials, a module's build cost): the sum of its
    /// valued parts; a part without a value counts 0.</summary>
    public double Of(IEnumerable<ItemAmount> list) => list.Sum(a => Of(a.Item) * a.Count);

    /// <summary>The depth of a blueprint in the tech tree: 1 for a blueprint without prerequisites, one more than its
    /// deepest prerequisite otherwise; 0 for no blueprint (or an unknown one).</summary>
    public static int BlueprintDepth(string? blueprint, IReadOnlyDictionary<string, BlueprintDefinition> blueprints)
        => Depth(blueprint, blueprints, new Dictionary<string, int>(StringComparer.Ordinal));

    /// <summary>The tier factor of a recipe at blueprint depth <paramref name="depth"/>.</summary>
    public static double TierFactor(MarketDefinition market, int depth)
    {
        var factors = market.TierFactors;
        if (factors.Count == 0)
        {
            return 1.0;
        }

        return factors[Math.Min(Math.Max(depth, 0), factors.Count - 1)];
    }

    /// <summary>Works the table out. <paramref name="groupMembers"/> names the items a group ingredient ("any log") may
    /// be paid with; the cheapest valued member counts.</summary>
    public static MarketValues Build(
        MarketDefinition market,
        IEnumerable<RecipeDefinition> recipes,
        IReadOnlyDictionary<string, BlueprintDefinition> blueprints,
        Func<ItemAmount, IEnumerable<string>> groupMembers)
    {
        var free = new HashSet<string>(market.Free, StringComparer.Ordinal);
        var raw = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var kv in market.Values)
        {
            if (kv.Value > 0 && !free.Contains(kv.Key))
            {
                raw[kv.Key] = kv.Value;
            }
        }

        var set = new HashSet<string>(raw.Keys, StringComparer.Ordinal);
        var tiers = new Dictionary<string, int>(StringComparer.Ordinal);
        var depths = new Dictionary<string, int>(StringComparer.Ordinal);

        // A stable order, so the result never depends on how the data happened to be enumerated.
        var crafting = recipes
            .Where(r => r.Station != CraftingStation.Market && r.Station != CraftingStation.Transmuter && r.Inputs.Count > 0 && r.Outputs.Count > 0)
            .OrderBy(r => r.Key, StringComparer.Ordinal)
            .ToList();

        // To a fixed point: a recipe whose ingredients are all valued (or free) values its outputs, the cheapest recipe wins.
        bool changed = true;
        for (int round = 0; changed && round < 64; round++)
        {
            changed = false;
            foreach (var recipe in crafting)
            {
                double sum = InputsValue(recipe, raw, free, groupMembers);
                if (sum <= 0)
                {
                    continue; // an unvalued ingredient, or made of free things only: no value from nothing
                }

                int depth = Depth(recipe.RequiredBlueprint, blueprints, depths);
                double each = sum * TierFactor(market, depth) / recipe.Outputs.Sum(o => o.Count);
                foreach (var output in recipe.Outputs)
                {
                    bool handSet = set.Contains(output.Item) || free.Contains(output.Item); // hand-set values stand
                    if (!handSet && (!raw.TryGetValue(output.Item, out double had) || each < had - 1e-9))
                    {
                        raw[output.Item] = each;
                        tiers[output.Item] = depth;
                        changed = true;
                    }
                }
            }
        }

        // Hand-set values stand as written; worked-out ones are rounded to a price people can read.
        return new MarketValues(raw.ToDictionary(kv => kv.Key, kv => set.Contains(kv.Key) ? kv.Value : Nice(kv.Value), StringComparer.Ordinal), tiers);
    }

    /// <summary>What a recipe's ingredients are worth together, or -1 while one of them has no value yet.</summary>
    private static double InputsValue(
        RecipeDefinition recipe,
        Dictionary<string, double> raw,
        HashSet<string> free,
        Func<ItemAmount, IEnumerable<string>> groupMembers)
    {
        double sum = 0;
        foreach (var input in recipe.Inputs)
        {
            double v = IngredientValue(input, raw, free, groupMembers);
            if (v < 0)
            {
                return -1;
            }

            sum += v * input.Count;
        }

        return sum;
    }

    /// <summary>A worked-out value as a price people can read: tenths below 3, whole credits below 20, steps of 5 below
    /// 100, of 10 below 1000 and of 50 above.</summary>
    public static double Nice(double value)
    {
        if (value >= 1000)
        {
            return Math.Round(value / 50, MidpointRounding.AwayFromZero) * 50;
        }

        if (value >= 100)
        {
            return Math.Round(value / 10, MidpointRounding.AwayFromZero) * 10;
        }

        if (value >= 20)
        {
            return Math.Round(value / 5, MidpointRounding.AwayFromZero) * 5;
        }

        if (value >= 3)
        {
            return Math.Round(value, MidpointRounding.AwayFromZero);
        }

        return Math.Max(0.1, Math.Round(value * 10, MidpointRounding.AwayFromZero) / 10);
    }

    /// <summary>The value one unit of an ingredient adds: 0 for a free one, the cheapest valued member for a group, -1 when
    /// it has no value yet.</summary>
    private static double IngredientValue(ItemAmount input, Dictionary<string, double> raw, HashSet<string> free, Func<ItemAmount, IEnumerable<string>> groupMembers)
    {
        if (free.Contains(input.Item))
        {
            return 0;
        }

        double best = raw.TryGetValue(input.Item, out double own) ? own : -1;
        if (!string.IsNullOrEmpty(input.Group))
        {
            foreach (string member in groupMembers(input))
            {
                if (free.Contains(member))
                {
                    return 0;
                }

                if (raw.TryGetValue(member, out double v) && (best < 0 || v < best))
                {
                    best = v;
                }
            }
        }

        return best;
    }

    private static int Depth(string? blueprint, IReadOnlyDictionary<string, BlueprintDefinition> blueprints, Dictionary<string, int> memo)
    {
        if (string.IsNullOrEmpty(blueprint) || !blueprints.TryGetValue(blueprint!, out var def))
        {
            return 0;
        }

        if (memo.TryGetValue(blueprint!, out int known))
        {
            return known;
        }

        memo[blueprint!] = 1; // a cycle in the data must not recurse forever
        int deepest = 0;
        foreach (string pre in def.Prerequisites)
        {
            deepest = Math.Max(deepest, Depth(pre, blueprints, memo));
        }

        return memo[blueprint!] = deepest + 1;
    }
}
