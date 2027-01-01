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
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4727: VEGA helps when the story stands still. Who follows the story gets its missions and tips although the basic
/// training is open; a lead only a jump can reach says so, once in VEGA's words and in the Journal while it holds; and after ten
/// minutes of play without progress VEGA names one thing that can be done where the player is.
/// </summary>
public sealed class StoryHelpTests : IDisposable
{
    private const string V = StoryRegistry.DefaultStoryId;
    private const string Tutorial = SvGameServer.OfficialTutorialPackId;
    private const string Signal = "vega.hint.fragment_signal";
    private const string Next = SvGameServer.NextStepLine;
    private const string Jump = SvGameServer.LeadNeedsJumpLine;

    private readonly string _root;
    private readonly GameContent _content;
    private readonly List<SqliteWorldRepository> _repos = new();

    public StoryHelpTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_story_help_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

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

    private (SvGameServer Server, RecordingTransport Transport) World(string world, bool training = false, bool ship = false, bool instantTravel = false)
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
            PlaceStarterShip = ship,
            PlaceSettlements = false,
            PlaceSpsTowers = false,
        };
        config.Rules.InstantTravel = instantTravel;
        config.Rules.StoryDensity = StoryDensity.Sparse; // a few points do not turn the chapter under a test
        if (!training)
        {
            config.Rules.TutorialPolicy = TutorialPolicy.Off;
        }

        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return (server, transport);
    }

    private static PlayerSession Join(SvGameServer server, int conn, string name)
    {
        server.HandlePayloadForTest(conn, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = name,
            Features = new[] { ClientFeatures.Packs1, ClientFeatures.Cutscenes1 },
        }));
        return server.Sessions[conn];
    }

    private static void Follow(SvGameServer server, PlayerSession p, bool on = true)
        => server.HandlePayloadForTest(p.ConnectionId, NetCodec.Encode(new StoryPackIntent
        {
            PackId = V,
            Action = on ? StoryPackActions.Track : StoryPackActions.Untrack,
        }));

    private static void EnsureFragments(SvGameServer server, int count = 1)
    {
        for (int i = 0; i < 128 && server.NetFragmentCount < count; i++)
        {
            server.PlaceStructureFragmentForTest("data_terminal", 100f + (i * 7f), 40f, -80f + (i * 5f));
        }

        Assert.True(server.NetFragmentCount >= count, "the data_terminal markers did not roll enough fragments");
    }

    private static void NoFragments(SvGameServer server)
    {
        while (server.NetFragmentCount > 0)
        {
            Assert.True(server.PickUpNetFragmentForTest(server.NetFragmentSnapshots[0].Id));
        }
    }

    private static void AddSettlement(SvGameServer server, PlayerSession p, int away = 60)
        => server.StampSettlementForTest("river_hamlet_home", (int)p.State.Position.X + away, (int)p.State.Position.Y - 1, (int)p.State.Position.Z + away, false);

    /// <summary>The queued story scenes went out and are long over.</summary>
    private static void ScenesOver(SvGameServer server, PlayerSession p)
    {
        for (int i = 0; i < 40 && (i < 4 || p.Story.CutsceneQueue.Count > 0); i++)
        {
            server.AdvanceUptimeForTest(SvGameServer.CutsceneCooldownSeconds);
            server.TickCutscenesForTest(p);
        }

        Assert.Empty(p.Story.CutsceneQueue);
        server.AdvanceUptimeForTest(120.0);
    }

    /// <summary>Whole seconds of one player's story help; an active player looks around in each of them.</summary>
    private static void Play(SvGameServer server, PlayerSession p, int seconds, bool active = true)
    {
        for (int i = 0; i < seconds; i++)
        {
            server.AdvanceUptimeForTest(1.0);
            p.State.Yaw += active ? 1f : 0f;
            server.TickStoryHelpForTest(p);
        }
    }

    /// <summary>A player whose chapter mission is through and who stood quietly on the world for a while.</summary>
    private static void Settled(SvGameServer server, params PlayerSession[] players)
    {
        foreach (var p in players)
        {
            p.State.Milestones.Add(StoryPackKeys.ChapterDone(V, "m_signal"));
            p.State.Health = p.State.Oxygen = 100f;
            ScenesOver(server, p);
        }

        foreach (var p in players)
        {
            Play(server, p, 40);
        }
    }

    /// <summary>Builds a mission board into the first free cabin cell of the player's parked ship.</summary>
    private void PutBoardAboard(SvGameServer server, PlayerSession p)
    {
        string name = p.State.Name;
        var board = _content.GetBlock("mission_board")!.NumericId;
        var (origin, _) = server.LandedShipBoundsForTest(name);
        p.State.InstantBuild = true;
        var ship = server.BuildShipStructureForTest(name);
        foreach (var c in ship.Cells.Keys.Select(c => new Vector3i(c.X, c.Y + 1, c.Z)).Where(c => ship.Get(c).IsAir && !ship.DoorCells.Contains(c)).ToList())
        {
            p.State.Position = new Vector3f(origin.X + c.X + 2f, origin.Y + c.Y, origin.Z + c.Z + 0.5f);
            server.HandleStructureEditForTest(name, new StructureEditIntent { StructureId = "ship:" + name, X = c.X, Y = c.Y, Z = c.Z, ItemKey = "mission_board" });
            if (server.BuildShipStructureForTest(name).Get(c) == board)
            {
                return;
            }
        }

        Assert.Fail("no cell of the ship took the board");
    }

    private void ToTheObservatorysChapter(SvGameServer server)
        => server.AdminAdvanceStory((int)Math.Ceiling(_content.Stories[V].ForPace(true).Beats[2].Threshold / server.StoryScaleForTest / 2f) + 1);

    private static int Said(RecordingTransport t, PlayerSession p) => t.LineKeys(p).Count(k => k is Signal or Next);

    // ---------------- The training ----------------

    [Fact]
    public void WhoFollowsTheStory_GetsItsMissionAndTips_WhileTheTrainingWaits_TheOtherPlayerDoesNot()
    {
        var (server, t) = World("help_training", training: true);
        var ann = Join(server, 1, "Ann");
        var ben = Join(server, 2, "Ben");
        EnsureFragments(server);
        server.StartStoryTrackForTest(ann);
        server.StartStoryTrackForTest(ben);
        Follow(server, ann);
        Assert.Equal(V, ann.State.TrackedStoryId);
        ScenesOver(server, ann);
        ScenesOver(server, ben);
        server.TickStoryMissionsForTest(ann);
        server.TickStoryMissionsForTest(ben);

        Assert.Equal(new[] { "m_signal" }, server.RunningMissionsForTest(ann));
        Assert.Contains("story.vega.m.signal.1.start", t.LineKeys(ann));
        Assert.Empty(server.RunningMissionsForTest(ben));
        Assert.Equal(ObjectiveSources.Story, server.ObjectiveSourceForTest("Ann"));
        Assert.Equal(ObjectiveSources.Tutorial, server.ObjectiveSourceForTest("Ben"));
        Assert.True(server.OpportunityTipsOpenForTest(ann));
        Assert.False(server.OpportunityTipsOpenForTest(ben));

        // The training is neither through nor skipped: the settings go on offering "skip", and it goes on when Ann lets go.
        Assert.True(t.To<ShipAiLine>(ann).Last().TutorialActive);
        Follow(server, ann, on: false);
        Assert.Equal(ObjectiveSources.Tutorial, server.ObjectiveSourceForTest("Ann"));
        Assert.False(server.OpportunityTipsOpenForTest(ann));
        Assert.Equal(new[] { "m_signal" }, server.RunningMissionsForTest(ann)); // it waits, it is not lost
        server.TickStoryPacksForTest(ann, 1000);
        server.TickStoryMissionsForTest(ann);
        Assert.DoesNotContain("story.vega.m.hint.fragment", t.LineKeys(ann)); // nor does its help talk into the lessons
    }

    [Fact]
    public void TheTrainingsHelp_KeepsQuiet_WhileTheStoryIsFollowed()
    {
        var (server, t) = World("help_training_quiet", training: true);
        var ann = Join(server, 1, "Ann");
        var ben = Join(server, 2, "Ben");
        foreach (var p in new[] { ann, ben })
        {
            server.StartStoryTrackForTest(p);
            ScenesOver(server, p);
            server.TickStoryPacksForTest(p); // the first lesson's clock runs
        }

        Follow(server, ann);
        int annLines = t.PackLines(ann, Tutorial).Count, benLines = t.PackLines(ben, Tutorial).Count;
        server.TickStoryPacksForTest(ann, 1000);
        server.TickStoryPacksForTest(ben, 1000);
        Assert.Equal(annLines, t.PackLines(ann, Tutorial).Count);
        Assert.True(t.PackLines(ben, Tutorial).Count > benLines);
    }

    [Fact]
    public void AFollowedMissionsStep_GetsItsMarker_AlthoughTheTrainingIsOpen()
    {
        var (server, t) = World("help_marker", training: true, instantTravel: true);
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        Follow(server, p);
        ToTheObservatorysChapter(server);
        ScenesOver(server, p);
        server.TickStoryMissionsForTest(p);
        Assert.Equal(new[] { "m_observatory" }, server.RunningMissionsForTest(p));
        string site = server.UniqueSiteBodyForTest("observatory")!;
        server.RaiseGameEventForTest(p, GameEventKeys.VisitBody, site);
        server.Travel(p.State.PlayerId, site);
        Assert.Equal((site, "m_observatory.2"), (p.CurrentLocationId, server.MissionChipStepForTest(p)));
        server.TickStoryPacksForTest(p, 6); // the step's marker is due after five seconds
        server.TickStoryMissionsForTest(p);
        Assert.NotEmpty(server.StoryMarkersForTest("Ann"));
        Assert.Contains(SvGameServer.StepMarkedLine, t.LineKeys(p));
    }

    [Fact]
    public void APinnedStoryWithAnOpenTraining_GetsItsMissionAtTheNextLogin()
    {
        var (server, t) = World("help_login", training: true);
        var p = Join(server, 1, "Ann");
        EnsureFragments(server);
        server.StartStoryTrackForTest(p);
        Follow(server, p);
        server.Stop();
        _repos[^1].Dispose();

        (server, t) = World("help_login", training: true); // the save again
        p = Join(server, 1, "Ann");
        EnsureFragments(server);
        Assert.Equal(V, p.State.TrackedStoryId);
        ScenesOver(server, p);
        t.Sent.Clear();
        server.TickStoryMissionsForTest(p);
        Assert.Equal(new[] { "m_signal" }, server.RunningMissionsForTest(p));
        Assert.Contains("story.vega.m.signal.1.start", t.LineKeys(p));
    }

    // ---------------- A lead only a jump can reach ----------------

    [Fact]
    public void ALeadInAnotherSystem_SaysOnceThatTheShipCannotJump_AndTheJournalSaysItAsLongAsItHolds()
    {
        var (server, t) = World("help_jump", ship: true);
        var p = Join(server, 1, "Ann");
        ToTheObservatorysChapter(server);
        var site = server.Galaxy.FindBody(server.UniqueSiteBodyForTest("observatory")!)!;
        var here = server.Galaxy.Systems.First(x => x.Id != site.SystemId && x.Bodies.Count > 0);
        p.CurrentLocationId = here.Bodies[0].Id;
        ResolvedStoryLead Lead() => server.LeadsForTest(p).First(l => l.Kind == StoryLeadTypes.UniqueSite);
        NetStoryLead Row() => server.JournalLeadsForTest(p).First(l => l.Index == Lead().Number);
        Assert.Equal((false, true), (Lead().Feasible, Lead().NeedsJump));
        Assert.Equal("module.jump_generator.name", Row().NeedsKey);

        p.Vega.VegaHintsMuted = true;
        Settled(server, p);
        Assert.Empty(t.Lines(p, Jump)); // not spent on a muted panel

        p.Vega.VegaHintsMuted = false;
        Play(server, p, 5);
        var line = Assert.Single(t.Lines(p, Jump));
        Assert.Contains(site.Name, line.LineArg, StringComparison.Ordinal);
        Assert.DoesNotContain("{0}", line.LineArg, StringComparison.Ordinal);
        Assert.DoesNotContain("story.vega", line.LineArg, StringComparison.Ordinal);
        server.AdvanceUptimeForTest(1000.0);
        Play(server, p, 40);
        p.Story.StoryLeads.Epoch++;
        Play(server, p, 40);
        Assert.Single(t.Lines(p, Jump));

        server.LinkSystemsForTest(site.SystemId, here.Id); // the way is there: the lead takes part, the row says nothing more
        Assert.Equal((true, false), (Lead().Feasible, Lead().NeedsJump));
        Assert.Equal(string.Empty, Row().NeedsKey);
    }

    [Fact]
    public void AJumpGenerator_TakesTheNoteOffTheLead_AndASiteThisSaveDoesNotHaveNeverSaysJump()
    {
        var (server, t) = World("help_jump_module", ship: true);
        var p = Join(server, 1, "Ann");
        ToTheObservatorysChapter(server);
        var site = server.Galaxy.FindBody(server.UniqueSiteBodyForTest("observatory")!)!;
        p.CurrentLocationId = server.Galaxy.Systems.First(x => x.Id != site.SystemId && x.Bodies.Count > 0).Bodies[0].Id;
        ResolvedStoryLead Lead() => server.LeadsForTest(p).First(l => l.Kind == StoryLeadTypes.UniqueSite);
        var modules = p.Ships[p.ActiveShipId].Modules;
        Assert.True(Lead().NeedsJump);
        modules.Add("jump_generator");
        Assert.Equal((true, false), (Lead().Feasible, Lead().NeedsJump)); // the module alone refreshes the resolved leads
        modules.Remove("jump_generator");
        Assert.True(Lead().NeedsJump);

        server.RecordUniqueSiteSkipForTest(site.Id, "observatory");
        Assert.Equal((false, false), (Lead().Feasible, Lead().NeedsJump));
        Settled(server, p);
        Assert.Empty(t.Lines(p, Jump));
    }

    // ---------------- The next step ----------------

    [Fact]
    public void AfterTenMinutesOfPlayWithoutProgress_TheFragmentHereIsNamed_OncePerSession_ToThePlayerWhoPlays()
    {
        var (server, t) = World("help_next");
        var ann = Join(server, 1, "Ann");
        var ben = Join(server, 2, "Ben"); // on the same world, not at the keyboard
        EnsureFragments(server);
        Settled(server, ann, ben);
        server.SetStoryHelpClockForTest(ann, 0);
        server.SetStoryHelpClockForTest(ben, 0);

        Play(server, ann, 599);
        Assert.Equal(0, Said(t, ann));
        Play(server, ann, 2);
        var line = Assert.Single(t.Lines(ann, Signal));
        Assert.Matches("^[0-9]+0 m .+", line.LineArg);
        Assert.Equal(1, line.Kind);

        Play(server, ben, 1000, active: false);
        Assert.Equal(0, Said(t, ben));
        Assert.True(ben.Story.Help.ActiveSeconds < 120.0);

        server.AdvanceUptimeForTest(2000.0);
        server.SetStoryHelpClockForTest(ann, 5000);
        Play(server, ann, 60);
        Assert.Equal(1, Said(t, ann));

        server.SetStoryHelpClockForTest(ben, 700); // back at the keyboard with ten minutes on the clock
        Play(server, ben, 2);
        Assert.Equal(1, Said(t, ben));
    }

    [Fact]
    public void TheClock_StartsAgainWithTheScoreAndWithAFollowedLead()
    {
        var (server, _) = World("help_clock");
        var ann = Join(server, 1, "Ann");
        var ben = Join(server, 2, "Ben");
        Settled(server, ann, ben);
        server.SetStoryHelpClockForTest(ann, 300);
        server.SetStoryHelpClockForTest(ben, 300);
        server.AdminAdvanceStory(1);
        Play(server, ann, 1);
        Assert.Equal(1.0, ann.Story.Help.ActiveSeconds);
        Assert.Equal(300.0, ben.Story.Help.ActiveSeconds); // not looked at yet
        Play(server, ben, 1);
        Assert.Equal(1.0, ben.Story.Help.ActiveSeconds); // the score is the world's

        server.AddMissionDefForTest(new Shared.Missions.MissionDefinition { Id = "help_test_1", ChainId = "help_test", Step = 1, Surface = "radio" });
        server.RaiseGameEventForTest(ann, GameEventKeys.MissionTurnedIn, "help_test_1"); // pays the chapter's bonus once …
        Play(server, ann, 1);
        Play(server, ben, 1);
        server.SetStoryHelpClockForTest(ann, 300);
        server.SetStoryHelpClockForTest(ben, 300);
        server.RaiseGameEventForTest(ben, GameEventKeys.MissionTurnedIn, "help_test_1"); // … so Ben's own lead moves no point
        Assert.Equal((300.0, 0.0), (ann.Story.Help.ActiveSeconds, ben.Story.Help.ActiveSeconds));
    }

    [Fact]
    public void WithNothingToName_SheLooksAgain_ThenTheMonument_AndASettlementsJobBeforeIt()
    {
        var (server, t) = World("help_order");
        var p = Join(server, 1, "Ann");
        NoFragments(server);
        p.State.Milestones.Add(StoryPackKeys.Lead(V, "signature", 1));
        p.State.Milestones.Add(StoryPackKeys.Lead(V, "signature", 2)); // nothing to follow here
        p.Story.StoryLeads.Epoch++; // the test wrote the keys itself: resolve again
        foreach (var name in server.MonumentsForTest().Select(m => m.Archetype))
        {
            p.State.ScannedNames[$"monument:{p.CurrentLocationId}:{name}"] = name;
        }

        Settled(server, p);
        server.SetStoryHelpClockForTest(p, 700);
        Play(server, p, 5);
        Assert.Equal(0, Said(t, p));
        Assert.False(p.Story.Help.NextStepSaid);

        server.SpawnMonumentForTest(new Vector3f(p.State.Position.X + 100f, p.State.Position.Y, p.State.Position.Z), "obelisk");
        p.State.ScannedNames.Remove($"monument:{p.CurrentLocationId}:obelisk");
        Play(server, p, 40); // she looks again after a while
        Assert.StartsWith("Find this world's monument and scan its runes (100 m ", Assert.Single(t.Lines(p, Next)).LineArg, StringComparison.Ordinal);

        AddSettlement(server, p);
        Again(server, p);
        Assert.StartsWith("Help the settlement Testvale: do a job from its board (", t.Lines(p, Next)[1].LineArg, StringComparison.Ordinal);
    }

    /// <summary>A world scores its first runes once, whoever reads them: the others are a step only for a chapter that asks.</summary>
    [Fact]
    public void AMonumentWhoseWorldCountedAlready_IsNamedOnlyWhileTheChapterAsksForOne()
    {
        var (server, t) = World("help_runes");
        var ann = Join(server, 1, "Ann");
        var ben = Join(server, 2, "Ben");
        NoFragments(server);
        foreach (var p in new[] { ann, ben })
        {
            p.State.Milestones.Add(StoryPackKeys.Lead(V, "signature", 1));
            p.State.Milestones.Add(StoryPackKeys.Lead(V, "signature", 2)); // nothing to follow here
            p.Story.StoryLeads.Epoch++; // the test wrote the keys itself: resolve again
            foreach (var name in server.MonumentsForTest().Select(m => m.Archetype))
            {
                p.State.ScannedNames[$"monument:{p.CurrentLocationId}:{name}"] = name;
            }

            p.State.ScannedNames.Remove($"monument:{p.CurrentLocationId}:obelisk");
        }

        var at = ann.State.Position;
        var stone = new Vector3f(at.X + 100f, at.Y, at.Z);
        server.SpawnMonumentForTest(stone, "obelisk");
        ben.State.Position = stone;
        int before = server.StoryProgressShownForTest;
        server.ScanSubject("Ben", "block", "rune_stone");
        Assert.Contains($"monument:{ben.CurrentLocationId}:obelisk", ben.State.ScannedNames.Keys);
        Assert.True(server.StoryProgressShownForTest > before); // Ben's reading scored for the save

        Settled(server, ann);
        server.SetStoryHelpClockForTest(ann, 700);
        Play(server, ann, 40);
        Assert.Equal(0, Said(t, ann)); // Ann has not read it, but it moves nothing any more

        server.AdminAdvanceStory((int)Math.Ceiling(_content.Stories[V].ForPace(true).Beats[5].Threshold / server.StoryScaleForTest / 2f) + 1);
        Assert.Contains(server.LeadsForTest(ann), l => l.Kind == StoryLeadTypes.Monument && !l.Done);
        ScenesOver(server, ann);
        Again(server, ann);
        Assert.StartsWith("Find this world's monument and scan its runes (100 m ", Assert.Single(t.Lines(ann, Next)).LineArg, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOwnShipsBoard_IsAStepToo()
    {
        var (server, t) = World("help_ship", ship: true);
        var p = Join(server, 1, "Ann");
        NoFragments(server);
        PutBoardAboard(server, p);
        Settled(server, p);
        server.SetStoryHelpClockForTest(p, 700);
        Play(server, p, 5);
        Assert.Equal("Do a job from the mission board aboard your ship", Assert.Single(t.Lines(p, Next)).LineArg);
    }

    [Fact]
    public void AMissionOnTheChip_HelpsFirst()
    {
        var (server, t) = World("help_mission");
        var p = Join(server, 1, "Ann");
        EnsureFragments(server);
        p.State.Health = p.State.Oxygen = 100f;
        ScenesOver(server, p);
        server.TickStoryMissionsForTest(p);
        Assert.Equal(new[] { "m_signal" }, server.RunningMissionsForTest(p));
        Play(server, p, 100);
        server.SetStoryHelpClockForTest(p, 700);
        Play(server, p, 40);
        Assert.Equal(0, Said(t, p));

        server.TickStoryPacksForTest(p, 601); // the mission's own hint and marker had their turn
        server.TickStoryMissionsForTest(p);
        Play(server, p, 40);
        Assert.Equal(1, Said(t, p));
    }

    [Theory]
    [InlineData("muted")]
    [InlineData("menu")]
    [InlineData("away")]
    [InlineData("fight")]
    [InlineData("hurt")]
    [InlineData("oxygen")]
    [InlineData("scene")]
    [InlineData("landing")]
    [InlineData("line")]
    [InlineData("progress")]
    [InlineData("tip")]
    public void TheNextStep_WaitsForAQuietMoment(string what)
    {
        var (server, t) = World("help_quiet_" + what);
        var p = Join(server, 1, "Ann");
        EnsureFragments(server);
        Settled(server, p);
        server.SetStoryHelpClockForTest(p, 700);
        string home = p.CurrentLocationId;
        switch (what)
        {
            case "muted": p.Vega.VegaHintsMuted = true; break;
            case "menu": p.Liveness.WantsPause = true; break;
            case "away": server.AdvanceUptimeForTest(SvGameServer.StoryHelpPresentSeconds); break;
            case "fight": p.Bandit.BanditDemandId = 7; break;
            case "hurt": p.State.Health = 90f; break;
            case "oxygen": p.State.Oxygen = 10f; break;
            case "scene": p.Story.CutsceneLastSentAt = server.UptimeForTest; break;
            case "landing": p.Story.Help.Place = "elsewhere"; break;
            case "line": p.Story.Help.LineAt = server.UptimeForTest; break;
            case "progress": p.Incidents.LastStoryProgressAt = server.UptimeForTest; break;
            case "tip": p.Vega.VegaTipReadyAt = server.UptimeForTest + 60.0; break;
        }

        Play(server, p, 10, active: what != "away");
        Assert.Equal(0, Said(t, p));

        p.Vega.VegaHintsMuted = p.Liveness.WantsPause = false;
        p.Bandit.BanditDemandId = 0;
        p.State.Oxygen = 100f;
        Play(server, p, 70);
        Assert.Equal(home, p.CurrentLocationId);
        Assert.Equal(1, Said(t, p)); // put off, not lost
    }

    [Fact]
    public void NoNextStep_BeforeTheStoryStarts_DuringTheTrainingUnlessFollowed_OrAfterTheWin()
    {
        var (server, t) = World("help_never", training: true);
        var p = Join(server, 1, "Ann");
        EnsureFragments(server);
        Settled(server, p);
        server.SetStoryHelpClockForTest(p, 5000);
        Play(server, p, 40);
        Assert.False(server.StoryTrackStarted(p));
        Assert.Equal(0, Said(t, p));

        server.StartStoryTrackForTest(p); // started early, not followed: the lessons go first
        Settled(server, p);
        server.SetStoryHelpClockForTest(p, 700);
        Play(server, p, 40);
        Assert.Equal(700.0, p.Story.Help.ActiveSeconds);
        Assert.Equal(0, Said(t, p));

        Follow(server, p);
        Settled(server, p);
        Assert.Equal(1, Said(t, p));

        p.Story.Help.NextStepSaid = false;
        server.MarkGuardianDefeatedForTest();
        ScenesOver(server, p);
        server.SetStoryHelpClockForTest(p, 5000);
        Play(server, p, 40);
        Assert.Equal(1, Said(t, p));
    }

    [Fact]
    public void TheRunningServer_TellsIt_InItsOwnStoryPass()
    {
        var (server, t) = World("help_tick");
        var p = Join(server, 1, "Ann");
        EnsureFragments(server);
        Settled(server, p);
        foreach (var tip in new[] { "o2", "energy", "cold", "heat", "hunger", "medkit", "lamp_off", "lamp_missing", "fragment_signal" })
        {
            p.State.Milestones.Add("vega:hint:" + tip + "#done"); // the tips have had their turn
        }

        server.SetStoryHelpClockForTest(p, 700);
        for (int i = 0; i < 60 && Said(t, p) == 0; i++)
        {
            p.State.Oxygen = p.State.Hunger = p.State.Health = 100f;
            p.State.Yaw += 1f;
            p.Vega.VegaTipReadyAt = 0.0;
            server.Tick(1.0);
        }

        Assert.Equal(1, Said(t, p));
    }

    /// <summary>A new session's first quiet moment, ten minutes on.</summary>
    private static void Again(SvGameServer server, PlayerSession p)
    {
        p.Story.Help.NextStepSaid = false;
        server.AdvanceUptimeForTest(300.0);
        server.SetStoryHelpClockForTest(p, 700);
        Play(server, p, 5);
    }
}
