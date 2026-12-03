// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Missions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>#4152: the random mini events of <c>data/incidents.json</c>.</summary>
public sealed partial class GameContent
{
    private IReadOnlyList<IncidentDefinition> _incidents = new List<IncidentDefinition>();

    /// <summary>The incident definitions in authored order — empty when <c>data/incidents.json</c> is absent.</summary>
    public IReadOnlyList<IncidentDefinition> Incidents => _incidents;

    /// <summary>The incident of this key, or null.</summary>
    public IncidentDefinition? FindIncident(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        foreach (var def in _incidents)
        {
            if (string.Equals(def.Key, key, StringComparison.Ordinal))
            {
                return def;
            }
        }

        return null;
    }

    /// <summary>Installs the incident definitions (called by the content loader). Null rows are dropped and null lists of a
    /// hand-edited file become empty ones; everything else is checked by <see cref="Validate"/>.</summary>
    public void SetIncidents(IEnumerable<IncidentDefinition>? incidents)
    {
        var list = new List<IncidentDefinition>();
        foreach (var d in incidents ?? Enumerable.Empty<IncidentDefinition>())
        {
            if (d is null)
            {
                continue;
            }

            d.Key ??= string.Empty;
            d.Where ??= IncidentDefinition.WhereAny;
            d.Reward ??= new List<ItemAmount>();
            d.Needs ??= new List<IncidentNeedSet>();
            d.Gifts ??= new List<List<ItemAmount>>();
            d.Goods ??= new List<ItemAmount>();
            foreach (var need in d.Needs.Where(n => n is not null))
            {
                need.Items ??= new List<ItemAmount>();
                need.Requires ??= string.Empty;
            }

            d.Needs.RemoveAll(n => n is null);
            d.Gifts.RemoveAll(g => g is null);
            list.Add(d);
        }

        _incidents = list;
    }

    /// <summary>#4152: the incident definitions — a unique key, a known place, a weight and a lifetime above zero, a small
    /// knowledge reward and only real items (an item group must exist and its representative belong to it).</summary>
    private void ValidateIncidents(List<string> problems, Action<string, string?> requireItem)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in _incidents)
        {
            if (string.IsNullOrWhiteSpace(d.Key))
            {
                problems.Add("Incident without a key.");
                continue;
            }

            string ctx = $"Incident '{d.Key}'";
            if (!keys.Add(d.Key))
            {
                problems.Add($"{ctx} is defined twice.");
            }

            if (Array.IndexOf(IncidentDefinition.KnownWheres, d.Where) < 0)
            {
                problems.Add($"{ctx} has an unknown place '{d.Where}' ({string.Join("|", IncidentDefinition.KnownWheres)}).");
            }

            if (d.Weight <= 0)
            {
                problems.Add($"{ctx} needs a weight above 0 ({d.Weight}).");
            }

            if (d.LifetimeSeconds <= 0)
            {
                problems.Add($"{ctx} needs a lifetime above 0 seconds ({d.LifetimeSeconds}).");
            }

            if (d.Knowledge < 0 || d.Knowledge > IncidentDefinition.MaxKnowledge)
            {
                problems.Add($"{ctx} pays {d.Knowledge} knowledge — 0..{IncidentDefinition.MaxKnowledge} only.");
            }

            ValidateIncidentAmounts(problems, requireItem, ctx + " reward", d.Reward);
            ValidateIncidentAmounts(problems, requireItem, ctx + " goods", d.Goods);
            for (int i = 0; i < d.Gifts.Count; i++)
            {
                ValidateIncidentAmounts(problems, requireItem, $"{ctx} gift set {i}", d.Gifts[i]);
            }

            ValidateIncidentNeeds(problems, requireItem, ctx, d.Needs);
        }
    }

    private void ValidateIncidentNeeds(List<string> problems, Action<string, string?> requireItem, string ctx, List<IncidentNeedSet> needs)
    {
        for (int i = 0; i < needs.Count; i++)
        {
            string setCtx = $"{ctx} need set {i}";
            if (needs[i].Items.Count == 0)
            {
                problems.Add($"{setCtx} names no items.");
            }

            if (Array.IndexOf(WishTemplate.KnownRequirements, needs[i].Requires) < 0)
            {
                problems.Add($"{setCtx} requires something unknown: '{needs[i].Requires}'.");
            }

            ValidateIncidentAmounts(problems, requireItem, setCtx, needs[i].Items);
        }
    }

    private void ValidateIncidentAmounts(List<string> problems, Action<string, string?> requireItem, string ctx, List<ItemAmount> amounts)
    {
        foreach (var a in amounts)
        {
            if (a is null || string.IsNullOrEmpty(a.Item))
            {
                problems.Add($"{ctx}: an entry without an item.");
                continue;
            }

            requireItem(ctx, a.Item);
            ValidateItemGroup(problems, ctx, a);
            if (a.Count < 1)
            {
                problems.Add($"{ctx}: '{a.Item}' has a count below 1 ({a.Count}).");
            }
        }
    }
}
