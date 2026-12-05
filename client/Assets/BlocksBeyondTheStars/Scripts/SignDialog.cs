// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The sign screen (#4249). Place with a sign in hand opens it to write the text of a new sign (<see cref="OpenNew"/>);
    /// E at a sign opens it for that sign (<see cref="OpenExisting"/>): the text big, as the board shows it — handy on a small
    /// tablet screen — and, for its owner or an admin, the field to change it, plus "Take down". The preview breaks the lines
    /// exactly like the board (<see cref="SignFormat.Wrap"/>). A holo sign (#4258) shows its text on a dark plate in its glow
    /// colour and, to whoever may write on it, a column of the five colours to pick from.
    /// <para>
    /// Every input path works without a keyboard: the field is <see cref="UiKit.AddInput"/>'s, so a pad gets the on-screen
    /// keyboard and a browser tablet its own text prompt; the buttons are big touch targets and the pad's focus stops. One
    /// line is all any of them types — the sign breaks it into lines itself. A modal panel of shape A (built on open,
    /// destroyed on close); like the photo picker it never holds the singleplayer world, whose server would drop the intent.
    /// The server checks the rule, the place and the text again (the chat screen), so nothing here decides.
    /// </para>
    /// </summary>
    public sealed class SignDialog : UiPanel
    {
        private const float DialogW = 960f, DialogH = 620f;
        private const float DialogX = (1920f - DialogW) * 0.5f, DialogY = (1080f - DialogH) * 0.5f;
        private const float BoardX = 150f, BoardY = 112f, BoardW = 660f, BoardH = 270f;
        private const float InputY = 404f, InputH = 60f, ButtonsY = 500f, ButtonH = 60f;

        /// <summary>#4258: the column of colour buttons to the right of a holo sign's board.</summary>
        private const float SwatchX = 846f, SwatchW = 82f, SwatchH = 50f, SwatchGap = 9f, SwatchMark = 5f;

        private static readonly Color BoardColour = new Color(0.69f, 0.5f, 0.31f, 1f);
        private static readonly Color BoardFrameColour = new Color(0.38f, 0.25f, 0.13f, 1f);
        private static readonly Color BoardTextColour = new Color(0.08f, 0.05f, 0.03f, 1f); // the sign's own ink
        private static readonly Color HoloBoardColour = new Color(0.025f, 0.03f, 0.045f, 1f);

        private string _frame = string.Empty;
        private Vector3i _anchor;
        private int _face;
        private int _dir;
        private int _style; // #4258: SignStyles — 0 wood, 1..5 a holo colour
        private NetPoster _sign; // null while a new sign is being written
        private bool _editable;
        private int _epoch;
        private InputField _input;
        private Text _preview;
        private Text _status;
        private Image _boardFrame;
        private Image _boardFill;
        private Image[] _swatchMarks;

        protected override string CanvasName => "SignDialog";

        protected override int CanvasSortingOrder => 58; // the shelf of the other world dialogs (photo picker, beacon label)

        /// <summary>True while the screen is open (gameplay hotkeys stand down).</summary>
        public override bool IsOpen => IsBuilt;

        /// <summary>Opens the screen to write a new sign for face <paramref name="face"/> of <paramref name="anchor"/> in
        /// <paramref name="frame"/> (empty: the world; else the player's landed ship, ship-local cells); a standing sign
        /// (face 0) looks along <paramref name="dir"/>. <paramref name="style"/> is its look (#4258): 0 a wooden sign, 1..5 a
        /// holo sign starting in that colour.</summary>
        public void OpenNew(string frame, Vector3i anchor, int face, int dir, int style)
        {
            _sign = null;
            _anchor = anchor;
            _face = face;
            _dir = dir;
            _style = SignStyles.Normalize(style);
            _editable = true;
            Open(frame);
        }

        /// <summary>Opens the screen for an existing sign of <paramref name="frame"/>: read it, and change or take it down.</summary>
        public void OpenExisting(string frame, NetPoster sign)
        {
            if (sign == null)
            {
                return;
            }

            _sign = sign;
            _style = SignStyles.Normalize(sign.Style);
            _editable = Game != null && Game.Rules != null && Game.Rules.SignsAllowed && MayWriteOn(sign);
            Open(frame);
        }

        /// <summary>The owner (by the name it was put up under) and the world's admins write on a sign — the server checks
        /// it again by player id; this only spares a field the server would refuse.</summary>
        private bool MayWriteOn(NetPoster sign)
            => Game.Network?.HasAdminView == true
               || string.Equals(sign.Owner, Game.PlayerName, StringComparison.OrdinalIgnoreCase);

        private void Open(string frame)
        {
            if (IsOpen || Game == null)
            {
                return;
            }

            _frame = frame ?? string.Empty;
            _epoch = Game.WorldEpoch;
            CreateCanvasNow();
            SetMenuOwned(true); // frees the cursor and pauses control — the world itself keeps running (no WorldHold)
            Build();
            PlayOpenEffect();
            ShowPreview(_sign != null ? _sign.Text : string.Empty);
            if (_input != null && InputMap.ActiveDevice != InputDeviceKind.Gamepad)
            {
                // A focused field swallows a pad's navigation (#1198): on a pad the focus goes to the buttons, and the field
                // opens the on-screen keyboard when it is chosen.
                _input.ActivateInputField();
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
                Close(); // the world changed under the open screen: its sign is gone
                return;
            }

            if (_input != null && Time.frameCount != OpenFrame
                && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                Confirm();
                return;
            }

            if (CancelPressed())
            {
                ConsumeMenuInput(); // this Esc is consumed — don't also pop the quit prompt (#413 N1)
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
            _status = null;
            _boardFrame = null;
            _boardFill = null;
            _swatchMarks = null;
            _sign = null;
        }

        protected override void OnDestroy()
        {
            Close();
            base.OnDestroy();
        }

        private void Build()
        {
            var panel = AddModal(DialogX, DialogY, DialogW, DialogH);
            bool holo = SignStyles.IsHolo(_style);
            string title = _sign == null ? L(holo ? "ui.sign.holo_title_new" : "ui.sign.title_new") : L(holo ? "ui.sign.holo_title" : "ui.sign.title");
            var head = UiKit.AddText(panel, 32f, 22f, DialogW - 64f, 44f, title, 28, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(head);
            string sub = _sign == null ? L(holo ? "ui.sign.holo_hint" : "ui.sign.hint") : L("ui.sign.by").Replace("{0}", _sign.Owner ?? string.Empty);
            var hint = UiKit.AddText(panel, 32f, 68f, DialogW - 64f, 34f, sub, 17, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabel(hint, 12, 17);

            BuildBoard(panel);
            if (holo && _editable)
            {
                BuildSwatches(panel);
            }

            if (_editable)
            {
                _input = UiKit.AddInput(panel, 32f, InputY, DialogW - 64f, InputH, _sign?.Text ?? string.Empty, ShowPreview,
                    L("ui.sign.placeholder"), SignFormat.MaxChars, 22);
                _input.lineType = InputField.LineType.SingleLine;
            }

            _status = UiKit.AddText(panel, 32f, ButtonsY - 40f, DialogW - 64f, 34f, string.Empty, 17, UiKit.DangerCol, TextAnchor.MiddleLeft);
            UiKit.FitLabel(_status, 12, 17);
            BuildButtons(panel);
        }

        /// <summary>The board preview: planks, a darker frame, the text in the board's own lines — for a holo sign (#4258) a
        /// dark plate in a frame and text of its glow colour (<see cref="ApplyBoardLook"/>).</summary>
        private void BuildBoard(Transform panel)
        {
            _boardFrame = UiKit.AddPanel(panel, BoardX - 8f, BoardY - 8f, BoardW + 16f, BoardH + 16f, BoardFrameColour);
            _boardFill = UiKit.AddPanel(panel, BoardX, BoardY, BoardW, BoardH, BoardColour);
            _preview = UiKit.AddText(panel, BoardX + 20f, BoardY + 14f, BoardW - 40f, BoardH - 28f, string.Empty, 56, BoardTextColour,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            ApplyBoardLook();
            _preview.supportRichText = false;
            _preview.horizontalOverflow = HorizontalWrapMode.Overflow;
            _preview.resizeTextForBestFit = true;
            _preview.resizeTextMinSize = 14;
            _preview.resizeTextMaxSize = 64;
            _preview.raycastTarget = false;
        }

        private void BuildButtons(Transform panel)
        {
            float x = 32f;
            if (_editable)
            {
                string confirm = _sign == null ? L("ui.sign.put_up") : L("ui.sign.save");
                UiKit.AddTierButton(panel, x, ButtonsY, 300f, ButtonH, confirm, Confirm, ButtonTier.Primary);
                x += 316f;
            }

            if (_sign != null)
            {
                UiKit.AddTierButton(panel, x, ButtonsY, 280f, ButtonH, L("ui.sign.take_down"), TakeDown, ButtonTier.Secondary);
            }

            string cancel = _editable ? L("ui.sign.cancel") : L("ui.sign.close");
            UiKit.AddTierButton(panel, DialogW - 32f - 260f, ButtonsY, 260f, ButtonH, cancel, () =>
            {
                Game?.MarkMenuInputHandled();
                Close();
            }, ButtonTier.Quiet, "btn_back");
        }

        /// <summary>Shows <paramref name="text"/> as the board will: normalised, broken into its lines.</summary>
        private void ShowPreview(string text)
        {
            if (_preview == null)
            {
                return;
            }

            var lines = SignFormat.Wrap(text);
            var ink = InkColour();
            _preview.text = lines.Count > 0 ? string.Join("\n", lines) : L("ui.sign.empty_board");
            _preview.color = lines.Count > 0 ? ink : new Color(ink.r, ink.g, ink.b, 0.45f);
            if (_status != null)
            {
                _status.text = string.Empty;
            }
        }

        /// <summary>#4258: the five glow colours of a holo sign, a column right of the board; a white edge marks the chosen one.
        /// Plain buttons, so mouse, touch and the pad's focus all reach them.</summary>
        private void BuildSwatches(Transform panel)
        {
            _swatchMarks = new Image[SignStyles.HoloCount];
            float y = BoardY - 8f;
            for (int i = 0; i < SignStyles.HoloCount; i++)
            {
                int style = i + 1;
                _swatchMarks[i] = UiKit.AddPanel(panel, SwatchX - SwatchMark, y - SwatchMark, SwatchW + (SwatchMark * 2f),
                    SwatchH + (SwatchMark * 2f), Color.white);
                _swatchMarks[i].raycastTarget = false;
                var swatch = UiKit.AddButton(panel, SwatchX, y, SwatchW, SwatchH, string.Empty, () => PickStyle(style));
                UiKit.AddImage(swatch.transform, 10f, 9f, SwatchW - 20f, SwatchH - 18f, UiKit.SolidSprite, PosterView.HoloColour(style));
                y += SwatchH + SwatchGap;
            }

            MarkSwatch();
        }

        /// <summary>A colour button: the board preview takes the colour at once; it goes to the server with "Put up" / "Save".</summary>
        private void PickStyle(int style)
        {
            if (!IsOpen || !SignStyles.IsHolo(style))
            {
                return;
            }

            _style = style;
            MarkSwatch();
            ApplyBoardLook();
            ShowPreview(_input != null ? _input.text : _sign?.Text ?? string.Empty);
        }

        private void MarkSwatch()
        {
            if (_swatchMarks == null)
            {
                return;
            }

            for (int i = 0; i < _swatchMarks.Length; i++)
            {
                if (_swatchMarks[i] != null)
                {
                    _swatchMarks[i].enabled = i + 1 == _style;
                }
            }
        }

        /// <summary>The board preview's colours: planks and a darker frame for wood; a dark plate framed in the glow colour for
        /// a holo sign.</summary>
        private void ApplyBoardLook()
        {
            bool holo = SignStyles.IsHolo(_style);
            if (_boardFrame != null)
            {
                _boardFrame.color = holo ? PosterView.HoloColour(_style) : BoardFrameColour;
            }

            if (_boardFill != null)
            {
                _boardFill.color = holo ? HoloBoardColour : BoardColour;
            }
        }

        /// <summary>The preview's text colour: dark brown on wood, the glow colour on a holo sign.</summary>
        private Color InkColour() => SignStyles.IsHolo(_style) ? PosterView.HoloColour(_style) : BoardTextColour;

        /// <summary>"Put up" / "Save": the text goes to the server, which screens it; an empty one is refused here.</summary>
        private void Confirm()
        {
            if (!IsOpen || _input == null || Game?.Network == null)
            {
                return;
            }

            string text = SignFormat.Normalize(_input.text);
            if (text.Length == 0)
            {
                if (_status != null)
                {
                    _status.text = L("ui.sign.write_first");
                }

                return;
            }

            if (_sign == null)
            {
                Game.Network.SendPlaceSign(_frame, _anchor.X, _anchor.Y, _anchor.Z, _face, _dir, text, _style);
            }
            else if (text != _sign.Text || _style != _sign.Style)
            {
                Game.Network.SendEditSign(_frame, _sign.Id, text, _style);
            }

            Game.MarkMenuInputHandled();
            Close();
        }

        /// <summary>"Take down": the sign comes back into the inventory (the server decides whether this player may).</summary>
        private void TakeDown()
        {
            if (_sign != null)
            {
                Game?.Network?.SendRemovePoster(_frame, _sign.Id);
            }

            Game?.MarkMenuInputHandled();
            Close();
        }
    }
}
