// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.Tests.Helpers;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4924 on a running server: red fluid on a small white eye wakes one Grand Technician (what it takes, what changes, who hears of
/// it, in which order), every refusal takes nothing, it is there exactly once after a restart, it gives air and peace, nobody
/// builds a base on top of it, it moves when walled in, it only hums until it gets a Language Memory, and it says and hears
/// nothing a settler would. A world without these ruins never runs any of it.
/// </summary>
public sealed class AquarisTests : IDisposable
{
    private const string Fluid = AquarisSystem.FluidItem;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_aquaris_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly GameContent _content = CivilizationTestWorlds.SeaContent("meadowlands");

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

    // ---------------------------------------------------------------- the world

    private SvGameServer Start(string name, out RecordingTransport transport, GameContent? content = null, GameMode mode = GameMode.Survival)
    {
        transport = new RecordingTransport();
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = CivilizationTestWorlds.Config(name, "meadowlands");
        config.Rules.GameMode = mode;
        config.Rules.AdminCheats = config.Rules.AllowCheatsInSurvival = true; // for /technician
        var server = new SvGameServer(config, content ?? _content, transport, repo);
        server.Start();
        return server;
    }

    /// <summary>A server whose start world is the Grand Technicians' home, with a sunken house in its sea.</summary>
    private SvGameServer Sea(string name, out RecordingTransport transport, GameMode mode = GameMode.Survival)
    {
        var server = Start(name, out transport, mode: mode);
        server.Metadata.CivilizationHomes[SvGameServer.TechnicianCivilization] = new List<string> { server.World.LocationId };
        return server;
    }

    /// <summary>A cell of open sea over the house, everything round it loaded.</summary>
    private static Vector3i OpenSea(SvGameServer server, int east = 0)
    {
        var site = Assert.Single(server.CivilizationSitesForTest);
        var at = CivilizationTestWorlds.At(server, site, (site.Structure.Width / 2) + east, site.Structure.Height + 2, site.Structure.Length / 2).ToBlock();
        for (int x = -32; x <= 32; x += 8)
        {
            for (int y = -24; y <= 24; y += 8)
            {
                for (int z = -32; z <= 32; z += 8)
                {
                    server.World.GetBlock(new Vector3i(at.X + x, at.Y + y, at.Z + z));
                }
            }
        }

        return at;
    }

    private BlockId Block(string key) => _content.GetBlock(key)!.NumericId;

    /// <summary>A small white eye in the open sea.</summary>
    private Vector3i Eye(SvGameServer server, int east = 0)
    {
        var at = OpenSea(server, east);
        Assert.Equal(Block("water"), server.World.GetBlock(at));
        server.World.SetBlock(at, Block(AquarisSystem.EyeBlock));
        return at;
    }

    private static PlayerSession Diver(SvGameServer server, string name, Vector3i near, float east = -2.5f, int fluid = 0)
    {
        var p = server.AddLocalPlayer(name);
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(near.X + 0.5f + east, near.Y, near.Z + 0.5f);
        if (fluid > 0)
        {
            p.State.Inventory.Add(Fluid, fluid, 64);
        }

        return p;
    }

    private static void Press(SvGameServer server, PlayerSession p, Vector3i cell)
        => server.HandlePayloadForTest(p.ConnectionId, NetCodec.Encode(new UseBlockIntent { X = cell.X, Y = cell.Y, Z = cell.Z }));

    /// <summary>Somebody is awake: the record and the diver who woke it.</summary>
    private (Vector3i Eye, PlayerSession Waker, AquarisRecord Record) Awake(SvGameServer server, RecordingTransport t)
    {
        var eye = Eye(server);
        var p = Diver(server, "Ada", eye, fluid: 6);
        Press(server, p, eye);
        var record = Assert.Single(server.Metadata.AquarisAwake);
        t.Sent.Clear();
        return (eye, p, record);
    }

    private static Vector3f Beside(AquarisRecord r, float east) => new(r.X + east, r.Y, r.Z);

    // ---------------------------------------------------------------- the waking

