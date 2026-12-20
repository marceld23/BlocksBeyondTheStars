// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The armed vehicle's shot on the server's side (#4504, the Guardian speeder's blue laser): the facade of
/// <see cref="VehicleSystem.HandleVehicleFire"/> and the two <see cref="IVehicleHost"/> members it needs. The target is
/// picked by the sentry's rules (a hostile machine, a robber who is fighting, a hostile or provoked animal — never a player,
/// a companion or pet, a giant, an animal in a duel) inside the cone in front of the vehicle
/// (<see cref="VehicleWeaponRules.InFront"/>) and the weapon's range, with the player's line of fire; the hit then goes
/// through <see cref="LandHit"/> like every player blow, so loot, achievements, events and story credit follow. No state of
/// its own: the cooldown lives on the live vehicle.
/// </summary>
public sealed partial class GameServer
{
    private void HandleVehicleFire(PlayerSession session, VehicleFireIntent intent) => _vehicleSystem.HandleVehicleFire(session, intent);

    /// <summary>The nearest target the vehicle's weapon may hit from <paramref name="from"/> heading
    /// <paramref name="yawDegrees"/>, within <paramref name="range"/>; null when nothing is in front.</summary>
    private CombatEntity? VehicleWeaponTarget(Vector3f from, float yawDegrees, float range)
    {
        CombatEntity? best = null;
        double bestDistSq = range * (double)range;

        void Consider(CombatEntity e)
        {
            double d = WrapDistSq(e.Position, from);
            if (d > bestDistSq)
            {
                return;
            }

            var at = Unwrapped(from, e.Position);
            if (VehicleWeaponRules.InFront(yawDegrees, at.X - from.X, at.Z - from.Z) && HasAttackLineOfSight(from, e.Position))
            {
                best = e;
                bestDistSq = d;
            }
        }

        foreach (var e in _planetEnemies)
        {
            if (e.IsBandit ? BanditIsFighting(e) : e.Hostile)
            {
                Consider(e);
            }
        }

        foreach (var b in _bandits)
        {
            if (BanditIsFighting(b))
            {
                Consider(b);
            }
        }

        foreach (var c in _creatures)
        {
            if (SentryMayShootCreature(c) && !ProtectedFromPlayers(c))
            {
                Consider(c);
            }
        }

        return best;
    }

    /// <summary>The shot lands: every player sees the blue tracer from the barrel, and the hit is booked like a blow.</summary>
    private void LandVehicleWeaponHit(PlayerSession session, CombatEntity target, ToolProperties weapon, Vector3f muzzle)
    {
        bool isCreature = _creatures.Contains(target);
        List<CombatEntity> list = isCreature ? _creatures : _bandits.Contains(target) ? _bandits : _planetEnemies;
        BroadcastToWorld(new SentryShot
        {
            X = muzzle.X,
            Y = muzzle.Y,
            Z = muzzle.Z,
            TargetId = target.Id,
            ColorRgb = VehicleWeaponRules.TracerRgb(weapon),
        });

        var to = Unwrapped(muzzle, target.Position);
        var dir = new Vector3f(to.X - muzzle.X, to.Y - muzzle.Y, to.Z - muzzle.Z);
        LandHit(session, target, list, isCreature, weapon.Damage, knockback: null, dir);
    }

    CombatEntity? IVehicleHost.VehicleWeaponTarget(Vector3f from, float yawDegrees, float range)
        => VehicleWeaponTarget(from, yawDegrees, range);

    void IVehicleHost.LandVehicleWeaponHit(PlayerSession session, CombatEntity target, ToolProperties weapon, Vector3f muzzle)
        => LandVehicleWeaponHit(session, target, weapon, muzzle);

    // ---------------- Test seams ----------------

    /// <summary>Test seam (#4504): the driver of <paramref name="speederId"/> pulls the trigger; true = a shot was fired.</summary>
    internal bool VehicleFireForTest(PlayerSession session, string speederId)
        => _vehicleSystem.HandleVehicleFire(session, new VehicleFireIntent { SpeederId = speederId });
}
