// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The server's side of the training robots (#4376): the host of <see cref="TrainingGuardianSystem"/>. No state here
/// (ADR 0019).</summary>
public sealed partial class GameServer : ITrainingGuardianHost
{
    /// <summary>The training robots of the active world — beside the machine list, never in it.</summary>
    private List<CombatEntity> TrainingGuardiansHere => _trainingGuardianSystem.Here;

    IReadOnlyList<Vector3i>? ITrainingGuardianHost.TrainingPostsHere()
    {
        if (ActiveStationInterior() is not { } station || IsDerelictId(station.Id))
        {
            return null;
        }

        var posts = new List<Vector3i>();
        foreach (var (type, pos) in station.Markers)
        {
            if (type == TrainingGuardianSystem.Marker)
            {
                posts.Add(pos.ToBlock());
            }
        }

        return posts;
    }

    IEnumerable<PlayerSession> ITrainingGuardianHost.JoinedInActiveWorld() => JoinedInActiveWorld();

    CombatEntity ITrainingGuardianHost.NewEnemy(string enemyKey, string tierName, CombatEntityKind kind, Vector3f at) => NewEnemy(enemyKey, tierName, kind, at);

    bool ITrainingGuardianHost.StandableAt(int x, int y, int z) => StandableAt(x, y, z);

    void ITrainingGuardianHost.BroadcastPlanetEnemies() => BroadcastPlanetEnemies();

    /// <summary>Test seam: the training robots of the active world.</summary>
    internal IReadOnlyList<CombatEntity> TrainingGuardiansForTest => TrainingGuardiansHere;

    /// <summary>Test seam: adds a training post to the boarded station (its room is built at the next tick).</summary>
    internal void AddTrainingPostForTest(string stationId, Vector3f at) => _stationsById[stationId].Markers.Add((TrainingGuardianSystem.Marker, at));
}
