// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What became of a pull of an armed vehicle's trigger (<see cref="VehicleSystem.HandleVehicleFire"/>).</summary>
internal enum VehicleShot
{
    /// <summary>Nothing left the barrel: not the driver, no gun, still cooling down, or the cell is too low.</summary>
    None,

    /// <summary>#4523: nothing valid stood in front — the beam went straight ahead, harmed nothing and cost nothing.</summary>
    Beam,

    /// <summary>The beam went to a target, hit it and was paid from the vehicle's cell — or bounced off it for free (#4738).</summary>
    Hit,
}

/// <summary>
/// The armed vehicle's weapon (#4504, the Guardian speeder's blue laser). The driver presses fire; the server checks the
/// seat and the weapon, keeps the weapon's cooldown on the live vehicle (<see cref="ServerSpeeder.NextShotAt"/>), lets the
/// host pick the nearest valid target in front of the vehicle (<see cref="IVehicleHost.VehicleWeaponTarget"/>), pays the
/// shot from the vehicle's own cell and has the host land the hit through the normal attack path. With nothing valid in
/// front the beam still shows (#4523): the host draws it straight ahead to the end of the weapon's reach or the first
/// block in its way (<see cref="IVehicleHost.FireVehicleWeaponFreely"/>) — it harms nothing and costs nothing, but it
/// starts the cooldown like every shot. An empty cell says so, at most every few seconds, and fires nothing.
/// </summary>
internal sealed partial class VehicleSystem
{
    private const double EmptyNoticeInterval = 3.0; // seconds between two "the cell is too low to fire" toasts

    /// <summary>The weapon of the vehicle's item, null for an unarmed vehicle.</summary>
    internal ToolProperties? VehicleWeapon(ServerSpeeder s) => _content.GetItem(VehicleItem(s.Rec))?.Vehicle?.Weapon;

    /// <summary>The driver pulls the trigger. Returns what became of it (for the tests; the client hears nothing more than
    /// the tracer every player sees).</summary>
    internal VehicleShot HandleVehicleFire(PlayerSession session, VehicleFireIntent intent)
    {
        var p = session.State;
        var s = _host.Speeders.FirstOrDefault(v => v.Id == intent.SpeederId && v.DriverId == p.PlayerId);
        if (s is null || p.InSpeeder != s.Id || VehicleWeapon(s) is not { } weapon)
        {
            return VehicleShot.None; // not your seat, or a vehicle without a gun: nothing to answer
        }

        double now = _host.Uptime;
        if (now < s.NextShotAt - VehicleWeaponRules.CooldownSlack)
        {
            return VehicleShot.None; // the hold repeats faster than the weapon: the cooldown swallows it quietly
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

            return VehicleShot.None;
        }

        s.NextShotAt = VehicleWeaponRules.NextReadyAt(now, s.NextShotAt, weapon.CooldownSeconds);
        var muzzle = VehicleWeaponRules.Muzzle(p.Position, p.Yaw);
        if (_host.VehicleWeaponTarget(p.Position, p.Yaw, weapon.Range) is not { } target)
        {
            // #4523: nothing valid in front. The beam reaches as far ahead of the seat as a hit would.
            _host.FireVehicleWeaponFreely(muzzle, p.Yaw, weapon.Range - VehicleWeaponRules.MuzzleAhead, weapon);
            return VehicleShot.Beam;
        }

        if (!_host.LandVehicleWeaponHit(session, target, weapon, muzzle))
        {
            return VehicleShot.Hit; // #4738: it bounced off a guardian giant's armour, so the cell keeps its charge
        }

        s.Rec.Fuel = Math.Max(0f, s.Rec.Fuel - cost);
        if (cost > 0f && now - s.LastGaugeSentAt >= SpeederGaugeInterval)
        {
            s.LastGaugeSentAt = now;
            BroadcastSpeeders(); // the driver's cell gauge follows the shot
        }

        return VehicleShot.Hit;
    }
}
