// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The hit check of the escort cruiser's long hull (#4739). Every hostile is hit round its centre (<see cref="ValidateSpaceAim"/>);
/// the cruiser is 44 units long, so a pilot beside it who aims at its bow or its stern would miss it. A shot whose line passes
/// the hull counts too — it only adds hits, the old check stays behind it. Range and damage are untouched.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Whether the shot's line passes the hull of the escort cruiser <paramref name="target"/>. False for every other
    /// target, and when the content holds no ship to measure.</summary>
    private bool NoseMeetsCruiserHull(SpaceInstance instance, Vector3f shipPos, CombatEntity target, Vector3f aim)
        => target.EnemyKey == EscortCruiserRules.EnemyKey
           && CruiserWreckTemplate() is { } ship
           && EscortCruiserAim.NoseMeetsHull(shipPos, aim, target.Position, CruiserFacing(instance, target),
               EscortCruiserAim.HalfSize(ship), EscortCruiserAim.CorridorPerDistance, out _);

    /// <summary>Where the cruiser's bow points, by the rule the client turns the model with: at the pilot its mega laser charges
    /// for, else at the nearest pilot. Zero when nobody is there.</summary>
    private static Vector3f CruiserFacing(SpaceInstance instance, CombatEntity boss)
    {
        if (boss.HeavyFireAt > 0 && instance.PlayerPoses.TryGetValue(boss.HeavyTargetId, out var aimedAt))
        {
            return aimedAt.Pos - boss.Position;
        }

        var facing = Vector3f.Zero;
        float nearest = float.MaxValue;
        foreach (string id in instance.Players)
        {
            if (instance.PlayerPoses.TryGetValue(id, out var pose) && pose.Pos.DistanceSquared(boss.Position) is var d && d < nearest)
            {
                nearest = d;
                facing = pose.Pos - boss.Position;
            }
        }

        return facing;
    }
}
