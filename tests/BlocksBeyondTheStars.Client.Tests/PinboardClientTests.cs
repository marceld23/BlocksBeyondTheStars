// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4585 — the client's half of the pinboard: the aim finds it on every face it covers, E at one is an aimed thing of its
/// own, and <see cref="PinboardDesk"/> turns picks into one change at a time while other players change the same board.
/// </summary>
public sealed class PinboardClientTests
{
    private const int Circumference = 6000;

    private static Pinboard Board(params (int Column, int Row, string Text, string Author)[] notes)
    {
        var b = new Pinboard();
        foreach (var (column, row, text, author) in notes)
        {
            b.Add(column, row, 2, text, author);
        }

        return b;
    }

    /// <summary>The board as it comes back from the server: parsed anew, never the same object.</summary>
    private static Pinboard Sent(Pinboard board)
    {
        Assert.True(PinboardFormat.TryParse(PinboardFormat.Write(board), out var copy));
        return copy;
    }

    private static PinboardDesk Desk(Pinboard board, bool mayWrite = true)
    {
        var desk = new PinboardDesk();
        desk.Open(string.Empty, 7, Sent(board), mayWrite, "Ada");
        return desk;
    }

    // ---------------------------------------------------------------- finding it

    [Fact]
    public void ThePinboard_IsFoundOnEveryFaceItCovers()
    {
        var store = new ClientPosters();
        var entry = new NetPoster { Id = 3, X = 10, Y = 5, Z = 20, Face = 3, W = 3, H = 2, Kind = PosterKinds.Pinboard };
        store.Apply(new PosterAdded { Poster = entry });
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                var cell = PosterGeometry.Backing(new Vector3i(10, 5, 20), 3, i, j);
                Assert.True(store.TryFindOnWall(ClientPosters.WorldFrame, cell, 3, Circumference, out var found));
                Assert.Equal(3, found.Id);
            }
        }

        Assert.False(store.TryFindOnWall(ClientPosters.WorldFrame, new Vector3i(10, 7, 20), 3, Circumference, out _));
        Assert.False(store.TryFindOnWall(ClientPosters.WorldFrame, new Vector3i(10, 5, 20), 2, Circumference, out _));
    }

    [Fact]
    public void E_OpensThePinboard_BehindWhatStandsInFront_AndBeforeWhatIsOnlyNear()
    {
        var f = new InteractFacts { AimedPinboard = true, TalkNear = true };
        Assert.Equal(InteractKind.AimedPinboard, InteractResolver.Resolve(f));
        Assert.True(InteractResolver.IsAimed(InteractKind.AimedPinboard));
        f.AimedItemFrame = true;
        Assert.Equal(InteractKind.AimedItemFrame, InteractResolver.Resolve(f));
        f.Clear();
        Assert.Equal(InteractKind.None, InteractResolver.Resolve(f));
    }

    // ---------------------------------------------------------------- the desk

    [Fact]
    public void AWriterStartsOnTheFirstFreePlace_AReaderOnTheFirstNote()
    {
        var board = Board((0, 0, "one", "Bo"), (1, 0, "two", "Bo"));
        var writer = Desk(board);
        Assert.Equal((2, 0, 0), (writer.Column, writer.Row, writer.NoteId));
        Assert.False(writer.CanSave);

        var reader = Desk(board, mayWrite: false);
        Assert.Equal((1, "one"), (reader.NoteId, reader.Draft));
        reader.Draft = "changed";
        Assert.False(reader.CanSave);
        Assert.False(reader.Begin(PinboardMode.Move));
        Assert.True(reader.Choose(1, 0));
        Assert.Equal("two", reader.Draft);
        Assert.Null(reader.Due(0));
    }

    [Fact]
    public void ANewNote_IsPinnedOn_AndSelectedOnceItIsThere()
    {
        var board = Board((0, 0, "theirs", "Bo"));
        var desk = Desk(board);
        desk.Choose(4, 2);
        desk.Draft = "  Find   copper ";
        desk.PickColour(5);
        Assert.True(desk.Save());
        var edit = desk.Due(100)!;
        Assert.Equal((7, PinboardOps.Add, 4, 2, 5, "Find copper"), (edit.Id, edit.Op, edit.Column, edit.Row, edit.Colour, edit.Text));
        Assert.False(desk.CanSave); // not twice

        board.Add(4, 2, 1, "Bo was faster", "Bo"); // another hand on the same place first
        desk.Show(Sent(board));
        Assert.Equal((0, "  Find   copper "), (desk.NoteId, desk.Draft));
        board.Add(4, 2, 5, "Find copper", "Ada");
        desk.Show(Sent(board));
        Assert.Equal((3, 5, 2, "Find copper"), (desk.NoteId, desk.Column, desk.Row, desk.Draft));
    }

    [Fact]
    public void ARefusedNote_KeepsItsWords_AndCanBeSentAgain()
    {
        var desk = Desk(new Pinboard());
        desk.Draft = "again";
        Assert.True(desk.Save());
        Assert.NotNull(desk.Due(0));
        Assert.False(desk.CanSave);
        desk.Refused();
        Assert.Equal("again", desk.Draft);
        Assert.True(desk.Save());
    }

    [Fact]
    public void OneChangeWaits_UntilTheServersPaceAllowsIt()
    {
        var desk = Desk(Board((0, 0, "a", "Bo"), (1, 0, "b", "Bo"), (2, 0, "c", "Bo")));
        desk.Choose(0, 0);
        Assert.True(desk.Begin(PinboardMode.Connect));
        desk.Choose(1, 0);
        Assert.NotNull(desk.Due(10));

        Assert.True(desk.Begin(PinboardMode.Connect));
        desk.Choose(2, 0);
        Assert.True(desk.Waiting);
        Assert.False(desk.CanChangeNote);
        Assert.False(desk.Remove());
        Assert.Null(desk.Due(11));
        var second = desk.Due(10 + PinboardDesk.PaceSeconds)!;
        Assert.Equal((PinboardOps.Connect, 1, 3), (second.Op, second.Note, second.Other));
        Assert.False(desk.Waiting);

        desk.Remove();
        desk.Forget();
        Assert.Null(desk.Due(1000));
    }

    [Fact]
    public void ConnectingTwice_CutsTheString_AndAnEmptyPlaceIsNoTarget()
    {
        var board = Board((0, 0, "a", "Bo"), (1, 0, "b", "Bo"));
        board.Connect(1, 2);
        var desk = Desk(board);
        desk.Choose(1, 0);
        desk.Begin(PinboardMode.Connect);
        Assert.False(desk.Choose(5, 3));
        Assert.Equal(PinboardMode.Connect, desk.Mode);
        Assert.True(desk.Choose(0, 0));
        Assert.Equal((PinboardOps.Disconnect, 2, 1), (desk.Due(0)!.Op, 2, 1));
        Assert.Equal(PinboardMode.Pick, desk.Mode);

        desk.Begin(PinboardMode.Connect);
        desk.Choose(1, 0); // the note itself: nothing to send
        Assert.False(desk.Waiting);
    }

    [Fact]
    public void Moving_TakesTwoPicks_AndEscLeavesIt()
    {
        var board = Board((0, 0, "a", "Bo"));
        var desk = Desk(board);
        Assert.False(desk.Begin(PinboardMode.Move)); // no note selected
        desk.Choose(0, 0);
        Assert.True(desk.Begin(PinboardMode.Move));
        Assert.True(desk.Cancel());
        Assert.False(desk.Cancel()); // now Esc closes the screen

        desk.Begin(PinboardMode.Move);
        desk.Choose(3, 3);
        var edit = desk.Due(0)!;
        Assert.Equal((PinboardOps.Move, 1, 3, 3), (edit.Op, edit.Note, edit.Column, edit.Row));
        board.Move(1, 3, 3);
        desk.Show(Sent(board));
        Assert.Equal((1, 3, 3), (desk.NoteId, desk.Column, desk.Row)); // the selection goes along
    }

    [Fact]
    public void WhatOthersDo_NeverTakesTypedWordsAway()
    {
        var board = Board((0, 0, "old", "Bo"));
        var desk = Desk(board);
        desk.Choose(0, 0);
        board.Write(1, 3, "newer", "Cy");
        desk.Show(Sent(board));
        Assert.Equal(("newer", 3), (desk.Draft, desk.Colour)); // nothing typed yet: the field follows

        desk.Draft = "my words";
        board.Write(1, 4, "newest", "Cy");
        desk.Show(Sent(board));
        Assert.Equal("my words", desk.Draft);

        board.Remove(1);
        desk.Show(Sent(board));
        Assert.Equal((0, "my words"), (desk.NoteId, desk.Draft)); // the note is gone: the words become a new one
        Assert.True(desk.Save());
        Assert.Equal(PinboardOps.Add, desk.Due(0)!.Op);
    }

    [Fact]
    public void OnAFullBoard_NoNewNoteCanBeSaved_ButNotesCanBeChanged()
    {
        var board = new Pinboard();
        for (int i = 0; i < PinboardFormat.MaxNotes; i++)
        {
            board.Add(0, 0, 1, "n" + i, "Bo");
        }

        var desk = Desk(board);
        Assert.Equal(1, desk.NoteId);
        desk.Choose(5, 3);
        desk.Draft = "one more";
        Assert.False(desk.CanSave);
        desk.Choose(0, 0);
        desk.PickColour(4); // a colour alone is a change
        Assert.True(desk.CanSave);
    }

    [Fact]
    public void TheWords_OfANewNote_ComeAlongToAnotherPlace()
    {
        var desk = Desk(Board((0, 0, "a", "Bo")));
        desk.Draft = "hello";
        desk.Choose(5, 3);
        Assert.Equal(("hello", 5, 3), (desk.Draft, desk.Column, desk.Row));
        desk.Choose(0, 0);
        desk.Choose(5, 3);
        Assert.Equal(string.Empty, desk.Draft); // the words of the note stay with the note
    }
}
