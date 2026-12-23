// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What the server tells about a body's landscape character before anybody lands (#4556): the star map's line and the
/// ship scanner's terrain row. A pure roll, no terrain is generated for it.</summary>
public sealed partial class GameServer
{
    /// <summary>A body's landscape character, <see cref="LandscapeKind.None"/> for one without (a station, an older world, a gas
    /// or cratered body).</summary>
    private LandscapeKind LandscapeOfBody(CelestialBody body)
    {
        if (body.Kind is not (CelestialKind.Planet or CelestialKind.Moon) || _content.GetPlanet(body.PlanetType ?? string.Empty) is not { } planet)
        {
            return LandscapeKind.None;
        }

        return LandscapeCharacter.For(planet, WorldGenerator.RosterSeedFor(_meta.Seed, body.Id), _meta.Description.TerrainGeneration,
            IsAirlessMoon(body, planet), startBody: body.Id == _startBodyId);
    }

    /// <summary>An airless MOON carries craters, whatever its type does on a full planet (item 33).</summary>
    private static bool IsAirlessMoon(CelestialBody? body, PlanetType planet)
        => body?.Kind == CelestialKind.Moon && string.Equals(planet.Atmosphere, "none", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>Test seam: the landscape character of a body by id.</summary>
    internal LandscapeKind LandscapeForTest(string bodyId)
        => _galaxy.FindBody(bodyId) is { } body ? LandscapeOfBody(body) : LandscapeKind.None;

    /// <summary>Test seam: the scanner's overview rows of a body.</summary>
    internal NetOverviewRow[] BodyOverviewForTest(string bodyId)
        => _galaxy.FindBody(bodyId) is { } body && _content.GetPlanet(body.PlanetType ?? string.Empty) is { } planet
            ? BuildBodyOverview(body, planet, tier: 3).Rows : System.Array.Empty<NetOverviewRow>();
}
