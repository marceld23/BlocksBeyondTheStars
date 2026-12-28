// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The holo computer (#4583) and the light switch (#4587) on foot. Both are found by the aim march that tests the world and
    /// the parked ships alike (<c>AimTarget</c>), so they answer in the own cabin as in a house: the intent then carries the
    /// ship's structure id and the ship-local cell. The server decides everything — which display comes next, which lamps
    /// light up, who may connect them.
    /// </summary>
    public sealed partial class PlayerController
    {
        /// <summary>A light switch is under the crosshair and the second key connects its lamps (the Actions list offers it on a
        /// pad and a tablet). Right beside an own parked vehicle that key packs the vehicle up, as the prompt there says.</summary>
        public bool CanConnectLamps => Game != null && Game.Interaction == InteractKind.LightSwitch && !_vehicles.OwnParkedInBoardReach;

        /// <summary>#4745: pointing out the lamps of a switch (null until the panel exists).</summary>
        private LampPointer LampPointer => Game?.Context.Panel<LightSwitchUi>()?.Pointer;

        /// <summary>The holo computer or the light switch under the crosshair (world or hull cell).</summary>
        private void GatherAimedUsedDeviceFacts()
        {
            var pointer = LampPointer is { Active: true } active ? active : null;
            if (!_targetAimed)
            {
                pointer?.AimAtNothing();
                return;
            }

            string key = AimedTargetBlockKey();
            if (pointer != null)
            {
                // #4745: while the lamps of a switch are pointed out, E on a lamp connects it. Not through a shut door.
                bool lamp = key != null && !_facts.DoorFirst && LightSwitchRules.IsSwitchable(Game.Content, Game.Content.GetBlock(key));
                _facts.PointedLamp = pointer.Aim(AimedDeviceCell(out string frame), frame, lamp);
            }

            _facts.LightSwitch = key == LightSwitchRules.BlockKey;
            _facts.HoloComputer = HoloComputer.IsKey(key);
            if (_facts.HoloComputer)
            {
                Game.AimedUseBlockKey = key; // the HUD names the display that is showing
            }
        }

        /// <summary>E at the holo computer (its next display), at the light switch (its lamps on or off) or at a lamp that is
        /// pointed out (#4745).</summary>
        private void UseAimedDevice(InteractKind kind)
        {
            if (kind == InteractKind.PointedLamp)
            {
                LampPointer?.Press();
                return;
            }

            var cell = AimedDeviceCell(out string frame);
            if (kind == InteractKind.HoloComputer)
            {
                Game.Network?.SendUseBlock(cell.X, cell.Y, cell.Z, frame);
            }
            else
            {
                LampPointer?.SwitchPressed(cell, frame);
                Game.Network?.SendLightSwitchFlip(cell.X, cell.Y, cell.Z, frame);
            }
        }

        /// <summary>The second key at a light switch: asks for the lamps around it — the answer opens the list
        /// (<see cref="LightSwitchUi"/>). True when a switch was under the crosshair.</summary>
        private bool TryConnectLamps()
        {
            if (!CanConnectLamps)
            {
                return false;
            }

            var cell = AimedDeviceCell(out string frame);
            LampPointer?.MakeWayForPanel();
            Game.Network?.SendLightSwitchList(cell.X, cell.Y, cell.Z, frame);
            return true;
        }

        /// <summary>The aimed cell as the server names it: a world cell with an empty frame, or the ship-local cell of the parked
        /// ship with that structure id.</summary>
        private Vector3i AimedDeviceCell(out string frame)
        {
            var hit = _targetHit;
            frame = string.Empty;
            if (_targetShip != null && !Game.LandedShipBlockAt(hit.x, hit.y, hit.z, out var ship, out var local).IsAir && ship != null)
            {
                frame = ship.StructureId;
                return local;
            }

            return new Vector3i(hit.x, hit.y, hit.z);
        }
    }
}
