// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// How much harder an enemy hits a player in the world's game mode (#4674, Justus: "the Guardians do too little damage").
/// The number is data: <c>hardSurvivalDamage</c> of <c>data/enemies.json</c>. It is asked at every hit, not when the enemy
/// is built, so <c>/gamemode</c> on a running world counts at once for the machines that already stand there.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>1 in every mode but Hard Survival, and always 1 for what is no enemy of the data (wildlife). The Guardian
    /// train's roof cannons have no entry of their own: they count like the Guardian robot.</summary>
    private float ModeDamageFactor(CombatEntity from)
    {
        if (from.EnemyKey.Length == 0 || CurrentWorldMode() != Shared.Configuration.WorldModes.Hard)
        {
            return 1f;
        }

        string key = from.EnemyKey == GuardianTrainRules.CannonVariant ? EnemyCatalog.GuardianRobot : from.EnemyKey;
        return _content.Enemy(key).HardSurvivalDamage;
    }
}
