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
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The setting behind the guided path (#4868): the world's default, the player's choice, who gets it at all — and the
/// clock that says how long a story step takes (#4866).</summary>
public sealed class GuidedPathSettingTests : IDisposable
{
    private const string T = SvGameServer.OfficialTutorialPackId;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_guided_setting_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        CloseRepos();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    private void CloseRepos()
    {
        foreach (var repo in _repos)
        {
            try { repo.Dispose(); } catch { /* best effort */ }
        }

        _repos.Clear();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    }

    private (SvGameServer Server, RecordingTransport Transport) World(string world, string mode)
    {
        var transport = new RecordingTransport();
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            MaxPlayers = 6,
            PlaceStarterShip = false,
        };
        WorldModes.Apply(config.Rules, mode, WorldModes.Explorer);
        config.CreativeUnlockAllBlueprints = WorldModes.HasHeadStart(mode);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var server = new SvGameServer(config, TestContent.Shared, transport, repo);
        server.Start();
        return (server, transport);
    }

    private static PlayerSession Join(SvGameServer server, int conn, string name, params string[] features)
    {
        server.HandlePayloadForTest(conn, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = name,
            Features = features,
        }));
        return server.Sessions[conn];
    }

    private static readonly string[] Newest = { ClientFeatures.Packs1, ClientFeatures.Choices1, ClientFeatures.Goals1, ClientFeatures.Path1 };

    private static void Send(SvGameServer server, PlayerSession who, string action)
        => server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(new StoryPackIntent { Action = action, PackId = T }));

    private static List<GuidedPathState> StatesFor(RecordingTransport transport, PlayerSession who)
        => transport.To<GuidedPathState>(who);

    [Theory]
    [InlineData(WorldModes.Adventure, true)]
    [InlineData(WorldModes.Explorer, false)]
    [InlineData(WorldModes.Hard, false)]
    [InlineData(WorldModes.Sandbox, false)]
    [InlineData(WorldModes.Creative, false)]
    public void OnlyANewAdventureWorld_StartsGuided(string mode, bool guided)
    {
        var (server, transport) = World("w", mode);
        var ada = Join(server, 1, "Ada", Newest);

        var path = server.GuidedPathForTest;
        Assert.Equal(guided, path.SettingGuided(ada));
        Assert.Equal(guided, path.GuidedFor(ada));
        Assert.Equal(!WorldModes.HasHeadStart(mode), path.Available(ada)); // free blueprints: nothing to lead to
        var state = Assert.Single(StatesFor(transport, ada));
        Assert.Equal((path.Available(ada), guided, false), (state.Available, state.Guided, state.Chosen));
    }

    [Fact]
    public void TheWorldsDefault_StaysWhatItWasAtCreation()
    {
        var (server, _) = World("w", WorldModes.Adventure);
        server.Stop();
        CloseRepos();

        // The same save, opened with the rules of another mode.
        var (again, _) = World("w", WorldModes.Hard);
        Assert.True(again.GuidedPathForTest.SettingGuided(Join(again, 1, "Ada", Newest)));
    }

    [Fact]
    public void TheChoice_IsThePlayersOwn_AndSurvivesARejoin()
    {
        var (server, transport) = World("w", WorldModes.Explorer);
        var ada = Join(server, 1, "Ada", Newest);
        var ben = Join(server, 2, "Ben", Newest);

        Send(server, ada, StoryPackActions.PathGuided);

        Assert.True(server.GuidedPathForTest.GuidedFor(ada));
        Assert.False(server.GuidedPathForTest.GuidedFor(ben));
        var state = StatesFor(transport, ada).Last();
        Assert.True(state is { Guided: true, Chosen: true });

        int sent = StatesFor(transport, ada).Count;
        Send(server, ada, StoryPackActions.PathGuided); // the same click again
        Assert.Equal(sent, StatesFor(transport, ada).Count);

        server.Stop();
        CloseRepos();
        var (again, _) = World("w", WorldModes.Explorer);
        ada = Join(again, 1, "Ada", Newest);
        Assert.Equal(PathModes.Guided, ada.State.PathMode);
        Send(again, ada, StoryPackActions.PathFree);
        Assert.False(again.GuidedPathForTest.GuidedFor(ada));
    }

    [Fact]
    public void AnOlderClient_IsFree_AndHearsNothingOfIt()
    {
        var (server, transport) = World("w", WorldModes.Adventure);
        var old = Join(server, 1, "Old", ClientFeatures.Packs1, ClientFeatures.Choices1, ClientFeatures.Goals1);

        Send(server, old, StoryPackActions.PathGuided);

        Assert.False(server.GuidedPathForTest.GuidedFor(old));
        Assert.Equal(string.Empty, old.State.PathMode);
        Assert.Empty(StatesFor(transport, old));
    }

    [Fact]
    public void IKnowTheGame_IsAnAnswerForThePathToo_ButASkipFromTheJournalIsNot()
    {
        var (server, _) = World("w", WorldModes.Adventure);
        var ada = Join(server, 1, "Ada", Newest);
        Assert.Equal(T, ada.Story.AskSkipOpenPack); // VEGA's first question is open
        Send(server, ada, StoryPackActions.SkipPack);
        Assert.Equal(PathModes.Free, ada.State.PathMode);

        var ben = Join(server, 2, "Ben", ClientFeatures.Packs1, ClientFeatures.Goals1, ClientFeatures.Path1); // draws no buttons: never asked
        Send(server, ben, StoryPackActions.SkipPack);
        Assert.Equal(string.Empty, ben.State.PathMode);
        Assert.True(server.GuidedPathForTest.GuidedFor(ben));
    }

    [Fact]
    public void TheClockCountsPlay_NotSittingThere_AndAStepNotesItsTime()
    {
        var (server, _) = World("w", WorldModes.Explorer);
        var ada = Join(server, 1, "Ada", Newest);
        ada.State.ActivePlaySeconds = 500;

        ada.State.Yaw += 10f;
        server.TickStoryPacksForTest(ada);
        Assert.Equal(501, ada.State.ActivePlaySeconds);

        server.AdvanceUptimeForTest(SvGameServer.StoryHelpAwaySeconds);
        server.TickStoryPacksForTest(ada);
        Assert.Equal(501, ada.State.ActivePlaySeconds);

        server.HandlePayloadForTest(ada.ConnectionId, NetCodec.Encode(new StoryPackIntent { Action = StoryPackActions.SkipStep, PackId = T, StepId = "b1.1" }));
        var (key, at) = Assert.Single(ada.State.StepTimes, t => t.Value < 0);
        Assert.StartsWith(T + ":", key, StringComparison.Ordinal);
        Assert.Equal(-501, at);
    }
}
