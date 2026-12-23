// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Posters;

/// <summary>One note on a pinboard (#4585).</summary>
public sealed class PinNote
{
    /// <summary>Unique on its board for good (<see cref="PinboardFormat.MaxNoteId"/>).</summary>
    public int Id { get; set; }

    /// <summary>1..<see cref="PinboardFormat.ColourCount"/>.</summary>
    public int Colour { get; set; } = 1;

    /// <summary>Its place on the grid; row 0 is the top one.</summary>
    public int Column { get; set; }

    public int Row { get; set; }

    /// <summary>Name of whoever wrote the text last — a board has many hands, so a report has to say whose words these are.</summary>
    public string Author { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;
}

/// <summary>How a change to a pinboard went.</summary>
public enum PinboardResult
{
    /// <summary>The board changed.</summary>
    Changed = 0,

    /// <summary>Nothing to do: the board already is that way.</summary>
    Same,

    /// <summary>The note is not on the board (any more).</summary>
    NoteGone,

    /// <summary>No room for another note.</summary>
    Full,

    /// <summary>No room for another string.</summary>
    StringsFull,

    /// <summary>A request no client of ours makes (a place off the grid, a note tied to itself).</summary>
    Invalid,
}

/// <summary>
/// The content of a pinboard and every way it can change (#4585). Each change is one small operation the server applies to
/// its own state, never "here is my whole board": two players at the same board cannot wipe each other's notes. So a new note
/// for a place that was taken meanwhile goes to the next free one, and a note moved onto another swaps places with it.
/// Texts and names come in screened and normalised (<see cref="SignFormat.Normalize"/>,
/// <see cref="PinboardFormat.NormalizeAuthor"/>).
/// </summary>
public sealed class Pinboard
{
    /// <summary>The id the next note gets.</summary>
    public int NextId { get; set; } = 1;

    /// <summary>The notes, ids ascending.</summary>
    public List<PinNote> Notes { get; } = new();

    /// <summary>The strings as pairs of note ids, the smaller id first.</summary>
    public List<(int A, int B)> Strings { get; } = new();

    public PinNote? Note(int id) => Notes.Find(n => n.Id == id);

    public PinNote? NoteAt(int column, int row) => Notes.Find(n => n.Column == column && n.Row == row);

    public bool AreConnected(int a, int b) => Strings.Contains(Pair(a, b));

    /// <summary>Pins a new note to the place — or, when that is taken, to the next free one in reading order.</summary>
    public PinboardResult Add(int column, int row, int colour, string text, string author)
    {
        if (!PinboardFormat.IsPlace(column, row) || text.Length == 0)
        {
            return PinboardResult.Invalid;
        }

        if (Notes.Count >= PinboardFormat.MaxNotes || NextId >= PinboardFormat.MaxNoteId)
        {
            return PinboardResult.Full;
        }

        int places = PinboardFormat.Columns * PinboardFormat.Rows;
        int place = (row * PinboardFormat.Columns) + column;
        while (NoteAt(place % PinboardFormat.Columns, place / PinboardFormat.Columns) != null)
        {
            place = (place + 1) % places; // ends: there are more places than notes
        }

        Notes.Add(new PinNote
        {
            Id = NextId++,
            Colour = PinboardFormat.NormalizeColour(colour),
            Column = place % PinboardFormat.Columns,
            Row = place / PinboardFormat.Columns,
            Author = author,
            Text = text,
        });
        return PinboardResult.Changed;
    }

    /// <summary>New words and colour for a note. A new colour alone leaves the author.</summary>
    public PinboardResult Write(int id, int colour, string text, string author)
    {
        if (text.Length == 0)
        {
            return PinboardResult.Invalid;
        }

        if (Note(id) is not { } note)
        {
            return PinboardResult.NoteGone;
        }

        int paper = PinboardFormat.NormalizeColour(colour);
        if (note.Text == text && note.Colour == paper)
        {
            return PinboardResult.Same;
        }

        note.Author = note.Text == text ? note.Author : author;
        note.Text = text;
        note.Colour = paper;
        return PinboardResult.Changed;
    }

    /// <summary>Moves a note; a note that is already there takes its old place.</summary>
    public PinboardResult Move(int id, int column, int row)
    {
        if (!PinboardFormat.IsPlace(column, row))
        {
            return PinboardResult.Invalid;
        }

        if (Note(id) is not { } note)
        {
            return PinboardResult.NoteGone;
        }

        if (note.Column == column && note.Row == row)
        {
            return PinboardResult.Same;
        }

        if (NoteAt(column, row) is { } other)
        {
            (other.Column, other.Row) = (note.Column, note.Row);
        }

        (note.Column, note.Row) = (column, row);
        return PinboardResult.Changed;
    }

    /// <summary>Takes a note off, and with it every string tied to it.</summary>
    public PinboardResult Remove(int id)
    {
        if (Notes.RemoveAll(n => n.Id == id) == 0)
        {
            return PinboardResult.NoteGone;
        }

        Strings.RemoveAll(s => s.A == id || s.B == id);
        return PinboardResult.Changed;
    }

    public PinboardResult Connect(int a, int b)
    {
        if (a == b)
        {
            return PinboardResult.Invalid;
        }

        if (Note(a) == null || Note(b) == null)
        {
            return PinboardResult.NoteGone;
        }

        if (AreConnected(a, b))
        {
            return PinboardResult.Same;
        }

        if (Strings.Count >= PinboardFormat.MaxStrings)
        {
            return PinboardResult.StringsFull;
        }

        Strings.Add(Pair(a, b));
        return PinboardResult.Changed;
    }

    public PinboardResult Disconnect(int a, int b) => Strings.Remove(Pair(a, b)) ? PinboardResult.Changed : PinboardResult.Same;

    private static (int A, int B) Pair(int a, int b) => a < b ? (a, b) : (b, a);
}
