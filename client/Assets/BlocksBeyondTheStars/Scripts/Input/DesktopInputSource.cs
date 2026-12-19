// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Keyboard + mouse backend. This is a 1:1 wrapper over the exact legacy <c>UnityEngine.Input</c> calls
    /// the gameplay code used before the abstraction existed, so routing a call site through
    /// <see cref="InputMap"/> onto this source changes nothing: <see cref="MoveX"/> is
    /// <c>GetAxis("Horizontal")</c> (which already merges WASD and, via the project's InputManager, the
    /// gamepad left stick), the look deltas are the raw mouse axes the caller still scales by sensitivity,
    /// and the standard buttons resolve to the same space / Ctrl / mouse buttons as before. Discrete actions
    /// resolve through <see cref="InputMap.Key"/> so the rebinding UI keeps working unchanged.
    ///
    /// #4489: every MOUSE read — buttons, look axes, wheel, actions bound to a mouse button — goes through
    /// <see cref="MouseCounts"/>. Unity turns fingers into mouse-button state, so on a tablet the thumb on the move stick
    /// read as a left click (mining) and the second finger as a right click (placing); the touch controls are the
    /// tablet's real input. Keys are never gated.
    /// </summary>
    public sealed class DesktopInputSource : IInputSource
    {
        private static readonly TouchMouseGuard s_mouseGuard = new TouchMouseGuard();
        private static int s_mouseFrame = -1;
        private static bool s_mouseCounts = true;

        /// <summary>#4489: whether the mouse is the player's mouse this frame — not while a finger is on the screen, nor
        /// shortly after (<see cref="TouchMouseGuard"/>). Sampled once per frame, so every read of a frame agrees.</summary>
        public static bool MouseCounts
        {
            get
            {
                if (Time.frameCount != s_mouseFrame)
                {
                    s_mouseFrame = Time.frameCount;
                    s_mouseCounts = s_mouseGuard.MouseCounts(Input.touchCount, Time.unscaledTime);
                }

                return s_mouseCounts;
            }
        }

        public InputDeviceKind Kind => InputDeviceKind.KeyboardMouse;

        public float MoveX() => Input.GetAxis("Horizontal");
        public float MoveY() => Input.GetAxis("Vertical");
        public float LookX() => MouseCounts ? Input.GetAxis("Mouse X") : 0f;
        public float LookY() => MouseCounts ? Input.GetAxis("Mouse Y") : 0f;
        public float HotbarScroll() => MouseCounts ? Input.GetAxis("Mouse ScrollWheel") : 0f;

        // The keyboard's jump is the space bar — read as the key, not as the legacy "Jump" button (#2461, N9): that
        // input-manager entry also carries Unity's stock "joystick button 3", which on an XInput pad is Y — so Y
        // jumped AND toggled the camera view (ToggleThirdPerson). The pad jumps on A through GamepadInputSource.
        public bool JumpHeld() => Input.GetKey(KeyCode.Space);
        public bool JumpDown() => Input.GetKeyDown(KeyCode.Space);
        public bool CrouchHeld() => InputMap.KeyboardCrouch(
            Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C),
            Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.C)); // held, or a toggle (Accessibility)

        // The same keys as a plain hold. The toggle is for sneaking only: latched, it would keep a flight sinking and
        // stand the player up from a seat the frame after sitting down.
        public bool DescendHeld() => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);

        public bool PrimaryDown() => MouseCounts && Input.GetMouseButtonDown(0);
        public bool PrimaryHeld() => MouseCounts && Input.GetMouseButton(0);
        public bool SecondaryDown() => MouseCounts && Input.GetMouseButtonDown(1);
        public bool SecondaryHeld() => MouseCounts && Input.GetMouseButton(1);

        public int HotbarSlotDown()
        {
            for (int i = 0; i < 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    return i;
                }
            }

            return -1;
        }

        // An action with no keyboard key at all (KeyCode.None — e.g. ContextActions, which pad/touch open
        // through their own control) is simply never down here. One bound to a mouse button (the helm's "target ahead"
        // on the right button, the slot actions on the middle one) obeys the touch guard like every mouse read (#4489).
        public bool ActionDown(InputAction action) { var k = InputMap.Key(action); return Readable(k) && Input.GetKeyDown(k); }
        public bool ActionHeld(InputAction action) { var k = InputMap.Key(action); return Readable(k) && Input.GetKey(k); }
        public bool ActionUp(InputAction action) { var k = InputMap.Key(action); return Readable(k) && Input.GetKeyUp(k); }

        /// <summary>A bound key that may be read this frame: any key, a mouse button only while the mouse counts.</summary>
        private static bool Readable(KeyCode key) => key != KeyCode.None && (!InputMap.IsMouseKey(key) || MouseCounts);

        /// <summary>Keyboard/mouse activity this frame — any key held or the mouse moved/clicked/scrolled.
        /// Used only to decide whether to show keyboard glyphs; a tiny mouse jitter threshold avoids
        /// flip-flopping the glyph set while the player rests a hand on the mouse. Nothing while a finger is on the screen
        /// or just left it (#4489): <c>Input.anyKey</c> includes the simulated mouse buttons, and a browser's late click
        /// after a tap flipped the hints back to the keyboard.</summary>
        public bool HadActivityThisFrame()
        {
            if (!MouseCounts)
            {
                return false;
            }

            if (Input.anyKey || Input.GetMouseButton(0) || Input.GetMouseButton(1))
            {
                return true;
            }

            const float MouseMoveEps = 0.5f;
            return Mathf.Abs(Input.GetAxis("Mouse X")) > MouseMoveEps
                || Mathf.Abs(Input.GetAxis("Mouse Y")) > MouseMoveEps
                || Mathf.Abs(Input.GetAxis("Mouse ScrollWheel")) > 0.01f;
        }
    }
}
