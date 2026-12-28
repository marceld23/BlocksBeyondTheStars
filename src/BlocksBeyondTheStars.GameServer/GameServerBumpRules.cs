// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

public sealed partial class GameServer
{
    /// <summary>
    /// The world rules a report about enemies or missions hangs on: "the officer never has a job" could not be answered
    /// from the snapshot, because it said neither whether bandits are on nor which missions the reporter holds.
    /// <c>banditsActive</c> and <c>planetEnemiesActive</c> are the verdicts the game itself uses (option and game mode).
    /// </summary>
    private object BumpRulesSnapshot() => new
    {
        gameMode = Rules.GameMode.ToString(),
        planetEnemies = Rules.PlanetEnemies.ToString(),
        planetEnemiesActive = PlanetEnemiesActive,
        bandits = Rules.Bandits.ToString(),
        banditsActive = BanditsActive,
    };

    /// <summary>The missions the reporter holds (not turned in yet): id, status and the count of every objective.</summary>
    private static object BumpMissionsSnapshot(PlayerState player)
        => player.Missions
            .Where(m => m.Status != MissionStatus.TurnedIn)
            .Select(m => new { id = m.MissionId, status = m.Status.ToString(), progress = m.ObjectiveProgress.ToList() })
            .ToList();
}
