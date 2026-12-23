// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4584/#4585: photo frames and pinboards in the world — the arena of <see cref="SignTests"/> with a longer stone wall. A
/// photo frame is a poster with a frame style and its own item; a pinboard is the board's fifth kind, 3 × 2, whose notes
/// everybody who may put up a sign there can change, one operation at a time.
/// </summary>
public sealed class PinboardTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private const int Cx = NpcLifeWorld.Cx, Cz = NpcLifeWorld.Cz;
    private const int WallX = Cx + 3;
    private const int West = 3; // the wall face toward −X; the anchor is the viewer's bottom-left cell

    private static NpcLifeWorld Arena(string name)
    {
        var w = new NpcLifeWorld(Content, name);
        for (int z = Cz - 8; z <= Cz + 8; z++)
        {
            for (int y = 0; y < 3; y++)
            {
                w.Set(WallX, w.Feet + y, z, "stone");
            }
        }

        Stand(w.Player, w, Cz);
        w.Player.State.Inventory.Add(SvGameServer.PinboardItem, 2, 16);
        w.Player.State.Inventory.Add(SvGameServer.PhotoFrameItem, 1, 16);
        for (int i = 0; i < 3; i++)
        {
            w.Server.Tick(0.05);
        }

        return w;
    }

    private static void Stand(PlayerSession who, NpcLifeWorld w, int z) => who.State.Position = new Vector3f(WallX - 1.5f, w.Feet, z + 0.5f);

    private static PlacePosterIntent Board(NpcLifeWorld w, int z = Cz) => new()
    {
        X = WallX,
        Y = w.Feet,
        Z = z,
        Face = West,
        W = PinboardFormat.Width,
        H = PinboardFormat.Height,
        Kind = PosterKinds.Pinboard,
        Text = "ignored",
    };

    private static PlacePosterIntent Photo(NpcLifeWorld w, int style, int z = Cz) => new()
    {
        X = WallX,
        Y = w.Feet,
        Z = z,
        Face = West,
        W = 1,
        H = 1,
        Style = style,
        Palette = PosterFormatTests.Palette(),
        Pixels = PosterFormatTests.Pixels(1, 1),
    };

    private static string? Put(NpcLifeWorld w, PlayerSession who, PlacePosterIntent intent)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextPosterAt = 0;
        w.Server.PlacePosterForTest(who, intent);
        return LastRefusal(w, who, before);
    }

    private static string? Edit(NpcLifeWorld w, PlayerSession who, EditPinboardIntent edit, bool paced = false)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextPosterAt = paced ? who.Throttles.NextPosterAt : 0;
        w.Server.EditPinboardForTest(who, edit);
        return LastRefusal(w, who, before);
    }

    private static EditPinboardIntent Add(int id, string text, int column = 0, int row = 0, int colour = 1)
        => new() { Id = id, Op = PinboardOps.Add, Column = column, Row = row, Colour = colour, Text = text };

    private static string? TakeDown(NpcLifeWorld w, PlayerSession who, int id)
    {
        int before = w.Transport.Sent.Count;
        w.Server.RemovePosterForTest(who, new RemovePosterIntent { Id = id });
        return LastRefusal(w, who, before);
    }

    private static string? LastRefusal(NpcLifeWorld w, PlayerSession who, int before)
        => w.Transport.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;

    private static StoredPoster Hung(NpcLifeWorld w) => Assert.Single(w.Server.WorldPostersForTest());

    private static Pinboard Notes(NpcLifeWorld w)
    {
        Assert.True(PinboardFormat.TryParse(Hung(w).Text, out var board));
        return board;
    }

    private static int Items(PlayerSession who, string item) => who.State.Inventory.CountOf(item);

    private static int Dropped(NpcLifeWorld w, string item)
        => w.Server.DropPackets.Sum(d => d.Items.Where(s => s.Item == item).Sum(s => s.Count));

    /// <summary>The arena with one empty pinboard on the wall and a second, ordinary player beside its owner.</summary>
    private static (NpcLifeWorld World, PlayerSession Other, int Id) WithBoard(string name)
    {
        var w = Arena(name);
        var other = w.Server.AddLocalPlayer("Bo");
        other.State.Role = PlayerRole.Player;
        Stand(other, w, Cz + 1);
        w.Server.Tick(0.05);
        Assert.Null(Put(w, w.Player, Board(w)));
        return (w, other, Hung(w).Id);
    }

    // ---------------------------------------------------------------- photo frames (#4584)

    [Theory]
    [InlineData(PhotoFrameStyles.Wood)]
    [InlineData(PhotoFrameStyles.Brass)]
    [InlineData(PhotoFrameStyles.DarkMetal)]
    [InlineData(PhotoFrameStyles.White)]
    public void APhotoFrame_TakesItsOwnItem_KeepsItsFrame_AndGivesTheFrameBack(int style)
    {
        using var w = Arena("photo_frame_" + style);
        var p = w.Player;
        Assert.Null(Put(w, p, Photo(w, style)));
        Assert.Equal((PosterKinds.Picture, style, 0), (Hung(w).Kind, Hung(w).Style, Items(p, SvGameServer.PhotoFrameItem)));
        Assert.Contains(w.Transport.To<PosterAdded>(p), a => a.Poster.Style == style && a.Poster.Pixels.Length > 0);

        w.Restart();
        Assert.Equal(style, Hung(w).Style);

        Assert.Null(TakeDown(w, w.Player, Hung(w).Id));
        Assert.Equal((1, 0), (Items(w.Player, SvGameServer.PhotoFrameItem), Items(w.Player, "poster")));
        Assert.Empty(w.Server.WorldPostersForTest());
    }

    [Fact]
    public void AFrameNeedsAFrame_ABarePosterABlankPoster_AndAnUnknownStyleIsABarePoster()
    {
        using var w = Arena("photo_frame_items");
        var p = w.Player;
        Assert.Equal("@srv.poster.no_item", Put(w, p, Photo(w, PhotoFrameStyles.None)));
        Assert.Equal("@srv.poster.no_item", Put(w, p, Photo(w, 77)));
        p.State.Inventory.Remove(SvGameServer.PhotoFrameItem, 1);
        p.State.Inventory.Add("poster", 1, 16);
        Assert.Equal("@srv.poster.no_frame_item", Put(w, p, Photo(w, PhotoFrameStyles.Brass)));
        Assert.Null(Put(w, p, Photo(w, 77)));
        Assert.Equal((0, 0), (Hung(w).Style, Items(p, "poster")));
    }

    [Fact]
    public void MiningTheWall_DropsThePhotoFrame()
    {
        using var w = Arena("photo_frame_support");
        Assert.Null(Put(w, w.Player, Photo(w, PhotoFrameStyles.White)));
        w.Server.MineBlock(NpcLifeWorld.Owner, WallX, w.Feet, Cz);
        Assert.Empty(w.Server.WorldPostersForTest());
        Assert.Equal((1, 0), (Dropped(w, SvGameServer.PhotoFrameItem), Dropped(w, "poster")));
    }

    // ---------------------------------------------------------------- hanging a pinboard (#4585)

    [Fact]
    public void APinboard_HangsEmpty_TakesTheItem_AndGivesItBackOnce()
    {
        var (w, other, id) = WithBoard("pin_hang");
        using var world = w;
        var row = Hung(w);
        Assert.Equal((PosterKinds.Pinboard, 3, 2, string.Empty, string.Empty), (row.Kind, row.W, row.H, row.Text, row.Pixels));
        Assert.Equal(1, Items(w.Player, SvGameServer.PinboardItem));
        Assert.Contains(w.Transport.To<PosterAdded>(other), a => a.Poster.Id == id && a.Poster.Kind == PosterKinds.Pinboard);

        Assert.Null(TakeDown(w, w.Player, id));
        Assert.NotNull(TakeDown(w, w.Player, id));
        Assert.Equal(2, Items(w.Player, SvGameServer.PinboardItem));
    }

    [Fact]
    public void EveryRefusalToHang_HasItsOwnReason_AndConsumesNothing()
    {
        using var w = Arena("pin_refusals");
        var p = w.Player;
        var high = Board(w);
        high.Y = w.Feet + 2; // its upper row has no wall
        Assert.Equal("@srv.pinboard.no_wall", Put(w, p, high));

        var odd = Board(w);
        odd.W = 2;
        Assert.Null(Put(w, p, odd)); // no client sends it: dropped without a word
        Assert.Empty(w.Server.WorldPostersForTest());

        Stand(p, w, Cz + 30);
        Assert.Equal("@srv.furnish.out_of_reach", Put(w, p, Board(w)));
        Stand(p, w, Cz);

        w.Set(WallX - 1, w.Feet + 1, Cz + 4, "stone");
        Assert.Equal("@srv.furnish.blocked", Put(w, p, Board(w, Cz + 5)));

        w.Server.RulesForTest.Signs = SignPolicy.Off;
        Assert.Equal("@srv.pinboard.off", Put(w, p, Board(w)));
        w.Server.RulesForTest.Signs = SignPolicy.Auto;

        Assert.Null(Put(w, p, Board(w)));
        Assert.Equal("@srv.furnish.occupied", Put(w, p, Board(w)));
        Assert.Equal(1, Items(p, SvGameServer.PinboardItem));
        Assert.Single(w.Server.WorldPostersForTest());
    }

    [Fact]
    public void WithoutTheItem_NothingHangs_AndTheWorldsCapHolds()
    {
        using var w = Arena("pin_cap");
        var p = w.Player;
        p.State.Inventory.Remove(SvGameServer.PinboardItem, 2);
        Assert.Equal("@srv.pinboard.no_item", Put(w, p, Board(w)));

        p.State.InstantBuild = true; // free, so the rest is about the cap
        int length = SvGameServer.MaxPinboardsPerWorld / 2 * PinboardFormat.Width; // two rows of boards
        int first = Cz - (length / 2);
        for (int z = first - 3; z <= first + length + 3; z++)
        {
            for (int y = 0; y < 4; y++)
            {
                w.Set(WallX, w.Feet + y, z, "stone");
            }
        }

        for (int i = 0; i < SvGameServer.MaxPinboardsPerWorld; i++)
        {
            var board = Board(w, first + (i / 2 * PinboardFormat.Width));
            board.Y += i % 2 * PinboardFormat.Height;
            Stand(p, w, board.Z);
            Assert.Null(Put(w, p, board));
        }

        Assert.Equal(SvGameServer.MaxPinboardsPerWorld, w.Server.WorldPostersForTest().Count);
        p.State.Position = new Vector3f(WallX + 1.5f, w.Feet, Cz + 0.5f);
        var behind = Board(w);
        behind.Face = 2; // the wall's other side
        Assert.Equal("@srv.pinboard.cap", Put(w, p, behind));
    }

    [Fact]
    public void MiningOneBlockOfTheWall_DropsTheBoard_Once()
    {
        var (w, _, id) = WithBoard("pin_support");
        using var world = w;
        Assert.Null(Edit(w, w.Player, Add(id, "soon gone")));
        var right = PosterGeometry.Right(West);
        w.Server.MineBlock(NpcLifeWorld.Owner, WallX, w.Feet + 1, Cz + (2 * right.Z));
        Assert.Empty(w.Server.WorldPostersForTest());
        Assert.Equal(1, Dropped(w, SvGameServer.PinboardItem));
        w.Server.MineBlock(NpcLifeWorld.Owner, WallX, w.Feet, Cz);
        Assert.Equal(1, Dropped(w, SvGameServer.PinboardItem));
    }

    // ---------------------------------------------------------------- the notes

    [Fact]
    public void TwoPlayers_WorkOnOneBoard_AndNothingIsLost()
    {
        var (w, other, id) = WithBoard("pin_two");
        using var world = w;
        Assert.Null(Edit(w, w.Player, Add(id, "Find copper", column: 2, row: 1)));
        Assert.Null(Edit(w, other, Add(id, "Me too", column: 2, row: 1, colour: 3))); // the same place, unseen: the next one
        Assert.Null(Edit(w, other, new EditPinboardIntent { Id = id, Op = PinboardOps.Connect, Note = 2, Other = 1 }));
        Assert.Null(Edit(w, other, new EditPinboardIntent { Id = id, Op = PinboardOps.Write, Note = 1, Colour = 5, Text = "Found copper" }));
        Assert.Null(Edit(w, w.Player, new EditPinboardIntent { Id = id, Op = PinboardOps.Move, Note = 2, Column = 5, Row = 3 }));

        var board = Notes(w);
        Assert.Equal(new[] { (1, 2, 1, 5, "Found copper", "Bo"), (2, 5, 3, 3, "Me too", "Bo") },
            board.Notes.Select(n => (n.Id, n.Column, n.Row, n.Colour, n.Text, n.Author)));
        Assert.True(board.AreConnected(1, 2));
        Assert.Equal(Hung(w).Text, w.Transport.To<PosterAdded>(other).Last().Poster.Text); // everybody sees the same
        Assert.Equal(Hung(w).Text, w.Transport.To<PosterAdded>(w.Player).Last().Poster.Text);

        w.Restart();
        Assert.Equal(PinboardFormat.Write(board), Hung(w).Text);
        Assert.Contains(w.Server.WorldPosterPagesForTest().SelectMany(p => p.Posters), p => p.Kind == PosterKinds.Pinboard && p.Text.Length > 0);
    }

    [Fact]
    public void TakingANoteOff_TakesItsStrings_AndALateEditOfItIsRefused()
    {
        var (w, other, id) = WithBoard("pin_remove");
        using var world = w;
        for (int i = 0; i < 3; i++)
        {
            Assert.Null(Edit(w, w.Player, Add(id, "note " + i, column: i)));
        }

        Assert.Null(Edit(w, w.Player, new EditPinboardIntent { Id = id, Op = PinboardOps.Connect, Note = 1, Other = 2 }));
        Assert.Null(Edit(w, w.Player, new EditPinboardIntent { Id = id, Op = PinboardOps.Connect, Note = 2, Other = 3 }));
        Assert.Null(Edit(w, w.Player, new EditPinboardIntent { Id = id, Op = PinboardOps.Connect, Note = 1, Other = 3 }));
        Assert.Null(Edit(w, other, new EditPinboardIntent { Id = id, Op = PinboardOps.Remove, Note = 2 }));
        Assert.Equal(new[] { (1, 3) }, Notes(w).Strings);

        Assert.Equal("@srv.pinboard.note_gone", Edit(w, w.Player, new EditPinboardIntent { Id = id, Op = PinboardOps.Write, Note = 2, Colour = 1, Text = "late" }));
        Assert.Null(Edit(w, w.Player, new EditPinboardIntent { Id = id, Op = PinboardOps.Disconnect, Note = 3, Other = 1 }));
        Assert.Empty(Notes(w).Strings);
    }

    [Fact]
    public void TheBoardIsFull_AtTwelveNotes()
    {
        var (w, _, id) = WithBoard("pin_full");
        using var world = w;
        for (int i = 0; i < PinboardFormat.MaxNotes; i++)
        {
            Assert.Null(Edit(w, w.Player, Add(id, "note " + i)));
        }

        Assert.Equal("@srv.pinboard.full", Edit(w, w.Player, Add(id, "too many")));
        Assert.Equal(PinboardFormat.MaxNotes, Notes(w).Notes.Count);
    }

    [Fact]
    public void NoteTexts_GoThroughTheSignScreen()
    {
        var (w, _, id) = WithBoard("pin_screen");
        using var world = w;
        Assert.Equal("@srv.pinboard.empty", Edit(w, w.Player, Add(id, " \n\t ")));
        Assert.Equal("@srv.pinboard.text_refused", Edit(w, w.Player, Add(id, "h.i.t.l.e.r fan club")));
        Assert.Empty(Notes(w).Notes);

        Assert.Null(Edit(w, w.Player, Add(id, "you asshole\tn\n1")));
        Assert.Equal("you ******* n 1", Notes(w).Notes.Single().Text); // masked, and no way to smuggle a line in
        Assert.Equal("@srv.pinboard.text_refused",
            Edit(w, w.Player, new EditPinboardIntent { Id = id, Op = PinboardOps.Write, Note = 1, Colour = 1, Text = "h.i.t.l.e.r" }));

        w.Server.RulesForTest.ChatMode = ChatMode.Safe;
        Assert.Equal("@srv.pinboard.text_refused", Edit(w, w.Player, Add(id, "you asshole")));
        Assert.Null(Edit(w, w.Player, Add(id, new string('a', 90))));
        Assert.Equal(PinboardFormat.MaxNoteChars, Notes(w).Notes[1].Text.Length);
    }

    [Fact]
    public void ThePace_TheReach_AndTheRule_HoldForEveryChange()
    {
        var (w, other, id) = WithBoard("pin_who");
        using var world = w;
        Assert.Null(Edit(w, other, Add(id, "first")));
        Assert.Equal("@srv.furnish.too_fast", Edit(w, other, new EditPinboardIntent { Id = id, Op = PinboardOps.Remove, Note = 1 }, paced: true));

        Stand(other, w, Cz + 30);
        Assert.Equal("@srv.furnish.out_of_reach", Edit(w, other, Add(id, "from afar")));
        Stand(other, w, Cz + 1);

        w.Server.RulesForTest.Signs = SignPolicy.Admins;
        w.Player.State.Role = PlayerRole.WorldAdmin;
        Assert.Equal("@srv.pinboard.admins_only", Edit(w, other, Add(id, "no")));
        Assert.Null(Edit(w, w.Player, Add(id, "yes")));
        w.Server.RulesForTest.Signs = SignPolicy.Off;
        Assert.Equal("@srv.pinboard.off", Edit(w, w.Player, Add(id, "no")));

        w.Server.RulesForTest.Signs = SignPolicy.Auto;
        Assert.Equal("@srv.pinboard.gone", Edit(w, w.Player, Add(id + 5, "where?")));
        Assert.Null(Edit(w, w.Player, new EditPinboardIntent { Id = id, Op = 42 })); // unknown: dropped
        Assert.Null(Edit(w, w.Player, Add(id, "off the grid", column: 9)));
        Assert.Equal(new[] { "first", "yes" }, Notes(w).Notes.Select(n => n.Text));
    }

    [Fact]
    public void OnProtectedGround_AStrangerReads_ButDoesNotWrite()
    {
        var (w, other, id) = WithBoard("pin_protected");
        using var world = w;
        w.FoundBase();
        Assert.Equal("@srv.pinboard.protected", Edit(w, other, Add(id, "graffiti")));
        Assert.Null(Edit(w, w.Player, Add(id, "mine")));
    }

    [Fact]
    public void TheIntent_GoesThroughTheWire()
    {
        var (w, _, id) = WithBoard("pin_wire");
        using var world = w;
        w.Player.Throttles.NextPosterAt = 0;
        w.Server.HandlePayloadForTest(w.Player.ConnectionId, NetCodec.Encode(Add(id, "over the wire", column: 4, row: 2, colour: 2)));
        var note = Notes(w).Notes.Single();
        Assert.Equal((4, 2, 2, "over the wire"), (note.Column, note.Row, note.Colour, note.Text));

        foreach (var encode in new Func<EditPinboardIntent, byte[]>[] { e => NetCodec.Encode(e), e => NetCodec.EncodeJson(e) })
        {
            var back = Assert.IsType<EditPinboardIntent>(NetCodec.Decode(encode(new EditPinboardIntent
            {
                Frame = "ship:Ada",
                Id = 3,
                Op = PinboardOps.Connect,
                Note = 4,
                Other = 5,
                Column = 1,
                Row = 2,
                Colour = 3,
                Text = "t",
            })));
            Assert.Equal(("ship:Ada", 3, 5, 4, 5, 1, 2, 3, "t"),
                (back.Frame, back.Id, back.Op, back.Note, back.Other, back.Column, back.Row, back.Colour, back.Text));
        }
    }

    // ---------------------------------------------------------------- moderation

    [Fact]
    public void ReportAndWipe_CoverPinboards_ButNotThePosterCommands()
    {
        var (w, _, id) = WithBoard("pin_moderation");
        using var world = w;
        w.Player.State.Role = PlayerRole.WorldAdmin;
        Assert.Null(Edit(w, w.Player, Add(id, "report me")));

        w.Server.SetChatClockForTest(1_000);
        w.Server.Chat(NpcLifeWorld.Owner, "/reportsign");
        Assert.Contains("@srv.sign.report_sent", w.Transport.TextsTo(w.Player));

        void Wipe(string verb) => w.Server.HandlePayloadForTest(w.Player.ConnectionId,
            NetCodec.Encode(new AdminCommandIntent { Command = verb, StringArg = "all" }));
        Wipe("posterwipe");
        Assert.Single(w.Server.WorldPostersForTest());
        Wipe("signwipe");
        Assert.Empty(w.Server.WorldPostersForTest());
        Assert.Contains("@srv.admin.sign_wiped:1", w.Transport.TextsTo(w.Player));
    }

    [Fact]
    public void TheTexts_AreInBothLanguages()
    {
        string[] keys =
        {
            "srv.pinboard.off", "srv.pinboard.admins_only", "srv.pinboard.no_wall", "srv.pinboard.no_item", "srv.pinboard.cap",
            "srv.pinboard.gone", "srv.pinboard.protected", "srv.pinboard.note_gone", "srv.pinboard.full", "srv.pinboard.strings_full",
            "srv.pinboard.empty", "srv.pinboard.text_refused", "srv.poster.no_frame_item", "item.pinboard.name", "item.pinboard.desc",
            "item.photo_frame.name", "item.photo_frame.desc",
        };
        var styles = Enumerable.Range(1, PhotoFrameStyles.Count).Select(PhotoFrameStyles.NameKey);
        foreach (string language in new[] { "en", "de" })
        {
            var table = TestLocales.Load(language);
            foreach (string key in keys.Concat(styles))
            {
                Assert.True(table.TryGetValue(key, out var text) && text.Length > 0, $"{language}: {key}");
            }
        }
    }
}
