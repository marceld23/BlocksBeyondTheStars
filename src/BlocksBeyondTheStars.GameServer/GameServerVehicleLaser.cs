// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The armed vehicle's shot on the server's side (#4504, the Guardian speeder's blue laser): the facade of
/// <see cref="VehicleSystem.HandleVehicleFire"/> and the <see cref="IVehicleHost"/> members it needs — the target, the hit,
/// and the beam of a shot with no target (#4523). The target is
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

    /// <summary>The shot lands: every player sees the blue tracer from the barrel, and the hit is booked like a blow.
    /// False when it bounced off an armoured guardian giant (#4738): then the shot is not paid.</summary>
    private bool LandVehicleWeaponHit(PlayerSession session, CombatEntity target, ToolProperties weapon, Vector3f muzzle)
    {
        bool bounces = IsArmouredGuardianGiant(target);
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
        return !bounces;
    }

    /// <summary>The shot that finds no target (#4523): every player sees the tracer run from the barrel straight along the
    /// heading, level, for <paramref name="reach"/> blocks or to the first block in its way. Nothing is hit — no block, no
    /// animal, no fire — so the beam is a picture only, like the tracer of a hit.</summary>
    private void FireVehicleWeaponFreely(Vector3f muzzle, float yawDegrees, float reach, ToolProperties weapon)
    {
        double yaw = yawDegrees * Math.PI / 180.0;
        float fx = (float)Math.Sin(yaw), fz = (float)Math.Cos(yaw);
        float length = FreeBeamLength(muzzle, fx, fz, reach, out bool onBlock);
        BroadcastToWorld(new SentryShot
        {
            X = muzzle.X,
            Y = muzzle.Y,
            Z = muzzle.Z,
            ColorRgb = VehicleWeaponRules.TracerRgb(weapon),
            Free = true,
            EndX = muzzle.X + (fx * length),
            EndY = muzzle.Y,
            EndZ = muzzle.Z + (fz * length),
            EndsOnBlock = onBlock,
        });
    }

    /// <summary>How far a level beam from <paramref name="muzzle"/> along (<paramref name="fx"/>, <paramref name="fz"/>)
    /// runs before a block stops it, at most <paramref name="reach"/>. It follows the player's line of fire
    /// (<see cref="HasAttackLineOfSight"/>): what the player walks through — leaves, flora, a torch — lets it pass, glass
    /// and walls stop it. Water does not stop a picture.</summary>
    private float FreeBeamLength(Vector3f muzzle, float fx, float fz, float reach, out bool onBlock)
    {
        const float Step = 0.25f;
        int y = (int)Math.Floor(muzzle.Y);
        int px = int.MinValue, pz = int.MinValue;
        int steps = (int)Math.Ceiling(reach / Step);
        for (int s = 0; s <= steps; s++)
        {
            float d = Math.Min(s * Step, reach);
            int x = (int)Math.Floor(muzzle.X + (fx * d)), z = (int)Math.Floor(muzzle.Z + (fz * d));
            if (x == px && z == pz)
            {
                continue; // four samples a block mostly land in the same cell
            }

            px = x;
            pz = z;
            var id = _world.GetBlock(new Vector3i(x, y, z)); // the lookup canonicalises the cell, so raw coords are fine
            if (IsSolidBlock(id) && !(_content.BlockById(id) is { } def && WalkThroughBlocks.IsWalkThrough(def.Key)))
            {
                onBlock = true;
                return Math.Max(d, VehicleWeaponRules.MinFreeBeam);
            }
        }

        onBlock = false;
        return Math.Max(reach, VehicleWeaponRules.MinFreeBeam);
    }

    CombatEntity? IVehicleHost.VehicleWeaponTarget(Vector3f from, float yawDegrees, float range)
        => VehicleWeaponTarget(from, yawDegrees, range);

    bool IVehicleHost.LandVehicleWeaponHit(PlayerSession session, CombatEntity target, ToolProperties weapon, Vector3f muzzle)
        => LandVehicleWeaponHit(session, target, weapon, muzzle);

    void IVehicleHost.FireVehicleWeaponFreely(Vector3f muzzle, float yawDegrees, float reach, ToolProperties weapon)
        => FireVehicleWeaponFreely(muzzle, yawDegrees, reach, weapon);

    // ---------------- Test seams ----------------

    /// <summary>Test seam (#4504): the driver of <paramref name="speederId"/> pulls the trigger; what became of it.</summary>
    internal VehicleShot VehicleFireForTest(PlayerSession session, string speederId)
        => _vehicleSystem.HandleVehicleFire(session, new VehicleFireIntent { SpeederId = speederId });
}