    [Fact]
    public void SixRedFluid_OnASmallEye_WakeExactlyOne_AndOnlyTheEyesCellChanges()
    {
        var server = Sea("wake", out var t);
        var eye = Eye(server);
        var p = Diver(server, "Ada", eye, fluid: 7);
        var near = Diver(server, "Bea", eye, east: 9f);
        var far = Diver(server, "Cid", eye, east: 60f);
        var heard = new SpsTowerLifeWorlds.Listener();
        server.AddGameEventListener(GameEventKeys.AquarisWoken, heard);
        Assert.True(_content.GetBlock(AquarisSystem.EyeBlock)!.Usable);
        Assert.False(server.EvaluateStoryConditionForTest("world:aquaris_awake", p));
        int npcs = server.NpcRosterForTest().Count;
        var before = Around(server, eye, 3);
        t.Sent.Clear();

        Press(server, p, eye);

        Assert.Equal(1, p.State.Inventory.CountOf(Fluid)); // six of the seven
        Assert.Equal(Block("water"), server.World.GetBlock(eye)); // no hole in the sea
        before[eye] = Block("water");
        Assert.Equal(before, Around(server, eye, 3));
        var record = Assert.Single(server.Metadata.AquarisAwake);
        Assert.Equal((server.World.LocationId, p.State.PlayerId, false), (record.LocationId, record.WokenBy, record.Speaks));
        Assert.NotEmpty(record.WokenUtc);

        // One figure, near the eye, with a look of its own and no human name: the client shows the text of the name key.
        var figure = Assert.Single(server.AquarisFiguresForTest);
        Assert.Equal(npcs + 1, server.NpcRosterForTest().Count);
        Assert.Equal((record.X, record.Y, record.Z), (figure.Pos.X, figure.Pos.Y, figure.Pos.Z));
        Assert.True(Math.Abs(figure.Pos.X - eye.X - 0.5f) <= 4f && Math.Abs(figure.Pos.Y - eye.Y) <= 5f && Math.Abs(figure.Pos.Z - eye.Z - 0.5f) <= 4f);
        var net = server.NetNpcForTest(figure.Id);
        Assert.Equal(("aquaris", string.Empty, "civ.grosstechniker.beings", "settler"), (net.Look, net.Name, net.NameKey, net.Role));

        // The cue at the middle of the eye's cell comes first, then the cell, then the figure in the list.
        server.TickForTest(0.1);
        var order = t.To(p);
        int cue = order.FindIndex(m => m is SoundFx { SoundId: AquarisSystem.WakeSound });
        int cell = order.FindIndex(m => m is BlockChanged b && b.X == eye.X && b.Y == eye.Y && b.Z == eye.Z);
        int list = order.FindIndex(m => m is NpcList l && l.Npcs.Any(n => n.Look == "aquaris"));
        Assert.True(cue >= 0 && cue < cell && cell < list, $"cue {cue}, cell {cell}, list {list}");
        var sound = (SoundFx)order[cue];
        Assert.Equal((eye.X + 0.5f, eye.Y + 0.5f, eye.Z + 0.5f), (sound.X, sound.Y, sound.Z));

        // Whoever is close saw it: the event, VEGA, the map. Nobody else.
        Assert.Equal(new[] { "Ada", "Bea" }, heard.Actors);
        Assert.All(heard.Events, e => Assert.Equal((GameEventKeys.AquarisWoken, record.LocationId), e));
        foreach (var witness in new[] { p, near })
        {
            Assert.Contains(t.To<ShipAiLine>(witness), l => l.LineKey == "vega.civ.grosstechniker.woke");
            Assert.Contains(server.PlanetPoisForTest(witness.State.PlayerId), poi => poi.Name == "Grand Technician, awake" && Math.Abs(poi.X - record.X) < 0.01f);
        }

        Assert.DoesNotContain(t.To<ShipAiLine>(far), l => l.LineKey == "vega.civ.grosstechniker.woke");
        Assert.DoesNotContain(server.PlanetPoisForTest(far.State.PlayerId), poi => poi.Name == "Grand Technician, awake");
        Assert.True(server.EvaluateStoryConditionForTest("world:aquaris_awake", far));
        Assert.False(server.EvaluateStoryConditionForTest("world:aquaris_speaks", far));
    }

    private static Dictionary<Vector3i, BlockId> Around(SvGameServer server, Vector3i at, int radius)
    {
        var cells = new Dictionary<Vector3i, BlockId>();
        for (int x = -radius; x <= radius; x++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                for (int z = -radius; z <= radius; z++)
                {
                    var c = new Vector3i(at.X + x, at.Y + y, at.Z + z);
                    cells[c] = server.World.GetBlock(c);
                }
            }
        }

