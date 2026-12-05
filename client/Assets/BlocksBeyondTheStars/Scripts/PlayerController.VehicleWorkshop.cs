// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The vehicle workshop on foot (#4260): a vehicle workshop block under the crosshair is an interact target of its own —
    /// E opens its window (<see cref="VehicleWorkshopUI"/>), where the player has what stands in the block's build box built
    /// into their own speeder or boat. Aiming at the block also tells the rig which block's box frame to draw
    /// (<see cref="VehicleWorkshopFrameView"/>). The server reads the box and decides every build itself.
    /// </summary>
    public sealed partial class PlayerController
    {
        /// <summary>#4260: the vehicle workshop fact for the aimed block <paramref name="key"/> on the scene cell
        /// <paramref name="cell"/>; an aimed workshop becomes the one whose build box is outlined.</summary>
        private void GatherAimedVehicleWorkshopFact(string key, Vector3Int cell)
        {
            _facts.VehicleWorkshop = key == VehicleDesign.WorkshopBlock;
            if (_facts.VehicleWorkshop)
            {
                Game.VehicleWorkshopCell = cell;
            }
        }

        /// <summary>#4260: E at the vehicle workshop block under the crosshair — its window, bound to that block.</summary>
        private void OpenAimedVehicleWorkshop()
        {
            var cell = _aim.Cell;
            Menu?.OpenVehicleWorkshop(cell.x, cell.y, cell.z);
        }
    }
}
