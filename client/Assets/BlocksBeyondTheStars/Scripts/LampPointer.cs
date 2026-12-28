// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Pointing out the lamps of a light switch in the world (#4745): started from the switch's panel (<see cref="LightSwitchUi"/>),
    /// it leaves the player free to walk, look at a lamp and press E. A small board at the top says so, how many lamps are
    /// connected, and how to finish: Esc, B on a pad, the button on a tablet. It ends by itself when the player leaves, dies,
    /// opens a menu or loses the switch. The rules are <see cref="LampPointing"/>.
    /// </summary>
    [DefaultExecutionOrder(-42)] // before the menus: the Esc that ends this must not open the pause menu too
    public sealed class LampPointer : MonoBehaviour
    {
        public LightSwitchUi Panel;

        // In HUD units, between the boss bar and the status toast: a banner, a boss and this board can all be up at once.
        private const float W = 520f, H = 58f, Top = 210f, SideW = 124f;

        private readonly LampPointing _rules = new LampPointing();
        private int _epoch;
        private int _beganFrame;
        private LampAim _aim;
        private Canvas _canvas;
        private Text _hint, _count, _exit;
        private Button _done;
        private RectTransform _board;
        private (LightSwitchLamps List, InputDeviceKind Device) _written;

        private GameBootstrap Game => Panel != null ? Panel.Game : null;

        /// <summary>True while lamps are pointed out.</summary>
        public bool Active => _rules.Active;

        /// <summary>The switch and its lamps, or null.</summary>
        public LightSwitchLamps List => _rules.List;

        /// <summary>The lamp under the crosshair that E connects or disconnects, or null.</summary>
        public Vector3i? AimedLamp { get; private set; }

        /// <summary>What E does with the aimed lamp, or why nothing (a locale key).</summary>
        public string PromptKey => LampPointing.PromptKey(_aim);

        /// <summary>Whether a press on the aimed lamp does something.</summary>
        public bool CanPress => _aim is LampAim.Connect or LampAim.Disconnect;

        public void Begin(LightSwitchLamps list)
        {
            _rules.Begin(list);
            _epoch = Game.WorldEpoch;
            _beganFrame = Time.frameCount;
            _written = default;
        }

        public void End()
        {
            _rules.End();
            _aim = LampAim.None;
            AimedLamp = null;
        }

        /// <summary>The player asks for the panel of a switch: this ends, and the answer opens the panel.</summary>
        public void MakeWayForPanel()
        {
            End();
            _rules.ExpectPanel();
        }

        /// <summary>E at a switch: one without lamps answers with its list, so the panel opens for it.</summary>
        public void SwitchPressed(Vector3i cell, string frame)
        {
            if (_rules.IsEmptySwitch(cell, frame, Game.Circumference))
            {
                MakeWayForPanel();
            }
        }

        /// <summary>Takes a list of the server; true when it must not open the panel.</summary>
        public bool Take(LightSwitchLamps list) => _rules.Take(list, Time.unscaledTimeAsDouble);

        /// <summary>The player rig names the aimed cell every frame (<c>PlayerController.UsedDevices.cs</c>). True when a lamp is
        /// there and E belongs to it.</summary>
        public bool Aim(Vector3i cell, string frame, bool isLamp)
        {
            _aim = _rules.AimAt(cell, frame, isLamp, Game.Circumference);
            AimedLamp = _aim == LampAim.None ? (Vector3i?)null : cell;
            return _aim != LampAim.None;
        }

        /// <summary>No block in reach under the crosshair.</summary>
        public void AimAtNothing()
        {
            _aim = LampAim.None;
            AimedLamp = null;
        }

        /// <summary>E at the aimed lamp. The server decides; a full switch or a lamp too far off gets its word for it.</summary>
        public void Press()
        {
            if (_rules.List is { } list && AimedLamp is { } cell)
            {
                var lamp = _rules.Press(cell, Game.Circumference, Time.unscaledTimeAsDouble);
                Game.Network?.SendLightSwitchLamp(list, lamp, _aim != LampAim.Disconnect);
            }
        }

        private void Update()
        {
            if (Active && Game != null)
            {
                if (!GoesOn())
                {
                    End();
                }
                else if (Time.frameCount != _beganFrame && !Game.ChatTyping && !Game.MenuInputHandledThisFrame && !UiKit.TextFieldFocused()
                    && InputMap.Down(InputAction.UiCancel))
                {
                    Game.MarkMenuInputHandled(); // this Esc is spent here
                    End();
                }
            }

            ShowBoard();
        }

        private bool GoesOn()
        {
            var list = _rules.List;
            bool switchThere = LampFrames.BlockAt(Game, list.Frame, new Vector3i(list.X, list.Y, list.Z), out Vector3 corner, out BlockId block)
                && Game.Content?.BlockById(block)?.Key == LightSwitchRules.BlockKey;
            bool onFoot = Game.WorldEpoch == _epoch && !Game.SpaceViewActive && string.IsNullOrEmpty(Game.InSpeeder)
                && !Game.OtherSide.Over && !GameBootstrap.CutsceneActive;
            return LampPointing.GoesOn(onFoot, Game.Health > 0f && !Game.AwaitingRespawnConfirm, Game.MenuOpen, switchThere,
                (corner + (Vector3.one * 0.5f) - Game.PlayerPosition).sqrMagnitude);
        }

        private void ShowBoard()
        {
            bool show = Active && !GameBootstrap.HudHidden;
            if (!show)
            {
                if (_canvas != null && _canvas.gameObject.activeSelf)
                {
                    _canvas.gameObject.SetActive(false);
                }

                return;
            }

            if (_canvas == null)
            {
                Build();
            }

            _canvas.gameObject.SetActive(true);
            var now = (_rules.List, InputMap.ActiveDevice);
            if (ReferenceEquals(now.List, _written.List) && now.ActiveDevice == _written.Device)
            {
                return;
            }

            _written = now;
            var loc = Game.Localizer;
            string done = L("ui.light_switch.point_done");
            bool touch = now.ActiveDevice == InputDeviceKind.Touch;
            _hint.text = HudUi.ExpandKeyTokens(loc, L("ui.light_switch.point_hint"));
            _count.text = string.Format(L("ui.light_switch.count"), now.List.Picked, LightSwitchRules.MaxLamps);
            _exit.text = touch ? string.Empty
                : (now.ActiveDevice == InputDeviceKind.Gamepad ? InputMap.Glyph(InputAction.UiCancel) : "Esc") + ": " + done;
            _done.gameObject.SetActive(touch); // on foot the mouse looks around: only a finger can press it
            _board.anchoredPosition = new Vector2(0f, -Top * UiKit.UserScale); // the HUD's lanes grow with the HUD size, the board does not: it must stay above the crosshair
            _canvas.sortingOrder = touch ? TouchControlsUi.SortingOrder + 1 : 41; // over the look pad, or the button gets no tap; else below every panel
        }

        private string L(string key) => Game?.Localizer?.Get(key) ?? key;

        /// <summary>The board. No pad focus on it (UiNav): the stick and A keep walking and jumping.</summary>
        private void Build()
        {
            _canvas = UiKit.CreateCanvas("LampPointer", UiKit.HudRefW, UiKit.HudRefH);
            _board = UiKit.AddPanel(_canvas.transform, 0f, Top, W, H, UiKit.CardFill).rectTransform;
            _board.anchorMin = _board.anchorMax = _board.pivot = new Vector2(0.5f, 1f); // the middle of the screen at every shape
            float side = W - 10f - SideW, text = side - 22f;
            _hint = UiKit.AddText(_board, 12f, 3f, text, 34f, string.Empty, 14, UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabel(_hint, 11, 14);
            _count = UiKit.AddText(_board, 12f, 37f, text, 18f, string.Empty, 13, UiKit.Cyan, TextAnchor.MiddleLeft);
            UiKit.FitLabel(_count, 11, 13);
            _exit = UiKit.AddText(_board, side, 10f, SideW, 38f, string.Empty, 14, UiKit.TextCol, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.FitLabel(_exit, 11, 14);
            _done = UiKit.AddTierButton(_board, side, 10f, SideW, 38f, L("ui.light_switch.point_done"), End, ButtonTier.Secondary, "btn_close");
            UiKit.AddHitArea(_done);
        }

        private void OnDestroy()
        {
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject); // a scene root of its own
            }
        }
    }
}
