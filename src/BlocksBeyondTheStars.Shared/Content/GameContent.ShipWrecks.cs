// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>The cross-checks of the <c>wreck</c> object of a <c>data/ships.json</c> entry (#4433,
/// <see cref="ShipWreckRules"/>): a typo in the world rule would keep the ship out of every wreck pool for good, a typo in
/// the claim price would ask for an item nobody can hold, and a wreck-only ship without a hull layout would never appear
/// anywhere.</summary>
public sealed partial class GameContent
{
    private void ValidateShipWrecks(List<string> problems)
    {
        foreach (var ship in _ships.Values)
        {
            if (ship.Wreck is not { } wreck)
            {
                continue;
            }

            string ctx = $"Ship '{ship.Key}' wreck";
            if (!ShipWreckRules.IsKnownRule(wreck.Rule))
            {
                problems.Add($"{ctx}: unknown rule '{wreck.Rule}' (known: {ShipWreckRules.RuleSpaceEnemies}, {ShipWreckRules.RuleUfos}).");
            }

            if (!string.IsNullOrEmpty(wreck.Origin) && wreck.Origin != ShipWreckRules.OriginGuardian)
            {
                problems.Add($"{ctx}: unknown origin '{wreck.Origin}' (known: {ShipWreckRules.OriginGuardian}).");
            }

            foreach (var cost in wreck.ClaimCost)
            {
                if (cost.Count <= 0 || !_items.ContainsKey(cost.Item))
                {
                    problems.Add($"{ctx}: claim cost '{cost.Item}' × {cost.Count} needs a known item and a count above zero.");
                }
            }

            if (wreck.LootCaches < 0 || wreck.ModuleCaches < 0)
            {
                problems.Add($"{ctx}: lootCaches and moduleCaches cannot be negative.");
            }

            if (wreck.BreachRadius < 1)
            {
                problems.Add($"{ctx}: breachRadius must be 1 or more.");
            }

            // A wreck of this ship is built from its layout only (the box wrecks of old worlds leave a wreck-only ship
            // out, and a ship behind a world rule joins through the layout pool).
            bool needsLayout = wreck.Only || !string.IsNullOrEmpty(wreck.Rule);
            if (needsLayout && !(_shipLayouts.TryGetValue(ship.Layout ?? string.Empty, out var layout) && layout.Cells.Count > 0))
            {
                problems.Add($"{ctx}: a wreck-only ship, or one behind a world rule, needs a hull layout (layout '{ship.Layout}' is missing or empty).");
            }
        }
    }
}
