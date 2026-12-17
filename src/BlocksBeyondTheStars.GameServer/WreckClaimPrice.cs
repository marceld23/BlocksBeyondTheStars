// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #4433: what claiming a repaired wreck costs on top of the repair — the <see cref="ShipWreckRules.ClaimCost"/> of the
/// ship the wreck becomes (a Guardian drone: titanium ore and Guardian plates; every other ship: nothing). One place for
/// the planet wreck's claim and the space wreck's (#4438), so both ask for the same price and word it the same way.
/// </summary>
internal static class WreckClaimPrice
{
    /// <summary>The price of claiming a wreck of <paramref name="design"/>; empty for a ship without one.</summary>
    public static IReadOnlyList<ItemAmount> Of(ShipDefinition? design)
        => design?.Wreck?.ClaimCost is { Count: > 0 } cost ? cost : Array.Empty<ItemAmount>();

    /// <summary>The price as it travels in <c>WreckRepairStatus.Price</c>: comma-separated <c>item:count</c> pairs, empty
    /// for no price.</summary>
    public static string Wire(ShipDefinition? design)
        => string.Join(",", Of(design).Select(c => c.Item + ":" + c.Count.ToString(CultureInfo.InvariantCulture)));

    /// <summary>What of the price <paramref name="pool"/> still lacks (item → missing count), in the price's order; empty
    /// when the pool covers it.</summary>
    public static List<ItemAmount> Missing(ShipDefinition? design, MaterialPool pool)
    {
        var missing = new List<ItemAmount>();
        foreach (var c in Of(design))
        {
            int have = pool.Count(c);
            if (have < c.Count)
            {
                missing.Add(new ItemAmount(c.Item, c.Count - have));
            }
        }

        return missing;
    }
}
