// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The rivalry of the two restaurants (#4219): the Blocks Restaurant's keeper talks down Blocks King's burgers, Blocks King's
/// keeper the Blocks Restaurant's fries — five written lines a side, in English and German, said in turn on every Talk and as
/// the greeting of the trade window, never an AI line. A keeper of any other theme, and a burger vendor who keeps no landmark,
/// talk as before; the trade itself is untouched.
/// </summary>
public sealed class KeeperBanterTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    private static readonly string[] Brands = { "Blocks King", "Blocks Restaurant", "Emsi Diner" };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_banter_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        _repos.ForEach(r => r.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    /// <summary>An AI backend that counts every NPC-line request (and answers none).</summary>
    private sealed class CountingAi : IAiMissionProvider
    {
        public int LineRequests;
        public MissionPlan? Generate(string context) => null;
        public string? GenerateNpcLine(NpcLineRequest request) { LineRequests++; return "An AI line."; }
        public MissionTextResult? GenerateMissionText(MissionTextRequest request) => null;
        public string[]? GenerateNpcLines(NpcLinesRequest request) { LineRequests++; return new[] { "An AI line." }; }
    }

    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Player, CountingAi Ai) Start(string name, string locale = "en")
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var transport = new RecordingTransport();
        var ai = new CountingAi();
        var server = new SvGameServer(new ServerConfig
        {
            WorldName = name,
            Seed = 4219,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceLodges = false,
            PlaceLandmarks = false,
            AiLevel = AiLevel.TextOnly,
        }, Content, transport, repo, logger: null, aiProvider: ai);
        server.Start();
        server.RunAiLinesSynchronouslyForTest();
        var player = server.AddLocalPlayer("Taster", locale);
        player.State.AboardShip = false;
        player.State.Position = new Vector3f(0.5f, 200, 0.5f);
        return (server, transport, player, ai);
    }

    private static List<NpcGreeting> Greetings(RecordingTransport t, PlayerSession p, int npc)
        => t.Sent.Where(s => s.Conn == p.ConnectionId).Select(s => s.Msg).OfType<NpcGreeting>().Where(g => g.NpcId == npc).ToList();

    private static string Line(string locale, string side, int n) => TestLocales.Load(locale)[$"npc.banter.{side}.{n}"];

    // ---------------------------------------------------------------- the lines

    [Fact]
    public void TheSidesAndTheirKeys_AreAPureMapping()
    {
        Assert.Equal(5, KeeperBanter.LineCount);
        Assert.Equal("fries", KeeperBanter.SideOf("fries"));
        Assert.Equal("burgers", KeeperBanter.SideOf("Burgers"));
        Assert.Null(KeeperBanter.SideOf("grocer"));
        Assert.Null(KeeperBanter.SideOf(null));
        Assert.Equal("npc.banter.fries.1", KeeperBanter.KeyFor("fries", 0));
        Assert.Equal("npc.banter.burgers.5", KeeperBanter.KeyFor("burgers", 4));
        Assert.Equal("npc.banter.fries.1", KeeperBanter.KeyFor("fries", 5)); // round again
        Assert.Equal("npc.banter.fries.5", KeeperBanter.KeyFor("fries", -1));
    }

    /// <summary>Five lines a side in English and German, all different; each names the rival's brand (untranslated), the
    /// same brands in both languages; the Emsi Diner turns up in one or two lines and nowhere else in the game.</summary>
    [Fact]
    public void EverySideHasFiveWrittenLines_InEnglishAndGerman_TheBrandsUntranslated()
    {
        var en = TestLocales.Load("en");
        var de = TestLocales.Load("de");
        var all = new List<string>();
        foreach (string side in KeeperBanter.Sides)
        {
            string rival = side == KeeperBanter.Fries ? "Blocks King" : "Blocks Restaurant";
            for (int n = 1; n <= KeeperBanter.LineCount; n++)
            {
                string key = $"npc.banter.{side}.{n}";
                Assert.True(en.ContainsKey(key) && de.ContainsKey(key), $"{key} is missing");
                Assert.NotEqual(en[key], de[key]);
                Assert.Contains(rival, en[key], StringComparison.Ordinal);
                Assert.Equal(Brands.Where(b => en[key].Contains(b, StringComparison.Ordinal)), Brands.Where(b => de[key].Contains(b, StringComparison.Ordinal)));
                Assert.True(en[key].Length <= 140, $"{key} is long for a speech bubble");
                all.Add(en[key]);
            }

            Assert.False(en.ContainsKey($"npc.banter.{side}.{KeeperBanter.LineCount + 1}"), "a sixth line would never be said");
        }

        Assert.Equal(all.Count, all.Distinct(StringComparer.Ordinal).Count());
        Assert.InRange(all.Count(l => l.Contains("Emsi Diner", StringComparison.Ordinal)), 1, 2);
        Assert.Equal(2, en.Values.Count(v => v.Contains("Emsi Diner", StringComparison.Ordinal))); // only these lines know it
    }

    // ---------------------------------------------------------------- in the world

    /// <summary>Every Talk carries exactly one line, in turn — as the bubble beside the vendor's own talk, which stays (the
    /// dialogues and the favour chain of a vendor are not taken away by the banter).</summary>
    [Fact]
    public void TheRestaurantsKeeper_SaysItsLinesInTurn_OnEveryTalk_BesideTheVendorsOwnTalk()
    {
        var (server, transport, player, _) = Start("banter_fries");
        int keeper = server.AddLandmarkKeeperForTest(new Vector3f(1.7f, 200, 0.5f), "blocks_restaurant", "fries");
        string me = player.State.PlayerId;

        for (int talk = 0; talk < KeeperBanter.LineCount + 1; talk++)
        {
            server.TalkToNpcForTest(me, keeper);
            var greetings = Greetings(transport, player, keeper);
            Assert.Equal(talk + 1, greetings.Count); // one line a talk, never two
            Assert.Equal(Line("en", "fries", (talk % KeeperBanter.LineCount) + 1), greetings.Last().Text);
            Assert.Equal(NpcGestures.HeadShake, greetings.Last().Gesture);
            Assert.NotNull(server.ActiveDialogForTest(me)); // the vendor's own talk, as for every vendor
        }

        server.Stop();
    }

    /// <summary>Blocks King's keeper (any world that has one) greets a German player with its side's lines when the trade window
    /// opens — once per greeting cooldown, an explicit Talk always — and the greeting never asks the AI.</summary>
    [Fact]
    public void BlocksKingsKeeper_GreetsTheTradeWindowWithTheNextLine_PacedByTheCooldown()
    {
        var (server, transport, player, ai) = Start("banter_burgers", "de");
        int keeper = server.AddLandmarkKeeperForTest(new Vector3f(1.7f, 200, 0.5f), "blocks_king", "burgers");
        string me = player.State.PlayerId;

        Assert.True(server.EmitGreetingForTest(me, "vendor"));
        Assert.Equal(Line("de", "burgers", 1), Greetings(transport, player, keeper).Last().Text);
        Assert.True(server.EmitGreetingForTest(me, "vendor")); // the window again, right away: no second line
        Assert.Single(Greetings(transport, player, keeper));
        server.TickGreetingsForTest();
        Assert.Equal(0, ai.LineRequests); // the greeting is the written line — the AI is never asked for one

        server.TalkToNpcForTest(me, keeper);
        Assert.Equal(Line("de", "burgers", 2), Greetings(transport, player, keeper).Last().Text);
        Assert.Equal(2, Greetings(transport, player, keeper).Count);
        server.Stop();
    }

    [Fact]
    public void AKeeperOfAnotherTheme_AndABurgerVendorWithoutALandmark_TalkAsBefore()
    {
        var (server, transport, player, _) = Start("banter_others");
        string me = player.State.PlayerId;
        var lines = KeeperBanter.Sides.SelectMany(s => Enumerable.Range(1, KeeperBanter.LineCount).Select(n => Line("en", s, n))).ToHashSet();

        int grocer = server.AddLandmarkKeeperForTest(new Vector3f(1.7f, 200, 0.5f), "sample_store", "grocer");
        server.TalkToNpcForTest(me, grocer);
        Assert.NotNull(server.ActiveDialogForTest(me)); // the vendor's own talk
        Assert.DoesNotContain(Greetings(transport, player, grocer), g => lines.Contains(g.Text));
        server.RemoveNpcForTest(grocer);

        int stall = server.AddLandmarkKeeperForTest(new Vector3f(1.7f, 200, 0.5f), string.Empty, "burgers");
        server.TalkToNpcForTest(me, stall);
        Assert.NotNull(server.ActiveDialogForTest(me));
        Assert.DoesNotContain(Greetings(transport, player, stall), g => lines.Contains(g.Text));
        server.Stop();
    }

    [Fact]
    public void TheTrade_IsUntouched_ByTheBanter()
    {
        var (server, transport, player, _) = Start("banter_trade");
        int keeper = server.AddLandmarkKeeperForTest(new Vector3f(1.7f, 200, 0.5f), "blocks_restaurant", "fries");
        string me = player.State.PlayerId;
        for (int i = 0; i < player.State.Inventory.SlotCount; i++)
        {
            player.State.Inventory.SetSlot(i, null);
        }

        server.SetCreditsForTest(me, 1000);

        server.TalkToNpcForTest(me, keeper);
        Assert.Single(Greetings(transport, player, keeper));
        var fries = server.MarketTradeForTest(me, new MarketTradeIntent { VendorId = keeper, Item = "fries", Lot = 1 });
        Assert.True(fries.Success, fries.Reason);
        var burger = server.MarketTradeForTest(me, new MarketTradeIntent { VendorId = keeper, Item = "burger", Lot = 3 }); // Blocks King's lot: the wrong keeper
        Assert.Equal("@srv.market.not_offered", burger.Reason);
        Assert.Equal(1, player.State.Inventory.CountOf("fries"));
        Assert.Equal(0, player.State.Inventory.CountOf("burger"));
        Assert.Equal(1000 + fries.Credits, server.CreditsForTest(me));
        Assert.True(fries.Credits < 0);
        server.Stop();
    }
}
