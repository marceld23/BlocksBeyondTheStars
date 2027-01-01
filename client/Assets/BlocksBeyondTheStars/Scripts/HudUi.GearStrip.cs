// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The gear strip of <see cref="HudUi"/> (#2290): one button per worn ACTIVE piece beside the quick-bar, on its own
    /// plain overlay canvas.
    /// </summary>
    public sealed partial class HudUi
    {
        // The gear strip (#2290): one small button per worn ACTIVE piece beside the quick-bar — see RefreshGearStrip. It
        // lives on its own plain overlay canvas: the HUD canvas may render through the visor camera, where a tap lands
        // wrong, and on a tablet the touch layer's full-screen look pad (sort 100) would swallow every tap below it.
        /// <summary>The worn ACTIVE gear, in the strip's order — the Suit tab's "Can be used actively" list reads it too.</summary>
        internal static readonly string[] ActiveGear = { "suit_lamp", "ressaw_lamp", "aquaris_light", "jetpack", "glider", "rocket_glider", "stealth_suit", PlayerGravBoots.ItemKey }; // #3339/#4928: the Ressaw lamp and the light stones switch like the suit lamp

        private sealed class GearCell
        {
            public string Key;
            public GameObject Go;
            public Image Frame;
            public RawImage Icon;
            public TMP_Text Label;
            public Image EnergyFill; // the jetpack's, the rocket hang glider's and the cloak's suit energy; null on the pieces that use none
            public float Pull;       // the grav boots: the pull their label names, and that label
            public string PullText;
        }

        private const float GearCellSize = 48f, GearPitch = 58f;
        private static readonly Color GearOffTint = new Color(0.62f, 0.72f, 0.82f, 0.55f);
        private Canvas _gearCanvas;
        private readonly System.Collections.Generic.List<GearCell> _gearCells = new();
        private object _gearEquipment;        // the Game.Equipment array the worn set below was read from
        private int _gearWorn, _gearBuiltFor = -1; // bit i = ActiveGear[i] worn; the set the cells were built for
        private bool _gearTouchLayout;
        private object _gearLoc;
        private TouchReservation _gearTouch; // the touch layer's controls the strip was laid out against
        private HudRect _gearRect;           // the strip's cells and key labels, HUD units

        /// <summary>
        /// What the HUD draws in the bottom band that VEGA's touch spot keeps clear of (VegaPanel.Layout.cs), in HUD units: the
        /// gear strip while it shows (its canvas lies above the touch layer — a tap on VEGA's continue pill under it toggled
        /// the lamp), the melody bar while it is open (its tones are tapped), and the quick-bar while it shows.
        /// </summary>
        internal void CollectBottomBand(System.Collections.Generic.List<HudRect> into)
        {
            if (_gearCanvas != null && _gearCanvas.enabled && _gearCells.Count > 0)
            {
                into.Add(_gearRect);
            }

            if (MelodyBarShown)
            {
                into.Add(new HudRect((W - MelodyBarW) / 2f, MelodyBarTop, MelodyBarW, MelodyBarH));
            }

            if (_hotbarRoot != null && _hotbarRoot.activeSelf)
            {
                // The quick-bar's backplate (HudUi.Hotbar: 12 left of cell 0, 10 above the cells, to the pickup feed's edge).
                into.Add(new HudRect(_hotbarX0 - 12f, _hotbarY - 10f, _pickupRightX - _hotbarX0 + 12f, 92f));
            }
        }

        private void CreateGearCanvas()
        {
            // The gear strip (#2290): its own plain canvas in the HUD's reference space (see the fields); cells on demand.
            _gearCanvas = UiKit.CreateCanvas("HudGearStrip", W, H, userScalable: true);
            _gearCanvas.sortingOrder = 11;
            _gearCanvas.enabled = false;
        }

        // --- gear strip (#2290) ---

        /// <summary>The gear strip (#2290): one small button per worn ACTIVE piece — lamp, jetpack, glider, stealth suit, grav boots — in
        /// line with the quick-bar past its right end (above its left end while the touch controls are up: their ► / … /
        /// DOWN / USE buttons own the right). Lit while the piece is on, dimmed while off; its control under it (a "hold"
        /// mark on the two that ride the jump); the suit energy left on the two that spend it. A tap toggles the lamp or
        /// the cloak, or says how the jetpack, the glider and the grav boots are used — on a tablet; on the desktop the cursor is
        /// locked.
        /// Hidden with the quick-bar, while dead / respawning / loading, and while nothing active is worn. The cells are
        /// rebuilt only when the worn set, the layout or the language changes; their states follow at the refresh rate.</summary>
        private void RefreshGearStrip(BlocksBeyondTheStars.Shared.Localization.Localizer loc)
        {
            if (_gearCanvas == null)
            {
                return;
            }

            // The worn set follows the equipment snapshot — a new array per inventory update.
            if (!ReferenceEquals(Game.Equipment, _gearEquipment))
            {
                _gearEquipment = Game.Equipment;
                _gearWorn = 0;
                for (int i = 0; i < ActiveGear.Length; i++)
                {
                    if (Game.Wears(ActiveGear[i]))
                    {
                        _gearWorn |= 1 << i;
                    }
                }
            }

            bool show = _gearWorn != 0 && _hotbarRoot != null && _hotbarRoot.activeSelf && Game.Health > 0f
                        && !Game.AwaitingRespawnConfirm && (_veil == null || !_veil.VeilActive);
            if (_gearCanvas.enabled != show)
            {
                _gearCanvas.enabled = show;
            }

            if (!show)
            {
                return;
            }

            var touchUi = TouchControlsUi.Active;
            bool touch = touchUi != null && touchUi.Visible;
            if (_gearWorn != _gearBuiltFor || touch != _gearTouchLayout || !ReferenceEquals(loc, _gearLoc)
                || (touch && !ReferenceEquals(HudZones.Touch, _gearTouch)))
            {
                BuildGearStrip(loc, touch);
            }

            if (_playerRig == null)
            {
                _playerRig = FindAnyObjectByType<PlayerController>(); // the rig WorldRig creates
            }

            float energy = Game.SuitEnergy / Mathf.Max(1f, Game.SuitEnergyMax); // #2297: the worn battery's full mark
            foreach (var cell in _gearCells)
            {
                bool on = GearOn(cell.Key);
                cell.Frame.color = on ? UiKit.SlotSelected : UiKit.SlotIdle;
                cell.Icon.color = on ? Color.white : GearOffTint;
                cell.Label.color = on ? UiKit.Cyan : UiKit.CyanDim;
                string label = cell.Key == PlayerGravBoots.ItemKey ? PullReading(loc, cell) : GearLabel(loc, cell.Key, touch);
                if (cell.Label.text != label)
                {
                    cell.Label.text = label;
                }

                if (cell.EnergyFill != null)
                {
                    UiHolo.SetBar(cell.EnergyFill, energy, GearCellSize - 12f);
                }
            }
        }

        /// <summary>Lays the cells out for the worn set — see <see cref="RefreshGearStrip"/> for where and why.</summary>
        private void BuildGearStrip(BlocksBeyondTheStars.Shared.Localization.Localizer loc, bool touch)
        {
            foreach (var cell in _gearCells)
            {
                Destroy(cell.Go);
            }

            _gearCells.Clear();
            _gearBuiltFor = _gearWorn;
            _gearTouchLayout = touch;
            _gearLoc = loc;

            // Above the touch layer (100) while it is up, so a tap reaches the strip and not the look pad under it; just
            // over the HUD otherwise, below every dialog.
            _gearCanvas.sortingOrder = touch ? 101 : 11;

            // Desktop / pad: past the quick-bar backplate's right end, level with its cells. Touch: above the bar's left
            // end, right of the ◄ button — the bar's right is the thumb zone there. The ◄ / ACT buttons follow the screen's
            // centre, the bar the HUD's 1536 frame: on a wide phone they move under the strip, which then rises clear of them.
            float x = touch ? _hotbarX0 + 112f : _pickupRightX + 12f;
            float y = touch ? _hotbarY - 82f : _hotbarY + 4f;
            int cells = 0;
            for (int i = 0; i < ActiveGear.Length; i++)
            {
                cells += (_gearWorn >> i) & 1;
            }

            _gearTouch = HudZones.Touch;
            _gearRect = new HudRect(x, y, ((cells - 1) * GearPitch) + GearCellSize, GearCellSize + 16f);
            if (touch)
            {
                _gearRect = _gearTouch.LiftClear(_gearRect, HudZones.Gap);
                y = _gearRect.Y;
            }

            for (int i = 0; i < ActiveGear.Length; i++)
            {
                if ((_gearWorn & (1 << i)) != 0)
                {
                    _gearCells.Add(MakeGearCell(loc, x, y, ActiveGear[i]));
                    x += GearPitch;
                }
            }
        }

        private GearCell MakeGearCell(BlocksBeyondTheStars.Shared.Localization.Localizer loc, float x, float y, string key)
        {
            var go = new GameObject("GearCell_" + key, typeof(RectTransform));
            go.transform.SetParent(_gearCanvas.transform, false);
            UiKit.Place(go, x, y, GearCellSize, GearCellSize + 16f);

            var frame = UiHolo.AddPanel(go.transform, 0f, 0f, GearCellSize, GearCellSize, UiKit.SlotIdle, 8f, 1f, 0.45f);
            frame.raycastTarget = true; // the tap target
            var button = frame.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // never a pad stop: no menu owns this canvas
            button.onClick.AddListener(() => OnGearTapped(key));

            var iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(frame.transform, false);
            UiKit.Place(iconGo, 6f, 4f, GearCellSize - 12f, GearCellSize - 12f);
            var icon = iconGo.AddComponent<RawImage>();
            icon.raycastTarget = false;
            var tex = IconResolver.ItemTexture(key);
            icon.texture = tex != null ? tex : IconFactory.ForItem(key, BlocksBeyondTheStars.Shared.Definitions.ToolKind.None);

            Image energy = null;
            if (key == "jetpack" || key == "rocket_glider" || key == "stealth_suit")
            {
                energy = UiHolo.AddBar(frame.transform, 6f, GearCellSize - 7f, GearCellSize - 12f, 3f,
                    new Color(0.03f, 0.07f, 0.13f, 0.9f), Energy).Fill;
            }

            if (key == "jetpack" || key == "glider" || key == "rocket_glider")
            {
                // The "hold" mark: these are no switch — they work while the jump is held.
                UiText.Add(frame.transform, 3f, 1f, GearCellSize - 6f, 12f, loc.Get("ui.hud.gear_hold"), 9, UiKit.TextCol,
                    TextAnchor.UpperLeft, FontStyle.Bold, UiText.Look.Outline);
            }

            // #3668: the key reads like the hotbar's slot numbers (it was a dim 11 px line) — the strip is part of the bar.
            var label = UiText.Add(go.transform, -5f, GearCellSize + 1f, GearCellSize + 10f, 16f, string.Empty, 14, UiKit.Cyan,
                TextAnchor.MiddleCenter, FontStyle.Bold, UiText.Look.Outline);
            label.enableAutoSizing = true; // "Leertaste" / "(Cross)" must fit under a 48 px cell
            label.fontSizeMin = 7f;
            label.fontSizeMax = 14f;
            return new GearCell { Key = key, Go = go, Frame = frame, Icon = icon, Label = label, EnergyFill = energy };
        }

        /// <summary>Whether a strip piece is on: the lamp lit, the jetpack firing, the glider open (the controller's
        /// state), the cloak up (the server's answer), the grav boots while there is a pull.</summary>
        private bool GearOn(string key)
        {
            switch (key)
            {
                case "suit_lamp":
                    return _playerRig != null && _playerRig.LampBeamOn; // #4928: rests while light stones shine
                case "ressaw_lamp":
                    return _playerRig != null && _playerRig.LampOn; // its night sight goes on beside the stones
                case "aquaris_light":
                    return _playerRig != null && _playerRig.LightStonesOn;
                case "jetpack":
                    return _playerRig != null && _playerRig.JetpackActive;
                case "glider":
                    return _playerRig != null && _playerRig.Gliding;
                case "rocket_glider": // #4919: its rocket burns or its wing is open
                    return _playerRig != null && (_playerRig.JetpackActive || _playerRig.Gliding);
                case PlayerGravBoots.ItemKey:
                    return !Game.OnFootInSpace; // floating: no pull, nothing to push off
                default:
                    return Game.Stealthed;
            }
        }

        /// <summary>The control under a strip cell: the lamp's and the cloak's key (nothing on a tablet — the cell itself is
        /// the button there), the jump for the jetpack and the gliders. The grav boots show <see cref="PullReading"/>.</summary>
        private static string GearLabel(BlocksBeyondTheStars.Shared.Localization.Localizer loc, string key, bool touch)
        {
            switch (key)
            {
                case "suit_lamp":
                case "ressaw_lamp":
                case "aquaris_light":
                    return touch ? string.Empty : ActionGlyph(loc, InputAction.ToggleLamp);
                case "stealth_suit":
                    return touch ? string.Empty : ActionGlyph(loc, InputAction.ToggleStealth);
                default:
                    return JumpGlyph(loc);
            }
        }

        /// <summary>The pull here under the grav boots (#4918), "0.4 g" as on the clock; nothing pulls while floating.</summary>
        private string PullReading(BlocksBeyondTheStars.Shared.Localization.Localizer loc, GearCell cell)
        {
            float pull = Game.OnFootInSpace || _playerRig == null ? 0f : _playerRig.Pull;
            if (cell.PullText == null || pull != cell.Pull)
            {
                cell.Pull = pull;
                cell.PullText = string.Format(loc.Get("ui.hud.gravity"), pull.ToString("0.0"));
            }

            return cell.PullText;
        }

        /// <summary>#4918: how strong the pull is here, how high the grav boots jump with it, and the two controls — what a tap on
        /// their cell says and the Suit tab shows, so mouse and pad players read it too.</summary>
        internal static string GravBootsLine(BlocksBeyondTheStars.Shared.Localization.Localizer loc, GameBootstrap game, PlayerController rig)
            => game.OnFootInSpace || rig == null
                ? loc.Get("ui.hud.gear_grav_floating")
                : ExpandKeyTokens(loc, loc.Get("ui.hud.gear_grav_hint"))
                    .Replace("{pull}", rig.Pull.ToString("0.0"))
                    .Replace("{height}", rig.GravBoots.JumpHeight.ToString("0.#"));

        /// <summary>A tap on a strip cell (#2290): the lamp and the cloak toggle like their keys; the jetpack and the gliders
        /// have nothing to switch, so the tap says how they are used; the grav boots add how strong the pull is here.</summary>
        private void OnGearTapped(string key)
        {
            var loc = Game?.Localizer;
            if (loc == null)
            {
                return;
            }

            if (_playerRig == null)
            {
                _playerRig = FindAnyObjectByType<PlayerController>();
            }

            switch (key)
            {
                case "suit_lamp":
                case "ressaw_lamp":
                case "aquaris_light":
                    if (_playerRig != null)
                    {
                        _playerRig.ToggleLamp();
                    }

                    break;
                case "stealth_suit":
                    if (_playerRig != null)
                    {
                        _playerRig.ToggleStealth();
                    }

                    break;
                case PlayerGravBoots.ItemKey:
                    Game.ShowMessage(GravBootsLine(loc, Game, _playerRig));
                    break;
                default:
                    Game.ShowMessage(loc.Get(key == "jetpack" ? "ui.hud.gear_jetpack_hint" : key == "glider" ? "ui.hud.gear_glider_hint" : "ui.hud.gear_rocket_glider_hint")
                        .Replace("{key}", JumpGlyph(loc)));
                    break;
            }
        }
    }
}
