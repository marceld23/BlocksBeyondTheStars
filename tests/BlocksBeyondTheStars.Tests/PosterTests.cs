// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4141/#4144: posters in a world. A stone wall runs along Z at <see cref="WallX"/>, three blocks high; the player stands
/// west of it, so a poster on its west face (face 3, −X) looks into the column at <c>WallX − 1</c> and its picture runs
/// toward −Z. Everything goes through the server's own handlers: the rule, every refusal, the blank poster taken and given
/// back, support loss, the save, the paged list, the report and the wipe.
/// </summary>
public sealed class PosterTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    private const int Cx = NpcLifeWorld.Cx, Cz = NpcLifeWorld.Cz;
    private const int WallX = Cx + 3;
    private const int West = 3; // the wall face toward −X

    private static void Wall(NpcLifeWorld w, int fromZ = Cz - 8, int toZ = Cz + 8, int height = 3)
    {
        for (int z = fromZ; z <= toZ; z++)
        {
            for (int y = 0; y < height; y++)
            {
                w.Set(WallX, w.Feet + y, z, "stone");
            }
        }
    }

    /// <summary>The arena with a wall and the owner in front of it holding one blank poster, as a plain player.</summary>
    private static NpcLifeWorld Arena(string name, Action<ServerConfig>? configure = null)
    {
        var w = new NpcLifeWorld(Content, name, configure: configure);
        Wall(w);
        Stand(w.Player, w, Cz);
        w.Player.State.Inventory.Add("poster", 1, 16);
        Settle(w);
        return w;
    }

    /// <summary>A few ticks: every client's queued poster list goes out, so single changes reach it as such.</summary>
    private static void Settle(NpcLifeWorld w)
    {
        for (int i = 0; i < 3; i++)
        {
            w.Server.Tick(0.05);
        }
    }

    private static void Stand(PlayerSession who, NpcLifeWorld w, int z) => who.State.Position = new Vector3f(WallX - 1.5f, w.Feet, z + 0.5f);

    private static PlacePosterIntent Intent(int x, int y, int z, int face = West, int wide = 1, int high = 1, string frame = "") => new()
    {
        Frame = frame,
        X = x,
        Y = y,
        Z = z,
        Face = face,
        W = wide,
        H = high,
        Palette = PosterFormatTests.Palette(),
        Pixels = PosterFormatTests.Pixels(wide, high),
    };

    private static string? Hang(NpcLifeWorld w, PlayerSession who, PlacePosterIntent intent)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextPosterAt = 0; // the pace has a test of its own
        w.Server.PlacePosterForTest(who, intent);
        return w.Transport.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;
    }

    private static string? TakeDown(NpcLifeWorld w, PlayerSession who, int id)
    {
        int before = w.Transport.Sent.Count;
        w.Server.RemovePosterForTest(who, new RemovePosterIntent { Id = id });
        return w.Transport.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;
    }

    private static int Posters(PlayerSession who) => who.State.Inventory.CountOf("poster");

    // ---------------------------------------------------------------- hanging and taking down

    [Fact]
    public void APoster_HangsOnTheWall_TakesTheBlankPoster_AndEveryoneHearsOfIt()
    {
        using var w = Arena("poster_hang");
        var visitor = w.Server.AddLocalPlayer("Visitor");
        Stand(visitor, w, Cz - 4);
        Settle(w);

        Assert.Null(Hang(w, w.Player, Intent(WallX, w.Feet, Cz + 1, wide: 2, high: 2)));

        var poster = Assert.Single(w.Server.WorldPostersForTest());
        Assert.Equal((2, 2, West), (poster.W, poster.H, poster.Face));
        Assert.Equal(w.Player.State.PlayerId, poster.OwnerId);
        Assert.Equal(0, Posters(w.Player));
        var added = Assert.Single(w.Transport.To<PosterAdded>(visitor));
        Assert.Equal(string.Empty, added.Frame);
        Assert.Equal(poster.Id, added.Poster.Id);
        Assert.Equal(NpcLifeWorld.Owner, added.Poster.Owner);
    }

    [Fact]
    public void TakingItDown_GivesTheBlankPosterBack_AndAFullInventoryRefuses()
    {
        using var w = Arena("poster_takedown");
        Assert.Null(Hang(w, w.Player, Intent(WallX, w.Feet, Cz)));
        int id = w.Server.WorldPostersForTest().Single().Id;

        w.Player.State.Inventory.Add("stone", 100_000, 64); // every slot full
        Assert.Equal("@inventory_full", TakeDown(w, w.Player, id));
        Assert.Single(w.Server.WorldPostersForTest());

        w.Player.State.Inventory.Remove("stone", 64);
        Assert.Null(TakeDown(w, w.Player, id));
        Assert.Empty(w.Server.WorldPostersForTest());
        Assert.Equal(1, Posters(w.Player));
        Assert.Contains(w.Transport.To<PosterRemoved>(w.Player), r => r.Id == id && r.Frame.Length == 0);
        Assert.Equal("@srv.poster.gone", TakeDown(w, w.Player, id));
    }

    [Fact]
    public void InCreativeMode_NoBlankPosterIsNeeded_AndNoneComesBack()
    {
        using var w = Arena("poster_creative");
        w.Player.State.Inventory.Remove("poster", 1);
        w.Player.State.ModeOverride = PlayerModeOverride.Creative;

        Assert.Null(Hang(w, w.Player, Intent(WallX, w.Feet, Cz)));
        Assert.Null(TakeDown(w, w.Player, w.Server.WorldPostersForTest().Single().Id));
        Assert.Equal(0, Posters(w.Player));
    }

    // ---------------------------------------------------------------- every refusal

    [Fact]
    public void EveryRefusal_HasItsOwnReason_AndConsumesNothing()
    {
        using var w = Arena("poster_refusals");
        var p = w.Player;

        // A payload no client of ours sends is dropped without a word.
        var broken = Intent(WallX, w.Feet, Cz);
        broken.Pixels = broken.Pixels.Substring(1);
        Assert.Null(Hang(w, p, broken));
        Assert.Null(Hang(w, p, Intent(WallX, w.Feet, Cz, face: 1)));

        Stand(p, w, Cz + 30);
        Assert.Equal("@srv.poster.out_of_reach", Hang(w, p, Intent(WallX, w.Feet, Cz)));
        Stand(p, w, Cz);

        Assert.Equal("@srv.poster.no_wall", Hang(w, p, Intent(WallX, w.Feet + 3, Cz)));          // air above the wall
        Assert.Equal("@srv.poster.no_wall", Hang(w, p, Intent(WallX, w.Feet + 2, Cz, high: 2))); // half of it over the top
        w.Set(WallX, w.Feet + 1, Cz - 2, "stone", ShapeCode.Pack(BlockShape.Slab, 0));
        Assert.Equal("@srv.poster.no_wall", Hang(w, p, Intent(WallX, w.Feet + 1, Cz - 2)));      // a slab is no full cube

        w.Set(WallX - 1, w.Feet, Cz + 4, "stone");
        Assert.Equal("@srv.poster.blocked", Hang(w, p, Intent(WallX, w.Feet, Cz + 4)));

        Assert.Equal(1, Posters(p));
        Assert.Null(Hang(w, p, Intent(WallX, w.Feet, Cz)));
        p.State.Inventory.Add("poster", 1, 16);
        Assert.Equal("@srv.poster.occupied", Hang(w, p, Intent(WallX, w.Feet, Cz + 1, wide: 2)));

        p.State.Inventory.Remove("poster", 1);
        Assert.Equal("@srv.poster.no_item", Hang(w, p, Intent(WallX, w.Feet + 1, Cz)));
        Assert.Single(w.Server.WorldPostersForTest());
    }

    [Fact]
    public void ThePace_IsOnePosterEveryTwoSeconds()
    {
        using var w = Arena("poster_pace");
        w.Player.State.Inventory.Add("poster", 1, 16);
        w.Server.PlacePosterForTest(w.Player, Intent(WallX, w.Feet, Cz));
        int before = w.Transport.Sent.Count;
        w.Server.PlacePosterForTest(w.Player, Intent(WallX, w.Feet + 1, Cz));
        Assert.Contains(w.Transport.Sent.Skip(before).Select(s => s.Msg).OfType<ActionRejected>(), r => r.Reason == "@srv.poster.too_fast");
        Assert.Single(w.Server.WorldPostersForTest());
        Assert.Equal(1, Posters(w.Player));
    }

    [Fact]
    public void AForeignBase_KeepsItsWalls_AndItsOwnersPosters()
    {
        using var w = Arena("poster_base");
        w.FoundBase();
        Assert.Null(Hang(w, w.Player, Intent(WallX, w.Feet, Cz))); // the owner decorates their own base

        var stranger = w.Server.AddLocalPlayer("Stranger");
        stranger.State.Role = PlayerRole.Player;
        Stand(stranger, w, Cz);
        stranger.State.Inventory.Add("poster", 1, 16);
        Assert.Equal("@srv.poster.protected", Hang(w, stranger, Intent(WallX, w.Feet + 1, Cz)));
        Assert.Equal("@srv.poster.not_yours", TakeDown(w, stranger, w.Server.WorldPostersForTest().Single().Id));
        Assert.Equal(1, Posters(stranger));
        Assert.Single(w.Server.WorldPostersForTest());
    }

    [Fact]
    public void AWorld_HoldsSixtyFourPosters()
    {
        using var w = Arena("poster_cap");
        var p = w.Player;
        p.State.InstantBuild = true; // free, so the test is about the cap
        Wall(w, Cz - 8, Cz + 7, height: 4);
        for (int z = Cz - 8; z <= Cz + 7; z++)
        {
            Stand(p, w, z);
            for (int y = 0; y < 4; y++)
            {
                Assert.Null(Hang(w, p, Intent(WallX, w.Feet + y, z)));
            }
        }

        Assert.Equal(SvGameServer.MaxPostersPerWorld, w.Server.WorldPostersForTest().Count);
        p.State.Position = new Vector3f(WallX + 1.5f, w.Feet, Cz + 0.5f);
        Assert.Equal("@srv.poster.cap", Hang(w, p, Intent(WallX, w.Feet, Cz, face: 2))); // the wall's other side
    }

    // ---------------------------------------------------------------- support loss

    [Fact]
    public void MiningTheWall_TakesThePosterOff_AndItFallsAsABlankPoster()
    {
        using var w = Arena("poster_mined");
        Assert.Null(Hang(w, w.Player, Intent(WallX, w.Feet + 1, Cz, high: 2)));
        int id = w.Server.WorldPostersForTest().Single().Id;
        int drops = w.Server.DropPackets.Sum(d => d.Items.Where(s => s.Item == "poster").Sum(s => s.Count));

        w.Server.MineBlock(NpcLifeWorld.Owner, WallX, w.Feet + 2, Cz);

        Assert.True(w.Server.World.GetBlock(new Vector3i(WallX, w.Feet + 2, Cz)).IsAir);
        Assert.Empty(w.Server.WorldPostersForTest());
        Assert.Contains(w.Transport.To<PosterRemoved>(w.Player), r => r.Id == id);
        Assert.Equal(drops + 1, w.Server.DropPackets.Sum(d => d.Items.Where(s => s.Item == "poster").Sum(s => s.Count)));
    }

    [Fact]
    public void BuildingInFront_TakesThePosterOff_ABlockBesideItDoesNot()
    {
        using var w = Arena("poster_built_over");
        Assert.Null(Hang(w, w.Player, Intent(WallX, w.Feet, Cz + 1, wide: 2)));
        w.Player.State.Inventory.Add("stone", 2, 64);

        w.Server.PlaceBlock(NpcLifeWorld.Owner, WallX - 1, w.Feet, Cz + 2, "stone"); // beside the picture: it stays
        Assert.Single(w.Server.WorldPostersForTest());

        w.Server.PlaceBlock(NpcLifeWorld.Owner, WallX - 1, w.Feet, Cz, "stone"); // in front of its right half
        Assert.False(w.Server.World.GetBlock(new Vector3i(WallX - 1, w.Feet, Cz)).IsAir);
        Assert.Empty(w.Server.WorldPostersForTest());
    }

    [Fact]
    public void SnowSettlingInFront_OnlyCoversThePoster()
    {
        // The weather writes its snow without a player behind it. A drift in front of a picture must not take it down:
        // the poster is still there when the snow melts.
        using var w = Arena("poster_snowed_in");
        Assert.Null(Hang(w, w.Player, Intent(WallX, w.Feet, Cz)));
        var front = new Vector3i(WallX - 1, w.Feet, Cz);

        w.Server.World.SetBlock(front, Content.GetBlock("snow")!.NumericId);

        Assert.False(w.Server.World.GetBlock(front).IsAir);
        Assert.Single(w.Server.WorldPostersForTest());
    }

    // ---------------------------------------------------------------- the save and the list

    [Fact]
    public void APoster_SurvivesARestart()
    {
        using var w = Arena("poster_restart");
        Assert.Null(Hang(w, w.Player, Intent(WallX, w.Feet, Cz + 1, wide: 3, high: 2)));
        var hung = w.Server.WorldPostersForTest().Single();

        w.Restart();

        var back = Assert.Single(w.Server.WorldPostersForTest());
        Assert.Equal((hung.Id, hung.X, hung.Y, hung.Z, hung.Face, hung.Pixels, hung.OwnerName),
            (back.Id, back.X, back.Y, back.Z, back.Face, back.Pixels, back.OwnerName));

        // Taken down after the restart, it is gone for good — and a new one gets a new id.
        w.Player.State.Position = new Vector3f(WallX - 1.5f, w.Feet, Cz + 0.5f);
        Assert.Null(TakeDown(w, w.Player, back.Id));
        Assert.Null(Hang(w, w.Player, Intent(WallX, w.Feet, Cz)));
        Assert.NotEqual(back.Id, w.Server.WorldPostersForTest().Single().Id);
    }

    [Fact]
    public void AClientJoiningOverTheNetwork_GetsThePagedList()
    {
        string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bbts_posterjoin_" + Guid.NewGuid().ToString("N"));
        using var repo = new SqliteWorldRepository(new SaveGamePaths(root, "poster_join"));
        var link = new LoopbackLink();
        var server = new SvGameServer(new ServerConfig { WorldName = "poster_join", Seed = 1, AutoSaveIntervalMinutes = 9999 },
            Content, new LoopbackServerTransport(link), repo);
        server.Start();
        try
        {
            var hanger = server.AddLocalPlayer("Hanger");
            hanger.State.InstantBuild = true;
            var at = hanger.State.Position;
            int x = (int)Math.Floor(at.X) + 2, y = (int)Math.Floor(at.Y), z = (int)Math.Floor(at.Z);
            var stone = Content.GetBlock("stone")!.NumericId;
            for (int dy = 0; dy < 2; dy++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    server.World.SetBlock(new Vector3i(x, y + dy, z + dz), stone);
                    server.World.SetBlock(new Vector3i(x - 1, y + dy, z + dz), BlocksBeyondTheStars.Shared.Primitives.BlockId.Air);
                }
            }

            server.PlacePosterForTest(hanger, Intent(x, y, z + 1, wide: 3, high: 2));
            int id = Assert.Single(server.WorldPostersForTest()).Id;

            var client = new LoopbackClientTransport(link);
            var inbox = new System.Collections.Generic.List<object>();
            client.PayloadReceived += payload => { if (NetCodec.Decode(payload) is { } m) { inbox.Add(m); } };
            client.Connect("loopback", 0);
            client.Send(NetCodec.Encode(new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = "Newcomer" }),
                DeliveryMode.ReliableOrdered);
            for (int i = 0; i < 6; i++)
            {
                server.Tick(0.1);
                client.Poll();
            }

            var pages = inbox.OfType<PosterList>().Where(l => l.Frame.Length == 0).ToList();
            Assert.NotEmpty(pages);
            Assert.True(pages[0].Reset);
            Assert.True(pages[^1].Final);
            var poster = Assert.Single(pages.SelectMany(l => l.Posters));
            Assert.Equal((id, 3, 2, "Hanger"), (poster.Id, poster.W, poster.H, poster.Owner));
            Assert.Equal(PosterFormatTests.Pixels(3, 2), poster.Pixels);
            Assert.All(pages, l => Assert.True(NetCodec.EncodeJson(l).Length <= NetCodec.MaxJsonPayloadBytes / 2));
        }
        finally
        {
            server.Stop();
        }
    }

    // ---------------------------------------------------------------- the world rule (#4144)

    [Theory]
    [InlineData(PosterPolicy.Everyone, true, true)]
    [InlineData(PosterPolicy.Admins, true, false)]
    [InlineData(PosterPolicy.Off, false, false)]
    [InlineData(PosterPolicy.Auto, true, true)]
    public void TheRule_DecidesWhoHangs_OnASelfHostedServer(PosterPolicy policy, bool admin, bool player)
    {
        using var w = Arena("poster_rule_" + policy);
        var normal = w.Server.AddLocalPlayer("Normal");
        normal.State.Role = PlayerRole.Player;
        w.Player.State.Role = PlayerRole.WorldAdmin;
        w.Server.RulesForTest.Posters = policy;

        Assert.Equal(admin, w.Server.MayHangPostersForTest(w.Player));
        Assert.Equal(player, w.Server.MayHangPostersForTest(normal));

        Stand(normal, w, Cz);
        normal.State.Inventory.Add("poster", 1, 16);
        string? refusal = Hang(w, normal, Intent(WallX, w.Feet, Cz));
        Assert.Equal(player ? null : policy == PosterPolicy.Admins ? "@srv.poster.admins_only" : "@srv.poster.off", refusal);
    }

    [Fact]
    public void Auto_IsOff_OnAHostedFleetInstance_ForAdminsToo()
    {
        using var w = Arena("poster_rule_hosted", c => c.JoinTokenSecret = "fleet-secret");
        w.Player.State.Role = PlayerRole.WorldAdmin;
        Assert.Equal(PosterPolicy.Auto, w.Server.RulesForTest.Posters);
        Assert.False(w.Server.MayHangPostersForTest(w.Player));

        w.Server.RulesForTest.Posters = PosterPolicy.Admins; // the owner may still switch it on for themselves
        Assert.True(w.Server.MayHangPostersForTest(w.Player));
    }

    [Fact]
    public void WithPostersOff_AHungPosterStaysAndCanStillBeTakenDown()
    {
        using var w = Arena("poster_rule_off");
        Assert.Null(Hang(w, w.Player, Intent(WallX, w.Feet, Cz)));
        w.Server.RulesForTest.Posters = PosterPolicy.Off;

        Assert.Single(w.Server.WorldPostersForTest());
        Assert.Null(TakeDown(w, w.Player, w.Server.WorldPostersForTest().Single().Id));
        Assert.Empty(w.Server.WorldPostersForTest());
    }

    [Fact]
    public void TheRule_GoesThroughTheWire_AndTheSave()
    {
        using var w = Arena("poster_rule_trip");
        w.Player.State.Role = PlayerRole.WorldAdmin;
        w.Server.HandlePayloadForTest(w.Player.ConnectionId, NetCodec.Encode(new SetWorldRulesIntent { Posters = "admins" }));

        Assert.Equal(PosterPolicy.Admins, w.Server.RulesForTest.Posters);
        Assert.Equal(PosterPolicy.Admins, w.Server.Metadata.RulesOverride!.Posters);
        var rules = w.Transport.To<ServerRules>(w.Player).Last();
        Assert.Equal("Admins", rules.Posters);
        Assert.True(rules.PostersAllowed);

        w.Server.HandlePayloadForTest(w.Player.ConnectionId, NetCodec.Encode(new SetWorldRulesIntent { Posters = "Sometimes" }));
        Assert.Equal(PosterPolicy.Admins, w.Server.RulesForTest.Posters); // an unknown value leaves it

        w.Restart();
        Assert.Equal(PosterPolicy.Admins, w.Server.RulesForTest.Posters);

        // A save written before posters has no field: it reads Auto.
        Assert.Equal(PosterPolicy.Auto, JsonSerializer.Deserialize<GameRules>("{\"Pvp\":0}")!.Posters);
        Assert.Equal(PosterPolicy.Everyone, JsonSerializer.Deserialize<GameRules>(JsonSerializer.Serialize(new GameRules { Posters = PosterPolicy.Everyone }))!.Posters);
    }

    // ---------------------------------------------------------------- moderation (#4144)

    [Fact]
    public void ReportPoster_FlagsTheNearestOne_OrSaysThereIsNone()
    {
        using var w = Arena("poster_report");
        w.Server.SetChatClockForTest(1_000);
        w.Server.Chat(NpcLifeWorld.Owner, "/reportposter");
        Assert.Contains("@srv.poster.report_none", w.Transport.TextsTo(w.Player));

        Assert.Null(Hang(w, w.Player, Intent(WallX, w.Feet, Cz)));
        w.Server.SetChatClockForTest(60_000); // past the chat pace
        w.Server.Chat(NpcLifeWorld.Owner, "/reportposter");
        Assert.Contains("@srv.poster.report_sent", w.Transport.TextsTo(w.Player));
    }

    [Fact]
    public void PosterWipe_TakesDownByPlayerIdOrAll_AndGivesNothingBack()
    {
        using var w = Arena("poster_wipe");
        var p = w.Player;
        p.State.Role = PlayerRole.WorldAdmin;
        p.State.InstantBuild = true;
        for (int y = 0; y < 3; y++)
        {
            Assert.Null(Hang(w, p, Intent(WallX, w.Feet + y, Cz)));
        }

        var stranger = w.Server.AddLocalPlayer("Stranger");
        stranger.State.Role = PlayerRole.Player;
        Stand(stranger, w, Cz + 3);
        stranger.State.Inventory.Add("poster", 1, 16);
        Assert.Null(Hang(w, stranger, Intent(WallX, w.Feet, Cz + 3)));

        void Wipe(string arg) => w.Server.HandlePayloadForTest(p.ConnectionId,
            NetCodec.Encode(new AdminCommandIntent { Command = "posterwipe", StringArg = arg }));

        Wipe("Stranger");
        Assert.Equal(3, w.Server.WorldPostersForTest().Count);
        Assert.Contains("@srv.admin.poster_wiped:1", w.Transport.TextsTo(p));
        Assert.Equal(0, Posters(stranger));

        Wipe("#" + w.Server.WorldPostersForTest()[0].Id);
        Assert.Equal(2, w.Server.WorldPostersForTest().Count);

        Wipe("Nobody");
        Assert.Contains("@srv.admin.poster_none:Nobody", w.Transport.TextsTo(p));

        Wipe("all");
        Assert.Empty(w.Server.WorldPostersForTest());

        // A player who is no admin cannot wipe.
        stranger.State.Inventory.Add("poster", 1, 16);
        Assert.Null(Hang(w, stranger, Intent(WallX, w.Feet + 1, Cz + 3)));
        w.Server.HandlePayloadForTest(stranger.ConnectionId, NetCodec.Encode(new AdminCommandIntent { Command = "posterwipe", StringArg = "all" }));
        Assert.Single(w.Server.WorldPostersForTest());
    }

    [Fact]
    public void ThePosterTexts_AreInBothLanguages()
    {
        string[] keys =
        {
            "srv.poster.off", "srv.poster.admins_only", "srv.poster.too_fast", "srv.poster.out_of_reach", "srv.poster.no_wall",
            "srv.poster.blocked", "srv.poster.occupied", "srv.poster.protected", "srv.poster.not_yours", "srv.poster.cap",
            "srv.poster.no_item", "srv.poster.gone", "srv.poster.not_your_ship", "srv.poster.report_none", "srv.poster.report_sent",
            "srv.admin.usage_posterwipe", "srv.admin.poster_none", "srv.admin.poster_wiped",
            "ui.chat.help_posters", "ui.admin.help_posters", "ui.cmd.usage_posterwipe",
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
