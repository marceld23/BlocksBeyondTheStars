// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4258: holo signs — the wooden sign of #4249 in light. The same arena as <see cref="SignTests"/> (a stone wall along Z at
/// <see cref="WallX"/>, the player west of it on the stone pad). What is new: the style (wood or one of five colours), the
/// item it takes and gives back (<c>holo_sign</c>), the colour edit that never turns wood into holo or back, the caps
/// shared with wooden signs, and the style in the save and on the wire.
/// </summary>
public sealed class HoloSignTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    private const int Cx = NpcLifeWorld.Cx, Cz = NpcLifeWorld.Cz;
    private const int WallX = Cx + 3;
    private const int West = 3; // the wall face toward −X
    private const int Amber = 3, Magenta = 4;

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
        w.Player.State.Inventory.Add(SvGameServer.SignItem, 2, 16);
        w.Player.State.Inventory.Add(SvGameServer.HoloSignItem, 2, 16);
        for (int i = 0; i < 3; i++)
        {
            w.Server.Tick(0.05);
        }

        return w;
    }

    private static void Stand(PlayerSession who, NpcLifeWorld w, int z) => who.State.Position = new Vector3f(WallX - 1.5f, w.Feet, z + 0.5f);

    private static PlacePosterIntent OnWall(int y, int z, string text, int style) => new()
    {
        X = WallX,
        Y = y,
        Z = z,
        Face = West,
        W = 1,
        H = 1,
        Kind = PosterKinds.Sign,
        Text = text,
        Style = style,
    };

    private static PlacePosterIntent Standing(int x, int y, int z, string text, int style) => new()
    {
        X = x,
        Y = y,
        Z = z,
        Face = SignFormat.TopFace,
        W = 1,
        H = 1,
        Kind = PosterKinds.Sign,
        Text = text,
        Dir = West,
        Style = style,
    };

    private static string? Put(NpcLifeWorld w, PlayerSession who, PlacePosterIntent intent)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextPosterAt = 0;
        w.Server.PlacePosterForTest(who, intent);
        return LastRefusal(w, who, before);
    }

    private static string? Edit(NpcLifeWorld w, PlayerSession who, int id, string text, int style)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextPosterAt = 0;
        w.Server.EditSignForTest(who, new EditSignIntent { Id = id, Text = text, Style = style });
        return LastRefusal(w, who, before);
    }

    private static string? TakeDown(NpcLifeWorld w, PlayerSession who, int id)
    {
        int before = w.Transport.Sent.Count;
        w.Server.RemovePosterForTest(who, new RemovePosterIntent { Id = id });
        return LastRefusal(w, who, before);
    }

    private static string? LastRefusal(NpcLifeWorld w, PlayerSession who, int before)
        => w.Transport.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;

    private static StoredPoster[] Signs(NpcLifeWorld w) => w.Server.WorldPostersForTest().Where(p => p.Kind == PosterKinds.Sign).ToArray();

    private static int Count(PlayerSession who, string item) => who.State.Inventory.CountOf(item);

    // ---------------------------------------------------------------- the style table

    [Fact]
    public void TheStyles_AreWoodAndFiveHoloColours_AndAnUnknownOneIsWood()
    {
        Assert.False(SignStyles.IsHolo(SignStyles.Wood));
        Assert.All(Enumerable.Range(1, SignStyles.HoloCount), s => Assert.True(SignStyles.IsHolo(s)));
        Assert.True(SignStyles.IsHolo(SignStyles.DefaultHolo));
        Assert.Equal(new[] { 0, 1, 5, 0, 0 }, new[] { 0, 1, 5, 6, -1 }.Select(SignStyles.Normalize));

        var colours = Enumerable.Range(1, SignStyles.HoloCount).Select(SignStyles.HoloRgb).ToArray();
        Assert.Equal(new[] { 0x4FE3FF, 0x5CFF8A, 0xFFB347, 0xFF5CE1, 0xF2F8FF }, colours);
        Assert.Equal(colours[0], SignStyles.HoloRgb(SignStyles.Wood)); // never a missing entry
        Assert.Equal(colours[0], SignStyles.HoloRgb(99));
    }

    [Theory]
    [InlineData(1, 4, 4)] // holo → another holo colour
    [InlineData(4, 0, 4)] // holo never turns wooden (also the 0 of an older client)
    [InlineData(0, 3, 0)] // wood never starts to glow
    [InlineData(2, 9, 2)] // an unknown number changes nothing
    public void AnEdit_ChangesAHoloColour_ButNeverTheMaterial(int current, int requested, int expected)
        => Assert.Equal(expected, SvGameServer.EditedSignStyle(current, requested));

    // ---------------------------------------------------------------- putting one up

    [Fact]
    public void AHoloSign_TakesAHoloSign_AndEveryoneSeesItsColour()
    {
        using var w = Arena("holo_put");
        var visitor = w.Server.AddLocalPlayer("Visitor");
        Stand(visitor, w, Cz - 4);
        w.Server.Tick(0.05);

        Assert.Null(Put(w, w.Player, OnWall(w.Feet + 1, Cz, "Lab", Amber)));

        var sign = Assert.Single(Signs(w));
        Assert.Equal(("Lab", Amber), (sign.Text, sign.Style));
        Assert.Equal((1, 2), (Count(w.Player, SvGameServer.HoloSignItem), Count(w.Player, SvGameServer.SignItem)));
        var added = Assert.Single(w.Transport.To<PosterAdded>(visitor));
        Assert.Equal((PosterKinds.Sign, Amber), (added.Poster.Kind, added.Poster.Style));

        // A wooden one next to it still takes a wooden sign; an unknown style is a wooden sign too.
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, "Shed", SignStyles.Wood)));
        Assert.Null(Put(w, w.Player, OnWall(w.Feet + 2, Cz, "Odd", 42)));
        Assert.Equal(new[] { Amber, 0, 0 }, Signs(w).OrderBy(s => s.Id).Select(s => s.Style));
        Assert.Equal((1, 0), (Count(w.Player, SvGameServer.HoloSignItem), Count(w.Player, SvGameServer.SignItem)));
    }

    [Fact]
    public void TheItemMustMatchTheStyle_ARefusalTakesNothing()
    {
        using var w = Arena("holo_item");
        var p = w.Player;
        p.State.Inventory.Remove(SvGameServer.HoloSignItem, Count(p, SvGameServer.HoloSignItem));
        Assert.Equal("@srv.sign.no_holo_item", Put(w, p, OnWall(w.Feet, Cz, "glow", 2)));
        Assert.Empty(Signs(w));
        Assert.Equal(2, Count(p, SvGameServer.SignItem));

        p.State.Inventory.Remove(SvGameServer.SignItem, 2);
        p.State.Inventory.Add(SvGameServer.HoloSignItem, 1, 16);
        Assert.Equal("@srv.sign.no_item", Put(w, p, OnWall(w.Feet, Cz, "wood", SignStyles.Wood)));
        Assert.Empty(Signs(w));
        Assert.Equal(1, Count(p, SvGameServer.HoloSignItem));

        // Instant build (as in creative mode) needs neither.
        p.State.Inventory.Remove(SvGameServer.HoloSignItem, 1);
        p.State.InstantBuild = true;
        Assert.Null(Put(w, p, OnWall(w.Feet, Cz, "free", Magenta)));
        Assert.Equal(Magenta, Assert.Single(Signs(w)).Style);
    }

    // ---------------------------------------------------------------- coming down

    [Fact]
    public void TakingItDown_OrLosingItsBlock_GivesAHoloSignBack()
    {
        using var w = Arena("holo_down");
        int x = WallX - 2;
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, "bye", 1)));
        Assert.Null(Put(w, w.Player, Standing(x, w.Feet - 1, Cz - 2, "there", 5)));
        Assert.Equal(0, Count(w.Player, SvGameServer.HoloSignItem));

        Assert.Null(TakeDown(w, w.Player, Signs(w).Single(s => s.Face == West).Id));
        Assert.Equal((1, 2), (Count(w.Player, SvGameServer.HoloSignItem), Count(w.Player, SvGameServer.SignItem)));

        int Dropped(string item) => w.Server.DropPackets.Sum(d => d.Items.Where(s => s.Item == item).Sum(s => s.Count));
        int wood = Dropped(SvGameServer.SignItem);
        w.Server.MineBlock(NpcLifeWorld.Owner, x, w.Feet - 1, Cz - 2); // the block it stood on
        Assert.Empty(Signs(w));
        Assert.Equal(1, Dropped(SvGameServer.HoloSignItem));
        Assert.Equal(wood, Dropped(SvGameServer.SignItem));
    }

    // ---------------------------------------------------------------- the colour edit

    [Fact]
    public void TheOwner_ChangesTheColour_AloneOrWithTheText_ButWoodStaysWood()
    {
        using var w = Arena("holo_edit");
        var visitor = w.Server.AddLocalPlayer("Visitor");
        visitor.State.Role = PlayerRole.Player;
        Stand(visitor, w, Cz + 1);
        w.Server.Tick(0.05);
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, "Open", 1)));
        Assert.Null(Put(w, w.Player, OnWall(w.Feet + 1, Cz, "Shed", SignStyles.Wood)));
        int holo = Signs(w).Single(s => s.Text == "Open").Id;
        int wood = Signs(w).Single(s => s.Text == "Shed").Id;

        Assert.Null(Edit(w, w.Player, holo, "Open", Magenta)); // the colour alone
        Assert.Equal(("Open", Magenta), Signs(w).Where(s => s.Id == holo).Select(s => (s.Text, s.Style)).Single());
        Assert.Contains(w.Transport.To<PosterAdded>(visitor), a => a.Poster.Id == holo && a.Poster.Style == Magenta);

        Assert.Null(Edit(w, w.Player, holo, "Closed", SignStyles.Wood)); // the text; the holo sign stays holo
        Assert.Equal(("Closed", Magenta), Signs(w).Where(s => s.Id == holo).Select(s => (s.Text, s.Style)).Single());

        Assert.Null(Edit(w, w.Player, wood, "Shed", Amber)); // wood never glows: nothing changes, nothing is sent
        Assert.Equal(SignStyles.Wood, Signs(w).Single(s => s.Id == wood).Style);
        Assert.DoesNotContain(w.Transport.To<PosterAdded>(visitor), a => a.Poster.Id == wood && a.Poster.Style != 0);

        Assert.Equal("@srv.sign.not_yours", Edit(w, visitor, holo, "Closed", Amber));
        Assert.Equal(Magenta, Signs(w).Single(s => s.Id == holo).Style);

        // Taken down after the edit, it is still a holo sign.
        Assert.Null(TakeDown(w, w.Player, holo));
        Assert.Equal(2, Count(w.Player, SvGameServer.HoloSignItem));
    }

    // ---------------------------------------------------------------- caps, save, wire

    [Fact]
    public void WoodenAndHoloSigns_ShareTheWorldsCap()
    {
        using var w = Arena("holo_cap");
        var p = w.Player;
        p.State.Inventory.Add(SvGameServer.SignItem, SvGameServer.MaxSignsPerWorld, 1000);
        int placed = 0;
        for (int x = Cx - 22; x < Cx - 2 && placed < SvGameServer.MaxSignsPerWorld - 1; x++)
        {
            for (int z = Cz - 20; z < Cz - 8 && placed < SvGameServer.MaxSignsPerWorld - 1; z++)
            {
                p.State.Position = new Vector3f(x + 0.5f, w.Feet, z + 0.5f);
                Assert.Null(Put(w, p, Standing(x, w.Feet - 1, z, "#" + placed, SignStyles.Wood)));
                placed++;
            }
        }

        Assert.Equal(SvGameServer.MaxSignsPerWorld - 1, Signs(w).Length);
        Stand(p, w, Cz);
        Assert.Null(Put(w, p, OnWall(w.Feet, Cz, "last one", 2)));
        Assert.Equal("@srv.sign.cap", Put(w, p, OnWall(w.Feet + 1, Cz, "one more", 2)));
        Assert.Equal("@srv.sign.cap", Put(w, p, OnWall(w.Feet + 1, Cz, "one more", SignStyles.Wood)));
        Assert.Equal(1, Count(p, SvGameServer.HoloSignItem));
    }

    [Fact]
    public void AHoloSign_SurvivesARestart_WithItsColour()
    {
        using var w = Arena("holo_restart");
        Assert.Null(Put(w, w.Player, Standing(WallX - 2, w.Feet - 1, Cz, "Garden", 2)));
        Assert.Null(Put(w, w.Player, OnWall(w.Feet + 1, Cz, "Kitchen", SignStyles.Wood)));

        w.Restart();

        Assert.Equal(new[] { ("Garden", 2), ("Kitchen", 0) }, Signs(w).OrderBy(s => s.Id).Select(s => (s.Text, s.Style)));
        var list = w.Server.WorldPosterPagesForTest().SelectMany(page => page.Posters).OrderBy(s => s.Id).ToArray();
        Assert.Equal(new[] { 2, 0 }, list.Select(s => s.Style));
    }

    [Fact]
    public void TheStyle_TravelsOnTheWire_InBothEncodings()
    {
        var added = new PosterAdded { Poster = new NetPoster { Id = 7, Kind = PosterKinds.Sign, Text = "Hi", Style = Magenta } };
        var place = new PlacePosterIntent { Kind = PosterKinds.Sign, Text = "Hi", Style = Amber };
        var edit = new EditSignIntent { Id = 7, Text = "Hi", Style = 5 };
        foreach (var encode in new System.Func<object, byte[]>[] { NetCodec.Encode, NetCodec.EncodeJson })
        {
            Assert.Equal(Magenta, Assert.IsType<PosterAdded>(NetCodec.Decode(encode(added))).Poster.Style);
            Assert.Equal(Amber, Assert.IsType<PlacePosterIntent>(NetCodec.Decode(encode(place))).Style);
            Assert.Equal(5, Assert.IsType<EditSignIntent>(NetCodec.Decode(encode(edit))).Style);
        }
    }

    [Fact]
    public void TheHoloSignTexts_AreInBothLanguages()
    {
        string[] keys =
        {
            "srv.sign.no_holo_item", "item.holo_sign.name", "item.holo_sign.desc",
            "ui.sign.holo_title_new", "ui.sign.holo_title", "ui.sign.holo_hint",
        };
        foreach (string language in new[] { "en", "de" })
        {
            var table = TestLocales.Load(language);
            foreach (string key in keys)
            {
                Assert.True(table.TryGetValue(key, out var text) && text.Length > 0, $"{language}: {key}");
            }
        }
    }
}
