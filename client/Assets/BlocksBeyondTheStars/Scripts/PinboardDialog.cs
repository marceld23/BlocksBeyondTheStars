// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The pinboard screen (#4585): E at a pinboard opens it. On the left the cork with its 6 × 4 places, the notes and the
    /// strings; on the right the selected note big, and — for whoever may write there — the text field, five colours and the
    /// buttons Pin on / Save, Move, Connect, Take note off. Nothing is dragged: a note is selected, then its target picked,
    /// so mouse, touch and pad do the same; every place and button is a plain button. What a click means is decided by
    /// <see cref="PinboardDesk"/> (Client.Core), which also holds one change back until the server takes it.
    /// <para>
    /// A modal panel of shape A, laid out once (<c>PinboardDialog.Layout.cs</c>) and refreshed in place: another player's
    /// change arrives as the whole board and must not take the text field away from somebody who is typing. It never holds
    /// the singleplayer world. It closes when the board comes down, the world changes, or the player is carried away from it.
    /// </para>
    /// </summary>
    public sealed partial class PinboardDialog : UiPanel
    {
        /// <summary>How far the player may be moved (blocks) before the screen closes.</summary>
        private const float LeaveDistance = 8f;

        /// <summary>A board may be missing for a moment while its list is sent anew.</summary>
        private const float GoneSeconds = 2f;

        private readonly PinboardDesk _desk = new PinboardDesk();
        private NetPoster _entry;
        private Vector3 _openedAt;
        private int _epoch;
        private float _missingSince = -1f;
        private bool _shownWaiting;
        private bool _fieldHadFocus;
        private bool _takeDownArmed;
        private string _refusal = string.Empty;
        private NetworkClient _subscribed;

        protected override string CanvasName => "PinboardDialog";

        protected override int CanvasSortingOrder => 58; // the shelf of the other world dialogs (sign screen, photo picker)

        /// <summary>True while the screen is open (gameplay hotkeys stand down).</summary>
        public override bool IsOpen => IsBuilt;

        /// <summary>Opens the screen for the hung <paramref name="board"/> of <paramref name="frame"/>.</summary>
        public void Open(string frame, NetPoster board)
        {
            if (IsOpen || Game == null || board == null || !PinboardFormat.TryParse(board.Text, out var notes))
            {
                return;
            }

            _entry = board;
            _epoch = Game.WorldEpoch;
            _openedAt = Game.PlayerPosition;
            _missingSince = -1f;
            _takeDownArmed = false;
            _refusal = string.Empty;
            _desk.Open(frame, board.Id, notes, MayWriteAt(frame ?? string.Empty), Game.PlayerName);
            _subscribed = Game.Network;
            if (_subscribed != null)
            {
                _subscribed.ActionRejected += OnRefused;
            }

            CreateCanvasNow();
            SetMenuOwned(true); // frees the cursor and pauses control — the world itself keeps running (no WorldHold)
            Build();
            PlayOpenEffect();
            Refresh();
            UiNav.Prefer(Canvas.gameObject, SlotButton(_desk.Column, _desk.Row));
            FocusField();
        }

        /// <summary>The sign rule, and aboard a ship its owner — the server checks both again, and the ground's protection;
        /// this only spares the controls the server would refuse.</summary>
        private bool MayWriteAt(string frame)
        {
            if (Game.Rules?.SignsAllowed != true)
            {
                return false;
            }

            return frame.Length == 0
                   || (!Game.Visiting && Game.LandedShips.TryGetValue(frame, out var ship) && ship.OwnerId == Game.LocalPlayerId);
        }

        private void Update()
        {
            SendDue(); // also after the screen closed: the last click still goes out
            if (!IsOpen)
            {
                return;
            }

            if (Game == null || Game.WorldEpoch != _epoch || (Game.PlayerPosition - _openedAt).sqrMagnitude > LeaveDistance * LeaveDistance
                || !FollowBoard())
            {
                Close();
                return;
            }

            if (_shownWaiting != _desk.Waiting)
            {
                Refresh();
            }

            bool field = _input != null && _input.isFocused;
            if ((field || _fieldHadFocus) && Time.frameCount != OpenFrame
                && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                Save();
            }

            _fieldHadFocus = field;
            if (CancelPressed())
            {
                ConsumeMenuInput(); // this Esc is consumed — don't also pop the quit prompt (#413 N1)
                if (_desk.Cancel())
                {
                    Refresh(); // the first Esc only leaves a started move or connection
                    return;
                }

                Close();
            }
        }

        private void SendDue()
        {
            if (!_desk.Waiting)
            {
                return;
            }

            if (Game == null || Game.WorldEpoch != _epoch)
            {
                _desk.Forget();
                return;
            }

            if (_desk.Due(Time.unscaledTimeAsDouble) is { } edit)
            {
                Game.Network?.SendEditPinboard(edit);
            }
        }

        /// <summary>Takes over a change that arrived; false once the board has been gone for a while.</summary>
        private bool FollowBoard()
        {
            if (Game.Posters == null || !Game.Posters.TryGet(_desk.Frame, _desk.PosterId, out var now) || now.Kind != PosterKinds.Pinboard)
            {
                _missingSince = _missingSince < 0f ? Time.unscaledTime : _missingSince;
                return Time.unscaledTime - _missingSince < GoneSeconds;
            }

            _missingSince = -1f;
            if (!ReferenceEquals(now, _entry))
            {
                _entry = now;
                if (PinboardFormat.TryParse(now.Text, out var notes))
                {
                    _desk.Show(notes);
                    Refresh();
                }
            }

            return true;
        }

        /// <summary>The server refused a change: its reason under the note (the toast says it too); a new note's words are
        /// still in the field.</summary>
        private void OnRefused(ActionRejected m)
        {
            if (!IsOpen || m == null || m.Action != "pinboard")
            {
                return;
            }

            _desk.Refused();
            _refusal = string.IsNullOrEmpty(m.Reason) ? string.Empty : Game.ServerTokenText(m.Reason);
            Refresh();
        }

        private void Close()
        {
            if (IsBuilt)
            {
                DestroyCanvas();
                SetMenuOwned(false);
            }

            if (_subscribed != null)
            {
                _subscribed.ActionRejected -= OnRefused;
            }

            _subscribed = null;
            _entry = null;
            _fieldHadFocus = false;
            ForgetWidgets();
        }

        protected override void OnDestroy()
        {
            Close();
            base.OnDestroy();
        }

        // ------------------------------------------------------------------ what the buttons do

        private void ChoosePlace(int column, int row)
        {
            if (!IsOpen)
            {
                return;
            }

            ClearNotices();
            _desk.Choose(column, row);
            Refresh();
            FocusField();
        }

        private void PickColour(int colour)
        {
            ClearNotices();
            _desk.PickColour(colour);
            Refresh();
        }

        private void Save()
        {
            ClearNotices();
            _desk.Save();
            Refresh();
        }

        private void Begin(PinboardMode mode)
        {
            ClearNotices();
            _desk.Begin(mode);
            Refresh();
        }

        private void RemoveNote()
        {
            ClearNotices();
            _desk.Remove();
            Refresh();
        }

        private void OnDraft(string text)
        {
            _desk.Draft = text ?? string.Empty;
            _refusal = string.Empty;
            Refresh();
        }

        /// <summary>"Take down the board": with notes on it a second press confirms, because they are lost.</summary>
        private void TakeDown()
        {
            if (_desk.Board.Notes.Count > 0 && !_takeDownArmed)
            {
                _takeDownArmed = true;
                Refresh();
                return;
            }

            _desk.Forget();
            Game?.Network?.SendRemovePoster(_desk.Frame, _desk.PosterId);
            Game?.MarkMenuInputHandled();
            Close();
        }

        private void ClearNotices()
        {
            _refusal = string.Empty;
            _takeDownArmed = false;
        }

        /// <summary>With a keyboard in hand a new note is typed at once. Never on touch (it would open the on-screen keyboard)
        /// nor on a pad (a focused field swallows its navigation, #1198), and not on an existing note, whose words the first
        /// key would replace.</summary>
        private void FocusField()
        {
            if (_input != null && _desk.Mode == PinboardMode.Pick && _desk.Selected == null
                && InputMap.ActiveDevice == InputDeviceKind.KeyboardMouse)
            {
                _input.ActivateInputField();
                _input.Select();
            }
        }
    }
}
