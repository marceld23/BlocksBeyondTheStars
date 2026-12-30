// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A world from before the new pace (#4831). A world a test creates has the later story thresholds and the wait before "The
/// Guardian"; a test about the authored thresholds writes such an older world into the empty save before the server starts:
/// <c>repo.AsOlderPaceWorld(config)</c>. A save that exists already is left alone, so a test may restart it the same way.
/// </summary>
public static class OlderPaceWorld
{
    /// <summary>Creates the save's metadata as the server would, but with the old pace. Returns <paramref name="repo"/>.</summary>
    public static T AsOlderPaceWorld<T>(this T repo, ServerConfig config)
        where T : IWorldRepository
    {
        repo.Initialize();
        if (repo.LoadMetadata() is null)
        {
            repo.SaveMetadata(new WorldMetadata
            {
                WorldName = config.WorldName,
                Seed = config.Seed,
                SaveVersion = WorldMetadata.CurrentSaveVersion,
                DefaultPlanetType = config.StartPlanet,
                ActiveLocationId = config.StartPlanet,
                Description = config.World,
                CreativeUnlockAllBlueprints = config.CreativeUnlockAllBlueprints,
                CreativeStartAllShips = config.CreativeStartAllShips,
                CreativeStarterKit = config.CreativeStarterKit,
                RulesOverride = config.Rules.Clone(),
                CreatedWithShipObjects = true,
                PacingVersion = 0,
            });
        }

        return repo;
    }
}
