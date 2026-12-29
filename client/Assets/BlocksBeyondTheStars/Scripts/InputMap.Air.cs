// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The controls of a ship over a planet (#4794) that need more than one key: up and down with every device, and
    /// the boost. Moving and looking are the same as everywhere (<see cref="MoveX"/>, <see cref="LookX"/>).</summary>
    public static partial class InputMap
    {
        private const float NudgeSeconds = 1f; // how long a pick from the Actions list rises or sinks

        private static readonly BoostSwitch AirBoostSwitch = new BoostSwitch();
        private static int _airBoostFrame = -1;
        private static float _nudge;
        private static float _nudgeUntil;

        /// <summary>1 = up, -1 = down, 0 = neither or both: the two keys, Ctrl beside the C (not in a browser, where Ctrl+W
        /// closes the page), the two buttons on a tablet, A and B, and the triggers while the player uses them.</summary>
        public static float AirRise()
        {
            bool up = Held(InputAction.AirAscend) || PadTriggerMineHeld();
            bool down = Held(InputAction.AirDescend) || PadTriggerPlaceHeld() || CtrlDescends();
            if (up || down)
            {
                _nudgeUntil = 0f;
                return up == down ? 0f : up ? 1f : -1f;
            }

            // Pressed without being held: picked from the Actions list.
            if (Down(InputAction.AirAscend) || Down(InputAction.AirDescend))
            {
                _nudge = Down(InputAction.AirAscend) ? 1f : -1f;
                _nudgeUntil = Time.time + NudgeSeconds;
            }

            return Time.time < _nudgeUntil ? _nudge : 0f;
        }

        /// <summary>Whether the boost is on. It is decided once a frame, however often it is asked.</summary>
        public static bool AirBoost()
        {
            if (Time.frameCount != _airBoostFrame)
            {
                _airBoostFrame = Time.frameCount;
                AirBoostSwitch.Next(BoostKeyHeld(), BoostToggleDown(), Mathf.Abs(MoveX()) + Mathf.Abs(MoveY()) > 0.05f);
            }

            return AirBoostSwitch.On;
        }

        /// <summary>The press of B, C or Ctrl that is down now did something else (it stopped a landing): the ship does not sink
        /// until the next press.</summary>
        public static void TakeDescendPress() => MenuPresses.Descend.Take();

        // The A or B that closed a menu is neither up nor down (#4564).
        private static bool AirPressIsMenus(InputAction action)
            => (action == InputAction.AirAscend && MenuPresses.Jump.Owned) || (action == InputAction.AirDescend && MenuPresses.Descend.Owned);

        private static bool CtrlDescends()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            // Only beside the stock key: whoever chose another one may have given Ctrl to something else.
            return Passes(InputAction.AirDescend) && !AirPressIsMenus(InputAction.AirDescend)
                && Key(InputAction.AirDescend) == DefaultKey(InputAction.AirDescend) && Input.GetKey(KeyCode.LeftControl);
#else
            return false;
#endif
        }
    }
}
