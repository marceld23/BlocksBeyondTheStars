// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Calculating a body ahead of time (#4789): the facade of <see cref="BodyPrewarmSystem"/> (ADR 0019).</summary>
public sealed partial class GameServer : IBodyPrewarmHost
{
    /// <summary>The highest terrain assumed for a world without ground.</summary>
    private const int UnknownHighestTerrain = 96;

    private void TickBodyPrewarm(double dt) => _bodyPrewarmSystem.Tick(dt);

    /// <summary>Test seam.</summary>
    internal BodyPrewarmSystem BodyPrewarmForTest => _bodyPrewarmSystem;

    /// <summary>The highest generated ground of a world, from the sample of the whole body its calibration takes; the sky's height
    /// follows from it.</summary>
    private int HighestTerrainOf(LoadedWorld world)
        => world.World.Planet.Void ? UnknownHighestTerrain : world.World.Generator.HighestSampledSurface(world.World.Planet);

    BodyPreparation? IBodyPrewarmHost.CreatePreparation(string bodyId)
    {
        if (bodyId == GuardianCoreBodyId || PreparableBody(bodyId) is not var (body, planet))
        {
            return null;
        }

        int circumference = WorldCircumferenceOf(body);
        var generator = BodyGenerator(circumference, IsAirlessMoon(body, planet), null, body.Id);
        bool search = PadsAreUnknown(body, planet, circumference);
        if (!search && generator.IsPrepared(planet))
        {
            return null;
        }

        return new BodyPreparation(body.Id, planet, generator, search ? new LandingPadSearch(generator) : null, circumference,
            search ? PadCountFor(body.Id, planet.Key, body.Kind) : 0);
    }

    /// <summary>The searched pads go into the process-wide results only: the save pins them when a pad list is answered or the world
    /// is loaded, as before.</summary>
    void IBodyPrewarmHost.KeepSearchedPads(BodyPreparation job)
    {
        if (job.Pads is { } pads && PreparableBody(job.BodyId) is var (body, planet)
            && PadSearchKeyFor(planet, body.Kind, body.Id, WorldCircumferenceOf(body)) is { } key)
        {
            PadResults.GetValue(_content, _ => new PadResultCache()).Store(key, pads);
        }
    }

    void IBodyPrewarmHost.AnswerLandingPads(PlayerSession session, string requestedId, string bodyId)
    {
        if (_galaxy.FindBody(bodyId) is { } body)
        {
            Serve(session); // the answer comes from the tick, not from the player's own message
            AnswerLandingPads(session, requestedId, body);
        }
    }

    /// <summary>Whether a body's pads would have to be searched: not in this server's memo, not in the save, not fixed by a place
    /// list, not found by another server of this process.</summary>
    private bool PadsAreUnknown(CelestialBody body, PlanetType planet, int circumference)
        => KnownPadCount(body.Id) is null && ListedPadCount(planet.Key) == 0
            && PadSearchKeyFor(planet, body.Kind, body.Id, circumference) is { } key
            && !(PadResults.TryGetValue(_content, out var results) && results.Holds(key));

    private (CelestialBody Body, PlanetType Planet)? PreparableBody(string bodyId)
        => _galaxy.FindBody(bodyId) is { } body && _content.GetPlanet(body.PlanetType ?? string.Empty) is { Void: false } planet
            ? (body, planet)
            : null;
}
