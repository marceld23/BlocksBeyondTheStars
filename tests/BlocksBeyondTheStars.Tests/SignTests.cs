// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using System.Text.Json;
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
/// #4249: wooden signs with text. The arena of <see cref="PosterTests"/>: a stone wall along Z at <see cref="WallX"/>, the
/// player west of it on the stone pad. A hung sign goes on the wall's west face (3); a standing one on top of the pad
/// (face 0), in the cell above it. Everything runs through the server's own handlers: the item, the text screen, the edit
/// and who may make it, the rule (Auto is Everyone, also on a hosted instance), support loss, the save, the wipe, the report.
/// </summary>
public sealed class SignTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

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
        w.Player.State.Inventory.Add(SvGameServer.SignItem, 2, 16);
        Settle(w);
        return w;
    }

    private static void Settle(NpcLifeWorld w)
    {
        for (int i = 0; i < 3; i++)
        {
            w.Server.Tick(0.05);
        }
    }

    private static void Stand(PlayerSession who, NpcLifeWorld w, int z) => who.State.Position = new Vector3f(WallX - 1.5f, w.Feet, z + 0.5f);

    /// <summary>A sign on the wall's west face at (<see cref="WallX"/>, <paramref name="y"/>, <paramref name="z"/>).</summary>
    private static PlacePosterIntent OnWall(int y, int z, string text, string frame = "") => new()
    {
        Frame = frame,
        X = WallX,
        Y = y,
        Z = z,
        Face = West,
        W = 1,
        H = 1,
        Kind = PosterKinds.Sign,
        Text = text,
    };

    /// <summary>A sign standing on top of the block at (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>).</summary>
    private static PlacePosterIntent Standing(int x, int y, int z, string text, int dir = West) => new()
    {
        X = x,
        Y = y,
        Z = z,
        Face = SignFormat.TopFace,
        W = 1,
        H = 1,
        Kind = PosterKinds.Sign,
        Text = text,
        Dir = dir,
    };

    private static string? Put(NpcLifeWorld w, PlayerSession who, PlacePosterIntent intent)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextPosterAt = 0; // the pace has a test of its own (shared with posters)
        w.Server.PlacePosterForTest(who, intent);
        return LastRefusal(w, who, before);
    }

    private static string? Edit(NpcLifeWorld w, PlayerSession who, int id, string text)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextPosterAt = 0;
        w.Server.EditSignForTest(who, new EditSignIntent { Id = id, Text = text });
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

    private static int SignItems(PlayerSession who) => who.State.Inventory.CountOf(SvGameServer.SignItem);

    // ---------------------------------------------------------------- putting one up

    [Fact]
    public void ASign_HangsOnTheWall_TakesTheSign_AndEveryoneSeesItsText()
    {
        using var w = Arena("sign_hang");
        var visitor = w.Server.AddLocalPlayer("Visitor");
        Stand(visitor, w, Cz - 4);
        Settle(w);

        Assert.Null(Put(w, w.Player, OnWall(w.Feet + 1, Cz, "Welcome  to\nmy   base! ")));

        var sign = Assert.Single(Signs(w));
        Assert.Equal((1, 1, West, "Welcome to my base!", 0), (sign.W, sign.H, sign.Face, sign.Text, sign.Dir));
        Assert.Equal(string.Empty, sign.Pixels);
        Assert.Equal(1, SignItems(w.Player));
        var added = Assert.Single(w.Transport.To<PosterAdded>(visitor));
        Assert.Equal((PosterKinds.Sign, "Welcome to my base!", NpcLifeWorld.Owner), (added.Poster.Kind, added.Poster.Text, added.Poster.Owner));
    }

    [Fact]
    public void AStandingSign_StandsOnTopOfABlock_AndLooksAlongItsDirection()
    {
        using var w = Arena("sign_standing");
        int x = WallX - 2;
        Assert.Null(Put(w, w.Player, Standing(x, w.Feet - 1, Cz, "Shop →", dir: 2)));

        var sign = Assert.Single(Signs(w));
        Assert.Equal((SignFormat.TopFace, 2), (sign.Face, sign.Dir));

        // A standing sign needs a direction; a client of ours always sends one, so a missing one is dropped without a word.
        Assert.Null(Put(w, w.Player, Standing(x, w.Feet - 1, Cz - 2, "no way", dir: 0)));
        Assert.Single(Signs(w));

        // Two signs never share a cell: a hung one in front of the wall and a standing one on the floor below it would.
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz + 2, "hung")));
        Assert.Equal("@srv.sign.occupied", Put(w, w.Player, Standing(WallX - 1, w.Feet - 1, Cz + 2, "standing")));

        // The ceiling of a block is no place for a sign: face 1 (−Y) is dropped.
        var under = Standing(x, w.Feet + 2, Cz - 4, "upside down");
        under.Face = 1;
        Assert.Null(Put(w, w.Player, under));
        Assert.Equal(2, Signs(w).Length);
    }

    [Fact]
    public void EveryRefusal_HasItsOwnReason_AndConsumesNothing()
    {
        using var w = Arena("sign_refusals");
        var p = w.Player;
        Assert.Equal("@srv.sign.empty", Put(w, p, OnWall(w.Feet, Cz, "   \n ")));

        Stand(p, w, Cz + 30);
        Assert.Equal("@srv.sign.out_of_reach", Put(w, p, OnWall(w.Feet, Cz, "far")));
        Stand(p, w, Cz);

        Assert.Equal("@srv.sign.no_wall", Put(w, p, OnWall(w.Feet + 3, Cz, "air")));
        w.Set(WallX - 1, w.Feet, Cz + 4, "stone");
        Assert.Equal("@srv.sign.blocked", Put(w, p, OnWall(w.Feet, Cz + 4, "covered")));

        Assert.Null(Put(w, p, OnWall(w.Feet, Cz, "first")));
        Assert.Equal("@srv.sign.occupied", Put(w, p, OnWall(w.Feet, Cz, "second")));

        p.State.Inventory.Remove(SvGameServer.SignItem, SignItems(p));
        Assert.Equal("@srv.sign.no_item", Put(w, p, OnWall(w.Feet + 1, Cz, "none left")));
        Assert.Single(Signs(w));
    }

    [Fact]
    public void ThePace_IsShared_WithPosters()
    {
        using var w = Arena("sign_pace");
        w.Server.PlacePosterForTest(w.Player, OnWall(w.Feet, Cz, "one"));
        int before = w.Transport.Sent.Count;
        w.Server.PlacePosterForTest(w.Player, OnWall(w.Feet + 1, Cz, "two"));
        Assert.Equal("@srv.sign.too_fast", LastRefusal(w, w.Player, before));
        Assert.Single(Signs(w));
    }

    // ---------------------------------------------------------------- the text screen

    [Fact]
    public void HateIsRefused_AndProfanityMasked_LikeChat()
    {
        using var w = Arena("sign_screen");
        Assert.Equal("@srv.sign.text_refused", Put(w, w.Player, OnWall(w.Feet, Cz, "h.i.t.l.e.r fan club")));
        Assert.Empty(Signs(w));
        Assert.Equal(2, SignItems(w.Player));

        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, "you asshole")));
        Assert.Equal("you *******", Assert.Single(Signs(w)).Text);
    }

    [Fact]
    public void OnASafeChatWorld_EvenAMaskedWord_IsRefused()
    {
        using var w = Arena("sign_safe");
        w.Server.RulesForTest.ChatMode = ChatMode.Safe;
        Assert.Equal("@srv.sign.text_refused", Put(w, w.Player, OnWall(w.Feet, Cz, "you asshole")));
        Assert.Empty(Signs(w));
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, "Cake for everyone")));
    }

    [Fact]
    public void ALongText_IsCutAtSixtyCharacters()
    {
        using var w = Arena("sign_long");
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, new string('a', 30) + " " + new string('b', 60))));
        Assert.Equal(SignFormat.MaxChars, Assert.Single(Signs(w)).Text.Length);
    }

    // ---------------------------------------------------------------- writing on it later

    [Fact]
    public void TheOwnerAndAnAdmin_ChangeTheText_AnybodyElseIsRefused()
    {
        using var w = Arena("sign_edit");
        var visitor = w.Server.AddLocalPlayer("Visitor");
        visitor.State.Role = PlayerRole.Player;
        Stand(visitor, w, Cz + 1);
        Settle(w);
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, "Open")));
        int id = Signs(w).Single().Id;

        Assert.Null(Edit(w, w.Player, id, "Closed today"));
        Assert.Equal("Closed today", Signs(w).Single().Text);
        Assert.Contains(w.Transport.To<PosterAdded>(visitor), a => a.Poster.Id == id && a.Poster.Text == "Closed today");

        Assert.Equal("@srv.sign.not_yours", Edit(w, visitor, id, "Mine now"));
        Assert.Equal("@srv.sign.text_refused", Edit(w, w.Player, id, "h.i.t.l.e.r"));
        Assert.Equal("Closed today", Signs(w).Single().Text);

        visitor.State.Role = PlayerRole.WorldAdmin;
        Assert.Null(Edit(w, visitor, id, "Open again"));
        Assert.Equal("Open again", Signs(w).Single().Text);
        Assert.Equal("@srv.sign.gone", Edit(w, w.Player, id + 7, "nothing"));
    }

    [Fact]
    public void TakingItDown_GivesTheSignBack_NotABlankPoster()
    {
        using var w = Arena("sign_takedown");
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, "bye")));
        Assert.Null(TakeDown(w, w.Player, Signs(w).Single().Id));
        Assert.Empty(Signs(w));
        Assert.Equal(2, SignItems(w.Player));
        Assert.Equal(0, w.Player.State.Inventory.CountOf("poster"));
    }

    // ---------------------------------------------------------------- support loss and the save

    [Fact]
    public void BuildingIntoItsCell_OrMiningTheBlockUnderIt_TakesAStandingSignDown()
    {
        using var w = Arena("sign_support");
        int x = WallX - 2;
        Assert.Null(Put(w, w.Player, Standing(x, w.Feet - 1, Cz, "here")));
        Assert.Null(Put(w, w.Player, Standing(x, w.Feet - 1, Cz - 2, "there")));
        int drops = w.Server.DropPackets.Sum(d => d.Items.Where(s => s.Item == SvGameServer.SignItem).Sum(s => s.Count));

        w.Player.State.Inventory.Add("stone", 1, 64);
        w.Server.PlaceBlock(NpcLifeWorld.Owner, x, w.Feet, Cz, "stone"); // into the sign's own cell
        Assert.Single(Signs(w));

        w.Server.MineBlock(NpcLifeWorld.Owner, x, w.Feet - 1, Cz - 2); // the block it stood on
        Assert.Empty(Signs(w));
        Assert.Equal(drops + 2, w.Server.DropPackets.Sum(d => d.Items.Where(s => s.Item == SvGameServer.SignItem).Sum(s => s.Count)));
    }

    [Fact]
    public void ASign_SurvivesARestart_WithItsTextAndDirection()
    {
        using var w = Arena("sign_restart");
        Assert.Null(Put(w, w.Player, Standing(WallX - 2, w.Feet - 1, Cz, "Garden", dir: 5)));
        Assert.Null(Put(w, w.Player, OnWall(w.Feet + 1, Cz, "Kitchen")));

        w.Restart();

        var back = Signs(w).OrderBy(s => s.Id).ToArray();
        Assert.Equal(new[] { ("Garden", 0, 5), ("Kitchen", West, 0) }, back.Select(s => (s.Text, s.Face, s.Dir)));
        var list = w.Server.WorldPosterPagesForTest().SelectMany(p => p.Posters).ToArray();
        Assert.All(list, p => Assert.Equal(PosterKinds.Sign, p.Kind));
    }

    // ---------------------------------------------------------------- the rule

    [Theory]
    [InlineData(SignPolicy.Everyone, true, true)]
    [InlineData(SignPolicy.Admins, true, false)]
    [InlineData(SignPolicy.Off, false, false)]
    [InlineData(SignPolicy.Auto, true, true)]
    public void TheRule_DecidesWhoPutsUpSigns(SignPolicy policy, bool admin, bool player)
    {
        using var w = Arena("sign_rule_" + policy);
        var normal = w.Server.AddLocalPlayer("Normal");
        normal.State.Role = PlayerRole.Player;
        w.Player.State.Role = PlayerRole.WorldAdmin;
        w.Server.RulesForTest.Signs = policy;

        Assert.Equal(admin, w.Server.MayPutUpSignsForTest(w.Player));
        Assert.Equal(player, w.Server.MayPutUpSignsForTest(normal));

        Stand(normal, w, Cz);
        normal.State.Inventory.Add(SvGameServer.SignItem, 1, 16);
        Assert.Equal(player ? null : policy == SignPolicy.Admins ? "@srv.sign.admins_only" : "@srv.sign.off",
            Put(w, normal, OnWall(w.Feet, Cz, "hello")));
    }

    [Fact]
    public void Auto_IsEveryone_OnAHostedFleetInstance_TooUnlikePosters()
    {
        using var w = Arena("sign_rule_hosted", c => c.JoinTokenSecret = "fleet-secret");
        var normal = w.Server.AddLocalPlayer("Normal");
        normal.State.Role = PlayerRole.Player;
        Assert.Equal(SignPolicy.Auto, w.Server.RulesForTest.Signs);
        Assert.True(w.Server.MayPutUpSignsForTest(normal));
        Assert.False(w.Server.MayHangPostersForTest(normal));
    }

    [Fact]
    public void WithSignsOff_TheyStay_CanBeTakenDown_ButNotWrittenOn()
    {
        using var w = Arena("sign_rule_off");
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, "keep")));
        int id = Signs(w).Single().Id;
        w.Server.RulesForTest.Signs = SignPolicy.Off;

        Assert.Equal("@srv.sign.off", Edit(w, w.Player, id, "changed"));
        Assert.Equal("keep", Signs(w).Single().Text);
        Assert.Null(TakeDown(w, w.Player, id));
        Assert.Empty(Signs(w));
    }

    [Fact]
    public void TheRule_GoesThroughTheWire_AndTheSave()
    {
        using var w = Arena("sign_rule_trip");
        w.Player.State.Role = PlayerRole.WorldAdmin;
        w.Server.HandlePayloadForTest(w.Player.ConnectionId, NetCodec.Encode(new SetWorldRulesIntent { Signs = "admins" }));

        Assert.Equal(SignPolicy.Admins, w.Server.RulesForTest.Signs);
        var rules = w.Transport.To<ServerRules>(w.Player).Last();
        Assert.Equal("Admins", rules.Signs);
        Assert.True(rules.SignsAllowed);

        w.Server.HandlePayloadForTest(w.Player.ConnectionId, NetCodec.Encode(new SetWorldRulesIntent { Signs = "Sometimes" }));
        Assert.Equal(SignPolicy.Admins, w.Server.RulesForTest.Signs);

        w.Restart();
        Assert.Equal(SignPolicy.Admins, w.Server.RulesForTest.Signs);
        Assert.Equal(SignPolicy.Auto, JsonSerializer.Deserialize<GameRules>("{\"Pvp\":0}")!.Signs);
    }

    // ---------------------------------------------------------------- moderation

    [Fact]
    public void SignsAndPosters_HaveTheirOwnReportAndWipe()
    {
        using var w = Arena("sign_moderation");
        var p = w.Player;
        p.State.Role = PlayerRole.WorldAdmin;
        p.State.Inventory.Add("poster", 1, 16);
        p.Throttles.NextPosterAt = 0;
        w.Server.PlacePosterForTest(p, new PlacePosterIntent
        {
            X = WallX,
            Y = w.Feet + 2,
            Z = Cz,
            Face = West,
            W = 1,
            H = 1,
            Palette = PosterFormatTests.Palette(),
            Pixels = PosterFormatTests.Pixels(1, 1),
        });

        w.Server.SetChatClockForTest(1_000);
        w.Server.Chat(NpcLifeWorld.Owner, "/reportsign");
        Assert.Contains("@srv.sign.report_none", w.Transport.TextsTo(p)); // a poster is no sign

        Assert.Null(Put(w, p, OnWall(w.Feet, Cz, "report me")));
        w.Server.SetChatClockForTest(60_000);
        w.Server.Chat(NpcLifeWorld.Owner, "/reportsign");
        Assert.Contains("@srv.sign.report_sent", w.Transport.TextsTo(p));

        void Wipe(string verb) => w.Server.HandlePayloadForTest(p.ConnectionId,
            NetCodec.Encode(new AdminCommandIntent { Command = verb, StringArg = "all" }));

        Wipe("posterwipe");
        Assert.Single(Signs(w));
        Assert.Contains("@srv.admin.poster_wiped:1", w.Transport.TextsTo(p));

        Wipe("signwipe");
        Assert.Empty(w.Server.WorldPostersForTest());
        Assert.Contains("@srv.admin.sign_wiped:1", w.Transport.TextsTo(p));
        Wipe("signwipe");
        Assert.Contains("@srv.admin.sign_none:all", w.Transport.TextsTo(p));
    }

    [Fact]
    public void TheSignTexts_AreInBothLanguages()
    {
        string[] keys =
        {
            "srv.sign.off", "srv.sign.admins_only", "srv.sign.too_fast", "srv.sign.out_of_reach", "srv.sign.no_wall",
            "srv.sign.blocked", "srv.sign.occupied", "srv.sign.protected", "srv.sign.not_yours", "srv.sign.cap",
            "srv.sign.no_item", "srv.sign.gone", "srv.sign.not_your_ship", "srv.sign.empty", "srv.sign.text_refused",
            "srv.sign.report_none", "srv.sign.report_sent", "srv.admin.usage_signwipe", "srv.admin.sign_none", "srv.admin.sign_wiped",
            "ui.chat.help_signs", "ui.admin.help_signs", "ui.cmd.usage_signwipe", "ui.admin.kind_sign", "item.sign.name", "item.sign.desc",
            "ui.rules.signs", "ui.rules.signs.hint", "ui.rules.signs_auto", "ui.rules.signs_off", "ui.rules.signs_admins", "ui.rules.signs_everyone",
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
