// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Where snow settles and thaws. Both questions are asked at the place, by its own sun (#4849): at each player for laying, at
/// each drift for thawing. So snow lies where the sky shows it falling, and it does not thaw in the freezing night because the
/// other side of the world has noon. On a planet with opposite hemispheres the season follows the latitude too (#3994: the north
/// can lie in winter while the south has summer). The altitude stays the reference one.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The side of the squares the thaw is decided for, in blocks: the sun differs by well under a degree within one, and a
    /// pass over a full drift table reads the air a few times instead of once per drift.</summary>
    private const int ThawStep = 16;

    /// <summary>The air has to be warmer than this for a drift to thaw.</summary>
    private const float ThawAbove = 2f;

    /// <summary>The air temperature at the reference altitude of the active world at a world X and Z: the local sun, and the season
    /// of that latitude.</summary>
    private float ReferenceTemperatureAt(double x, double z)
        => ReferenceTemperature(LocalDayFraction(new Vector3f((float)x, 0f, (float)z)), z);

    private float ReferenceTemperature(double localDay, double z)
    {
        PlanetType? planet = _content.GetPlanet(_worlds.Active.PlanetType);
        if (planet?.Void == true)
        {
            return CabinComfortC;
        }

        double warmth = SeasonOf(_world.LocationId, planet, _dayLength, z, _world.Circumference).Warmth;
        return TemperatureAt(planet, _sim, _weatherState, localDay, _breathable, default, warmth);
    }

    /// <summary>Whether snow settles at a world X and Z right now: snow is the falling form and the air is at freezing.</summary>
    private bool SnowFallsAt(double x, double z)
    {
        float t = ReferenceTemperatureAt(x, z);
        return PrecipitationFor(_weatherState, t) is "snow" && t <= 1f;
    }

    /// <summary>Whether snow settles where any player is out on the surface.</summary>
    private bool SnowFallsNearAnyPlayer()
    {
        foreach (var session in JoinedInActiveWorld())
        {
            var p = session.State;
            if (!p.InEva && !p.AboardShip && SnowFallsAt(p.Position.X, p.Position.Z))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Which drifts thaw in this pass, or null while it freezes on the whole world even at noon.</summary>
    private Func<Vector3i, bool>? ThawingDrifts()
    {
        bool byLatitude = ActiveWorldHasHemispheres;
        if (!byLatitude && ReferenceTemperature(0.5, 0.0) <= ThawAbove)
        {
            return null;
        }

        var known = new Dictionary<(int X, int Z), bool>();
        return cell =>
        {
            var square = (X: (int)Math.Floor(cell.X / (double)ThawStep), Z: byLatitude ? (int)Math.Floor(cell.Z / (double)ThawStep) : 0);
            if (!known.TryGetValue(square, out bool thaws))
            {
                thaws = ReferenceTemperatureAt((square.X + 0.5) * ThawStep, (square.Z + 0.5) * ThawStep) > ThawAbove;
                known[square] = thaws;
            }

            return thaws;
        };
    }

    /// <summary>Test seam (#4849, #3994): whether snow would settle at a world X and Z now.</summary>
    public bool SnowFallsAtForTest(double x, double z) => SnowFallsAt(x, z);

    /// <summary>Test seam (#4849, #3994): the reference air temperature at a world X and Z.</summary>
    public float ReferenceTemperatureForTest(double x, double z) => ReferenceTemperatureAt(x, z);
}
