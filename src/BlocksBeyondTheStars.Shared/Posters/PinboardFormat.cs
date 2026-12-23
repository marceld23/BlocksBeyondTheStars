// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;

namespace BlocksBeyondTheStars.Shared.Posters;

/// <summary>
/// The one place that knows a pinboard's shape and how its content is written (#4585): a cork board of
/// <see cref="Width"/> × <see cref="Height"/> block faces on a wall, with up to <see cref="MaxNotes"/> notes on a grid of
/// <see cref="Columns"/> × <see cref="Rows"/> places and up to <see cref="MaxStrings"/> strings between them. The content
/// lives in the board entry's text (the column and the wire field signs use), so there is no new column and no new list.
/// <para>
/// <b>The text.</b> Lines separated by a line feed, fields by a tab — neither can occur in a normalised note text:
/// </para>
/// <code>
/// p1 &lt;next note id&gt;
/// n &lt;id&gt; &lt;colour&gt; &lt;column&gt; &lt;row&gt; &lt;author&gt; &lt;text&gt;     (one line per note, ids ascending)
/// s &lt;note id&gt; &lt;note id&gt;                               (one line per string, the smaller id first)
/// </code>
/// <para>An empty text is an empty board. <see cref="TryParse"/> takes exactly what <see cref="Write"/> writes and nothing
/// else: limits, ids, places, colours, normalised texts, and byte for byte the same spelling.</para>
/// </summary>
public static class PinboardFormat
{
    /// <summary>Size in block faces.</summary>
    public const int Width = 3, Height = 2;

    public const int MaxNotes = 12;
    public const int MaxStrings = 16;

    /// <summary>Most characters of a note's text (a sign's length, and normalised like one).</summary>
    public const int MaxNoteChars = SignFormat.MaxChars;

    /// <summary>Most characters kept of the name of whoever wrote a note.</summary>
    public const int MaxAuthorChars = 32;

    /// <summary>The places a note can be pinned to: column 0 at the left, row 0 at the top. Twice as many as notes, so a
    /// full board can still be rearranged.</summary>
    public const int Columns = 6, Rows = 4;

    /// <summary>The note colours, 1..<see cref="ColourCount"/>.</summary>
    public const int ColourCount = 5;

    /// <summary>Longest text <see cref="TryParse"/> looks at — well above the longest board <see cref="Write"/> can make.</summary>
    public const int MaxChars = 4096;

    /// <summary>Note ids are handed out once and never again, so an edit of a removed note cannot hit a newer one.</summary>
    public const int MaxNoteId = 1_000_000_000;

    private const string Version = "p1";

    /// <summary>Yellow, pink, blue, green, orange as 0xRRGGBB.</summary>
    private static readonly int[] Colours = { 0xFFE66B, 0xFF9EC4, 0x8FD0FF, 0xA6E88A, 0xFFB45E };

    public static bool IsColour(int colour) => colour >= 1 && colour <= ColourCount;

    /// <summary>A known colour stays, anything else is the first one.</summary>
    public static int NormalizeColour(int colour) => IsColour(colour) ? colour : 1;

    /// <summary>A note's paper as 0xRRGGBB.</summary>
    public static int ColourRgb(int colour) => Colours[NormalizeColour(colour) - 1];

    public static bool IsPlace(int column, int row) => column >= 0 && column < Columns && row >= 0 && row < Rows;

    /// <summary>Whether a board entry has a pinboard's shape: on a wall face, 3 × 2.</summary>
    public static bool IsShape(int face, int w, int h) => PosterFormat.IsWallFace(face) && w == Width && h == Height;

    /// <summary>An author's name as a board keeps it: one line, at most <see cref="MaxAuthorChars"/> characters.</summary>
    public static string NormalizeAuthor(string? name)
    {
        string clean = SignFormat.Normalize(name);
        if (clean.Length <= MaxAuthorChars)
        {
            return clean;
        }

        int cut = char.IsHighSurrogate(clean[MaxAuthorChars - 1]) ? MaxAuthorChars - 1 : MaxAuthorChars;
        return clean.Substring(0, cut).TrimEnd();
    }

    /// <summary>The content as text; an untouched board is the empty text.</summary>
    public static string Write(Pinboard board)
    {
        if (board.NextId == 1 && board.Notes.Count == 0)
        {
            return string.Empty;
        }

        var sb = new System.Text.StringBuilder();
        sb.Append(Version).Append('\t').Append(Number(board.NextId));
        foreach (var n in board.Notes)
        {
            sb.Append("\nn\t").Append(Number(n.Id)).Append('\t').Append(Number(n.Colour)).Append('\t').Append(Number(n.Column))
                .Append('\t').Append(Number(n.Row)).Append('\t').Append(n.Author).Append('\t').Append(n.Text);
        }

        foreach (var (a, b) in board.Strings)
        {
            sb.Append("\ns\t").Append(Number(a)).Append('\t').Append(Number(b));
        }

        return sb.ToString();
    }

    /// <summary>Reads a board's text. False — and an empty board — for anything <see cref="Write"/> would not have written.</summary>
    public static bool TryParse(string? text, out Pinboard board)
    {
        board = new Pinboard();
        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        if (text.Length > MaxChars || !TryRead(text, board) || Write(board) != text)
        {
            board = new Pinboard();
            return false;
        }

        return true;
    }

    private static bool TryRead(string text, Pinboard board)
    {
        string[] lines = text.Split('\n');
        string[] head = lines[0].Split('\t');
        if (head.Length != 2 || head[0] != Version || !TryNumber(head[1], out int next) || next < 1)
        {
            return false;
        }

        board.NextId = next;
        for (int i = 1; i < lines.Length; i++)
        {
            string[] f = lines[i].Split('\t');
            bool ok = f[0] switch
            {
                "n" => board.Strings.Count == 0 && TryReadNote(f, board),
                "s" => TryReadString(f, board),
                _ => false,
            };
            if (!ok)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryReadNote(string[] f, Pinboard board)
    {
        if (f.Length != 7 || board.Notes.Count >= MaxNotes || !TryNumber(f[1], out int id) || !TryNumber(f[2], out int colour)
            || !TryNumber(f[3], out int column) || !TryNumber(f[4], out int row))
        {
            return false;
        }

        int last = board.Notes.Count > 0 ? board.Notes[board.Notes.Count - 1].Id : 0;
        bool ok = id > last && id < board.NextId && IsColour(colour) && IsPlace(column, row) && board.NoteAt(column, row) == null
                  && NormalizeAuthor(f[5]) == f[5] && f[6].Length > 0 && SignFormat.Normalize(f[6]) == f[6];
        if (ok)
        {
            board.Notes.Add(new PinNote { Id = id, Colour = colour, Column = column, Row = row, Author = f[5], Text = f[6] });
        }

        return ok;
    }

    private static bool TryReadString(string[] f, Pinboard board)
    {
        if (f.Length != 3 || board.Strings.Count >= MaxStrings || !TryNumber(f[1], out int a) || !TryNumber(f[2], out int b)
            || a >= b || board.Note(a) == null || board.Note(b) == null || board.AreConnected(a, b))
        {
            return false;
        }

        board.Strings.Add((a, b));
        return true;
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool TryNumber(string text, out int value)
        => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= MaxNoteId;
}
