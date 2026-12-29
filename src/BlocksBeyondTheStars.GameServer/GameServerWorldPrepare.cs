// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Loading a world in steps (#4789): the facade of <see cref="WorldLoadSystem"/> (ADR 0019).</summary>
public sealed partial class GameServer : IWorldLoadHost
{
    private void HandleAtmosphereApproach(PlayerSession session, AtmosphereApproachIntent intent) => _worldLoadSystem.Approach(session, intent.BodyId);

    private void TickWorldLoad(double dt) => _worldLoadSystem.Tick(dt);

    private bool BeginWorldLoad(string bodyId) => _worldLoadSystem.Begin(bodyId);

    private WorldLoadRun? FindWorldLoad(string bodyId) => _worldLoadSystem.Find(bodyId);

    private void CancelWorldLoad(string bodyId) => _worldLoadSystem.Cancel(bodyId);

    /// <summary>The uptime of the last progress of any open load: a pilot who waits behind another body's load is not stuck.</summary>
    private double LastWorldLoadProgressAt() => _worldLoadSystem.LastProgressAt;

    private void SendWorldLoadProgress(PlayerSession session, string bodyId) => _worldLoadSystem.SendProgress(session, bodyId);

    BodyPreparation? IWorldLoadHost.PrepareForLoad(string bodyId) => _bodyPrewarmSystem.Ensure(bodyId, waiting: true);

    float IWorldLoadHost.PreparedShare(string bodyId) => _bodyPrewarmSystem.ProgressOf(bodyId);

    void IWorldLoadHost.WishPreparation(string playerId, string bodyId) => _bodyPrewarmSystem.Wish(playerId, bodyId);

    bool IWorldLoadHost.MayApproach(PlayerSession session, string bodyId)
        => !session.Spectating
           && InSpace(session.State.PlayerId)
           && _galaxy?.FindBody(bodyId) is { } body
           && ResolveLocationBody(session.CurrentLocationId) is { } here
           && string.Equals(here.SystemId, body.SystemId, StringComparison.Ordinal)
           && AtmosphereFlightRules.CanDiveInto(body.Id, body.Kind.ToString(), _content.GetPlanet(body.PlanetType ?? string.Empty));

    bool IWorldLoadHost.CanLoadInSteps(string bodyId)
        => _galaxy?.FindBody(bodyId)?.PlanetType is { Length: > 0 } type && _content.GetPlanet(type) is { Void: false };

    void IWorldLoadHost.OpenWorldLoad(WorldLoadRun run)
    {
        string type = _galaxy?.FindBody(run.LocationId)?.PlanetType ?? string.Empty;
        OpenWorldLoad(run, _content.GetPlanet(type) ?? throw new InvalidOperationException($"Unknown planet type '{type}'."));
    }

    void IWorldLoadHost.AdoptWorld(WorldLoadRun run)
    {
        AdoptLoadedWorld(run);
        if (run.World!.VirginAtLoad)
        {
            _repo.SaveMetadata(_meta); // where everything was placed belongs to the blocks the steps have written already
        }
    }

    void IWorldLoadHost.FailWorldLoad(WorldLoadRun run, Exception error) => DropHalfWorld(run, error);

    bool IWorldLoadHost.MayDropWorld(string locationId)
    {
        if (string.Equals(locationId, _meta.ActiveLocationId, StringComparison.Ordinal) || OccupiedLocations().Contains(locationId))
        {
            return false;
        }

        // Somebody on board a station or in a ship's cabin goes back to the body below it: that must not build a world anew.
        foreach (var back in _boardedReturn.Values)
        {
            if (string.Equals(back.Loc, locationId, StringComparison.Ordinal))
            {
                return false;
            }
        }

        foreach (var back in _inShipInterior.Values)
        {
            if (string.Equals(back.ReturnLoc, locationId, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    void IWorldLoadHost.SaveBeforeUnload() => CheckpointSave("idle world dropped");

    bool IWorldLoadHost.LandingPadsKnown(string bodyId)
    {
        if (KnownPadCount(bodyId) is not null)
        {
            return true;
        }

        if (_galaxy?.FindBody(bodyId) is not { } body || _content.GetPlanet(body.PlanetType ?? string.Empty) is not { } planet)
        {
            return false;
        }

        return ListedPadCount(planet.Key) > 0
               || (PadResults.TryGetValue(_content, out var results)
                   && PadSearchKeyFor(planet, body.Kind, body.Id, WorldCircumferenceOf(body)) is { } key
                   && results.TryGet(key) is not null);
    }

    void IWorldLoadHost.SendLandInfo(PlayerSession session, string bodyId)
    {
        if (_worlds.Find(bodyId) is { } loaded)
        {
            SendLandInfo(session, FarTerrainSystem.FarLandFacts.Of(loaded.World), groundReady: true);
        }
        else if (_galaxy?.FindBody(bodyId) is { } body && _content.GetPlanet(body.PlanetType ?? string.Empty) is { } planet)
        {
            SendLandInfo(session, LandFactsOf(body, planet), groundReady: false);
        }
    }

    private void SendLandInfo(PlayerSession session, in FarTerrainSystem.FarLandFacts facts, bool groundReady)
        => Send(session, new BodyLandInfo { Land = _farTerrainSystem.BuildWorldInfo(facts), GroundReady = groundReady });

    /// <summary>The land of a body without a world: what <see cref="OpenWorldLoad"/> and <see cref="BuildLandingPads"/> would give
    /// the world, and the building sites the save knows from an earlier visit.</summary>
    private FarTerrainSystem.FarLandFacts LandFactsOf(CelestialBody body, PlanetType planet)
    {
        int circumference = WorldCircumferenceOf(body);
        bool cratered = IsAirlessMoon(body, planet);
        bool geography = MapWorldRules.PipelineGeneration(_meta.Description.TerrainGeneration, planet) >= WorldDescription.GeographyGeneration;
        var sites = geography && _meta.BodySites.TryGetValue(body.Id, out string? text) ? SiteFlat.Parse(text, out _) : new List<SiteFlat>();
        return new FarTerrainSystem.FarLandFacts(body.Id, planet, circumference, cratered,
            BodyGenerator(circumference, cratered, null, body.Id).OnStartBody, PadFlats(ComputeLandingPadsForBody(body)), sites);
    }

    // ------------------------------------------------------------------ test seams

    /// <summary>Test seam: the loading of worlds in steps.</summary>
    internal WorldLoadSystem WorldLoadsForTest => _worldLoadSystem;

    /// <summary>Test seam: a resident world with everything in it; null while a body's world is still loading.</summary>
    internal LoadedWorld? ResidentWorldForTest(string locationId) => _worlds.Find(locationId);

    /// <summary>Test seam: drops a world from memory, as the idle rule does.</summary>
    internal bool UnloadWorldForTest(string locationId) => _worlds.Unload(locationId);
}
