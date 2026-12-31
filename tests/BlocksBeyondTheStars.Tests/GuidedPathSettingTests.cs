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
using BlocksBeyondTheStars.Shared.State;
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

    private (SvGameServer Server, RecordingTransport Transport) World(string world, string mode, Action<ServerConfig>? configure = null, PlayerState? veteran = null)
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
        configure?.Invoke(config);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        if (veteran is not null)
        {
            repo.Initialize();
            repo.SavePlayer(veteran);
        }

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

    // ---------------- VEGA's question ----------------

    private const string FirstLesson = "story.tutorial.b1.walk.start";

    /// <summary>Somebody who played before VEGA had lessons: no first start, so no question.</summary>
    private static PlayerState Veteran(params string[] blueprints)
        => new() { PlayerId = "Vet", Name = "Vet", KnowledgePoints = 5, UnlockedBlueprints = new HashSet<string>(blueprints) };

    [Theory]
    [InlineData(WorldModes.Adventure)]
    [InlineData(WorldModes.Hard)]
    public void ANewcomer_IsAskedForThePath_RightBehindTheFirstQuestion(string mode)
    {
        var (server, transport) = World("asked", mode);
        var ada = Join(server, 1, "Ada", Newest);

        var ask = Assert.Single(transport.Lines(ada, SvGameServer.AskPathLine));
        Assert.Equal((T, (byte)0), (ask.PackId, ask.Kind)); // the same pack: "I know the game" takes the waiting question along
        Assert.Equal(2, ask.Choices.Length);
        Assert.True(ShipAiChoices.TryDecode(ask.Choices[0], out string yes, out string guided, out string pack, out _));
        Assert.Equal((SvGameServer.ChoicePathYes, StoryPackActions.PathGuided, T), (yes, guided, pack)); // the continue control
        Assert.True(ShipAiChoices.TryDecode(ask.Choices[1], out string no, out string free, out _, out _));
        Assert.Equal((SvGameServer.ChoicePathNo, StoryPackActions.PathFree), (no, free));

        var keys = transport.LineKeys(ada);
        Assert.Equal(keys.IndexOf(SvGameServer.AskSkipLine) + 1, keys.IndexOf(SvGameServer.AskPathLine));
        Assert.True(keys.IndexOf(SvGameServer.AskPathLine) < keys.IndexOf(FirstLesson), string.Join(", ", keys));
        Assert.Equal(string.Empty, ada.State.PathMode); // nothing waits for the answer; until then the world's default counts
    }

    [Theory]
    [InlineData("older_client")]
    [InlineData("no_buttons")]
    [InlineData("sandbox")]
    [InlineData("no_story")]
    [InlineData("courses")]
    [InlineData("opt_in")]
    [InlineData("training_off")]
    [InlineData("veteran")]
    public void NobodyElse_IsAskedForThePath(string who)
    {
        var (server, transport) = World("w", who == "sandbox" ? WorldModes.Sandbox : WorldModes.Explorer, config =>
        {
            config.Rules.TutorialPolicy = who switch
            {
                "courses" => TutorialPolicy.Courses,
                "opt_in" => TutorialPolicy.OptIn,
                "training_off" => TutorialPolicy.Off,
                _ => config.Rules.TutorialPolicy,
            };
            config.Rules.StoryId = who == "no_story" ? "none" : config.Rules.StoryId;
        }, who == "veteran" ? Veteran() : null);
        string[] features = who switch
        {
            "older_client" => new[] { ClientFeatures.Packs1, ClientFeatures.Choices1, ClientFeatures.Goals1 },
            "no_buttons" => new[] { ClientFeatures.Packs1, ClientFeatures.Goals1, ClientFeatures.Path1 },
            _ => Newest,
        };

        var p = Join(server, 1, "Vet", features);

        Assert.Empty(transport.Lines(p, SvGameServer.AskPathLine));
        if (who is "older_client" or "no_story")
        {
            Assert.Single(transport.Lines(p, SvGameServer.AskSkipLine)); // the first question stays as it was
        }
    }

    [Fact]
    public void TheAnswer_CountsAtOnce_AlsoInAHeldWorld_AndIsNotAskedForAgain()
    {
        var (server, transport) = World("w", WorldModes.Explorer);
        var ada = Join(server, 1, "Ada", Newest);
        server.PauseForTest(ada, true);
        Assert.True(server.IsPaused);

        Send(server, ada, StoryPackActions.PathGuided);
        Assert.True(StatesFor(transport, ada).Last() is { Guided: true, Chosen: true });

        // The training skipped later from the Journal: the player has chosen, so that says nothing about the path.
        Send(server, ada, StoryPackActions.SkipPack);
        Assert.True(server.GuidedPathForTest.GuidedFor(ada));

        server.DisconnectLocalPlayerForTest(ada.State.PlayerId);
        transport.Sent.Clear();
        ada = Join(server, 2, "Ada", Newest);
        Assert.True(server.GuidedPathForTest.GuidedFor(ada));
        Assert.Empty(transport.Lines(ada, SvGameServer.AskPathLine));
    }

    // ---------------- Once, where the switch is ----------------

    /// <summary>Scenes over, then this many seconds of play, a look around in each.</summary>
    private static void Play(SvGameServer server, PlayerSession p, int seconds)
    {
        for (int i = 0; i < 40 && (i < 4 || p.Story.CutsceneQueue.Count > 0); i++)
        {
            server.AdvanceUptimeForTest(SvGameServer.CutsceneCooldownSeconds);
            server.TickCutscenesForTest(p);
        }

        for (int i = 0; i < seconds; i++)
        {
            server.AdvanceUptimeForTest(1.0);
            p.State.Yaw += 1f;
            server.TickPathSwitchHintForTest(p);
        }
    }

    [Fact]
    public void AnOlderSave_HearsOnce_WhereTheSwitchIs()
    {
        var (server, transport) = World("w", WorldModes.Explorer, c => c.Lean(), Veteran());
        var p = Join(server, 1, "Vet", Newest);
        p.Vega.VegaHintsMuted = true;
        Play(server, p, 200);
        Assert.Empty(transport.Lines(p, SvGameServer.PathSwitchHintLine)); // muted: not heard, and not used up either

        p.Vega.VegaHintsMuted = false;
        Play(server, p, 400);
        Assert.Single(transport.Lines(p, SvGameServer.PathSwitchHintLine));

        server.DisconnectLocalPlayerForTest(p.State.PlayerId);
        transport.Sent.Clear();
        p = Join(server, 2, "Vet", Newest);
        Play(server, p, 400);
        Assert.Empty(transport.Lines(p, SvGameServer.PathSwitchHintLine));
    }

    [Theory]
    [InlineData("chosen")]
    [InlineData("guided_world")]
    [InlineData("older_client")]
    [InlineData("found_their_way")]
    [InlineData("just_asked")]
    public void TheSwitch_IsNotMentioned_When(string why)
    {
        string gift = TestContent.Shared.GuidedPath.Sections.SelectMany(s => s.Gifts).First();
        var (server, transport) = World("w", why == "guided_world" ? WorldModes.Adventure : WorldModes.Explorer, c => c.Lean(),
            why switch { "just_asked" => null, "found_their_way" => Veteran(gift), _ => Veteran() });
        var p = Join(server, 1, "Vet", why == "older_client" ? new[] { ClientFeatures.Packs1, ClientFeatures.Choices1, ClientFeatures.Goals1 } : Newest);
        if (why == "chosen")
        {
            Send(server, p, StoryPackActions.PathFree);
        }

        Play(server, p, 400);

        Assert.Empty(transport.Lines(p, SvGameServer.PathSwitchHintLine));
    }

    [Fact]
    public void TheQuestionAndTheHint_AreInEnglishAndGerman()
    {
        var en = TestContent.Shared.CreateLocalizer(BlocksBeyondTheStars.Shared.Localization.GameLocale.English);
        var de = TestContent.Shared.CreateLocalizer(BlocksBeyondTheStars.Shared.Localization.GameLocale.German);
        foreach (string key in new[] { SvGameServer.AskPathLine, SvGameServer.ChoicePathYes, SvGameServer.ChoicePathNo, SvGameServer.PathSwitchHintLine })
        {
            Assert.True(en.Has(key) && de.Has(key), key);
            Assert.NotEqual(en.Get(key), de.Get(key));
        }
    }
}
