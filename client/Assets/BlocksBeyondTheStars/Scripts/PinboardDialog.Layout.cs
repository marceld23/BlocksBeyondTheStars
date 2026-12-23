// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The pinboard screen's widgets (#4585): built once per opening, then only moved, coloured and re-labelled
    /// (<see cref="Refresh"/>) — the text field stays the same object while the board changes under it.</summary>
    public sealed partial class PinboardDialog
    {
        private const float DialogW = 1660f, DialogH = 920f;
        private const float DialogX = (1920f - DialogW) * 0.5f, DialogY = (1080f - DialogH) * 0.5f;

        /// <summary>The cork: 6 × 4 places of 180 pixels, the wall board's own 3 : 2.</summary>
        private const float CorkX = 32f, CorkY = 112f, Slot = 180f;
        private const float CorkW = Slot * PinboardFormat.Columns, CorkH = Slot * PinboardFormat.Rows;

        /// <summary>A note inside its place, and its pin.</summary>
        private const float CardW = 156f, CardH = 150f, CardDx = (Slot - CardW) * 0.5f, CardDy = (Slot - CardH) * 0.5f, PinPx = 14f, PinY = CardDy + 14f;
        private const float MarkPx = 7f, StringPx = 5f;

        /// <summary>The column on the right.</summary>
        private const float SideX = CorkX + CorkW + 32f, SideW = DialogW - SideX - 32f;
        private const float BigY = CorkY, BigH = 200f, AuthorY = 316f, HintY = 350f, HintH = 84f, InputY = 442f, InputH = 60f, ColoursY = 516f,
            SaveY = 584f, PairY = 650f, RemoveY = 716f, SideButtonH = 56f, BottomY = 848f, BottomH = 52f, Gap = 12f, SwatchH = 52f;

        private static readonly Color CorkColour = new Color(0.76f, 0.58f, 0.38f, 1f);
        private static readonly Color InkColour = new Color(0.08f, 0.05f, 0.03f, 1f); // the signs' ink
        private static readonly Color StringColour = new Color(0.77f, 0.17f, 0.17f, 1f);

        private readonly Button[] _slots = new Button[PinboardFormat.Columns * PinboardFormat.Rows];
        private readonly Image[] _cards = new Image[PinboardFormat.MaxNotes + 1]; // the last one is the new note being written
        private readonly Text[] _cardTexts = new Text[PinboardFormat.MaxNotes + 1];
        private readonly Image[] _pins = new Image[PinboardFormat.MaxNotes + 1];
        private readonly Image[] _strings = new Image[PinboardFormat.MaxStrings];
        private readonly Image[] _colourMarks = new Image[PinboardFormat.ColourCount];
        private Image _mark;
        private Image _big;
        private Text _bigText;
        private Text _author;
        private Text _hint;
        private InputField _input;
        private Button _save, _move, _connect, _remove, _takeDown;

        private void Build()
        {
            var panel = AddModal(DialogX, DialogY, DialogW, DialogH);
            var head = UiKit.AddText(panel, 32f, 22f, DialogW - 64f, 44f, L("ui.pinboard.title"), 28, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(head);
            var by = UiKit.AddText(panel, 32f, 66f, DialogW - 64f, 34f, L("ui.sign.by").Replace("{0}", _entry.Owner ?? string.Empty), 17, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabel(by, 12, 17);

            BuildCork(panel);
            BuildSide(panel);
            _takeDown = UiKit.AddTierButton(panel, CorkX, BottomY, 460f, BottomH, L("ui.pinboard.take_down"), TakeDown, ButtonTier.Quiet);
            UiKit.AddTierButton(panel, DialogW - 32f - 260f, BottomY, 260f, BottomH, L("ui.sign.close"), () =>
            {
                Game?.MarkMenuInputHandled();
                Close();
            }, ButtonTier.Quiet, "btn_back");
        }

        /// <summary>The places (buttons, cork-coloured, so hover and the pad's focus light them up), then on top of them —
        /// never in the way of a click — the mark, the notes, the strings and the pins.</summary>
        private void BuildCork(Transform panel)
        {
            var cork = UiKit.AddPanel(panel, CorkX, CorkY, CorkW, CorkH, new Color(0.38f, 0.25f, 0.13f, 1f)).transform;
            for (int i = 0; i < _slots.Length; i++)
            {
                int column = i % PinboardFormat.Columns, row = i / PinboardFormat.Columns;
                _slots[i] = UiKit.AddButton(cork, column * Slot, row * Slot, Slot, Slot, string.Empty, () => ChoosePlace(column, row));
                _slots[i].GetComponent<Image>().color = CorkColour;
            }

            _mark = Solid(cork, UiKit.Cyan);
            for (int i = 0; i < _cards.Length; i++)
            {
                _cards[i] = Solid(cork, Color.white);
                _cardTexts[i] = NoteText(_cards[i].transform, 8f, 30f, CardW - 16f, CardH - 36f, 11, 24);
            }

            for (int i = 0; i < _strings.Length; i++)
            {
                _strings[i] = Solid(cork, StringColour);
            }

            for (int i = 0; i < _pins.Length; i++)
            {
                _pins[i] = Solid(cork, StringColour);
            }
        }

        private void BuildSide(Transform panel)
        {
            _big = UiKit.AddImage(panel, SideX, BigY, SideW, BigH, UiKit.SolidSprite, Color.white);
            _big.raycastTarget = false;
            _bigText = NoteText(_big.transform, 18f, 14f, SideW - 36f, BigH - 28f, 14, 36);
            _author = UiKit.AddText(panel, SideX, AuthorY, SideW, 30f, string.Empty, 17, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabel(_author, 12, 17);
            _hint = UiKit.AddText(panel, SideX, HintY, SideW, HintH, string.Empty, 18, UiKit.TextCol, TextAnchor.UpperLeft);
            UiKit.FitLabel(_hint, 12, 18);
            if (!_desk.MayWrite)
            {
                return;
            }

            _input = UiKit.AddInput(panel, SideX, InputY, SideW, InputH, _desk.Draft, OnDraft, L("ui.pinboard.placeholder"), PinboardFormat.MaxNoteChars, 22);
            _input.lineType = InputField.LineType.SingleLine;
            float pitch = (SideW + Gap) / PinboardFormat.ColourCount, swatchW = pitch - Gap;
            for (int i = 0; i < PinboardFormat.ColourCount; i++)
            {
                int colour = i + 1;
                float x = SideX + (i * pitch);
                _colourMarks[i] = UiKit.AddImage(panel, x - 4f, ColoursY - 4f, swatchW + 8f, SwatchH + 8f, UiKit.SolidSprite, Color.white);
                _colourMarks[i].raycastTarget = false;
                var swatch = UiKit.AddButton(panel, x, ColoursY, swatchW, SwatchH, string.Empty, () => PickColour(colour));
                var patch = UiKit.AddImage(swatch.transform, 8f, 8f, swatchW - 16f, SwatchH - 16f, UiKit.SolidSprite, NoteColour(colour));
                patch.raycastTarget = false;
            }

            float half = (SideW - Gap) * 0.5f;
            _save = UiKit.AddButton(panel, SideX, SaveY, SideW, SideButtonH, L("ui.pinboard.pin_on"), Save);
            _move = UiKit.AddButton(panel, SideX, PairY, half, SideButtonH, L("ui.pinboard.move"), () => Begin(PinboardMode.Move));
            _connect = UiKit.AddButton(panel, SideX + half + Gap, PairY, half, SideButtonH, L("ui.pinboard.connect"), () => Begin(PinboardMode.Connect));
            _remove = UiKit.AddButton(panel, SideX, RemoveY, SideW, SideButtonH, L("ui.pinboard.remove"), RemoveNote);
        }

        private static Image Solid(Transform parent, Color colour)
        {
            var image = UiKit.AddImage(parent, 0f, 0f, 1f, 1f, UiKit.SolidSprite, colour);
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        /// <summary>A player's words on paper: plain text (no markup), as big as they fit.</summary>
        private static Text NoteText(Transform parent, float x, float y, float w, float h, int min, int max)
        {
            var text = UiKit.AddText(parent, x, y, w, h, string.Empty, max, InkColour, TextAnchor.MiddleCenter, FontStyle.Bold);
            text.supportRichText = false;
            text.raycastTarget = false;
            UiKit.FitLabel(text, min, max);
            return text;
        }

        private static Color NoteColour(int colour) => PosterView.RgbColour(PinboardFormat.ColourRgb(colour));

        private Button SlotButton(int column, int row) => _slots[(row * PinboardFormat.Columns) + column];

        // ------------------------------------------------------------------ showing the desk

        /// <summary>Shows the desk as it is now, in the widgets that are there.</summary>
        private void Refresh()
        {
            if (!IsOpen || _mark == null)
            {
                return;
            }

            _shownWaiting = _desk.Waiting;
            ShowCork();
            ShowSide();
            Label(_takeDown, _takeDownArmed ? "ui.pinboard.take_down_sure" : "ui.pinboard.take_down");
            UiKit.StyleTier(_takeDown, _takeDownArmed ? ButtonTier.Danger : ButtonTier.Quiet);
        }

        private void ShowCork()
        {
            var board = _desk.Board;
            for (int i = 0; i < PinboardFormat.MaxNotes; i++)
            {
                var note = i < board.Notes.Count ? board.Notes[i] : null;
                ShowCard(i, note != null, note?.Column ?? 0, note?.Row ?? 0, note?.Colour ?? 1, note?.Text ?? string.Empty, 1f);
            }

            // The new note as it will hang there: see-through until it is pinned on.
            bool writing = _desk.MayWrite && _desk.Selected == null && !_desk.BoardFull && board.NoteAt(_desk.Column, _desk.Row) == null;
            ShowCard(PinboardFormat.MaxNotes, writing, _desk.Column, _desk.Row, _desk.Colour, SignFormat.Normalize(_desk.Draft), 0.55f);

            _mark.enabled = true;
            UiKit.Place(_mark.gameObject, (_desk.Column * Slot) + CardDx - MarkPx, (_desk.Row * Slot) + CardDy - MarkPx, CardW + (2f * MarkPx), CardH + (2f * MarkPx));
            for (int i = 0; i < _strings.Length; i++)
            {
                _strings[i].enabled = i < board.Strings.Count;
                if (i < board.Strings.Count)
                {
                    var (a, b) = board.Strings[i];
                    ShowString(_strings[i], PinAt(board.Note(a)), PinAt(board.Note(b)));
                }
            }
        }

        private void ShowCard(int index, bool shown, int column, int row, int colour, string text, float alpha)
        {
            _cards[index].enabled = shown;
            _cardTexts[index].enabled = shown;
            _pins[index].enabled = shown && alpha >= 1f;
            if (!shown)
            {
                return;
            }

            float x = column * Slot, y = row * Slot;
            UiKit.Place(_cards[index].gameObject, x + CardDx, y + CardDy, CardW, CardH);
            UiKit.Place(_pins[index].gameObject, x + ((Slot - PinPx) * 0.5f), y + PinY - (PinPx * 0.5f), PinPx, PinPx);
            var paper = NoteColour(colour);
            paper.a = alpha;
            _cards[index].color = paper;
            _cardTexts[index].text = text;
        }

        /// <summary>A note's pin on the cork, y downwards.</summary>
        private static Vector2 PinAt(PinNote note) => new Vector2((note.Column + 0.5f) * Slot, (note.Row * Slot) + PinY);

        /// <summary>A string: a thin bar turned around the middle between the two pins.</summary>
        private static void ShowString(Image bar, Vector2 from, Vector2 to)
        {
            var d = to - from;
            var middle = (from + to) * 0.5f;
            var rt = bar.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(d.magnitude, StringPx);
            rt.anchoredPosition = new Vector2(middle.x, -middle.y);
            rt.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        private void ShowSide()
        {
            var note = _desk.Selected;
            _big.color = NoteColour(_desk.MayWrite || note == null ? _desk.Colour : note.Colour);
            _bigText.text = _desk.MayWrite ? SignFormat.Normalize(_desk.Draft) : note?.Text ?? string.Empty;
            _big.enabled = _desk.MayWrite || note != null;
            _author.text = note != null ? L("ui.pinboard.by").Replace("{0}", note.Author) : _desk.MayWrite ? L("ui.pinboard.new_note") : string.Empty;
            bool refused = _refusal.Length > 0;
            _hint.text = refused ? _refusal : L(HintKey(note));
            _hint.color = refused ? UiKit.DangerCol : UiKit.TextCol;
            if (_input == null)
            {
                return;
            }

            if (_input.text != _desk.Draft)
            {
                _input.SetTextWithoutNotify(_desk.Draft);
            }

            for (int i = 0; i < _colourMarks.Length; i++)
            {
                _colourMarks[i].enabled = i + 1 == _desk.Colour;
            }

            Label(_save, note == null ? "ui.pinboard.pin_on" : "ui.pinboard.save");
            UiKit.StyleTier(_save, _desk.CanSave ? ButtonTier.Primary : ButtonTier.Quiet);
            ShowMode(_move, PinboardMode.Move, "ui.pinboard.move");
            ShowMode(_connect, PinboardMode.Connect, "ui.pinboard.connect");
            UiKit.StyleTier(_remove, _desk.CanChangeNote ? ButtonTier.Secondary : ButtonTier.Quiet);
        }

        /// <summary>Move and Connect: "Never mind" while their target is being picked. A button that does nothing right now is
        /// drawn quiet rather than switched off — a pad's focus on it must not vanish.</summary>
        private void ShowMode(Button button, PinboardMode mode, string key)
        {
            bool active = _desk.Mode == mode;
            Label(button, active ? "ui.pinboard.back" : key);
            UiKit.StyleTier(button, active ? ButtonTier.Primary : _desk.CanChangeNote ? ButtonTier.Secondary : ButtonTier.Quiet);
        }

        private string HintKey(PinNote note)
        {
            if (!_desk.MayWrite)
            {
                return "ui.pinboard.hint_read";
            }

            if (_desk.Waiting)
            {
                return "ui.pinboard.wait";
            }

            return _desk.Mode switch
            {
                PinboardMode.Move => "ui.pinboard.hint_move",
                PinboardMode.Connect => "ui.pinboard.hint_connect",
                _ => note != null ? "ui.pinboard.hint_note" : _desk.BoardFull ? "ui.pinboard.board_full" : "ui.pinboard.hint_new",
            };
        }

        private void Label(Button button, string key)
        {
            var text = button.GetComponentInChildren<Text>(true);
            if (text != null)
            {
                text.text = L(key);
            }
        }

        /// <summary>Forgets the widgets of the closed screen (its canvas is destroyed).</summary>
        private void ForgetWidgets()
        {
            System.Array.Clear(_slots, 0, _slots.Length);
            System.Array.Clear(_cards, 0, _cards.Length);
            System.Array.Clear(_cardTexts, 0, _cardTexts.Length);
            System.Array.Clear(_pins, 0, _pins.Length);
            System.Array.Clear(_strings, 0, _strings.Length);
            System.Array.Clear(_colourMarks, 0, _colourMarks.Length);
            _mark = null;
            _big = null;
            _bigText = null;
            _author = null;
            _hint = null;
            _input = null;
            _save = _move = _connect = _remove = _takeDown = null;
        }
    }
}
