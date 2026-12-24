// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The name of a door (#4620): E with a blank key at the own door opens it. One line to type, the key's name below it as
    /// it will read in the inventory, two buttons. Built like the sign screen (<see cref="SignDialog"/>), so a pad gets the
    /// on-screen keyboard and a tablet its text prompt, and the world keeps running. The server screens the name and checks
    /// the door and the key again.
    /// </summary>
    public sealed class DoorKeyDialog : UiPanel
    {
        private const float DialogW = 760f, DialogH = 400f;
        private const float DialogX = (1920f - DialogW) * 0.5f, DialogY = (1080f - DialogH) * 0.5f;
        private const float InnerW = DialogW - 64f, ButtonsY = 304f, ButtonH = 60f;

        private int _doorId;
        private int _epoch;
        private InputField _input;
        private Text _preview;

        protected override string CanvasName => "DoorKeyDialog";

        protected override int CanvasSortingOrder => 58; // the shelf of the other world dialogs (sign, photo picker)

        /// <summary>True while the screen is open (gameplay hotkeys stand down).</summary>
        public override bool IsOpen => IsBuilt;

        /// <summary>Asks for the name of door <paramref name="doorId"/> and links the key in the hand to it.</summary>
        public void OpenFor(int doorId)
        {
            if (IsOpen || Game == null)
            {
                return;
            }

            _doorId = doorId;
            _epoch = Game.WorldEpoch;
            CreateCanvasNow();
            SetMenuOwned(true);
            Build();
            PlayOpenEffect();
            ShowPreview(string.Empty);
            if (InputMap.ActiveDevice != InputDeviceKind.Gamepad)
            {
                _input.ActivateInputField(); // on a pad a focused field would swallow the navigation (#1198)
                _input.Select();
            }
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            if (Game == null || Game.WorldEpoch != _epoch)
            {
                Close(); // the world changed under the open screen: its door is gone
                return;
            }

            if (Time.frameCount != OpenFrame && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                Confirm();
                return;
            }

            if (CancelPressed())
            {
                ConsumeMenuInput(); // this Esc is consumed: no quit prompt on top
                Close();
            }
        }

        private void Close()
        {
            if (IsBuilt)
            {
                DestroyCanvas();
                SetMenuOwned(false);
            }

            _input = null;
            _preview = null;
        }

        protected override void OnDestroy()
        {
            Close();
            base.OnDestroy();
        }

        private void Build()
        {
            var panel = AddModal(DialogX, DialogY, DialogW, DialogH);
            var head = UiKit.AddText(panel, 32f, 22f, InnerW, 44f, L("ui.door_key.title"), 28, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(head);
            UiKit.FitLabel(head, 18, 28);
            var hint = UiKit.AddText(panel, 32f, 70f, InnerW, 52f, L("ui.door_key.hint"), 18, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabel(hint, 12, 18);

            _input = UiKit.AddInput(panel, 32f, 136f, InnerW, 60f, string.Empty, ShowPreview, L("ui.door_key.placeholder"), DoorKeys.NameMaxChars, 22);
            _input.lineType = InputField.LineType.SingleLine;

            _preview = UiKit.AddText(panel, 32f, 214f, InnerW, 60f, string.Empty, 24, UiKit.Cyan, TextAnchor.MiddleCenter);
            _preview.supportRichText = false; // the name is the player's own text
            UiKit.FitLabel(_preview, 14, 24);

            UiKit.AddTierButton(panel, 32f, ButtonsY, 340f, ButtonH, L("ui.door_key.confirm"), Confirm, ButtonTier.Primary);
            UiKit.AddTierButton(panel, DialogW - 32f - 260f, ButtonsY, 260f, ButtonH, L("ui.sign.cancel"), () =>
            {
                Game?.MarkMenuInputHandled();
                Close();
            }, ButtonTier.Quiet, "btn_back");
        }

        /// <summary>Shows what the key will be called.</summary>
        private void ShowPreview(string text)
        {
            if (_preview == null || Game?.Localizer == null)
            {
                return;
            }

            string name = DoorKeys.CleanName(text);
            _preview.color = UiKit.Cyan;
            _preview.text = name.Length > 0 ? ItemNames.DoorKeyName(Game.Localizer, name) : string.Empty;
        }

        private void Confirm()
        {
            if (!IsOpen || _input == null || Game?.Network == null)
            {
                return;
            }

            string name = DoorKeys.CleanName(_input.text);
            if (name.Length == 0)
            {
                _preview.color = UiKit.DangerCol;
                _preview.text = L("srv.door_key.name_empty");
                return;
            }

            Game.Network.SendLinkDoorKey(_doorId, name);
            Game.MarkMenuInputHandled();
            Close();
        }
    }
}
