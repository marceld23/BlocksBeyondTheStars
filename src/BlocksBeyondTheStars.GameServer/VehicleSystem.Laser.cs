// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The armed vehicle's weapon (#4504, the Guardian speeder's blue laser). The driver presses fire; the server checks the
/// seat and the weapon, keeps the weapon's cooldown on the live vehicle (<see cref="ServerSpeeder.NextShotAt"/>), lets the
/// host pick the nearest valid target in front of the vehicle (<see cref="IVehicleHost.VehicleWeaponTarget"/>), pays the
/// shot from the vehicle's own cell and has the host land the hit through the normal attack path. A press with nothing in
/// front costs nothing and says nothing; an empty cell says so, at most every few seconds.
/// </summary>
internal sealed partial class VehicleSystem
{
    private const double EmptyNoticeInterval = 3.0; // seconds between two "the cell is too low to fire" toasts

    /// <summary>The weapon of the vehicle's item, null for an unarmed vehicle.</summary>
    internal ToolProperties? VehicleWeapon(ServerSpeeder s) => _content.GetItem(VehicleItem(s.Rec))?.Vehicle?.Weapon;

    /// <summary>The driver pulls the trigger. Returns whether a shot was fired (for the tests; the client hears nothing
    /// more than the tracer every player sees).</summary>
    internal bool HandleVehicleFire(PlayerSession session, VehicleFireIntent intent)
    {
        var p = session.State;
        var s = _host.Speeders.FirstOrDefault(v => v.Id == intent.SpeederId && v.DriverId == p.PlayerId);
        if (s is null || p.InSpeeder != s.Id || VehicleWeapon(s) is not { } weapon)
        {
            return false; // not your seat, or a vehicle without a gun: nothing to answer
        }

        double now = _host.Uptime;
        if (now < s.NextShotAt)
        {
            return false; // the hold repeats faster than the weapon: the cooldown swallows it quietly
        }

        bool free = !_host.Rules.CraftingCostsMaterialsFor(p.ModeOverride) || p.InstantBuild;
        float cost = VehicleWeaponRules.ShotCost(weapon, free, s.Rec.FuelMax > 0f);
        if (cost > 0f && s.Rec.Fuel < cost)
        {
            if (now >= s.EmptyNoticeAt)
            {
                s.EmptyNoticeAt = now + EmptyNoticeInterval;
                _host.Reject(session, "speeder", "@srv.speeder.laser_empty");
            }

            return false;
        }

        if (_host.VehicleWeaponTarget(p.Position, p.Yaw, weapon.Range) is not { } target)
        {
            return false; // nothing in front: no shot, no cost
        }

        s.NextShotAt = now + weapon.CooldownSeconds;
        s.Rec.Fuel = Math.Max(0f, s.Rec.Fuel - cost);
        double yaw = p.Yaw * Math.PI / 180.0;
        var muzzle = new Vector3f(
            p.Position.X + (float)Math.Sin(yaw) * VehicleWeaponRules.MuzzleAhead,
            p.Position.Y + VehicleWeaponRules.MuzzleUp,
            p.Position.Z + (float)Math.Cos(yaw) * VehicleWeaponRules.MuzzleAhead);
        _host.LandVehicleWeaponHit(session, target, weapon, muzzle);
        if (cost > 0f && now - s.LastGaugeSentAt >= SpeederGaugeInterval)
        {
            s.LastGaugeSentAt = now;
            BroadcastSpeeders(); // the driver's cell gauge follows the shot
        }

        return true;
    }
}
