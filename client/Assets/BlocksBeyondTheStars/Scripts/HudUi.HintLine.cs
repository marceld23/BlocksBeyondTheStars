// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using TMPro;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the on-foot controls line sits (#3668). The short line — at most four keys for the situation — sits bottom
    /// right (HudZones G), right-aligned, out of the hotbar's way; the full line keeps the old place, one row across the
    /// whole screen bottom (#3431). The mode is <see cref="ClientSettings.ControlsHint"/>.
    /// </summary>
    public sealed partial class HudUi
    {
        /// <summary>Width of the short controls line in the bottom-right corner.</summary>
        private const float ShortHintW = 560f;

        private int _hintPlaced = -1; // 0 full, 1 short — the rect is only touched when the mode (or the short line's edge) changes
        private float _hintRight;     // the short line's right edge as placed

        /// <summary>
        /// The short line's right edge: 10 in from the HUD frame's right side — and in a browser also clear of the page's
        /// fullscreen button, which sits over the canvas's real bottom-right corner (WebGLTemplates index.html) and covered the
        /// line's last key. On a canvas wider than the frame the button may be far enough away already.
        /// </summary>
        private float ShortHintRight()
        {
            float right = W - 10f;
            if (Application.platform == RuntimePlatform.WebGLPlayer && _canvas != null)
            {
                float canvasW = ((RectTransform)_canvas.transform).rect.width;
                right = Mathf.Min(right, canvasW - TouchHudLayout.BrowserButtonInset(_canvas.scaleFactor, Screen.dpi / 96f));
            }

            return right;
        }

        /// <summary>
        /// The controls line's text for this refresh: nothing in the space view and over a planet (both flights print their own line
        /// in the same spot, #2247, #4794), with the line switched off and on touch (the on-screen buttons label themselves); else the short or
        /// the full line of the device in hand, with the hints of the moment (<see cref="WithContextHints"/>).
        /// <para>#3906: on the other side the FULL line would name mining, placing, attacking and looting — none of which
        /// exists over there. It gives way to the other side's own line: with the Resonance Blaster in hand the
        /// palette's keys (<see cref="OtherSideBarHint"/> — shape, dissolve, a tone picks the next sound), else the short
        /// line (move, jump, use, menu — the use key works a rune stone and talks to the Echoes). The short line names
        /// nothing that is refused over there, so it stays as it is — but while bare hands aim at a sound block they can
        /// work (#3914, <see cref="OtherSideBareHandHint"/>) its last part names the mine key.</para>
        /// </summary>
        private string ControlsLine(BlocksBeyondTheStars.Shared.Localization.Localizer loc, int hintMode, bool shortHint)
        {
            _quiet.HintStays = !shortHint || Game.OtherSide.Over; // the plain short line leaves again (HudQuietLines.cs)
            var device = InputMap.ActiveDevice;
            if (Game.SpaceViewActive || Game.Airborne || hintMode == ClientSettings.ControlsHintOff || device == InputDeviceKind.Touch)
            {
                return string.Empty;
            }

            bool pad = device == InputDeviceKind.Gamepad;
            bool overThere = Game.OtherSide.Over;
            if (overThere && !shortHint && HoldsSoundBlaster())
            {
                return OtherSideBarHint(loc, device);
            }

            if (shortHint || overThere)
            {
                // #2461 (N9) / #2502: the pad's glyph set and bindings, the keyboard's bound keys ({key:Action} tokens).
                string line = pad ? PadLine(loc, "ui.hud.hint_short_pad") : ExpandKeyTokens(loc, loc.Get("ui.hud.hint_short"));
                if (overThere && Game.BareHandSoundAimed)
                {
                    return AddContextHint(line, OtherSideBareHandHint(loc, device), pad); // #3914: bare hands on a sound block
                }

                return shortHint ? WithContextHints(loc, line, shortHint: true) : line;
            }

            return WithContextHints(loc, pad ? PadHint(loc) : KeyboardHint(loc, MelodyBarShown), shortHint: false); // #3431: no hotbar under the bar
        }

        /// <summary>
        /// Adds the hints that only apply in the moment to the controls line: the full line appends all of them, the short
        /// one lets the first that applies take its last slot (the menu key, which the pause menu's Esc needs no line for)
        /// — so the short line stays at four keys and still names the control the player cannot find otherwise (#3668).
        /// On a pad it is added behind the menu button instead (#4566): that is the only way in, and nothing else names it.
        /// While swimming the swim keys come first: appended to the full line, the middle of the short one (#3924).
        /// </summary>
        private string WithContextHints(BlocksBeyondTheStars.Shared.Localization.Localizer loc, string hint, bool shortHint)
        {
            if (hint.Length == 0)
            {
                return hint;
            }

            // Creative/Sandbox worlds only: the one control the hint can't afford to omit, because flight has
            // no other tell. Appended rather than baked into ui.hud.hint so Explorer worlds stay uncluttered.
            // #2502: "{key:Jump}×2" — the pad line used to append the keyboard's "Space×2".
            // #3924: while swimming the line names the keys that swim up and dive instead — nothing else says that Crouch
            // dives. #4028: a double jump flies out of the water and from its surface again — not from under it.
            bool swimming = Game.Swimming;
            string swim = MovementHint(loc, swimming);
            string fly = WaterTakeoff.ShowsFlyHint(Game.CanFly, swimming, Game.SwimmingAtSurface)
                ? ExpandKeyTokens(loc, loc.Get("ui.hud.hint_fly"))
                : null;

            // Holding a rotatable block (a crafted shape or furniture): surface the rotate control (#863) —
            // nothing else in the game ever said the key exists. Appended only while it applies, like the
            // fly hint, so the always-on line stays short.
            // On a pad only the first half: "Shift+{key} back" is the keyboard's alone.
            // #4312: not where the same key only repairs (the own cockpit or console, a wreck — #4301): the line would
            // name a job the key does not do there.
            string rotate = RotateOrRepairKey.ShowsRotateHint(Game.HoldingRotatableBlock, RepairAppliesHere(), InputMap.RotateSharesRepairInput)
                ? loc.Get("ui.hud.hint_rotate").Replace("{key}", RotateGlyph(loc))
                : null;
            if (InputMap.ActiveDevice == InputDeviceKind.Gamepad)
            {
                rotate = FirstHintPart(rotate);
            }

            // The middle-click slot-action ring (#924) has no other on-screen tell (#935): advertise it
            // while the hotbar is up and the selected slot holds anything to act on, like the hints above.
            // RefreshHotbar ran just before this, so the root's active state is current for this frame.
            string slot = _hotbarRoot != null && _hotbarRoot.activeSelf && !string.IsNullOrEmpty(Game.ItemInSlot(Game.SelectedHotbarSlot))
                ? loc.Get("ui.hud.hint_slot_actions").Replace("{key}", GlyphText(loc, InputAction.HotbarAction))
                : null;
            _quiet.HintStays |= swim != null || fly != null || rotate != null; // a line with a hint of the moment stays; the slot's badge shows its own key

            if (shortHint)
            {
                // #3924: swimming, the short line trades its middle (jump, use) for the swim keys — still four of them.
                return AddContextHint(SwimRules.SwimControlsLine(hint, swim), fly ?? FirstHintPart(rotate) ?? slot,
                    InputMap.ActiveDevice == InputDeviceKind.Gamepad);
            }

            foreach (string extra in new[] { swim, fly, rotate, slot })
            {
                if (extra != null)
                {
                    hint += " · " + extra;
                }
            }

            return hint;
        }

        /// <summary>The keys of a movement that is not walking, or null. Swimming: up and down. #4028: on foot above the atmosphere
        /// line (or in a station's zero-g) the keys that rise and sink — the line said "jump" up there, and nothing on screen told
        /// how to get back down. #4919: the rocket hang glider in the air, whose one key does three things.</summary>
        private string MovementHint(BlocksBeyondTheStars.Shared.Localization.Localizer loc, bool swimming)
        {
            string hint = swimming ? loc.Get("ui.hud.hint_swim")
                : Game.OnFootInSpace ? loc.Get("ui.hud.hint_zero_g")
                : _playerRig != null && _playerRig.RocketGliderInAir ? loc.Get("ui.hud.hint_rocket_glider") : null;
            return hint == null ? null : ExpandKeyTokens(loc, hint);
        }

        /// <summary>The hint of the moment in the short line: behind it on a pad, in its last slot elsewhere (#4566).</summary>
        internal static string AddContextHint(string shortLine, string context, bool pad)
            => pad && !string.IsNullOrEmpty(context) && !string.IsNullOrEmpty(shortLine)
                ? shortLine + " · " + context
                : WithContextSlot(shortLine, context);

        /// <summary>The short controls line with its last " · " part replaced by <paramref name="context"/> (unchanged when
        /// there is none) — every language writes the short lines as " · "-separated parts.</summary>
        internal static string WithContextSlot(string shortLine, string context)
        {
            if (string.IsNullOrEmpty(context) || string.IsNullOrEmpty(shortLine))
            {
                return shortLine;
            }

            int cut = shortLine.LastIndexOf(" · ", System.StringComparison.Ordinal);
            return (cut > 0 ? shortLine.Substring(0, cut) : shortLine) + " · " + context;
        }

        /// <summary>
        /// The control that turns a held shape, for the controls line. RotateShape has no stock pad button
        /// (GamepadInputSource.DefaultButtonFor): on a pad it lives on the d-pad's down arrow (GamepadInputSource.DpadActionDown,
        /// #1220) unless the player bound a button to it — so the pad reads "D-pad ▼", never the keyboard's R that
        /// <see cref="GlyphText"/> fell back to. The keyboard keeps its bound key (<see cref="ActionGlyph"/>).
        /// </summary>
        internal static string RotateGlyph(BlocksBeyondTheStars.Shared.Localization.Localizer loc)
        {
            if (InputMap.ActiveDevice == InputDeviceKind.Gamepad && InputMap.PadGlyph(GamepadInputSource.ButtonFor(InputAction.RotateShape)) == null)
            {
                return loc.Get("ui.key.pad_dpad") + " ▼";
            }

            return ActionGlyph(loc, InputAction.RotateShape);
        }

        /// <summary>#4312: a repair applies where the player stands — the own cockpit or console with the repair panel up,
        /// or a wreck registered for repair. The same condition the shared key is split on (PlayerController's
        /// <see cref="RotateOrRepairKey.Resolve"/> call).</summary>
        private bool RepairAppliesHere()
        {
            if (_playerRig == null)
            {
                _playerRig = FindAnyObjectByType<PlayerController>(); // the rig WorldRig creates; null in the menu
            }

            return _playerRig != null && (_playerRig.CanRepairOwnShip || _playerRig.NearWreck);
        }

        // "R rotate · Shift+R back" → "R rotate": one slot, one key.
        private static string FirstHintPart(string hint)
        {
            if (hint == null)
            {
                return null;
            }

            int cut = hint.IndexOf(" · ", System.StringComparison.Ordinal);
            return cut > 0 ? hint.Substring(0, cut) : hint;
        }

        private void PlaceHintLine(bool shortHint)
        {
            int placed = shortHint ? 1 : 0;
            float right = ShortHintRight();
            if (_hint == null || (placed == _hintPlaced && Mathf.Approximately(right, _hintRight)))
            {
                return;
            }

            _hintPlaced = placed;
            _hintRight = right;
            if (shortHint)
            {
                UiKit.Place(_hint.gameObject, right - ShortHintW, H - 30f, ShortHintW, 22f);
                _hint.alignment = TextAlignmentOptions.Right;
                _hint.fontSizeMax = 16f;
                _hint.fontSize = 16f;
            }
            else
            {
                // The full line spans the frame; in a browser its margins grow to clear the fullscreen button too.
                float margin = Mathf.Max(HintMargin, W - right);
                UiKit.Place(_hint.gameObject, margin, H - 26f, W - (2f * margin), 20f);
                _hint.alignment = TextAlignmentOptions.Center;
                _hint.fontSizeMax = 14f;
                _hint.fontSize = 14f;
            }
        }
    }
}
