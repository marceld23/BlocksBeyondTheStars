// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>The check of the ships with an open cockpit (#4784, <see cref="ShipDefinition.OpenCockpit"/>): their hull has a
/// helm, a seat under the free sky and a place to stand (<see cref="OpenCockpitRules"/>), and they have no wreck rules,
/// because no wreck is ever made of them.</summary>
public sealed partial class GameContent
{
    private void ValidateOpenCockpits(List<string> problems)
    {
        foreach (var ship in _ships.Values.Where(s => s.OpenCockpit))
        {
            string ctx = $"Ship '{ship.Key}'";
            if (ship.Wreck is not null)
            {
                problems.Add($"{ctx}: a ship with an open cockpit is never a wreck, so it has no 'wreck' rules.");
            }

            if (GetShipLayout(ship.Layout) is not { Cells.Count: > 0 } layout)
            {
                problems.Add($"{ctx}: an open cockpit needs a hull layout (layout '{ship.Layout}' is missing or empty).");
                continue;
            }

            problems.AddRange(OpenCockpitRules.Problems(layout).Select(p => $"{ctx} (layout '{layout.Key}'): {p}."));
        }
    }
}
