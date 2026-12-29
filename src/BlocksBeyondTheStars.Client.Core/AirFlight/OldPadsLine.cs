// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>Why there are landing pads where nobody lives (#4801): the line under the pad map.</summary>
public static class OldPadsLine
{
    /// <summary>The text key for a body, or null where nothing is told: no public pads, a city world whose pads belong to its
    /// port, or a world without ground.</summary>
    public static string? KeyFor(string? bodyKind, PlanetType? planet, bool cityWorld, int communalPads)
    {
        if (communalPads <= 0 || cityWorld || planet is { Void: true })
        {
            return null;
        }

        if (planet is { IsGasWorld: true })
        {
            return "ui.pads.old_gas";
        }

        return FixedSystemRules.KindOf(bodyKind) switch
        {
            CelestialKind.Moon => "ui.pads.old_moon",
            CelestialKind.AsteroidField => "ui.pads.old_asteroid",
            _ => "ui.pads.old_planet",
        };
    }
}
