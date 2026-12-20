// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>The cross-checks of a vehicle item's hull and weapon and of a plan item's blueprint (#4504, the Guardian
/// speeder): a hull of 0 would deploy a vehicle that is already a wreck, a weapon without damage, reach or cooldown would
/// fire nothing or fire every tick, and a plan naming a blueprint the content does not have would teach nothing.</summary>
public sealed partial class GameContent
{
    private void ValidateVehiclesAndPlans(List<string> problems)
    {
        foreach (var item in _items.Values)
        {
            if (item.Vehicle is { } vehicle)
            {
                if (!(vehicle.Hull > 0f))
                {
                    problems.Add($"Item '{item.Key}' has a vehicle hull of {vehicle.Hull} (must be above 0).");
                }

                // Packing a vehicle up gives back the item its kind names, so a kind of its own must be its item's key.
                if (!VehicleDesign.Designable(vehicle.Kind) && vehicle.Kind != item.Key)
                {
                    problems.Add($"Item '{item.Key}' has vehicle kind '{vehicle.Kind}' — a new vehicle kind must be its item's key.");
                }

                if (vehicle.Weapon is { } weapon
                    && (!(weapon.Damage > 0f) || !(weapon.Range > 0f) || !(weapon.CooldownSeconds > 0f) || weapon.EnergyPerUse < 0f))
                {
                    problems.Add($"Item '{item.Key}' has a vehicle weapon without positive damage, range and cooldown (or a negative energy cost).");
                }
            }

            if (!string.IsNullOrEmpty(item.TeachesBlueprint) && !_blueprints.ContainsKey(item.TeachesBlueprint))
            {
                problems.Add($"Item '{item.Key}' teaches unknown blueprint '{item.TeachesBlueprint}'.");
            }
        }
    }
}
