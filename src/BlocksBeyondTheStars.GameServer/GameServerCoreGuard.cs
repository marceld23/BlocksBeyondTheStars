// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The server's side of the core's guard (#4375): the host of <see cref="CoreGuardSystem"/> and its tick step. No
/// state here (ADR 0019).</summary>
public sealed partial class GameServer : ICoreGuardHost
{
    private void TickCoreGuard(double dt) => _coreGuardSystem.Tick(dt);

    bool ICoreGuardHost.CoreIsGuarded => PlanetEnemiesActive && StoryActive && !_storyState.GuardianDefeated;

    List<CombatEntity> ICoreGuardHost.PlanetEnemies => _planetEnemies;

    HashSet<string> ICoreGuardHost.CoreGuardsDefeated => _storyState.CoreGuardsDefeated;

    IEnumerable<PlayerSession> ICoreGuardHost.JoinedInActiveWorld() => JoinedInActiveWorld();

    CombatEntity ICoreGuardHost.NewEnemy(string enemyKey, string tierName, CombatEntityKind kind, Vector3f at) => NewEnemy(enemyKey, tierName, kind, at);

    int? ICoreGuardHost.GroundPost(int x, int z)
    {
        int feet = WalkerFeetAt(x, z, GroundProbeRefY(x, z));
        return MachineWaterDepth(x, z, feet) == 0 ? feet : null;
    }

    bool ICoreGuardHost.StandableAt(int x, int y, int z)
    {
        // The standable probe never loads a chunk; the chamber lies deep under whoever walks up to it, so read the post's
        // cells for real first (floor, feet, head — at most two chunks).
        for (int dy = -1; dy <= 1; dy++)
        {
            _ = _world.GetBlock(new Vector3i(x, y + dy, z));
        }

        return StandableAt(x, y, z);
    }

    void ICoreGuardHost.ForgetMachine(string id) => ForgetMachine(id);

    void ICoreGuardHost.BroadcastPlanetEnemies() => BroadcastPlanetEnemies();

    void ICoreGuardHost.PersistStoryState() => PersistStoryState();

    /// <summary>Test seam: whether a guard stands in the core's chamber right now.</summary>
    internal bool CoreChamberGuardedForTest => _coreGuardSystem.ChamberGuarded();

    /// <summary>Test seam: one beat of the core's guard on the active world.</summary>
    internal void TickCoreGuardForTest() => TickCoreGuard(1.0);
}
