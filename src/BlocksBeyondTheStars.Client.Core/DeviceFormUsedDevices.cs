// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    // #4583, #4587: the holo computer and the light switch — two things a player uses.
    // The computer stands on the floor of its cell and turns its screen to the player who places it ("facing": "toward").
    // Its four displays are four blocks with the same boxes; the block's own picture is the DISPLAY, shown whole on the
    // screen's front. The light switch hangs on the back of its cell ("facing": "wall") and is built from material tiles
    // only: its own picture is just its inventory icon. No dye: no slot is undyed (DeviceForms.SlotTintMode).
    public static partial class DeviceForms
    {
        /// <summary>A dark console with a lit key deck in front, a slim stand, a thin upright screen at full height that shows
        /// the display, and a glowing projector bar on each side of it.</summary>
        private static DeviceForm HoloComputerForm(string key)
        {
            var deck = new DeviceFormSlot(Sl(Deck), Sl(MetalDark), Sl(MetalDark), Sl(MetalDark), glow: true);
            var screen = new DeviceFormSlot(Sl(MetalDark), Sl(MetalDark), Sl(MetalDark), DeviceFormTile.Fit(null, 0f, 0f, 1f, 1f),
                glow: true);
            return new DeviceForm(key, new[]
            {
                B(0, 0, 0, 8, 1, 8, 1),     // console
                B(1, 1, 0, 7, 2, 4, 2),     // key deck
                B(3, 1, 5, 5, 2, 7, 1),     // stand
                B(1, 2, 5, 7, 8, 6, 3),     // the screen: the display whole on its front
                B(0, 1, 5, 1, 7, 6, 4), B(7, 1, 5, 8, 7, 6, 4), // projector bars
            }, new[] { Mat(MetalDark), deck, screen, Mat(Screen, glow: true) });
        }

        /// <summary>A white plate on the wall, a steel rocker on it and a small amber light that finds the switch in the dark.</summary>
        private static DeviceForm LightSwitch()
        {
            return new DeviceForm(LightSwitchRules.BlockKey, new[]
            {
                B(2, 2, 7, 6, 6, 8, 1),     // plate
                B(3, 3, 6, 5, 5, 7, 2),     // rocker
                B(3, 5, 6, 5, 6, 7, 3),     // light
            }, new[] { Mat(Ceramic), Mat(Steel), Mat(LampAmber, glow: true) }, DeviceFormMount.BackWall);
        }

        /// <summary>Adds the computer's four displays and the light switch to the table.</summary>
        private static void AddUsedDevices(System.Action<DeviceForm> add)
        {
            foreach (string display in HoloComputer.Keys)
            {
                add(HoloComputerForm(display));
            }

            add(LightSwitch());
        }
    }
}
