// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// How bright a world's day is by its distance from the star (#4720): the innermost orbit a little brighter, every orbit further
/// out a little darker, in even steps. Display only — temperature, plants, creatures and every other rule of the game keep
/// reading the planet's type and the clock.
/// <para>The level is a factor on the LINEAR light. It is small on purpose, not physics (that would be a factor of fifty between
/// the first and the sixth orbit): a planet's light also depends on its star's colour, its air and its weather, and too dark days
/// were reported twice (#1457, #1610). The client keeps a floor under all of them together (<c>DistanceLight</c> in
/// Client.Core).</para>
/// </summary>
public static class SunDistance
{
    /// <summary>System-space distances of the first and the sixth orbit of a rolled system (<c>UniverseGenerator</c>: 420 + 520 per
    /// orbit). Closer and farther worlds keep the level of these two. The straight line between them passes 1 at about 1290, so
    /// the Earth of the Sol system (1400) is as bright as every world was before.</summary>
    public const double Near = 420.0, Far = 3020.0;

    /// <summary>The light of the nearest and of the farthest worlds, and of a place without a distance.</summary>
    public const float NearLevel = 1.10f, FarLevel = 0.80f, Neutral = 1f;

    /// <summary>The day level at a distance from the star. A body at the star itself or without a place (0) is neutral.</summary>
    public static float DayLevel(double distance)
    {
        if (!(distance > 1.0) || double.IsInfinity(distance))
        {
            return Neutral;
        }

        double share = Math.Min(1.0, Math.Max(0.0, (distance - Near) / (Far - Near)));
        return (float)(NearLevel + ((FarLevel - NearLevel) * share));
    }

    /// <summary>The day level of a body: a planet's and an asteroid field's from its own place, a moon's from its planet's (its
    /// own place may lie hundreds of units off, even next to the star). Stations, wrecks and unknown places are neutral. The
    /// planet a save starts on (<paramref name="startBodyId"/>) is never dimmer than neutral, like its star is never a red one:
    /// it is the light of a player's first hours.</summary>
    public static float DayLevelOf(CelestialBody? body, Func<string, CelestialBody?> find, string? startBodyId)
    {
        if (body is null || body.Kind is not (CelestialKind.Planet or CelestialKind.Moon or CelestialKind.AsteroidField))
        {
            return Neutral;
        }

        var place = body.Kind == CelestialKind.Moon && !string.IsNullOrEmpty(body.ParentId) ? find(body.ParentId) ?? body : body;
        float level = DayLevel(Math.Sqrt(((double)place.SystemX * place.SystemX) + ((double)place.SystemZ * place.SystemZ)));
        bool start = !string.IsNullOrEmpty(startBodyId) && string.Equals(body.Id, startBodyId, StringComparison.Ordinal);
        return start ? Math.Max(Neutral, level) : level;
    }
}
