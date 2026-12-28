// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The list of a light switch (#4587): one row per lamp around it — its picture in its dye, its name, how far away it
    /// hangs and on which side, whether it is lit — and a button that connects or disconnects it. The server sends the list
    /// (<see cref="LightSwitchLamps"/>): on E at a switch without lamps, on "Connect lamps", and again after every change, so
    /// the panel only shows what the server says. An answer for the open switch updates the rows where they are; the scroll
    /// position and the pad's focus stay. What the rows say comes from <see cref="LightSwitchRows"/>.
    /// "Point at lamps" (#4745) closes it and lets the player pick the lamps in the world (<see cref="LampPointer"/>); the
    /// connected lamps and the one of the chosen row have a frame there (<see cref="LampFrames"/>).
    /// A modal panel of shape A (docs/developer/UI_PANELS.md) for mouse, touch and pad; the world keeps running behind it.
    /// </summary>
    public sealed class LightSwitchUi : UiPanel
    {
        private const float W = 880f, H = 720f, RowH = 68f;

        private readonly List<RowWidgets> _widgets = new List<RowWidgets>();
        private List<LightSwitchRow> _rows = new List<LightSwitchRow>();
        private LightSwitchLamps _list;
        private float _yaw;       // the player's heading when the list opened: "left" stays left while it is open
        private int _epoch;
        private bool _subscribed;
        private Text _count;
        private LampFrames _frames;

        /// <summary>#4745: pointing out lamps in the world. Comes with every panel.</summary>
        public LampPointer Pointer { get; private set; }

        /// <summary>The parts of a row that change while the list is open.</summary>
        private sealed class RowWidgets
        {
            public RectTransform Row;
            public Text State;
            public Button Toggle;
            public Text ToggleLabel;
        }

        protected override string CanvasName => "LightSwitchUI";

        // pad: the stick walks the rows, A connects, B closes
        protected override int CanvasSortingOrder => 58; // the shelf of the other world dialogs

        /// <summary>True while the list is open (gameplay hotkeys stand down).</summary>
        public override bool IsOpen => IsBuilt;

        private void Awake()
        {
            _frames = gameObject.AddComponent<LampFrames>();
            Pointer = gameObject.AddComponent<LampPointer>();
            Pointer.Panel = this;
        }

        private void LateUpdate()
        {
            _frames.Game = Game;
            _frames.Show(IsOpen ? _list : Pointer.List, IsOpen ? ChosenLamp() : Pointer.AimedLamp);
        }

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            if (!_subscribed && Game.Network != null)
            {
                Game.Network.LightSwitchLampsReceived += OnLamps;
                _subscribed = true;
            }

            if (!IsOpen)
            {
                return;
            }

            if (Game.WorldEpoch != _epoch)
            {
                Close(); // the world changed under the open list
                return;
            }

            if (CancelPressed())
            {
                ConsumeMenuInput(); // this Esc is consumed — don't also pop the quit prompt (#413 N1)
                Close();
            }
        }

        /// <summary>The server's list: opens the panel, or updates the open one.</summary>
        private void OnLamps(LightSwitchLamps list)
        {
            if (Game == null || list == null || Pointer.Take(list))
            {
                return;
            }

            if (!IsOpen)
            {
                if (Game.MenuOpen || Game.ChatTyping || GameBootstrap.CutsceneActive)
                {
                    return; // the player opened something else before the answer came
                }

                _yaw = Game.PlayerYaw;
                _epoch = Game.WorldEpoch;
                _list = list;
                _rows = BuildRows(list, null);
                CreateCanvasNow();
                SetMenuOwned(true); // frees the cursor and pauses control — the world itself keeps running (no WorldHold)
                Build();
                PlayOpenEffect();
                return;
            }

            bool sameSwitch = _list != null && _list.X == list.X && _list.Y == list.Y && _list.Z == list.Z && _list.Frame == list.Frame;
            var rows = BuildRows(list, sameSwitch ? _rows : null);
            bool samePlaces = sameSwitch && SamePlaces(_rows, rows);
            _list = list;
            _rows = rows;
            if (samePlaces)
            {
                Refresh();
            }
            else
            {
                DestroyOverlay();
                Build();
            }
        }

        private List<LightSwitchRow> BuildRows(LightSwitchLamps list, List<LightSwitchRow> shown)
            => LightSwitchRows.Build(list, _yaw, string.IsNullOrEmpty(list.Frame) ? Game.Circumference : 0, shown);

        /// <summary>Whether both lists name the same lamps in the same order, so the rows can stay and only change their words.</summary>
        private static bool SamePlaces(List<LightSwitchRow> a, List<LightSwitchRow> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int i = 0; i < a.Count; i++)
            {
                var (x, y) = (a[i].Lamp, b[i].Lamp);
                if (x.X != y.X || x.Y != y.Y || x.Z != y.Z || x.Block != y.Block || x.Tint != y.Tint)
                {
                    return false;
                }
            }

            return true;
        }

        private void Build()
        {
            _widgets.Clear();
            var panel = AddModal((1920f - W) * 0.5f, (1080f - H) * 0.5f, W, H);
            var head = UiKit.AddText(panel, 32f, 22f, W - 64f, 40f, L("ui.light_switch.title"), 26, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(head);
            var hint = UiKit.AddText(panel, 32f, 64f, W - 64f, 46f, L("ui.light_switch.hint"), 16, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabel(hint, 12, 16);
            _count = UiKit.AddText(panel, 32f, 114f, W - 64f, 28f, string.Empty, 18, UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);

            if (_rows.Count == 0)
            {
                var none = UiKit.AddText(panel, 32f, 170f, W - 64f, 60f, string.Format(L("ui.light_switch.none"), LightSwitchRules.Range), 18,
                    UiKit.CyanDim, TextAnchor.UpperLeft);
                UiKit.FitLabel(none, 13, 18);
            }
            else
            {
                var content = UiKit.ScrollList(panel, 24f, 150f, W - 48f, H - 150f - 90f, 6f);
                for (int i = 0; i < _rows.Count; i++)
                {
                    AddRow(content, i);
                }
            }

            UiKit.AddTierButton(panel, 32f, H - 72f, 320f, 48f, L("ui.light_switch.point"), PointAtLamps, ButtonTier.Secondary); // #4745
            UiKit.AddTierButton(panel, W - 32f - 220f, H - 72f, 220f, 48f, L("ui.action.close"), () =>
            {
                ConsumeMenuInput();
                Close();
            }, ButtonTier.Quiet, "btn_close"); // built last: the pad lands on a lamp
            Refresh();
        }

        /// <summary>One lamp: picture, name, where it hangs, what it does right now, and the connect button.</summary>
        private void AddRow(RectTransform content, int index)
        {
            var go = new GameObject("Row", typeof(RectTransform));
            go.transform.SetParent(content, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, RowH);
            var element = go.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = RowH;

            var row = _rows[index];
            var lamp = row.Lamp;
            var tint = lamp.Tint != 0 ? EditorVoxelPreview.RgbToColor(lamp.Tint) : IconResolver.Tint(lamp.Block, Game);
            UiKit.AddIconSprite(go.transform, 10f, 10f, 48f, IconResolver.Resolve(lamp.Block, Game), tint);

            string name = Game.Content?.GetBlock(lamp.Block) is { } def ? L(def.NameKey) : lamp.Block;
            var title = UiKit.AddText(go.transform, 72f, 6f, 420f, 30f, name, 20, UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabelSingleLine(title, 420f, 13, 20);
            string where = Game.Localizer != null ? row.Where(Game.Localizer) : string.Empty;
            var place = UiKit.AddText(go.transform, 72f, 36f, 420f, 24f, where, 16, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabelSingleLine(place, 420f, 12, 16);

            var widgets = new RowWidgets
            {
                Row = go.GetComponent<RectTransform>(),
                State = UiKit.AddText(go.transform, 504f, 8f, 120f, 52f, string.Empty, 16, UiKit.TextCol, TextAnchor.MiddleCenter),
                Toggle = UiKit.AddButton(go.transform, 636f, 10f, 170f, 48f, L(row.ActionKey), () => Toggle(index)),
            };
            UiKit.FitLabel(widgets.State, 10, 16);
            widgets.ToggleLabel = widgets.Toggle.GetComponentInChildren<Text>(true);
            _widgets.Add(widgets);
        }

        /// <summary>Writes what can change while the list is open into the rows: lit or not, connected or not, and how many.</summary>
        private void Refresh()
        {
            if (_count != null)
            {
                _count.text = string.Format(L("ui.light_switch.count"), _list.Picked, LightSwitchRules.MaxLamps);
            }

            for (int i = 0; i < _widgets.Count && i < _rows.Count; i++)
            {
                var row = _rows[i];
                var widgets = _widgets[i];
                widgets.State.text = L(row.StateKey);
                widgets.State.color = row.Lamp.On && !row.Lamp.Networked ? UiKit.Cyan : UiKit.CyanDim;
                widgets.ToggleLabel.text = L(row.ActionKey);
                UiKit.StyleTier(widgets.Toggle, row.Lamp.Picked ? ButtonTier.Secondary : ButtonTier.Primary);
                widgets.Toggle.interactable = row.CanToggle;
            }
        }

        private void Toggle(int index)
        {
            if (IsOpen && index < _rows.Count)
            {
                var lamp = _rows[index].Lamp;
                Game?.Network?.SendLightSwitchLamp(_list, lamp, !lamp.Picked); // the server answers with the new list
            }
        }

        /// <summary>#4745: closes the panel and lets the player point out the lamps in the world.</summary>
        private void PointAtLamps()
        {
            var list = _list;
            ConsumeMenuInput();
            Close();
            Pointer.Begin(list);
        }

        /// <summary>#4745: the lamp of the chosen row: the one the pad stands on, or under the mouse (or the last tap).</summary>
        private Vector3i? ChosenLamp()
        {
            bool pad = InputMap.ActiveDevice == InputDeviceKind.Gamepad;
            var selected = pad && EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            for (int i = 0; i < _widgets.Count && i < _rows.Count; i++)
            {
                var row = _widgets[i].Row;
                bool chosen = pad
                    ? selected == _widgets[i].Toggle.gameObject
                    : RectTransformUtility.RectangleContainsScreenPoint(row, Input.mousePosition, null)
                        && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)row.parent.parent, Input.mousePosition, null); // not one scrolled out
                if (chosen)
                {
                    var lamp = _rows[i].Lamp;
                    return new Vector3i(lamp.X, lamp.Y, lamp.Z);
                }
            }

            return null;
        }

        private void Close()
        {
            if (IsBuilt)
            {
                DestroyCanvas();
                SetMenuOwned(false);
            }

            _widgets.Clear();
            _rows = new List<LightSwitchRow>();
            _list = null;
            _count = null;
        }

        protected override void OnDestroy()
        {
            if (_subscribed && Game?.Network != null)
            {
                Game.Network.LightSwitchLampsReceived -= OnLamps;
            }

            Close();
            base.OnDestroy();
        }
    }
}
