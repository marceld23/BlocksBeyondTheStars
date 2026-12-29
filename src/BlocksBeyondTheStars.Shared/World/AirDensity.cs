// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>How thick the air of a world is (#4804): one pure function for the server's fog, the film's landscape and the client,
/// which so knows it for every body of the star map without asking.</summary>
public static class AirDensity
{
    /// <summary>0..1: 0 without air, else the type's own value, else a seeded 0.2 to 0.8, so that worlds range from crisp to hazy.</summary>
    /// <param name="airless">The body has no air (its type is unknown, airless or lies under a black sky).</param>
    /// <param name="bodyId">The id of the body, as the server names its location.</param>
    public static double Of(PlanetType? planet, bool airless, string bodyId, long worldSeed)
        => airless ? 0.0
            : planet?.AtmosphereDensity is { } density ? Math.Clamp(density, 0.0, 1.0)
            : 0.2 + ((((uint)AtmosphereTints.StableHash(bodyId) ^ (uint)worldSeed) & 0xFFFFu) / 65535.0) * 0.6;
}