        return cells;
    }

    [Fact]
    public void TwoPlayersPressAtOnce_OnePays_AndTheOtherIsShownTheWay()
    {
        var server = Sea("two", out var t);
        var eye = Eye(server);
        var second = Eye(server, east: 6);
        var ada = Diver(server, "Ada", eye, fluid: 6);
        var bea = Diver(server, "Bea", second, east: 2.5f, fluid: 6);
        Press(server, ada, eye);
        Press(server, bea, second);
        Assert.Equal(0, ada.State.Inventory.CountOf(Fluid));
        Assert.Equal(6, bea.State.Inventory.CountOf(Fluid));
        Assert.Single(server.Metadata.AquarisAwake);
        Assert.Single(server.AquarisFiguresForTest);
        Assert.Equal(Block(AquarisSystem.EyeBlock), server.World.GetBlock(second));
        Assert.Contains("Somebody is awake already! Follow the marker.", t.To<ServerMessage>(bea).Select(m => m.Text));
    }

    [Theory]
    [InlineData("fluid", "The eye stays white. It needs 6 red fluid, and you have 5.")]
    [InlineData("big", "This eye is too big for your fluid. Let it sleep and try a small one.")]
    [InlineData("base", "Somebody lives here. Try an eye outside the base.")]
    [InlineData("other", "It stays white here. Try it on {planet}.")]
    [InlineData("nowhere", "It stays white. This eye is only pretty.")]
    [InlineData("there", "Somebody is awake already, on {planet}.")]
    public void ARefusal_IsAFriendlyLine_AndTakesNothing(string why, string line)
    {
        var server = Sea("no_" + why, out var t);
        var eye = Eye(server);
        int fluid = why == "fluid" ? 5 : 6;
        var p = Diver(server, "Ada", eye, fluid: fluid);
        string elsewhere = server.Galaxy.AllBodies().First(b => b.Id != server.World.LocationId && b.Name.Length > 0).Id;
        switch (why)
        {
            case "big":
                server.World.SetBlock(new Vector3i(eye.X + 1, eye.Y + 1, eye.Z), Block(AquarisSystem.EyeBlock)); // touches over an edge
                break;
            case "base":
                server.PlaceBaseForTest(p, new Vector3i(eye.X, eye.Y - 1, eye.Z));
                break;
            case "other":
                server.Metadata.CivilizationHomes[SvGameServer.TechnicianCivilization] = new List<string> { elsewhere };
                break;
            case "nowhere":
                server.Metadata.CivilizationHomes.Remove(SvGameServer.TechnicianCivilization);
                break;
            case "there":
                server.Metadata.AquarisAwake.Add(new AquarisRecord { LocationId = elsewhere, Y = 40f });
                break;
        }

        int awake = server.Metadata.AquarisAwake.Count;
        Press(server, p, eye);

        string said = Assert.Single(t.To<ServerMessage>(p), m => m.Text.Contains("eye", StringComparison.Ordinal) || m.Text.StartsWith("It stays", StringComparison.Ordinal)
            || m.Text.StartsWith("Somebody", StringComparison.Ordinal)).Text;
        Assert.Equal(line.Replace("{planet}", server.Galaxy.FindBody(elsewhere)!.Name, StringComparison.Ordinal), said);
        Assert.Equal(fluid, p.State.Inventory.CountOf(Fluid));
        Assert.Equal(Block(AquarisSystem.EyeBlock), server.World.GetBlock(eye));
        Assert.Equal(awake, server.Metadata.AquarisAwake.Count);
        Assert.Empty(server.AquarisFiguresForTest);
        Assert.DoesNotContain(t.Messages(), m => m is SoundFx { SoundId: AquarisSystem.WakeSound });
    }

    [Fact]
    public void AnEyeBetweenTheSeaAndAnAirPocket_BecomesSea_AndThePocketStaysDry()
    {
        var server = Sea("pocket", out _);
        OpenSea(server);
        var site = server.CivilizationSitesForTest[0];
        var s = site.Structure;
        var roof = CivilizationTestWorlds.At(server, site, s.Width / 2, s.Height - 1, s.Length / 2).ToBlock(); // the sea over it, the pocket under it
        server.World.SetBlock(roof, Block(AquarisSystem.EyeBlock));
        var p = Diver(server, "Ada", new Vector3i(roof.X, roof.Y + 2, roof.Z), fluid: 6);
        Press(server, p, roof);
        Assert.Single(server.Metadata.AquarisAwake);
        Assert.Equal(Block("water"), server.World.GetBlock(roof));
        for (int i = 0; i < 20; i++)
        {
            server.TickForTest(0.5);
        }

        Assert.True(server.World.GetBlock(new Vector3i(roof.X, roof.Y - 1, roof.Z)).IsAir, "the sea ran into the air pocket");
    }

    [Fact]
    public void OnLand_TheEyesCellIsAirAfterwards()
    {
        var server = Sea("land", out _);
        var at = new Vector3i(OpenSea(server).X, 180, OpenSea(server).Z); // high in the air
        server.World.SetBlock(at, Block(AquarisSystem.EyeBlock));
        Press(server, Diver(server, "Ada", at, fluid: 6), at);
        Assert.Single(server.AquarisFiguresForTest);
        Assert.True(server.World.GetBlock(at).IsAir);
    }

    [Fact]
    public void InACreativeWorld_TheSameRuleHolds()
    {
        var server = Sea("creative", out _, GameMode.Creative);
        var eye = Eye(server);
        var p = Diver(server, "Ada", eye, fluid: 5);
        Press(server, p, eye);
        Assert.Empty(server.Metadata.AquarisAwake);
        p.State.Inventory.Add(Fluid, 1, 64);
        Press(server, p, eye);
        Assert.Single(server.AquarisFiguresForTest);
        Assert.Equal(0, p.State.Inventory.CountOf(Fluid));
    }

    // ---------------------------------------------------------------- it stays

    [Fact]
    public void AfterARestart_ItIsThereExactlyOnce_InItsPlace_AndStillSpeaks()
    {
        var first = Sea("restart", out var t);
        var (eye, p, record) = Awake(first, t);
        p.State.Inventory.Add(AquarisSystem.MemoryItem, 1, 1);
        Assert.Equal(AquarisMemoryResult.Given, first.AquarisForTest.GiveMemory(p));
        first.Stop();
        _repos[^1].Dispose();

        var second = Start("restart", out var t2);
        var kept = Assert.Single(second.Metadata.AquarisAwake);
        Assert.Equal((record.X, record.Y, record.Z, true, p.State.PlayerId, p.State.PlayerId), (kept.X, kept.Y, kept.Z, kept.Speaks, kept.WokenBy, kept.MemoryBy));
        Diver(second, "Bea", eye);
        for (int i = 0; i < 4; i++)
        {
            second.TickForTest(1.1);
        }

        var figure = Assert.Single(second.AquarisFiguresForTest);
        Assert.Equal((record.X, record.Y, record.Z), (figure.Pos.X, figure.Pos.Y, figure.Pos.Z));
        Assert.Equal(AquarisSystem.UnnamedKey, figure.NameKey); // #4925: each player learns its name in their own talk
        Assert.NotEqual(Block(AquarisSystem.EyeBlock), second.World.GetBlock(eye));
        Assert.NotEmpty(t2.Sent);
    }

    [Fact]
    public void WhoeverIsMissing_IsPutBack_Once()
    {
        var server = Sea("missing", out var t);
        Awake(server, t);
        server.RemoveNpcForTest(server.AquarisFiguresForTest[0].Id);
        Assert.Empty(server.AquarisFiguresForTest);
        server.TickAquarisForTest();
        server.TickAquarisForTest();
        Assert.Single(server.AquarisFiguresForTest);
    }

    [Fact]
    public void WalledIn_ItMovesToAFreeSpot_AndAHouseRoundItIsFine()
    {
        var server = Sea("walls", out var t);
        var (_, _, record) = Awake(server, t);
        var box = AquarisSpots.Corner(new Vector3f(record.X, record.Y, record.Z));

        // A closed room 5 × 4 × 5 round it: it stays.
        foreach (var c in Shell(new Vector3i(box.X - 2, box.Y - 2, box.Z - 2), 6))
        {
            server.World.SetBlock(c, Block("stone"));
        }

        server.TickAquarisForTest();
        Assert.Equal(AquarisSpots.Feet(box), server.AquarisFiguresForTest[0].Pos);

        // Stone right round its body: it does not.
        foreach (var c in Shell(new Vector3i(box.X - 1, box.Y - 1, box.Z - 1), 4))
        {
            server.World.SetBlock(c, Block("stone"));
        }

        server.TickAquarisForTest();
        var figure = Assert.Single(server.AquarisFiguresForTest);
        var moved = Assert.Single(server.Metadata.AquarisAwake);
        Assert.NotEqual(AquarisSpots.Feet(box), figure.Pos);
        Assert.Equal((moved.X, moved.Y, moved.Z), (figure.Pos.X, figure.Pos.Y, figure.Pos.Z));
        foreach (var c in AquarisSpots.Box(AquarisSpots.Corner(figure.Pos)))
        {
            Assert.False(_content.BlockById(server.World.GetBlock(c)) is { Solid: true });
        }
    }

    /// <summary>The outer cells of a cube.</summary>
    private static IEnumerable<Vector3i> Shell(Vector3i corner, int edge)
    {
        for (int x = 0; x < edge; x++)
        {
            for (int y = 0; y < edge; y++)
            {
                for (int z = 0; z < edge; z++)
                {
                    if (x == 0 || y == 0 || z == 0 || x == edge - 1 || y == edge - 1 || z == edge - 1)
                    {
                        yield return new Vector3i(corner.X + x, corner.Y + y, corner.Z + z);
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------------- what it does for people

    [Fact]
    public void ADiverBreathesWithinEightBlocks_AndTheHudSaysWhoseAirItIs_OnlyAfterTheNaming()
    {
        var server = Sea("air", out var t);
        var (_, p, record) = Awake(server, t);
        p.State.Position = Beside(record, 7f);
        p.State.Oxygen = 40f;
        server.TickForTest(1.1);
        Assert.True(p.State.Oxygen > 40f, $"seven blocks off the tank must fill (oxygen {p.State.Oxygen})");
        Assert.Equal(AquarisSystem.AirSource, p.State.LifeSupportSource);

        p.State.Position = Beside(record, 10f);
        float had = p.State.Oxygen;
        server.TickForTest(1.1);
        Assert.True(p.State.Oxygen < had, $"ten blocks off it must drain (oxygen {p.State.Oxygen}, was {had})");
        Assert.Equal(0, p.State.LifeSupportSource);

        server.AquarisForTest.TellName(p);
        p.State.Position = Beside(record, 3f);
        server.TickForTest(1.1);
        Assert.Equal(AquarisSystem.NamedAirSource, p.State.LifeSupportSource);
    }

    [Fact]
    public void NothingHuntsItsGuests()
    {
        var server = Sea("peace", out var t);
        var (_, p, record) = Awake(server, t);
        p.State.Position = Beside(record, 7f);
        Assert.True(server.HostilesIgnoreForTest(p));
        p.State.Position = Beside(record, 10f);
        Assert.False(server.HostilesIgnoreForTest(p));
    }

    [Fact]
    public void ABaseCoreWithinSixteenBlocks_IsRefused_AndKept()
    {
        var server = Sea("core", out var t);
        var (_, p, record) = Awake(server, t);
        p.State.Inventory.Add("base_core", 1, 16);
        var near = new Vector3i((int)record.X + 12, (int)record.Y, (int)record.Z);
        p.State.Position = new Vector3f(near.X + 2.5f, near.Y, near.Z + 0.5f);
        server.PlaceBlock(p.State.PlayerId, near.X, near.Y, near.Z, "base_core");
        Assert.Contains(t.To<ActionRejected>(p), r => r.Reason == "@srv.base.somebody_lives_here");
        Assert.Equal(1, p.State.Inventory.CountOf("base_core"));
        Assert.False(server.AquarisForTest.LivesNear(new Vector3i((int)record.X + 18, (int)record.Y, (int)record.Z)));
    }

    // ---------------------------------------------------------------- the talk

    [Fact]
    public void ItHums_AgainAndAgain_AndNothingOfASettlersTalkIsHeard()
    {
        var server = Sea("hum", out var t);
        var (_, p, record) = Awake(server, t);
        p.State.Position = Beside(record, 2f);
        int id = server.AquarisFiguresForTest[0].Id;
        for (int round = 0; round < 2; round++)
        {
            t.Sent.Clear();
            server.TalkToNpcForTest(p.State.PlayerId, id);
            var panel = Assert.Single(t.To<NpcDialogState>(p));
            Assert.Equal("Grand Technicians", panel.Name);
            Assert.StartsWith("Hmmmm. Hm-hm. Hmmmm?", panel.Text, StringComparison.Ordinal);
            Assert.Equal(3, panel.Choices.Length);
            server.ChooseDialogForTest(p.State.PlayerId, 2); // nod and go: nobody asked what its picture means (AquarisTalkTests)
            var answer = t.To<NpcDialogState>(p)[^1];
            Assert.True(answer.End);
            Assert.Equal("Hmmmm.", answer.Text);
        }

        // Hours later, close by, with a shot fired beside it: no hello, no welcome back, no cry, no wave, no memory of people.
        t.Sent.Clear();
        server.AdvanceSystemDaysForTest(3);
        for (int i = 0; i < 5; i++)
        {
            server.TickPassingGreetingsForTest();
        }

        Assert.Equal(0, server.StartleNpcsNear(p, p.State.Position));
        server.EmoteForTest(p.State.PlayerId, 1);
        Assert.Empty(t.To<NpcGreeting>(p));
        Assert.DoesNotContain(t.Messages(), m => m is NpcEmote e && e.NpcId == id);
        Assert.Empty(p.State.NpcMemory);
    }

    [Fact]
    public void ALanguageMemory_IsTakenOnce_AndLetsItSpeakWithEverybody()
    {
        var server = Sea("speak", out var t);
        var (_, ada, record) = Awake(server, t);
        var bea = Diver(server, "Bea", new Vector3i((int)record.X, (int)record.Y, (int)record.Z), east: 3f);
        var heard = new SpsTowerLifeWorlds.Listener();
        server.AddGameEventListener(GameEventKeys.AquarisSpeaks, heard);
        ada.State.Position = Beside(record, 2f);
        Assert.Equal(AquarisMemoryResult.NoMemory, server.AquarisForTest.GiveMemory(ada));
        ada.State.Inventory.Add(AquarisSystem.MemoryItem, 2, 4);
        ada.State.Position = Beside(record, 12f);
        Assert.Equal(AquarisMemoryResult.TooFar, server.AquarisForTest.GiveMemory(ada));
        Assert.Equal(2, ada.State.Inventory.CountOf(AquarisSystem.MemoryItem));

        ada.State.Position = Beside(record, 2f);
        Assert.Equal(AquarisMemoryResult.Given, server.AquarisForTest.GiveMemory(ada));
        Assert.Equal(AquarisMemoryResult.SpeaksAlready, server.AquarisForTest.GiveMemory(ada));
        Assert.Equal(1, ada.State.Inventory.CountOf(AquarisSystem.MemoryItem));
        Assert.Equal(new[] { "Ada", "Bea" }, heard.Actors.OrderBy(a => a, StringComparer.Ordinal));
        Assert.True(server.EvaluateStoryConditionForTest("world:aquaris_speaks", bea));
        Assert.Single(server.AquarisFiguresForTest);

        // Its name is for whoever it told (#4925).
        Assert.Contains(server.PlanetPoisForTest(bea.State.PlayerId), poi => poi.Name == "Grand Technician, awake");
        Assert.True(server.AquarisForTest.TellName(bea));
        Assert.False(server.AquarisForTest.TellName(bea));
        Assert.Contains(server.PlanetPoisForTest(bea.State.PlayerId), poi => poi.Name == "The Watch");
        Assert.DoesNotContain(server.PlanetPoisForTest(ada.State.PlayerId), poi => poi.Name == "The Watch");

        // Nobody is awake on a world without anybody awake.
        server.Metadata.AquarisAwake.Clear();
        Assert.Equal(AquarisMemoryResult.NotAwake, server.AquarisForTest.GiveMemory(ada));
    }

    [Fact]
    public void NoTextBeforeTheNaming_SaysTheWord()
    {
        string[] keys =
        {
            "srv.gt_eye.need", "srv.gt_eye.other_world", "srv.gt_eye.no_home", "srv.gt_eye.too_big", "srv.gt_eye.in_base", "srv.gt_eye.awake_here",
            "srv.gt_eye.awake_there", "srv.technician.where", "srv.technician.nobody", "srv.technician.not_here", "srv.technician.reset",
            "srv.technician.refilled", "srv.technician.unknown", "srv.base.somebody_lives_here", "ui.hud.technician_air", "ui.map.technician_awake",
            "ui.admin.help_technician", "ui.use.gt_eye", "item.gt_fluid.name", "item.gt_fluid.desc", "item.gt_eye.desc",
            "block.gt_fluid.desc", "block.gt_eye.desc", "block.glyph_stone.desc", "vega.civ.grosstechniker.pump", "vega.civ.grosstechniker.eye",
            "vega.civ.grosstechniker.eye_giant", "vega.civ.grosstechniker.wake", "vega.civ.grosstechniker.woke", "dlg.aquaris_hum.prompt",
            "dlg.aquaris_hum.c_wave", "dlg.aquaris_hum.r_wave", "dlg.aquaris_hum.c_hum", "dlg.aquaris_hum.r_hum_back", "dlg.aquaris_hum.c_bye",
            "dlg.aquaris_hum.r_hum",
        };
        string[] never = { "aquari", "revive", "wiederbeleb", "dead", "blood", "blut", "switched off", "ausgeschaltet", "endless", "endlos" };
        foreach (var locale in new[] { GameLocale.English, GameLocale.German })
        {
            var texts = _content.CreateLocalizer(locale);
            foreach (string key in keys)
            {
                string text = texts.Get(key);
                Assert.True(text.Length > 0 && text != key && text[0] != '[', $"{locale} has no text for {key}");
                Assert.All(never, word => Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase));
            }
        }
    }

    // ---------------------------------------------------------------- VEGA

    [Fact]
    public void VegaSpeaksAtAnEye_EachLineOnce_AndSaysWhatToPressOnceTheFluidIsThere()
    {
        var server = Sea("vega", out var t);
        var eye = Eye(server);
        var p = Diver(server, "Ada", eye);
        Assert.Equal(new[] { "eye" }, Lines(server, t, p));
        Assert.Empty(Lines(server, t, p));
        p.State.Inventory.Add(Fluid, 6, 64);
        Assert.Equal(new[] { "wake" }, Lines(server, t, p));
        Assert.Empty(Lines(server, t, p));

        var big = new Vector3i(eye.X + 12, eye.Y, eye.Z);
        server.World.SetBlock(big, Block(AquarisSystem.EyeBlock));
        server.World.SetBlock(new Vector3i(big.X, big.Y + 1, big.Z), Block(AquarisSystem.EyeBlock));
        p.State.Position = new Vector3f(big.X - 1.5f, big.Y, big.Z + 0.5f);
        Assert.Equal(new[] { "eye_giant" }, Lines(server, t, p));

        // Muted hints wait; and where nobody sleeps nobody says a word.
        var bea = Diver(server, "Bea", eye);
        bea.Vega.VegaHintsMuted = true;
        Assert.Empty(Lines(server, t, bea));
        bea.Vega.VegaHintsMuted = false;
        server.Metadata.CivilizationHomes.Clear();
        Assert.Empty(Lines(server, t, bea));
    }

    private static string[] Lines(SvGameServer server, RecordingTransport t, PlayerSession p)
    {
        t.Sent.Clear();
        server.TickAquarisForTest();
        const string prefix = "vega.civ.grosstechniker.";
        return t.To<ShipAiLine>(p).Where(l => l.LineKey.StartsWith(prefix, StringComparison.Ordinal)).Select(l => l.LineKey[prefix.Length..]).ToArray();
    }

    // ---------------------------------------------------------------- the administrator

    [Fact]
    public void TheAdministrator_WakesMovesAndResetsIt()
    {
        var server = Sea("admin", out var t);
        var at = OpenSea(server);
        var admin = Diver(server, "Admin", at);
        admin.State.Role = PlayerRole.WorldAdmin;
        List<string> Run(string arg)
        {
            t.Sent.Clear();
            server.HandleForTest(admin, new AdminCommandIntent { Command = "technician", StringArg = arg });
            return t.To<ServerMessage>(admin).Select(m => m.Text).ToList();
        }

        Assert.Contains(Run(string.Empty), m => m.StartsWith("Nobody is awake yet.", StringComparison.Ordinal));
        Assert.Contains(Run("here"), m => m.StartsWith("Awake on ", StringComparison.Ordinal));
        Assert.Contains(t.To(admin), m => m is SoundFx { SoundId: AquarisSystem.WakeSound });
        var first = Assert.Single(server.AquarisFiguresForTest).Pos;
        admin.State.Position = new Vector3f(admin.State.Position.X + 20f, admin.State.Position.Y, admin.State.Position.Z);
        Run("move");
        Assert.NotEqual(first, Assert.Single(server.AquarisFiguresForTest).Pos);
        Run("speak");
        Assert.True(Assert.Single(server.Metadata.AquarisAwake).Speaks);
        server.AquarisForTest.Meet(admin);
        Assert.Contains(AquarisSystem.MetMilestone, admin.State.Milestones);
        Run("reset");
        Assert.Empty(server.Metadata.AquarisAwake);
        Assert.Empty(server.AquarisFiguresForTest);
        Assert.DoesNotContain(admin.State.Milestones, m => m.StartsWith("aquaris:", StringComparison.Ordinal));
        Run("dance");
        Assert.Contains(t.To<ActionRejected>(admin), r => r.Reason == "@srv.technician.unknown");
    }

    /// <summary>An administrator calls it to another world: who stays behind has to lose the mark of a place where nobody is.</summary>
    [Fact]
    public void CalledToAnotherWorld_ItsMarkGoesFromTheMapOfThoseWhoStay()
    {
        var server = Sea("call_away", out var t);
        var (eye, ada, record) = Awake(server, t);
        var bea = Diver(server, "Bea", eye, east: 300f); // never met it, and nobody told them
        string home = record.LocationId;
        var admin = Diver(server, "Admin", eye);
        admin.State.Role = PlayerRole.WorldAdmin;
        void Call() => server.HandleForTest(admin, new AdminCommandIntent { Command = "technician", StringArg = "move" });
        Call();
        string mark = _content.CreateLocalizer(GameLocale.English).Get("ui.map.technician_awake"); // the ruin itself is on the map too
        bool Marked(PlanetPoiList map) => Array.Exists(map.Pois, x => x.Type == SvGameServer.CivilizationMapType && x.Name == mark);
        Assert.True(Marked(t.To<PlanetPoiList>(ada).Last()));

        server.Travel("Admin", server.Galaxy.Systems.Single(s => s.Id == server.Galaxy.FindBody(home)!.SystemId).Bodies
            .First(b => b.Id != home && !string.IsNullOrEmpty(b.PlanetType)).Id);
        admin.State.AboardShip = false;
        Assert.NotEqual(home, admin.CurrentLocationId);
        for (int i = 0; i < 8; i++)
        {
            server.Tick(0.5); // everything else that sends the map has done so
        }

        Call();
        Assert.Equal(admin.CurrentLocationId, Assert.Single(server.Metadata.AquarisAwake).LocationId);
        t.Sent.Clear();
        server.Tick(0.25);
        server.Tick(0.25);
        Assert.False(Marked(Assert.Single(t.To<PlanetPoiList>(ada))));
        Assert.Empty(t.To<PlanetPoiList>(bea));
    }

    // ---------------------------------------------------------------- the real ruin

    /// <summary>The shipped people with their giant dwelling only, at home on the start world.</summary>
    private static GameContent RealContent()
    {
        var content = TestContent.Fresh();
        var civ = content.GetCivilization(SvGameServer.TechnicianCivilization)!;
        civ.Scope = new CivilizationScope
        {
            Count = new List<int> { CivilizationRules.MaxHomes },
            PerSystem = 0,
            PlanetTypes = new List<string> { "meadowlands" },
            StartSystem = CivilizationRules.StartOnly,
            Underwater = true,
        };
        civ.Guarantee = null!;
        civ.Sites = civ.Sites.Where(s => s.Pool == CivilizationRules.PoolGiant).ToList();
        var templates = content.CivilizationTemplates.Where(t => t.Civilization == civ.Key && (t.CivPool == CivilizationRules.PoolGiant || t.CivPool == CivilizationRules.PoolProp)).ToList();
        var warnings = new List<string>();
        content.SetCivilizations(new[] { civ }, templates, warnings.Add);
        Assert.DoesNotContain(warnings, m => !m.StartsWith("Content names unknown civilization", StringComparison.Ordinal)); // the others are left out on purpose
        return content;
    }

    [Fact]
    public void InTheGiantDwelling_ADiverPumpsSix_WakesASmallEye_AndTheTankCanBeFilledAgain()
    {
        var content = RealContent();
        var server = Start("dwelling", out var t, content);
        var site = Assert.Single(server.CivilizationSitesForTest);
        Assert.Equal("gt_giant_dwelling", site.Key);
        var fluid = content.GetBlock(Fluid)!.NumericId;
        var eyeId = content.GetBlock(AquarisSystem.EyeBlock)!.NumericId;
        var cells = GiantWreckTestWorlds.AllCells(site.Structure).ToList();
        int tank = cells.Count(c => site.Structure.Get(c.X, c.Y, c.Z) == fluid.Value);
        Assert.True(tank > 100, $"{tank} cells of red fluid");
        foreach (var c in cells)
        {
            server.World.GetBlock(site.Cell(c)); // the whole ruin is loaded
        }

        var p = server.AddLocalPlayer("Ada");
        p.State.AboardShip = false;

        // #4926: whoever a rumour led here has the ruin on the map before anybody came near it; nobody else has.
        Assert.DoesNotContain(server.PlanetPoisForTest("Ada"), poi => poi.Type == SvGameServer.CivilizationMapType);
        p.State.Milestones.Add(SvGameServer.CivilizationRumourPrefix + "npc.rumour.civ.grosstechniker.place");
        Assert.Single(server.PlanetPoisForTest("Ada"), poi => poi.Type == SvGameServer.CivilizationMapType);
        p.State.Role = PlayerRole.WorldAdmin;
        p.State.Inventory.Add("fluid_pump", 1, 1);
        foreach (var c in cells.Where(c => site.Structure.Get(c.X, c.Y, c.Z) == fluid.Value).Take(6))
        {
            var cell = site.Cell(c);
            p.State.Position = new Vector3f(cell.X + 0.5f, cell.Y + 1f, cell.Z + 0.5f);
            p.State.SuitEnergy = 100f;
            server.UseGadgetForTest("Ada", "fluid_pump", new Vector3f(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f));
            server.TickForTest(5.0);
            Assert.NotEqual(fluid, server.World.GetBlock(cell));
        }

        Assert.Equal(6, p.State.Inventory.CountOf(Fluid));
        var eye = cells.Where(c => site.Structure.Get(c.X, c.Y, c.Z) == eyeId.Value).Select(site.Cell).First(server.AquarisForTest.IsSingleEye);
        p.State.Position = new Vector3f(eye.X + 0.5f, eye.Y + 2f, eye.Z + 0.5f);
        Press(server, p, eye);
        Assert.Single(server.AquarisFiguresForTest);
        Assert.Equal(0, p.State.Inventory.CountOf(Fluid));

        t.Sent.Clear();
        server.HandleForTest(p, new AdminCommandIntent { Command = "technician", StringArg = "refill" });
        Assert.Contains("Red fluid filled up: 6 cells.", t.To<ServerMessage>(p).Select(m => m.Text));
        Assert.Equal(tank, cells.Count(c => server.World.GetBlock(site.Cell(c)) == fluid));
    }

    [Fact]
    public void AWorldWithoutTheseRuins_KnowsNothingOfIt()
    {
        var server = Start("plain", out var t);
        server.Metadata.CivilizationHomes.Clear();
        var eye = Eye(server);
        var p = Diver(server, "Ada", eye, fluid: 6);
        Assert.Empty(Lines(server, t, p));
        Press(server, p, eye);
        for (int i = 0; i < 3; i++)
        {
            server.TickForTest(1.1);
        }

        Assert.Empty(server.Metadata.AquarisAwake);
        Assert.Empty(server.AquarisFiguresForTest);
        Assert.Equal(6, p.State.Inventory.CountOf(Fluid));
    }
}
