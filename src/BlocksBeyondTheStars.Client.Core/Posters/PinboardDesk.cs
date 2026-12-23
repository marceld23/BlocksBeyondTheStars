// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Posters;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the next pick on the board does (<see cref="PinboardDesk.Choose"/>).</summary>
    public enum PinboardMode
    {
        /// <summary>Selects the note, or the empty place for a new one.</summary>
        Pick = 0,

        /// <summary>The place the selected note goes to.</summary>
        Move,

        /// <summary>The note the selected one gets tied to (or cut loose from).</summary>
        Connect,
    }

    /// <summary>
    /// What a player does at an open pinboard (#4585), without any Unity: which place or note is selected, the draft in the
    /// text field, and the one change waiting to go to the server. The dialog draws it and forwards the clicks.
    /// <list type="bullet">
    /// <item><b>Two picks, no dragging:</b> select a note, press Move or Connect, pick the target — so mouse, touch and pad
    /// do the same.</item>
    /// <item><b>Other hands:</b> every change comes back as the whole board (<see cref="Show"/>). The selection follows its
    /// note when somebody moves it, a note somebody took off turns the draft into a new note, and words the player has
    /// typed but not saved are never replaced.</item>
    /// <item><b>Pace:</b> the server takes one change every two seconds. One change waits here until it may go
    /// (<see cref="Due"/>); the caller keeps asking even after the dialog closed, so the last click is not lost.</item>
    /// </list>
    /// </summary>
    public sealed class PinboardDesk
    {
        /// <summary>The server's pace for the poster board (2 s) plus a little for the way there.</summary>
        public const double PaceSeconds = 2.1;

        private EditPinboardIntent? _waiting;
        private double _nextAt;
        private int _addedFrom; // the board's next id when an Add left; 0: none on its way
        private string _addedDraft = string.Empty;
        private string _author = string.Empty;

        /// <summary>The board the desk is about.</summary>
        public string Frame { get; private set; } = string.Empty;

        public int PosterId { get; private set; }

        public Pinboard Board { get; private set; } = new Pinboard();

        /// <summary>Whether this player may change the board, as far as the client can tell.</summary>
        public bool MayWrite { get; private set; }

        public PinboardMode Mode { get; private set; }

        /// <summary>The selected note, 0 for a new one at <see cref="Column"/>/<see cref="Row"/>.</summary>
        public int NoteId { get; private set; }

        public int Column { get; private set; }

        public int Row { get; private set; }

        /// <summary>What the text field holds.</summary>
        public string Draft { get; set; } = string.Empty;

        /// <summary>The colour the note gets (1..<see cref="PinboardFormat.ColourCount"/>); a new note keeps the last one used.</summary>
        public int Colour { get; private set; } = 1;

        /// <summary>The selected note, or null for a new one.</summary>
        public PinNote? Selected => NoteId == 0 ? null : Board.Note(NoteId);

        /// <summary>A change still waits for its turn: the buttons that make another one rest until it went out.</summary>
        public bool Waiting => _waiting != null;

        /// <summary>A new note finds no room.</summary>
        public bool BoardFull => Board.Notes.Count >= PinboardFormat.MaxNotes;

        /// <summary>"Pin on" / "Save" would do something.</summary>
        public bool CanSave
        {
            get
            {
                string text = SignFormat.Normalize(Draft);
                if (!MayWrite || Waiting || text.Length == 0)
                {
                    return false;
                }

                return Selected is { } note ? note.Text != text || note.Colour != Colour : !BoardFull && _addedFrom == 0;
            }
        }

        /// <summary>Move, Connect and Take off need a selected note.</summary>
        public bool CanChangeNote => MayWrite && !Waiting && Selected != null;

        /// <summary>Sits down at a board. A writer starts with a new note on the first free place, a reader with the first
        /// note. A change still waiting for another board stays queued.</summary>
        public void Open(string? frame, int posterId, Pinboard? board, bool mayWrite, string? playerName)
        {
            Frame = frame ?? string.Empty;
            PosterId = posterId;
            Board = board ?? new Pinboard();
            MayWrite = mayWrite;
            Mode = PinboardMode.Pick;
            _author = PinboardFormat.NormalizeAuthor(playerName);
            _addedFrom = 0;
            if (mayWrite && !BoardFull)
            {
                SelectFirstFree();
            }
            else if (Board.Notes.Count > 0)
            {
                SelectNote(Board.Notes[0]);
            }
            else
            {
                SelectPlace(0, 0);
            }
        }

        /// <summary>The board as the server has it now.</summary>
        public void Show(Pinboard? board)
        {
            var before = Selected;
            Board = board ?? new Pinboard();
            if (_addedFrom != 0 && OwnNewNote() is { } mine)
            {
                bool typedOn = Draft != _addedDraft;
                _addedFrom = 0;
                if (NoteId == 0 && !typedOn)
                {
                    SelectNote(mine); // the note just pinned on: ready to be connected or changed
                    return;
                }
            }

            if (NoteId == 0)
            {
                return; // a new note's draft stays; a place taken meanwhile is no matter, the server finds the next one
            }

            if (Board.Note(NoteId) is not { } now)
            {
                NoteId = 0; // somebody took it off: what the field holds becomes a new note
                Mode = PinboardMode.Pick;
                return;
            }

            Column = now.Column;
            Row = now.Row;
            if (before != null && SignFormat.Normalize(Draft) == before.Text)
            {
                Draft = now.Text;
            }

            if (before != null && Colour == before.Colour)
            {
                Colour = now.Colour;
            }
        }

        /// <summary>A place was picked: selects it, or ends a move or a connection with it. True when anything changed.</summary>
        public bool Choose(int column, int row)
        {
            if (!PinboardFormat.IsPlace(column, row))
            {
                return false;
            }

            var target = Board.NoteAt(column, row);
            switch (Mode)
            {
                case PinboardMode.Move:
                    Mode = PinboardMode.Pick;
                    if (CanChangeNote && (column != Column || row != Row))
                    {
                        Queue(new EditPinboardIntent { Op = PinboardOps.Move, Note = NoteId, Column = column, Row = row });
                    }

                    return true;

                case PinboardMode.Connect:
                    if (target == null)
                    {
                        return false; // a string needs a note at its end: the mode stays
                    }

                    Mode = PinboardMode.Pick;
                    if (CanChangeNote && target.Id != NoteId)
                    {
                        int op = Board.AreConnected(NoteId, target.Id) ? PinboardOps.Disconnect : PinboardOps.Connect;
                        Queue(new EditPinboardIntent { Op = op, Note = NoteId, Other = target.Id });
                    }

                    return true;

                default:
                    if (target != null)
                    {
                        SelectNote(target);
                    }
                    else
                    {
                        bool typedNew = NoteId == 0 && Draft.Length > 0;
                        string draft = Draft;
                        SelectPlace(column, row);
                        Draft = typedNew ? draft : string.Empty; // a new note's words come along to the other place
                    }

                    return true;
            }
        }

        /// <summary>One of the five colours.</summary>
        public void PickColour(int colour)
        {
            if (PinboardFormat.IsColour(colour))
            {
                Colour = colour;
            }
        }

        /// <summary>"Pin on" / "Save": the draft becomes a new note, or the selected note's words and colour.</summary>
        public bool Save()
        {
            if (!CanSave)
            {
                return false;
            }

            string text = SignFormat.Normalize(Draft);
            Mode = PinboardMode.Pick;
            if (Selected != null)
            {
                Queue(new EditPinboardIntent { Op = PinboardOps.Write, Note = NoteId, Colour = Colour, Text = text });
                return true;
            }

            NoteId = 0;
            _addedFrom = Board.NextId;
            _addedDraft = Draft;
            Queue(new EditPinboardIntent { Op = PinboardOps.Add, Column = Column, Row = Row, Colour = Colour, Text = text });
            return true;
        }

        /// <summary>"Take note off". The field empties: the words went with the note.</summary>
        public bool Remove()
        {
            if (!CanChangeNote)
            {
                return false;
            }

            Queue(new EditPinboardIntent { Op = PinboardOps.Remove, Note = NoteId });
            SelectPlace(Column, Row);
            return true;
        }

        /// <summary>"Move" / "Connect": the next pick is the target. The same button again leaves the mode.</summary>
        public bool Begin(PinboardMode mode)
        {
            if (mode == Mode || !CanChangeNote)
            {
                return Cancel();
            }

            Mode = mode;
            return true;
        }

        /// <summary>Leaves a started move or connection; false when there was none (Esc then closes the dialog).</summary>
        public bool Cancel()
        {
            if (Mode == PinboardMode.Pick)
            {
                return false;
            }

            Mode = PinboardMode.Pick;
            return true;
        }

        /// <summary>The server refused the last change: a new note may be sent again (its words are still in the field).</summary>
        public void Refused() => _addedFrom = 0;

        /// <summary>The change to send now, or null. Asked every frame.</summary>
        public EditPinboardIntent? Due(double now)
        {
            if (_waiting == null || now < _nextAt)
            {
                return null;
            }

            var edit = _waiting;
            _waiting = null;
            _nextAt = now + PaceSeconds;
            return edit;
        }

        /// <summary>Drops the waiting change: the world changed, or the board came down.</summary>
        public void Forget()
        {
            _waiting = null;
            _addedFrom = 0;
        }

        private void Queue(EditPinboardIntent edit)
        {
            edit.Frame = Frame;
            edit.Id = PosterId;
            _waiting = edit;
        }

        /// <summary>The note an Add of this player made: newer than when it left, and under their name.</summary>
        private PinNote? OwnNewNote() => Board.Notes.Find(n => n.Id >= _addedFrom && n.Author == _author);

        private void SelectNote(PinNote note)
        {
            NoteId = note.Id;
            Column = note.Column;
            Row = note.Row;
            Draft = note.Text;
            Colour = note.Colour;
        }

        private void SelectPlace(int column, int row)
        {
            NoteId = 0;
            Column = column;
            Row = row;
            Draft = string.Empty;
        }

        private void SelectFirstFree()
        {
            for (int place = 0; place < PinboardFormat.Columns * PinboardFormat.Rows; place++)
            {
                int column = place % PinboardFormat.Columns, row = place / PinboardFormat.Columns;
                if (Board.NoteAt(column, row) == null)
                {
                    SelectPlace(column, row);
                    return;
                }
            }
        }
    }
}
