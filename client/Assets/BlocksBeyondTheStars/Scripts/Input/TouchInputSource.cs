// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Touch backend (tablet / touch browser). It is a thin reader over <see cref="TouchControlsUi"/>: the
    /// on-screen joystick, look pad and buttons live in that MonoBehaviour, and this maps them onto the
    /// <see cref="IInputSource"/> verbs. When no touch UI is active (desktop, or the controls are hidden
    /// during flight/menus) every getter returns zero/false, so <see cref="InputMap"/>'s combined read is
    /// unaffected — the abstraction stays behaviour-preserving on non-touch devices.
    ///
    /// Look conversion: the pad reports a pixel drag delta; <see cref="LookYawScale"/> maps it into the same
    /// space as a mouse delta (the caller still multiplies by MouseSensitivity, so the sensitivity slider
    /// scales touch look too). The exact scale is a feel tunable that needs an on-device pass (issue #196).
    /// </summary>
    public sealed class TouchInputSource : IInputSource
    {
        // Pixels → mouse-delta-equivalent. Roughly matches the InputManager's 0.1 mouse sensitivity so a drag
        // feels similar to a mouse move after the caller applies MouseSensitivity.
        private const float LookYawScale = 0.08f;
        private const float LookPitchScale = 0.08f;

        public InputDeviceKind Kind => InputDeviceKind.Touch;

        private static TouchControlsUi Ui => TouchControlsUi.Active;
        private static bool Live => Ui != null && Ui.Visible;

        public float MoveX() => Live ? Ui.Move.x : 0f;
        public float MoveY() => Live ? Ui.Move.y : 0f;
        public float LookX() => Live ? Ui.LookDelta.x * LookYawScale : 0f;
        public float LookY() => Live ? Ui.LookDelta.y * LookPitchScale : 0f;
        public float HotbarScroll() => Live ? Ui.HotbarStep() : 0f;

        public bool JumpHeld() => Live && Ui.JumpHeld;
        public bool JumpDown() => Live && Ui.JumpDown;
        public bool CrouchHeld() => Live && Ui.DescendHeld;
        public bool DescendHeld() => CrouchHeld(); // the on-screen button is always a hold
        public bool PrimaryDown() => Live && Ui.MineDown;
        public bool PrimaryHeld() => Live && Ui.MineHeld;
        public bool SecondaryDown() => Live && Ui.PlaceDown;
        public bool SecondaryHeld() => Live && Ui.PlaceHeld;

        // #4748: a tap on a slot of the hotbar; the ◄ ► buttons cycle it (HotbarScroll).
        public int HotbarSlotDown() => Live ? Ui.SlotTap.Slot : -1;

        // Discrete actions come from the per-context button clusters (USE / LAND / SHIP / AUTO / VIEW / MAP /
        // ROTATE / ATTACK / DEPLOY / EXIT / FUEL / NEXT, with BOOST and ATTACK also as holds). Everything else
        // is reachable through the context-actions list (ContextActionsUi, #1042), which injects the picked
        // action into InputMap directly — so no verb is touch-unreachable any more.
        public bool ActionDown(InputAction action) => Live && Ui.ActionDownFor(action);
        public bool ActionHeld(InputAction action) => Live && Ui.ActionHeldFor(action);
        public bool ActionUp(InputAction action) => false;

        /// <summary>Any finger on the screen this frame. A raw touch counts first (#2461, N8): a TAP on the look pad moves
        /// nothing and presses no button, so it never registered — and the browser's mouse emulation of that same tap
        /// then flipped the glyphs to keyboard/mouse. It also counts while the on-screen controls are hidden (a menu, a
        /// cutscene) and in the shell, so a tablet player gets touch hints from the first tap, not only from the first
        /// tap on an on-screen button.</summary>
        public bool HadActivityThisFrame()
        {
            if (Input.touchCount > 0)
            {
                return true;
            }

            if (!Live)
            {
                return false;
            }

            return Ui.Move.sqrMagnitude > 0.0001f
                || Ui.LookDelta.sqrMagnitude > 0.0001f
                || Ui.AnyButtonPressed; // any tap counts, so the HUD flips to touch glyphs on the first press (#1042)
        }
    }
}
