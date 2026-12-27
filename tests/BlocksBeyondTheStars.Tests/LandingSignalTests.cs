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
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4727: the landing map names the unread net fragments of a body, for the players whose story asks for them — the ones that
/// lie on a loaded world, and on a world that is not loaded the surface ones it gets when it loads, without loading it.
/// </summary>
public sealed class LandingSignalTests : IDisposable
{
    private const string Signal = "fragment_signal";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_landsignals_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var repo in _repos)
        {
            try { repo.Dispose(); } catch { /* best effort */ }
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    /// <summary>A world without buildings, where every fragment lies on the surface unless a test puts one in a structure — or
    /// with <paramref name="structures"/>, as in the game.</summary>
    private (SvGameServer Server, RecordingTransport Transport) World(string name, GameContent? content = null, bool structures = false)
    {
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            PlaceStarterShip = false,
        };
        if (!structures)
        {
            config.Lean();
        }

        config.Rules.FreeSpaceFlight = true;
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var transport = new RecordingTransport();
        var server = new SvGameServer(config, content ?? TestContent.Shared, transport, repo);
        server.Start();
        return (server, transport);
    }

    private static NetPoi[] Map(SvGameServer server, RecordingTransport transport, PlayerSession player, string body)
    {
        transport.Sent.Clear();
        server.RequestLandingPadsForTest(player, body);
        return transport.To<LandingPadList>(player).Last(l => l.BodyId == body).Signals;
    }

    /// <summary>The ground columns, in one order (a fragment stands in the middle of its block).</summary>
    private static List<(float X, float Z)> Columns(IEnumerable<NetPoi> signals) => signals.Select(s => (s.X, s.Z)).OrderBy(c => c).ToList();

    private static List<(float X, float Z)> Lying(SvGameServer server) => server.NetFragmentSnapshots.Select(f => (f.Pos.X, f.Pos.Z)).OrderBy(c => c).ToList();

    private static void Place(SvGameServer server, int count)
    {
        for (int i = 0; i < 256 && server.NetFragmentCount < count; i++)
        {
            server.PlaceStructureFragmentForTest("data_terminal", 100f + (i * 7f), 40f, -80f + (i * 5f));
        }

        Assert.True(server.NetFragmentCount >= count, $"only {server.NetFragmentCount} fragments");
    }

    [Fact]
    public void AboveTheWorldTheShipLeft_TheUnreadFragmentsShow_ToWhoeverTheStoryAsks()
    {
        var (server, transport) = World("signals_two");
        var pilot = server.AddLocalPlayer("Pilot");
        var other = server.AddLocalPlayer("Other");
        string home = server.ActiveLocationId;
        Place(server, 3);
        Assert.Empty(Map(server, transport, pilot, home)); // nobody's story has started

        server.StartStoryTrackForTest(pilot);
        pilot.Vega.VegaHintsMuted = true; // as on the compass: the hints say nothing about the signals
        int revealed = server.Metadata.RevealedPois.Count;
        var signals = Map(server, transport, pilot, home);
        Assert.Equal(Lying(server), Columns(signals));
        Assert.All(signals, s => Assert.True(s.Type == Signal && s.HasY && s.Name.Length > 0));
        Assert.Empty(Map(server, transport, other, home));
        Assert.Equal(revealed, server.Metadata.RevealedPois.Count); // a look at the map marks nothing for the others

        pilot.State.AboardShip = true;
        server.EnterSpace("Pilot", skipLaunch: true);
        Assert.True(server.InSpace("Pilot"));
        Assert.Equal(Lying(server), Columns(Map(server, transport, pilot, home)));
        Assert.Equal(Lying(server), Columns(Map(server, transport, pilot, string.Empty))); // "the body I launched from"

        var lying = server.NetFragmentSnapshots;
        Assert.True(server.PickUpNetFragmentForTest(lying[0].Id)); // the other player takes one …
        server.RecordStoryFragmentForTest(lying[1].Key);           // … and is handed the text of a second, whose copy stays
        var left = Map(server, transport, pilot, home);
        Assert.Equal(lying.Count - 2, left.Length);
        Assert.DoesNotContain(left, s => (s.X, s.Z) == (lying[0].Pos.X, lying[0].Pos.Z) || (s.X, s.Z) == (lying[1].Pos.X, lying[1].Pos.Z));

        server.AdminRevealFinale();
        server.MarkGuardianDefeatedForTest();
        Assert.Empty(Map(server, transport, pilot, home));
    }

    [Fact]
    public void AWorldNeverVisited_ShowsWhatLiesThereOnArrival_WithoutBeingLoaded()
    {
        var (server, transport) = World("signals_remote");
        var pilot = server.AddLocalPlayer("Pilot");
        server.StartStoryTrackForTest(pilot);
        server.Ship.Modules.Add("jump_generator");
        var bodies = server.Galaxy.AllBodies()
            .Where(b => b.Id != server.ActiveLocationId && b.Kind is CelestialKind.Planet or CelestialKind.Moon)
            .Where(b => TestContent.Shared.GetPlanet(b.PlanetType ?? string.Empty) is { Void: false })
            .Take(40).ToList();
        int empty = 0, marked = 0;
        foreach (var body in bodies)
        {
            var signals = Map(server, transport, pilot, body.Id);
            Assert.False(server.HasWorldLoadedForTest(body.Id));
            Assert.InRange(signals.Length, 0, 2);
            Assert.All(signals, s => Assert.False(s.HasY)); // the ground there is not known
            Assert.Equal(Columns(signals), Columns(Map(server, transport, pilot, body.Id))); // looking changes nothing
            if (signals.Length == 0 ? empty++ > 0 : marked++ > 1)
            {
                continue; // one bare world and two with signals are enough to fly to
            }

            server.Travel("Pilot", body.Id);
            Assert.Equal(body.Id, server.ActiveLocationId);
            Assert.Empty(transport.To<LandingPadList>(pilot).Last().Signals); // a world entry: the planet map has the signals as places
            Assert.Equal(Lying(server), Columns(signals));
            Assert.Equal(Lying(server), Columns(Map(server, transport, pilot, body.Id))); // loaded now: the same places
            if (empty > 0 && marked > 1)
            {
                return;
            }
        }

        Assert.Fail($"{bodies.Count} bodies: {marked} with a signal, {empty} without");
    }

    /// <summary>A world's wrecks, vaults and relics take their fragments before the surface does: with few left the marked spot
    /// would be bare. So such a world shows nothing until it stands, and with enough left every signal is true.</summary>
    [Theory]
    [InlineData(SvGameServer.LandingSignalMinUnread, 4)]
    [InlineData(SvGameServer.LandingSignalMinUnread - 1, 1)]
    [InlineData(1, 1)]
    public void ASignalOfAWorldWithBuildings_IsThereOnArrival_OrNotSent(int unread, int visits)
    {
        var (server, transport) = World("signals_few_" + unread, structures: true);
        var pilot = server.AddLocalPlayer("Pilot");
        server.StartStoryTrackForTest(pilot);
        server.Ship.Modules.Add("jump_generator");
        var bodies = server.Galaxy.AllBodies()
            .Where(b => b.Id != server.ActiveLocationId && b.Kind is CelestialKind.Planet or CelestialKind.Moon)
            .Where(b => TestContent.Shared.GetPlanet(b.PlanetType ?? string.Empty) is { Void: false })
            .Take(40).ToList();
        var marked = bodies.Where(b => Map(server, transport, pilot, b.Id).Length > 0).ToList();
        Assert.True(marked.Count >= visits, $"{marked.Count} of {bodies.Count} bodies with a signal");
        foreach (var f in TestContent.Shared.DefaultStory.Fragments.Skip(unread))
        {
            server.RecordStoryFragmentForTest(f.Key);
        }

        int sent = 0;
        foreach (var body in marked.Where(b => !server.HasWorldLoadedForTest(b.Id)).Take(visits))
        {
            var signals = Map(server, transport, pilot, body.Id);
            sent += signals.Length;
            server.Travel("Pilot", body.Id);
            Assert.Subset(Lying(server).ToHashSet(), Columns(signals).ToHashSet());
            Assert.Equal(Lying(server), Columns(Map(server, transport, pilot, body.Id))); // loaded: what lies there shows either way
        }

        Assert.Equal(unread >= SvGameServer.LandingSignalMinUnread, sent > 0);
    }

    [Fact]
    public void AMapCarriesAFewSignalsAtMost_AndNoneWhileTheStoryIsOff()
    {
        var content = TestContent.Fresh();
        content.DefaultStory.Fragments.AddRange(
            Enumerable.Range(0, 20).Select(i => new StoryFragment { Key = "more_" + i, Category = "sps", TextKey = "lore.frag.frag_sps_outpost7" }));
        var (server, transport) = World("signals_size", content);
        var pilot = server.AddLocalPlayer("Pilot");
        server.StartStoryTrackForTest(pilot);
        string home = server.ActiveLocationId;
        Place(server, SvGameServer.MaxLandingSignals + 1);
        var signals = Map(server, transport, pilot, home);
        Assert.Equal(SvGameServer.MaxLandingSignals, signals.Length);

        var sent = new LandingPadList { BodyId = home, Signals = signals };
        int size = NetCodec.Encode(sent).Length - NetCodec.Encode(new LandingPadList { BodyId = home }).Length;
        Assert.True(size < 2048, $"{size} bytes");
        var read = Assert.IsType<LandingPadList>(NetCodec.Decode(NetCodec.Encode(sent)));
        Assert.Equal(Columns(signals), Columns(read.Signals));
        Assert.Empty(new LandingPadList().Signals); // an older server

        server.SetActiveStoryForTest("none");
        Assert.Empty(Map(server, transport, pilot, home));
    }
}
