// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>The checks of a planet type's landscape list (#4555; partial of <see cref="GameContent"/>).</summary>
public sealed partial class GameContent
{
    private static void ValidateLandscapes(PlanetType planet, List<string> problems)
    {
        foreach (var key in planet.Landscapes)
        {
            if (!LandscapeKinds.TryParse(key, out _))
            {
                problems.Add($"Planet '{planet.Key}' names unknown landscape '{key}'.");
            }
        }

        if (planet.LandscapeReliefMin <= 0.0 || planet.LandscapeReliefMin > planet.LandscapeReliefMax)
        {
            problems.Add($"Planet '{planet.Key}' has a malformed landscape relief range ({planet.LandscapeReliefMin} … {planet.LandscapeReliefMax}).");
        }
    }
}
