// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Shared.Posters;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4585: a pinboard's content without a server — every operation, its limits, and the text it is stored and sent
/// as: what is written reads back the same, and anything else is refused.</summary>
public sealed class PinboardFormatTests
{
    private static Pinboard Sample()
    {
        var b = new Pinboard();
        Assert.Equal(PinboardResult.Changed, b.Add(0, 0, 1, "Find copper", "Ada"));
        Assert.Equal(PinboardResult.Changed, b.Add(5, 3, 4, "Größe: 12 × 4, \"ja\"!", "Zoë"));
        Assert.Equal(PinboardResult.Changed, b.Add(2, 1, 5, "🚀 fly", string.Empty));
        Assert.Equal(PinboardResult.Changed, b.Connect(3, 1));
        Assert.Equal(PinboardResult.Changed, b.Connect(1, 2));
        return b;
    }

    [Fact]
    public void ABoard_ReadsBackAsItWasWritten()
    {
        string text = PinboardFormat.Write(Sample());
        Assert.True(PinboardFormat.TryParse(text, out var back));
        Assert.Equal(text, PinboardFormat.Write(back));
        Assert.Equal(4, back.NextId);
        Assert.Equal(new[] { (1, 0, 0, 1, "Find copper", "Ada"), (2, 5, 3, 4, "Größe: 12 × 4, \"ja\"!", "Zoë"), (3, 2, 1, 5, "🚀 fly", string.Empty) },
            back.Notes.Select(n => (n.Id, n.Column, n.Row, n.Colour, n.Text, n.Author)));
        Assert.Equal(new[] { (1, 3), (1, 2) }, back.Strings);
    }

    [Fact]
    public void AnEmptyText_IsAnEmptyBoard_ButAUsedOneKeepsItsNextId()
    {
        Assert.Equal(string.Empty, PinboardFormat.Write(new Pinboard()));
        Assert.True(PinboardFormat.TryParse(null, out var none));
        Assert.Empty(none.Notes);

        var b = new Pinboard();
        b.Add(0, 0, 1, "x", "A");
        b.Remove(1);
        Assert.True(PinboardFormat.TryParse(PinboardFormat.Write(b), out var back));
        Assert.Equal(2, back.NextId); // the id of a removed note never comes back
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("p2\t1")]
    [InlineData("p1")]
    [InlineData("p1\t0")]
    [InlineData("p1\t1")]                                           // an untouched board is the empty text
    [InlineData("p1\t02")]                                          // another spelling of a number
    [InlineData("p1\t-2")]
    [InlineData("p1\t99999999999")]
    [InlineData("p1\t2\n")]
    [InlineData("p1\t2\nn\t1\t1\t0\t0\tA")]                         // a field short
    [InlineData("p1\t2\nn\t1\t1\t0\t0\tA\tx\ty")]                   // a field more
    [InlineData("p1\t2\nn\t1\t1\t0\t0\tA\t")]                       // no text
    [InlineData("p1\t2\nn\t1\t1\t0\t0\tA\t x")]                     // not normalised
    [InlineData("p1\t2\nn\t1\t6\t0\t0\tA\tx")]                      // no such colour
    [InlineData("p1\t2\nn\t1\t1\t6\t0\tA\tx")]                      // off the grid
    [InlineData("p1\t2\nn\t1\t1\t0\t4\tA\tx")]
    [InlineData("p1\t2\nn\t2\t1\t0\t0\tA\tx")]                      // an id not handed out yet
    [InlineData("p1\t3\nn\t2\t1\t0\t0\tA\tx\nn\t1\t1\t1\t0\tA\ty")] // ids out of order
    [InlineData("p1\t3\nn\t1\t1\t0\t0\tA\tx\nn\t2\t1\t0\t0\tA\ty")] // two notes on one place
    [InlineData("p1\t2\nn\t1\t1\t0\t0\tA\tx\ns\t1\t1")]             // tied to itself
    [InlineData("p1\t2\nn\t1\t1\t0\t0\tA\tx\ns\t1\t2")]             // tied to nothing
    [InlineData("p1\t3\nn\t1\t1\t0\t0\tA\tx\nn\t2\t1\t1\t0\tA\ty\ns\t2\t1")]           // the pair the wrong way round
    [InlineData("p1\t3\nn\t1\t1\t0\t0\tA\tx\nn\t2\t1\t1\t0\tA\ty\ns\t1\t2\ns\t1\t2")] // the same string twice
    [InlineData("p1\t2\nq\t1")]
    public void HostileText_IsRefused_AndReadsAsAnEmptyBoard(string text)
    {
        Assert.False(PinboardFormat.TryParse(text, out var board));
        Assert.Empty(board.Notes);
        Assert.Empty(board.Strings);
    }

    [Fact]
    public void TooLongTexts_AndTooManyLines_AreRefused()
    {
        string longNote = "p1\t2\nn\t1\t1\t0\t0\tA\t" + new string('x', PinboardFormat.MaxNoteChars + 1);
        Assert.False(PinboardFormat.TryParse(longNote, out _));
        string longName = "p1\t2\nn\t1\t1\t0\t0\t" + new string('x', PinboardFormat.MaxAuthorChars + 1) + "\tx";
        Assert.False(PinboardFormat.TryParse(longName, out _));
        string manyNotes = "p1\t14" + string.Concat(Enumerable.Range(1, 13).Select(i => $"\nn\t{i}\t1\t{(i - 1) % 6}\t{(i - 1) / 6}\tA\tx"));
        Assert.False(PinboardFormat.TryParse(manyNotes, out _));
        Assert.False(PinboardFormat.TryParse(new string('p', PinboardFormat.MaxChars + 1), out _));
    }

