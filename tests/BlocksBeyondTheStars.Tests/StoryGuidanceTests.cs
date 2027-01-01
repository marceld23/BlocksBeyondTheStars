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
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4723: the story stood still although a fragment or a job nearby would have taken it on. A fragment's signal is on the map
/// whatever the objective chip shows, with its height, until the fragment is taken; a stand-in that is done is named again
/// before a bare "explore", and gives nothing twice; the machines leave the text once they no longer count; and a jump lane is
/// a way to a lead.
/// </summary>
public sealed class StoryGuidanceTests : IDisposable
{
    private const string V = StoryRegistry.DefaultStoryId;
    /// <summary>The signal's marker type and VEGA's tip about it carry the same name.</summary>
    private const string Signal = "fragment_signal";

    private readonly string _root;
    private readonly GameContent _content;
    private readonly List<SqliteWorldRepository> _repos = new();

    public StoryGuidanceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_story_guidance_" + Guid.NewGuid().ToString("N"));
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

    private (SvGameServer Server, RecordingTransport Transport) World(string world, Action<ServerConfig>? configure = null)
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
            PlaceSettlements = false,
        };
        configure?.Invoke(config);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return (server, transport);
    }

    private static void TutorialOff(ServerConfig c) => c.Rules.TutorialPolicy = TutorialPolicy.Off;

    /// <summary>The tutorial off and the slowest story: a few points do not turn the chapter under a test.</summary>
    private static void SlowStory(ServerConfig c)
    {
        TutorialOff(c);
        c.Rules.StoryDensity = StoryDensity.Sparse;
    }

    private static PlayerSession Join(SvGameServer server, int conn, string name, bool packs = true)
    {
        server.HandlePayloadForTest(conn, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = name,
            Features = packs ? new[] { ClientFeatures.Packs1, ClientFeatures.Cutscenes1 } : Array.Empty<string>(),
        }));
        return server.Sessions[conn];
    }

    private static void EnsureFragments(SvGameServer server, int count = 1)
    {
        for (int i = 0; i < 128 && server.NetFragmentCount < count; i++)
        {
            server.PlaceStructureFragmentForTest("data_terminal", 100f + (i * 7f), 40f, -80f + (i * 5f));
        }

        Assert.True(server.NetFragmentCount >= count, "the data_terminal markers did not roll enough fragments");
    }

    /// <summary>A village with a mission board.</summary>
    private const string Village = "river_hamlet_home";

    /// <summary>A settlement on the player's world, some way off.</summary>
    private static void AddSettlement(SvGameServer server, PlayerSession p, string template = Village, bool ruined = false, int away = 60)
        => server.StampSettlementForTest(template, (int)p.State.Position.X + away, (int)p.State.Position.Y - 1, (int)p.State.Position.Z + away, ruined);

    /// <summary>The 1 Hz story pass, once.</summary>
    private static void Second(SvGameServer server) => server.Tick(1.1);

    private static List<NetPoi> Signals(SvGameServer server, string player)
        => server.PlanetPoisForTest(player).Where(p => p.Type == Signal).ToList();

    private static bool Has(PlayerSession p, string milestone) => p.State.Milestones.Contains(milestone);

    // ---------------- The signal ----------------

    [Fact]
    public void WithASettlementJobOnTheChip_TheFragmentHereIsMarked_WithItsHeight()
    {
        var (server, transport) = World("signal_settlement", SlowStory);
        var p = Join(server, 1, "Pilot");
        AddSettlement(server, p);
        server.UncoverMapForTest("Pilot"); // the village is on the map already (#4800): the lists counted below are the signal's
        p.State.Milestones.Add(StoryPackKeys.Lead(V, "signature", 1)); // the chapter's fragment is found: the stand-in is next
        p.State.Milestones.Add(StoryPackKeys.ChapterDone(V, "m_signal")); // and VEGA's mission about it is done
        EnsureFragments(server, 2);
        p.Story.StoryLeads.Epoch++; // the test wrote the keys itself: resolve again
        Assert.Equal("story.vega.obj.settlement_help", server.ObjectiveKeyForTest("Pilot"));
        Assert.Empty(Signals(server, "Pilot"));

        Second(server);
        Assert.Equal("story.vega.obj.settlement_help", server.ObjectiveKeyForTest("Pilot"));
        var signals = Signals(server, "Pilot");
        Assert.Equal(server.NetFragmentCount, signals.Count);
        Assert.All(signals, s => Assert.True(s.HasY));
        Assert.Equal(server.NetFragmentSnapshots.Select(f => f.Pos.Y).OrderBy(y => y), signals.Select(s => s.Y).OrderBy(y => y));

        var sent = transport.To<PlanetPoiList>(p).Last().Pois.First(x => x.Type == Signal); // over the wire
        Assert.True(sent.HasY);
        Assert.Contains(server.NetFragmentSnapshots, f => f.Pos.Y == sent.Y && f.Pos.X == sent.X);
        Assert.False(new NetPoi().HasY); // an older server, and every other kind of place

        // Marked once: the next seconds save and send nothing.
        int revealed = server.Metadata.RevealedPois.Count, lists = transport.To<PlanetPoiList>(p).Count;
        Second(server);
        Second(server);
        Assert.Equal(revealed, server.Metadata.RevealedPois.Count);
        Assert.Equal(lists, transport.To<PlanetPoiList>(p).Count);
    }

    [Fact]
    public void WhileTheTrainingRuns_TheFragmentIsMarked_OnceTheStoryHasStarted_NotBefore()
    {
        var (server, _) = World("signal_training");
        var p = Join(server, 1, "Pilot");
        EnsureFragments(server);
        Second(server);
        Assert.False(server.StoryTrackStarted(p));
        Assert.Empty(Signals(server, "Pilot"));

        server.StartStoryTrackForTest(p); // "Start the story now" during the lessons
        Second(server);
        Assert.Equal(ObjectiveSources.Tutorial, server.ObjectiveSourceForTest("Pilot"));
        Assert.Equal(server.NetFragmentCount, Signals(server, "Pilot").Count);
    }

    [Fact]
    public void AfterTheWin_NoFragmentIsMarked_ButWithTheHintsMuted_ItIs()
    {
        var (won, _) = World("signal_won", TutorialOff);
        Join(won, 1, "Pilot");
        won.AdminRevealFinale();
        won.MarkGuardianDefeatedForTest();
        EnsureFragments(won);
        Second(won);
        Assert.Empty(Signals(won, "Pilot"));

        var (muted, _) = World("signal_muted", TutorialOff);
        var quiet = Join(muted, 1, "Quiet");
        quiet.Vega.VegaHintsMuted = true;
        EnsureFragments(muted);
        Second(muted);
        Assert.Equal(muted.NetFragmentCount, Signals(muted, "Quiet").Count); // the Journal goes on naming it
    }

    [Fact]
    public void ATakenFragment_LeavesTheMapAtOnce_AndACopyOfAReadOneIsNeitherMarkedNorAskedFor()
    {
        var (server, transport) = World("signal_taken", SlowStory);
        var p = Join(server, 1, "Pilot");
        EnsureFragments(server, 2);
        Second(server);
        int signals = Signals(server, "Pilot").Count;
        var taken = server.NetFragmentSnapshots[0];
        p.State.Position = taken.Pos;
        transport.Sent.Clear();
        server.HandlePayloadForTest(p.ConnectionId, NetCodec.Encode(new NetFragmentFoundIntent { FragmentId = taken.Id }));
        Assert.Equal(signals - 1, transport.To<PlanetPoiList>(p).Last().Pois.Count(x => x.Type == Signal));

        foreach (var left in server.NetFragmentSnapshots)
        {
            server.RecordStoryFragmentForTest(left.Key); // handed over elsewhere; the copy stays on the ground
        }

        Assert.NotEqual(0, server.NetFragmentCount);
        Assert.Empty(Signals(server, "Pilot"));
        Assert.DoesNotContain(transport.To<PlanetPoiList>(p).Last().Pois, x => x.Type == Signal); // and the client was told
        Assert.False(server.LeadsForTest(p).Single(l => l.Kind == StoryLeadTypes.Fragment).Feasible);
    }

    // ---------------- The stand-ins ----------------

    [Fact]
    public void ADoneStandIn_IsNamedAgain_FragmentFirst_AndGivesNothingTwice()
    {
        var (server, _) = World("standins", SlowStory);
        var p = Join(server, 1, "Pilot");
        AddSettlement(server, p);
        EnsureFragments(server, 2);
        server.AddMissionDefForTest(new MissionDefinition { Id = "help_test_1", ChainId = "help_test", Step = 1, Surface = "radio" });

        while (server.NetFragmentCount > 1)
        {
            Assert.True(server.PickUpNetFragmentForTest(server.NetFragmentSnapshots[0].Id, "Pilot"));
        }

        Assert.Equal("story.vega.obj.settlement_help", server.StoryObjectiveForTest(p).Key); // the open stand-in goes first
        server.TickStoryLeadsForTest(p);
        Assert.Single(server.StoryMarkersForTest("Pilot"));
        server.RaiseGameEventForTest(p, GameEventKeys.MissionTurnedIn, "help_test_1");
        Assert.Empty(server.StoryMarkersForTest("Pilot"));
        Assert.True(Has(p, StoryPackKeys.Lead(V, "signature", 1)) && Has(p, StoryPackKeys.Lead(V, "signature", 2)));
        Assert.Equal("signature", server.TrackChapterIdForTest(p));

        // Both are done: the fragment that still lies here is the task again, and an open one in the Journal.
        Assert.Equal((StoryLeadTypes.Fragment, true), (server.CurrentLeadForTest(p)!.Kind, server.CurrentLeadForTest(p)!.Done));
        Assert.Equal(StoryLeads.FragmentOnKey, server.StoryObjectiveForTest(p).Key);
        var row = Assert.Single(server.JournalLeadsForTest(p));
        Assert.Equal((StoryLeadTypes.Fragment, true, false), (row.Type, row.Current, row.Done));

        // The last fragment here is taken: the settlement, with its marker — which stays, as the task does.
        server.TickStoryLeadsForTest(p);
        int milestones = server.StorySnapshot.Milestones, memories = server.PlayerMemoryCount("Pilot");
        Assert.True(server.PickUpNetFragmentForTest(server.NetFragmentSnapshots[0].Id, "Pilot"));
        Assert.Equal("story.vega.obj.settlement_help", server.StoryObjectiveForTest(p).Key);
        Assert.Contains(server.JournalLeadsForTest(p), r => r is { Type: StoryLeadTypes.Fragment, Done: true, Current: false });
        Assert.Contains(server.JournalLeadsForTest(p), r => r is { Type: StoryLeadTypes.SettlementHelp, Done: false, Current: true });
        server.TickStoryLeadsForTest(p);
        Assert.Single(server.StoryMarkersForTest("Pilot"));
        server.RaiseGameEventForTest(p, GameEventKeys.MissionTurnedIn, "help_test_1");
        server.TickStoryLeadsForTest(p);
        Assert.Single(server.StoryMarkersForTest("Pilot"));

        Assert.Equal((milestones, memories), (server.StorySnapshot.Milestones, server.PlayerMemoryCount("Pilot"))); // no second bonus
        Assert.Equal("signature", server.TrackChapterIdForTest(p));
    }

    [Fact]
    public void WithoutAFragmentHere_TheSettlementKeepsItsMarker_JobAfterJob()
    {
        var (server, _) = World("standins_settlement", SlowStory);
        var p = Join(server, 1, "Pilot");
        p.State.Milestones.Add(StoryPackKeys.Lead(V, "signature", 1)); // the chapter's fragment is found; until then a job here gives it (#4907)
        AddSettlement(server, p);
        server.AddMissionDefForTest(new MissionDefinition { Id = "help_test_1", ChainId = "help_test", Step = 1, Surface = "radio" });
        while (server.NetFragmentCount > 0)
        {
            Assert.True(server.PickUpNetFragmentForTest(server.NetFragmentSnapshots[0].Id));
        }

        server.TickStoryLeadsForTest(p);
        for (int job = 0; job < 3; job++)
        {
            Assert.Equal("story.vega.obj.settlement_help", server.StoryObjectiveForTest(p).Key);
            Assert.Single(server.StoryMarkersForTest("Pilot"));
            server.RaiseGameEventForTest(p, GameEventKeys.MissionTurnedIn, "help_test_1");
            server.TickStoryLeadsForTest(p);
        }

        Assert.True(server.CurrentLeadForTest(p)!.Done);
    }

    [Theory]
    [InlineData(Village, true)]                  // a ruin
    [InlineData("stone_roundhouse_home", false)] // a hamlet too small for a board
    public void ASettlementWithoutAMissionBoard_IsNeverNamed(string template, bool ruined)
    {
        var (server, _) = World("standins_board_" + template, SlowStory);
        var p = Join(server, 1, "Pilot");
        while (server.NetFragmentCount > 0)
        {
            Assert.True(server.PickUpNetFragmentForTest(server.NetFragmentSnapshots[0].Id));
        }

        AddSettlement(server, p, template, ruined);
        p.State.Milestones.Add(StoryPackKeys.Lead(V, "signature", 1));
        p.State.Milestones.Add(StoryPackKeys.Lead(V, "signature", 2));
        p.Story.StoryLeads.Epoch++; // the test wrote the keys itself: resolve again
        Assert.Null(server.CurrentLeadForTest(p));
        Assert.Equal(StoryLeads.ExploreKey, server.StoryObjectiveForTest(p).Key);

        AddSettlement(server, p, away: 200); // farther off, but it has jobs
        p.Story.StoryLeads.Epoch++;
        var lead = server.CurrentLeadForTest(p)!;
        Assert.Equal(StoryLeadTypes.SettlementHelp, lead.Kind);
        Assert.True(lead.GroundTarget!.Value.X - p.State.Position.X > 150f);
    }

    [Fact]
    public void WithNothingHereToName_TheChipStillSaysExplore()
    {
        var (server, _) = World("standins_none", SlowStory);
        var p = Join(server, 1, "Pilot");
        p.State.Milestones.Add(StoryPackKeys.Lead(V, "signature", 1));
        p.State.Milestones.Add(StoryPackKeys.Lead(V, "signature", 2));
        p.CurrentLocationId = "test:void";
        Assert.Null(server.CurrentLeadForTest(p));
        Assert.Equal(StoryLeads.ExploreKey, server.StoryObjectiveForTest(p).Key);
    }

    // ---------------- The machines and the lane ----------------

    [Fact]
    public void OnceTheMachinesNoLongerCount_TheTextStopsAskingForThem_AndNoRuleMoves()
    {
        var (server, _) = World("kill_cap", SlowStory);
        var p = Join(server, 1, "Pilot");
        var old = Join(server, 2, "Old", packs: false);
        foreach (var fragment in _content.Stories[V].Fragments)
        {
            server.RecordStoryFragmentForTest(fragment.Key);
        }

        p.CurrentLocationId = "test:void"; // nothing here to name: the explore text
        int cap = _content.Stories[V].KillContributionCap;
        float scale = server.StoryScaleForTest;
        for (int i = 0; i < cap - 1; i++)
        {
            server.RecordStoryMachineKill();
        }

        Assert.Equal(StoryLeads.ExploreKey, server.StoryObjectiveForTest(p).Key);
        Assert.Equal("story.obj.help", server.StoryObjectiveForTest(old).Key);

        server.RecordStoryMachineKill(); // the last that counts — the cached lead follows
        Assert.Equal(StoryLeads.ExplorePeacefulKey, server.StoryObjectiveForTest(p).Key);
        Assert.Equal("story.obj.help_peaceful", server.StoryObjectiveForTest(old).Key);
        Assert.Equal(scale, server.StoryScaleForTest); // the pacing still knows a world with machines
    }

    [Fact]
    public void ALeadInASystemAJumpLaneLeadsTo_CanBeFollowed_WithoutAJumpGenerator()
    {
        var (server, _) = World("lane", TutorialOff);
        var p = Join(server, 1, "Pilot");
        server.AdminAdvanceStory((_content.Stories[V].ForPace(true).Beats[2].Threshold + 1) / 2); // chapter 2: the observatory
        var site = server.Galaxy.FindBody(server.UniqueSiteBodyForTest("observatory")!)!;
        var here = server.Galaxy.Systems.First(s => s.Id != site.SystemId && s.Bodies.Count > 0);
        p.CurrentLocationId = here.Bodies[0].Id;
        ResolvedStoryLead Lead() => server.LeadsForTest(p).First(l => l.Kind == StoryLeadTypes.UniqueSite);
        Assert.False(Lead().Feasible);

        server.LinkSystemsForTest(site.SystemId, here.Id);
        Assert.True(Lead().Feasible); // the lane alone refreshes the resolved leads
    }

    // ---------------- The tip ----------------

    [Fact]
    public void TheSignalTip_ComesAsOftenAsTheStoryHasFragments()
    {
        int fragments = _content.Stories[V].Fragments.Count;
        var (server, transport) = World("tip_count", TutorialOff);
        var p = Join(server, 1, "Pilot");
        p.State.AboardShip = false;
        foreach (var other in new[] { "o2", "energy", "cold", "heat", "hunger", "medkit", "lamp_off", "lamp_missing" })
        {
            p.State.Milestones.Add("vega:hint:" + other + "#done");
        }

        EnsureFragments(server);
        for (int told = 1; told < fragments; told++)
        {
            p.State.Milestones.Add("vega:hint:" + Signal + (told == 1 ? string.Empty : "#" + told));
        }

        Tell();
        Assert.Single(transport.Lines(p, "vega.hint.fragment_signal"));
        Assert.Contains("vega:hint:" + Signal + "#" + fragments, p.State.Milestones);
        Assert.Equal(server.Metadata.RevealedPois.Count, server.Metadata.RevealedPois.Distinct().Count()); // marked before: not twice

        p.Vega.VegaTipMentioned.Clear();
        Tell();
        Assert.Single(transport.Lines(p, "vega.hint.fragment_signal"));

        void Tell()
        {
            for (int i = 0; i < 12; i++)
            {
                p.State.Oxygen = p.State.Hunger = p.State.Health = 100f;
                server.SkipVegaTipCooldownsForTest("Pilot");
                server.Tick(1.0);
            }
        }
    }
}
