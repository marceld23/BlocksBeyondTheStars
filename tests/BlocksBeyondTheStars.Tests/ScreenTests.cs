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
/// #4337: flat and holo screens — the poster board's third kind. The arena of <see cref="SignTests"/> (a stone wall along
/// Z at <see cref="WallX"/>, the player west of it). What is pinned here: both looks take their own item and give it back,
/// a holo screen also stands 1 × 1 on a block, a channel is checked against the built-in table, the owner switches it, a
/// photo follows the poster rule while a channel goes up with posters off, a photo screen is what the poster report and
/// wipe mean, losing the wall drops the screen, and a screen survives a restart.
/// </summary>
public sealed class ScreenTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private const int Cx = NpcLifeWorld.Cx, Cz = NpcLifeWorld.Cz;
    private const int WallX = Cx + 3;
    private const int West = 3; // the wall face toward −X

    private static NpcLifeWorld Arena(string name, Action<ServerConfig>? configure = null)
    {
        var w = new NpcLifeWorld(Content, name, configure: configure);
        for (int z = Cz - 8; z <= Cz + 8; z++)
        {
            for (int y = 0; y < 3; y++)
            {
                w.Set(WallX, w.Feet + y, z, "stone");
            }
        }

        Stand(w.Player, w, Cz);
        w.Player.State.Inventory.Add(SvGameServer.FlatScreenItem, 2, 16);
        w.Player.State.Inventory.Add(SvGameServer.HoloScreenItem, 2, 16);
        for (int i = 0; i < 3; i++)
        {
            w.Server.Tick(0.05);
        }

        return w;
    }

    private static void Stand(PlayerSession who, NpcLifeWorld w, int z) => who.State.Position = new Vector3f(WallX - 1.5f, w.Feet, z + 0.5f);

    /// <summary>A screen on the wall's west face, its bottom-left cell at (<see cref="WallX"/>, <paramref name="y"/>,
    /// <paramref name="z"/>); an empty <paramref name="channel"/> shows a photo of its size.</summary>
    internal static PlacePosterIntent OnWall(int y, int z, int style, string channel, int width = 1, int height = 1) => new()
    {
        X = WallX,
        Y = y,
        Z = z,
        Face = West,
        W = width,
        H = height,
        Kind = PosterKinds.Screen,
        Text = channel,
        Style = style,
        Palette = channel.Length == 0 ? PosterFormatTests.Palette() : string.Empty,
        Pixels = channel.Length == 0 ? PosterFormatTests.Pixels(width, height) : string.Empty,
    };

    private static PlacePosterIntent Standing(int x, int y, int z, int style, string channel, int width = 1, int height = 1) => new()
    {
        X = x,
        Y = y,
        Z = z,
        Face = SignFormat.TopFace,
        W = width,
        H = height,
        Kind = PosterKinds.Screen,
        Text = channel,
        Dir = West,
        Style = style,
        Palette = channel.Length == 0 ? PosterFormatTests.Palette() : string.Empty,
        Pixels = channel.Length == 0 ? PosterFormatTests.Pixels(width, height) : string.Empty,
    };

    private static string? Put(NpcLifeWorld w, PlayerSession who, PlacePosterIntent intent)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextPosterAt = 0;
        w.Server.PlacePosterForTest(who, intent);
        return LastRefusal(w, who, before);
    }

    private static string? Switch(NpcLifeWorld w, PlayerSession who, int id, string channel)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextPosterAt = 0;
        w.Server.EditSignForTest(who, new EditSignIntent { Id = id, Text = channel });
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

    private static StoredPoster[] Screens(NpcLifeWorld w) => w.Server.WorldPostersForTest().Where(p => p.Kind == PosterKinds.Screen).ToArray();

    private static int Count(PlayerSession who, string item) => who.State.Inventory.CountOf(item);

    // ---------------------------------------------------------------- the shared tables

    [Fact]
    public void TheChannelTable_KnowsTheFiveChannels_AndNothingElse()
    {
        Assert.Equal(new[] { "system_map", "weather", "clock", "fireplace", "aquarium" }, ScreenChannels.All);
        Assert.All(ScreenChannels.All, c => Assert.True(ScreenChannels.IsKnown(c)));
        Assert.False(ScreenChannels.IsKnown("shopping"));
        Assert.False(ScreenChannels.IsKnown(string.Empty));
        Assert.False(ScreenChannels.IsKnown(null));
        Assert.Equal("ui.screen.channel.clock", ScreenChannels.NameKey(ScreenChannels.Clock));
    }

    [Theory]
    [InlineData(ScreenStyles.Flat, West, 2, 2, 0, true)]
    [InlineData(ScreenStyles.Holo, West, 3, 2, 0, true)]
    [InlineData(ScreenStyles.Holo, SignFormat.TopFace, 1, 1, West, true)]
    [InlineData(ScreenStyles.Flat, SignFormat.TopFace, 1, 1, West, false)] // only the holo screen stands
    [InlineData(ScreenStyles.Holo, SignFormat.TopFace, 2, 1, West, false)] // and only 1 × 1
    [InlineData(ScreenStyles.Flat, West, 4, 4, 0, false)] // not one of the six sizes
    [InlineData(3, West, 1, 1, 0, false)] // an unknown look
    public void TheShape_IsAPosterSizeOnAWall_OrAStandingHoloScreen(int style, int face, int width, int height, int dir, bool ok)
        => Assert.Equal(ok, BoardFurnishing.IsScreenShape(style, face, width, height, dir));

    // ---------------------------------------------------------------- putting one up

    [Fact]
    public void AFlatScreenOnAChannel_TakesAFlatScreen_AndEveryoneSeesIt()
    {
        using var w = Arena("screen_put");
        var visitor = w.Server.AddLocalPlayer("Visitor");
        Stand(visitor, w, Cz - 4);
        w.Server.Tick(0.05);

        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, ScreenStyles.Flat, ScreenChannels.Clock, 2, 2)));

        var screen = Assert.Single(Screens(w));
        Assert.Equal((ScreenChannels.Clock, ScreenStyles.Flat, 2, 2), (screen.Text, screen.Style, screen.W, screen.H));
        Assert.Equal(string.Empty, screen.Pixels);
        Assert.Equal((1, 2), (Count(w.Player, SvGameServer.FlatScreenItem), Count(w.Player, SvGameServer.HoloScreenItem)));
        var added = Assert.Single(w.Transport.To<PosterAdded>(visitor));
        Assert.Equal((PosterKinds.Screen, ScreenChannels.Clock), (added.Poster.Kind, added.Poster.Text));
    }

    [Fact]
    public void AHoloScreen_HangsOnAWall_OrStandsOnABlock_AndTakesAHoloScreen()
    {
        using var w = Arena("screen_holo");
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, ScreenStyles.Holo, ScreenChannels.Aquarium, 1, 2)));
        Assert.Null(Put(w, w.Player, Standing(WallX - 2, w.Feet - 1, Cz - 2, ScreenStyles.Holo, ScreenChannels.Fireplace)));
        Assert.Equal(new[] { SignFormat.TopFace, West }, Screens(w).Select(s => s.Face).OrderBy(f => f));
        Assert.Equal(West, Screens(w).Single(s => s.Face == SignFormat.TopFace).Dir);
        Assert.Equal((2, 0), (Count(w.Player, SvGameServer.FlatScreenItem), Count(w.Player, SvGameServer.HoloScreenItem)));

        // A flat screen never stands, and a standing one is 1 × 1: a client of ours never sends either, so no line.
        w.Player.State.Inventory.Add(SvGameServer.HoloScreenItem, 1, 16);
        Assert.Null(Put(w, w.Player, Standing(WallX - 2, w.Feet - 1, Cz + 2, ScreenStyles.Flat, ScreenChannels.Clock)));
        Assert.Null(Put(w, w.Player, Standing(WallX - 2, w.Feet - 1, Cz + 2, ScreenStyles.Holo, ScreenChannels.Clock, 2, 1)));
        Assert.Equal(2, Screens(w).Length);
        Assert.Equal((2, 1), (Count(w.Player, SvGameServer.FlatScreenItem), Count(w.Player, SvGameServer.HoloScreenItem)));
    }

    [Fact]
    public void WithoutTheItem_NothingGoesUp_AndAnUnknownChannelIsRefused()
    {
        using var w = Arena("screen_refused");
        var p = w.Player;
        Assert.Equal("@srv.screen.unknown_channel", Put(w, p, OnWall(w.Feet, Cz, ScreenStyles.Flat, "shopping")));
        Assert.Empty(Screens(w));
        Assert.Equal(2, Count(p, SvGameServer.FlatScreenItem));

        p.State.Inventory.Remove(SvGameServer.FlatScreenItem, 2);
        p.State.Inventory.Remove(SvGameServer.HoloScreenItem, 2);
        Assert.Equal("@srv.screen.no_item", Put(w, p, OnWall(w.Feet, Cz, ScreenStyles.Flat, ScreenChannels.Clock)));
        Assert.Equal("@srv.screen.no_holo_item", Put(w, p, OnWall(w.Feet, Cz, ScreenStyles.Holo, ScreenChannels.Clock)));
        Assert.Empty(Screens(w));
    }

    // ---------------------------------------------------------------- the channel, the photo

    [Fact]
    public void TheOwner_SwitchesTheChannel_AStrangerCannot()
    {
        using var w = Arena("screen_switch");
        var visitor = w.Server.AddLocalPlayer("Visitor");
        visitor.State.Role = PlayerRole.Player;
        Stand(visitor, w, Cz + 1);
        w.Server.Tick(0.05);
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, ScreenStyles.Flat, ScreenChannels.Clock)));
        int id = Screens(w).Single().Id;

        Assert.Null(Switch(w, w.Player, id, ScreenChannels.Weather));
        Assert.Equal(ScreenChannels.Weather, Screens(w).Single().Text);
        Assert.Contains(w.Transport.To<PosterAdded>(visitor), a => a.Poster.Id == id && a.Poster.Text == ScreenChannels.Weather);
        Assert.Equal(1, Count(w.Player, SvGameServer.FlatScreenItem)); // a switch moves no item

        Assert.Equal("@srv.screen.unknown_channel", Switch(w, w.Player, id, "shopping"));
        Assert.Equal("@srv.screen.unknown_channel", Switch(w, w.Player, id, string.Empty));
        Assert.Equal("@srv.furnish.not_yours", Switch(w, visitor, id, ScreenChannels.Aquarium));
        Assert.Equal(ScreenChannels.Weather, Screens(w).Single().Text);
    }

    [Fact]
    public void APhoto_FollowsThePosterRule_WhileAChannelGoesUpWithPostersOff()
    {
        using var w = Arena("screen_rule");
        var p = w.Player;
        w.Server.RulesForTest.Posters = PosterPolicy.Off;
        Assert.Equal("@srv.screen.photo_off", Put(w, p, OnWall(w.Feet, Cz, ScreenStyles.Flat, string.Empty)));
        Assert.Null(Put(w, p, OnWall(w.Feet, Cz, ScreenStyles.Flat, ScreenChannels.Fireplace)));
        var screen = Screens(w).Single();

        // A photo onto the hung screen (the dialog's photo tab) is refused too while the rule is off.
        Assert.Equal("@srv.screen.photo_off", Put(w, p, OnWall(w.Feet, Cz, ScreenStyles.Flat, string.Empty)));
        Assert.Equal(ScreenChannels.Fireplace, Screens(w).Single().Text);

        var normal = w.Server.AddLocalPlayer("Normal");
        normal.State.Role = PlayerRole.Player;
        Stand(normal, w, Cz + 2);
        normal.State.Inventory.Add(SvGameServer.FlatScreenItem, 1, 16);
        w.Server.RulesForTest.Posters = PosterPolicy.Admins;
        Assert.Equal("@srv.screen.photo_admins_only", Put(w, normal, OnWall(w.Feet, Cz + 2, ScreenStyles.Flat, string.Empty)));
        Assert.Null(Put(w, normal, OnWall(w.Feet, Cz + 2, ScreenStyles.Flat, ScreenChannels.Clock)));

        // With posters on, the owner shows a photo on the hung screen: no item moves, the channel is gone.
        w.Server.RulesForTest.Posters = PosterPolicy.Everyone;
        Assert.Null(Put(w, p, OnWall(w.Feet, Cz, ScreenStyles.Flat, string.Empty)));
        var photo = Screens(w).Single(s => s.Id == screen.Id);
        Assert.Equal((string.Empty, PosterFormatTests.Pixels(1, 1)), (photo.Text, photo.Pixels));
        Assert.Equal(1, Count(p, SvGameServer.FlatScreenItem));

        // And back to a channel by the edit.
        Assert.Null(Switch(w, p, screen.Id, ScreenChannels.Clock));
        Assert.Equal((ScreenChannels.Clock, string.Empty), Screens(w).Where(s => s.Id == screen.Id).Select(s => (s.Text, s.Pixels)).Single());
    }

    // ---------------------------------------------------------------- coming down

    [Fact]
    public void TakingItDown_GivesItsOwnItemBack_LosingItsWallDropsIt()
    {
        using var w = Arena("screen_down");
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, ScreenStyles.Flat, ScreenChannels.Clock)));
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz + 3, ScreenStyles.Holo, ScreenChannels.Weather)));
        Assert.Equal((1, 1), (Count(w.Player, SvGameServer.FlatScreenItem), Count(w.Player, SvGameServer.HoloScreenItem)));

        Assert.Null(TakeDown(w, w.Player, Screens(w).Single(s => s.Style == ScreenStyles.Holo).Id));
        Assert.Equal((1, 2), (Count(w.Player, SvGameServer.FlatScreenItem), Count(w.Player, SvGameServer.HoloScreenItem)));

        int Dropped(string item) => w.Server.DropPackets.Sum(d => d.Items.Where(s => s.Item == item).Sum(s => s.Count));
        w.Server.MineBlock(NpcLifeWorld.Owner, WallX, w.Feet, Cz); // the wall behind the flat screen
        Assert.Empty(Screens(w));
        Assert.Equal(1, Dropped(SvGameServer.FlatScreenItem));
    }

    // ---------------------------------------------------------------- moderation and caps

    [Fact]
    public void APhotoScreen_IsWhatThePosterReportAndWipeMean_AChannelScreenIsNot()
    {
        using var w = Arena("screen_moderation");
        var p = w.Player;
        p.State.Role = PlayerRole.WorldAdmin;
        Assert.Null(Put(w, p, OnWall(w.Feet, Cz, ScreenStyles.Flat, ScreenChannels.Clock)));

        w.Server.SetChatClockForTest(1_000);
        w.Server.Chat(NpcLifeWorld.Owner, "/reportposter");
        Assert.Contains("@srv.poster.report_none", w.Transport.TextsTo(p)); // a channel is no player picture

        Assert.Null(Put(w, p, OnWall(w.Feet + 1, Cz, ScreenStyles.Holo, string.Empty)));
        w.Server.SetChatClockForTest(60_000);
        w.Server.Chat(NpcLifeWorld.Owner, "/reportposter");
        Assert.Contains("@srv.poster.report_sent", w.Transport.TextsTo(p));

        w.Server.HandlePayloadForTest(p.ConnectionId, NetCodec.Encode(new AdminCommandIntent { Command = "posterwipe", StringArg = "all" }));
        Assert.Contains("@srv.admin.poster_wiped:1", w.Transport.TextsTo(p));
        Assert.Equal(ScreenChannels.Clock, Assert.Single(Screens(w)).Text);
    }

    [Fact]
    public void AStranger_TakesDownAScreen_OnlyWhereAPosterWouldComeDown()
    {
        using var w = Arena("screen_stranger");
        var visitor = w.Server.AddLocalPlayer("Visitor");
        visitor.State.Role = PlayerRole.Player;
        Stand(visitor, w, Cz + 1);
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, ScreenStyles.Flat, ScreenChannels.Clock)));

        // Unprotected ground: like a poster, anybody takes it down — the screen goes into their hands.
        Assert.Null(TakeDown(w, visitor, Screens(w).Single().Id));
        Assert.Empty(Screens(w));
        Assert.Equal(1, Count(visitor, SvGameServer.FlatScreenItem));
    }

    [Fact]
    public void AScreen_SurvivesARestart_WithItsLookAndChannel()
    {
        using var w = Arena("screen_restart");
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, ScreenStyles.Flat, ScreenChannels.SystemMap, 2, 1)));
        Assert.Null(Put(w, w.Player, Standing(WallX - 2, w.Feet - 1, Cz, ScreenStyles.Holo, string.Empty)));

        w.Restart();

        var rows = Screens(w).OrderBy(s => s.Id).Select(s => (s.Style, s.Face, s.W, s.H, s.Text)).ToArray();
        Assert.Equal(new[] { (ScreenStyles.Flat, West, 2, 1, ScreenChannels.SystemMap), (ScreenStyles.Holo, SignFormat.TopFace, 1, 1, string.Empty) }, rows);
        Assert.Equal(PosterFormatTests.Pixels(1, 1), Screens(w).Single(s => s.Style == ScreenStyles.Holo).Pixels);
        var list = w.Server.WorldPosterPagesForTest().SelectMany(page => page.Posters).OrderBy(s => s.Id).ToArray();
        Assert.Equal(new[] { PosterKinds.Screen, PosterKinds.Screen }, list.Select(s => s.Kind));
        Assert.Equal(new[] { ScreenStyles.Flat, ScreenStyles.Holo }, list.Select(s => s.Style));
    }

    [Fact]
    public void TheScreenTexts_AreInBothLanguages()
    {
        var keys = new[]
        {
            "item.flat_screen.name", "item.flat_screen.desc", "item.holo_screen.name", "item.holo_screen.desc",
            "srv.screen.no_item", "srv.screen.no_holo_item", "srv.screen.unknown_channel", "srv.screen.photo_off", "srv.screen.photo_admins_only",
            "srv.furnish.out_of_reach", "srv.furnish.no_wall", "srv.furnish.blocked", "srv.furnish.occupied", "srv.furnish.protected",
            "srv.furnish.cap", "srv.furnish.picture_cap", "srv.furnish.too_fast", "srv.furnish.not_yours", "srv.furnish.not_your_ship",
            "ui.screen.title_new_flat", "ui.screen.title_new_holo", "ui.screen.title_flat", "ui.screen.title_holo", "ui.screen.hint",
            "ui.screen.tab_channel", "ui.screen.tab_photo", "ui.screen.photo_locked", "ui.screen.pick_photo", "ui.screen.shows",
            "ui.screen.shows_photo", "ui.screen.no_room", "ui.screen.wall_only", "ui.screen.wall_or_top", "ui.screen.own_ship_only",
            "ui.screen.unsupported", "ui.screen.interact",
        }.Concat(ScreenChannels.All.Select(ScreenChannels.NameKey));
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