    [Fact]
    public void TheFullestBoard_FitsTheLimit()
    {
        var b = new Pinboard { NextId = PinboardFormat.MaxNoteId - PinboardFormat.MaxNotes };
        for (int i = 0; i < PinboardFormat.MaxNotes; i++)
        {
            Assert.Equal(PinboardResult.Changed, b.Add(0, 0, 1, new string('ä', PinboardFormat.MaxNoteChars), new string('ö', PinboardFormat.MaxAuthorChars)));
        }

        var ids = b.Notes.Select(n => n.Id).ToArray();
        for (int i = 0; b.Strings.Count < PinboardFormat.MaxStrings; i++)
        {
            Assert.Equal(PinboardResult.Changed, b.Connect(ids[i % 11], ids[(i % 11) + 1 + (i / 11 * ((i % 11) < 10 ? 1 : 0))]));
        }

        string text = PinboardFormat.Write(b);
        Assert.InRange(text.Length, 1000, PinboardFormat.MaxChars / 2);
        Assert.True(PinboardFormat.TryParse(text, out _));

        Assert.Equal(PinboardResult.Full, b.Add(3, 3, 1, "one more", "A"));
        Assert.Equal(PinboardResult.StringsFull, b.Connect(ids[0], ids[11]));
    }

    [Fact]
    public void ANewNoteOnATakenPlace_GoesToTheNextFreeOne()
    {
        var b = new Pinboard();
        b.Add(5, 3, 1, "last place", "A");
        b.Add(5, 3, 1, "wraps to the first", "B");
        b.Add(0, 0, 1, "and on", "C");
        Assert.Equal(new[] { (5, 3), (0, 0), (1, 0) }, b.Notes.Select(n => (n.Column, n.Row)));
    }

    [Fact]
    public void MovingANote_OntoAnother_SwapsThem_AndTheStringsStay()
    {
        var b = Sample();
        Assert.Equal(PinboardResult.Changed, b.Move(1, 5, 3));
        Assert.Equal((5, 3), (b.Note(1)!.Column, b.Note(1)!.Row));
        Assert.Equal((0, 0), (b.Note(2)!.Column, b.Note(2)!.Row));
        Assert.True(b.AreConnected(2, 1));
        Assert.Equal(PinboardResult.Same, b.Move(1, 5, 3));
        Assert.Equal(PinboardResult.Invalid, b.Move(1, 6, 0));
        Assert.Equal(PinboardResult.NoteGone, b.Move(9, 1, 1));
    }

    [Fact]
    public void ARemovedNote_TakesItsStrings_AndNothingElse()
    {
        var b = Sample();
        b.Connect(2, 3);
        Assert.Equal(PinboardResult.Changed, b.Remove(1));
        Assert.Equal(new[] { 2, 3 }, b.Notes.Select(n => n.Id));
        Assert.Equal(new[] { (2, 3) }, b.Strings);
        Assert.Equal(PinboardResult.NoteGone, b.Remove(1));
        b.Add(0, 0, 1, "new", "A");
        Assert.Null(b.Note(1));
        Assert.NotNull(b.Note(4));
    }

    [Fact]
    public void Strings_NeedTwoDifferentNotes_AndComeOffAgain()
    {
        var b = Sample();
        Assert.Equal(PinboardResult.Same, b.Connect(1, 3));
        Assert.Equal(PinboardResult.Invalid, b.Connect(2, 2));
        Assert.Equal(PinboardResult.NoteGone, b.Connect(2, 8));
        Assert.Equal(PinboardResult.Changed, b.Disconnect(3, 1));
        Assert.Equal(PinboardResult.Same, b.Disconnect(3, 1));
        Assert.Equal(new[] { (1, 2) }, b.Strings);
    }

    [Fact]
    public void WritingANote_NamesWhoeverWroteTheWords()
    {
        var b = Sample();
        Assert.Equal(PinboardResult.Changed, b.Write(1, 3, "Find copper", "Bo")); // only the colour: still Ada's words
        Assert.Equal(("Ada", 3), (b.Note(1)!.Author, b.Note(1)!.Colour));
        Assert.Equal(PinboardResult.Changed, b.Write(1, 3, "Found it", "Bo"));
        Assert.Equal("Bo", b.Note(1)!.Author);
        Assert.Equal(PinboardResult.Same, b.Write(1, 3, "Found it", "Cy"));
        Assert.Equal(PinboardResult.NoteGone, b.Write(7, 1, "x", "Cy"));
        Assert.Equal(PinboardResult.Changed, b.Write(1, 99, "Found it", "Cy")); // an unknown colour is the first one
        Assert.Equal(1, b.Note(1)!.Colour);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(-1, false)]
    public void APhotoFrameStyle_IsOneOfFour_AnythingElseIsABarePoster(int style, bool framed)
    {
        Assert.Equal(framed, PhotoFrameStyles.IsFramed(style));
        Assert.Equal(framed ? style : 0, PhotoFrameStyles.Normalize(style));
    }
}
