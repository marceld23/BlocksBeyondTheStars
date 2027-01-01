// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Where the story's goal points, and that it stays there: a net fragment on a world that has none (#4907), the chosen settlement
/// through everything that used to move it (#4909), the crew that hears who moved the story on (#4909), and a job that counts,
/// the job after it and the jobs a player already holds (#4910). Everything runs on the server's own clock.
/// </summary>
public sealed class StoryGoalTargetTests
{
    private const string V = StoryRegistry.DefaultStoryId;
    private const string Ann = "Ann", Ben = "Ben";
    private const string Village = "river_hamlet_home";
    private const string Settlement = "vega.goal.settlement", SettlementFragment = "vega.goal.settlement_fragment", SettlementAgain = "vega.goal.settlement_again";
    private const string Counts = "This counts for VEGA's story.";

    private static void Plain(ServerConfig c)
    {
        c.Rules.FreeSpaceFlight = true;
        c.Rules.StoryDensity = StoryDensity.Sparse; // a few points do not turn the chapter under a test
    }

    /// <summary>A world whose start planet has no net fragment, by its own roll. Every seed costs a server start, so a rare case
    /// names the seed it was found at (<paramref name="firstSeed"/>); the search goes on from there when the worlds change.</summary>
    private static GuidedStoryWorld WithoutAFragment(GameContent? content = null, Func<GuidedStoryWorld, bool>? also = null, int firstSeed = 1)
    {
        for (int seed = firstSeed; seed < firstSeed + 200; seed++)
        {
            var w = new GuidedStoryWorld(c =>
            {
                Plain(c);
                c.Seed = seed;
            }, content);
            if (w.Server.NetFragmentCount == 0 && also?.Invoke(w) != false)
            {
                return w;
            }

            w.Dispose();
        }

        throw new InvalidOperationException("no such world in 200 seeds");
    }

    private static void Seconds(GuidedStoryWorld w, int n)
    {
        for (int i = 0; i < n; i++)
        {
            foreach (var s in w.Server.Sessions.Values)
            {
                s.Throttles.MsgBudget = 60;
                s.Liveness.HeartbeatTracked = false; // the test's clock jumps must not look like a dead connection
                s.State.Health = 100f;
                s.State.Oxygen = 100f;
                s.State.Hunger = Math.Max(s.State.Hunger, 80f);
            }

            w.Server.Tick(1.1);
        }
    }

    private static PlayerSession Arrive(GuidedStoryWorld w, int conn, string name, bool steps = true)
    {
        var p = w.Join(conn, name, guided: false, steps: steps);
        w.Settle(p);
        p.State.AboardShip = false;
        Seconds(w, 2);
        return p;
    }

    /// <summary>A village with a mission board, some way from the player. The stamp forgets the ones before, so they are put back.</summary>
    private static void AddVillage(GuidedStoryWorld w, PlayerSession p, string name, int away)
    {
        var before = w.Server.SettlementListForTest.ToList();
        w.Server.StampSettlementForTest(Village, (int)p.State.Position.X + away, (int)p.State.Position.Y - 1, (int)p.State.Position.Z + away, name: name);
        w.Server.SettlementListForTest.InsertRange(0, before);
    }

    private static Vector3f BoardOf(GuidedStoryWorld w, string village)
        => w.Server.SettlementListForTest.Single(s => s.Name == village).Markers.First(m => m.Type == "mission_board").Pos;

    /// <summary>The chapter's own fragment and VEGA's mission about it are behind the player: the settlement is next.</summary>
    private static void FragmentFound(PlayerSession p)
    {
        p.State.Milestones.Add(StoryPackKeys.Lead(V, "signature", 1));
        p.State.Milestones.Add(StoryPackKeys.ChapterDone(V, "m_signal"));
        p.Story.StoryLeads.Epoch++;
    }

    private static (string? Key, string? Arg) Line(GuidedStoryWorld w, string who = Ann)
        => (w.Server.ObjectiveKeyForTest(who), w.Server.ObjectiveArgForTest(who));

    private static NetMarker Marker(GuidedStoryWorld w, string who = Ann) => Assert.Single(w.Server.StoryMarkersForTest(who));

    /// <summary>A job of this village with nothing to do, held and ready.</summary>
    private static string Hold(GuidedStoryWorld w, PlayerSession p, string village, string tail, bool counts = true, string chain = "")
    {
        string place = w.Server.SettlementLocationKeyForTest(village);
        string id = chain.Length > 0 ? chain + tail : place + tail;
        w.Server.AddMissionDefForTest(new MissionDefinition { Id = id, NameKey = "mission.first_iron.name", ChainId = chain, Step = 1, Surface = "board", CountsForStory = counts });
        p.State.Missions.Add(new MissionProgress { MissionId = id, ChainId = chain, AcceptedFrom = chain.Length > 0 ? place : string.Empty, AcceptedBodyId = p.CurrentLocationId! });
        return id;
    }

    private static void HandIn(GuidedStoryWorld w, PlayerSession p, string village, string id)
    {
        p.State.Position = BoardOf(w, village);
        w.Server.TurnInMission(p.State.PlayerId, id);
        Assert.DoesNotContain(p.State.Missions, m => m.MissionId == id && m.Status == MissionStatus.Active);
    }

    private static MissionResult LastResult(GuidedStoryWorld w, PlayerSession p) => w.Transport.To<MissionResult>(p).Last();

    // ---------------- #4907: a world without a fragment ----------------

    [Fact]
    public void WithoutAFragmentOrASettlement_TheGoalNamesAnotherWorld_FliesThere_AndVegaSaysSoOnce()
    {
        using var w = WithoutAFragment();
        var p = Arrive(w, 1, Ann);
        var (key, world) = Line(w);
        Assert.Equal(StoryLeads.FragmentOnKey, key);
        var lead = w.Server.CurrentLeadForTest(p)!;
        var body = w.Server.Galaxy.FindBody(lead.WaypointId)!;
        Assert.NotEqual(p.CurrentLocationId, body.Id);
        Assert.Equal(body.Name, world);
        Assert.Contains(w.Transport.To<ShipAiLine>(p), l => l.SpaceWaypointId == body.Id);

        Seconds(w, 40);
        Assert.Single(w.Transport.To<ShipAiLine>(p), l => l.LineKey == "vega.step.marked_world");
        Assert.Equal((key, world), Line(w));

        w.Server.Travel(Ann, body.Id); // and one really lies there
        Seconds(w, 2);
        Assert.NotEqual(0, w.Server.NetFragmentCount);
        Assert.Equal((key, world), Line(w));
    }

    [Theory]
    [InlineData("_0", "")]                 // a job of the board
    [InlineData("_bounty_camp1", "")]      // a bounty: it does not count as a story point
    [InlineData("_1", "helpers")]          // a step of a mission chain, taken there
    public void WithASettlement_TheGoalLeadsToItsBoard_AndAJobOfAnyKindGivesTheFragment(string tail, string chain)
    {
        using var w = WithoutAFragment();
        var p = Arrive(w, 1, Ann);
        AddVillage(w, p, "Testvale", 60);
        p.Story.StoryLeads.Epoch++;
        Seconds(w, 2);
        Assert.Equal((SettlementFragment, "Testvale"), Line(w));
        var marker = Marker(w);
        Assert.Equal(NetMarker.GoalLineOn, marker.GoalLine);
        Assert.InRange(marker.X - p.State.Position.X, 30f, 120f);

        int found = w.Server.StorySnapshot.Fragments;
        string id = Hold(w, p, "Testvale", tail, counts: !tail.Contains("bounty", StringComparison.Ordinal), chain);
        HandIn(w, p, "Testvale", id);
        Assert.Equal(found + 1, w.Server.StorySnapshot.Fragments);
        Seconds(w, 2);
        Assert.NotEqual(SettlementFragment, Line(w).Key);
    }

    /// <summary>Only the start world's kind can hold fragments here, so there are systems where no roll brings one.</summary>
    [Fact]
    public void WhenNoWorldOfTheSystemHasOne_TheNearestIsGivenOne_AndKeepsItThroughFiveLoads()
    {
        var content = TestContent.Fresh();
        foreach (var planet in content.Planets.Values.Where(x => x.Key != "rocky"))
        {
            planet.Void = true;
        }

        string? given = null;
        using var w = WithoutAFragment(content, x =>
        {
            var p = Arrive(x, 1, Ann);
            given = x.Server.FragmentWorldsForTest.FirstOrDefault(b => b != p.CurrentLocationId);
            return given is not null;
        }, firstSeed: 28);
        List<(string Key, Vector3f Pos)>? first = null;
        for (int load = 0; load < 5; load++)
        {
            var p = w.Server.Sessions.TryGetValue(1, out var here) ? here : Arrive(w, 1, Ann);
            w.Server.Travel(Ann, given!);
            Seconds(w, 1);
            var lies = w.Server.NetFragmentSnapshots.Select(f => (f.Key, f.Pos)).ToList();
            Assert.Single(lies);
            first ??= lies;
            Assert.Equal(first, lies);
            Assert.Equal(given, p.CurrentLocationId);
            w.Restart();
        }
    }

    /// <summary>The pity budget used to give a dry world a fragment at one load and take it away at the next.</summary>
    [Fact]
    public void AStartWorldThatWasGivenAFragment_ShowsTheSameOneAtEveryLoad()
    {
        using var w = WithoutAFragment();
        string start = w.Server.ActiveLocationId;
        int pity = 2;
        Assert.Equal(1, SvGameServer.RollNetFragmentCount(new Random(Dry()), ref pity)); // the budget's gift, as before
        w.Server.GiveFragmentForTest(start);
        List<(string, Vector3f)>? first = null;
        for (int load = 0; load < 5; load++)
        {
            w.Restart();
            var lies = w.Server.NetFragmentSnapshots.Select(f => (f.Key, f.Pos)).ToList();
            Assert.Single(lies);
            first ??= lies;
            Assert.Equal(first, lies);
        }
    }

    private static int Dry() => Enumerable.Range(0, 100).First(seed => new Random(seed).NextDouble() < 0.5);

    // ---------------- #4909: the settlement stays ----------------

    [Fact]
    public void TheChosenSettlement_StaysThroughScansBlueprintsFlightsAndFriends_UntilAnotherOneIsEntered()
    {
        using var w = new GuidedStoryWorld(Plain);
        var p = Arrive(w, 1, Ann);
        var ben = Arrive(w, 2, Ben);
        var start = p.State.Position;
        AddVillage(w, p, "Nearby", 60);
        AddVillage(w, p, "Farther", -260);
        FragmentFound(p);
        Seconds(w, 2);
        Assert.Equal((Settlement, "Nearby"), Line(w));
        var marker = Marker(w);

        void Same(string after)
        {
            p.Story.StoryLeads.Epoch++; // what every one of these facts does
            Seconds(w, 2);
            Assert.True((Settlement, "Nearby") == Line(w), after);
            var now = Marker(w);
            Assert.True((marker.X, marker.Z) == (now.X, now.Z), after);
        }

        p.State.Position = new Vector3f(start.X - 130f, start.Y, start.Z - 130f); // the other one is nearer now, but not entered
        Same("walked");
        Assert.True(w.Server.ScanSubject(Ann, "block", "stone").FirstTime);
        Same("a first scan");
        p.State.UnlockedBlueprints.Add("stasis_projector");
        Same("a blueprint");
        w.Server.RecordStoryFragmentForTest("found_elsewhere");
        Same("a friend's fragment");

        p.State.AboardShip = true;
        w.Server.EnterSpace(Ann, skipLaunch: true);
        Seconds(w, 2);
        Assert.StartsWith("Nearby", Line(w).Arg, StringComparison.Ordinal);
        w.Server.LandOnCurrentBodyForTest(p);
        Same("a launch and a landing");

        w.Restart();
        p = Arrive(w, 1, Ann);
        AddVillage(w, p, "Nearby", 60);
        Assert.Equal("Nearby", p.State.StorySettlement!.Name); // kept in the save

        using var v = new GuidedStoryWorld(Plain);
        p = Arrive(v, 1, Ann);
        AddVillage(v, p, "Nearby", 60);
        AddVillage(v, p, "Farther", -260);
        FragmentFound(p);
        Seconds(v, 2);
        p.State.Position = BoardOf(v, "Farther");
        Seconds(v, 2);
        Assert.Equal((Settlement, "Farther"), Line(v));
        p.State.Position = start;
        Seconds(v, 2);
        Assert.Equal((Settlement, "Farther"), Line(v));
    }

    /// <summary>The flight targets the client was given since the last look. It forgets its one at every world it enters or leaves.</summary>
    private static string[] Targets(GuidedStoryWorld w, PlayerSession p)
    {
        Seconds(w, 4);
        var ids = w.Transport.To<ShipAiLine>(p).Where(l => l.SpaceWaypointId.Length > 0).Select(l => l.SpaceWaypointId).ToArray();
        w.Transport.Sent.Clear();
        return ids;
    }

    private static void Launch(GuidedStoryWorld w, PlayerSession p)
    {
        p.State.AboardShip = true;
        w.Server.EnterSpace(Ann);
        Assert.True(w.Server.InSpace(Ann));
    }

    private static string AnotherPlanet(GuidedStoryWorld w, string from)
    {
        var here = w.Server.Galaxy.FindBody(from)!;
        return w.Server.Galaxy.Systems.Single(s => s.Id == here.SystemId).Bodies
            .First(b => b.Id != from && b.Kind is CelestialKind.Planet or CelestialKind.Moon && b.Id != from && !string.IsNullOrEmpty(b.PlanetType)).Id;
    }

    /// <summary>The client has one flight target and drops it at every landing, launch and docking: from every other body of the
    /// system the settlement's world has to be it again, and never the body right below, which a flight does not know by its id.</summary>
    [Fact]
    public void TheSettlementsWorld_IsTheFlightTarget_AfterEveryLandingLaunchAndDocking_ButNotFromItself()
    {
        using var w = new GuidedStoryWorld(c =>
        {
            Plain(c);
            c.World.SpaceStations = Frequency.Frequent;
        });
        var p = Arrive(w, 1, Ann);
        string home = p.CurrentLocationId!, other = AnotherPlanet(w, home);
        AddVillage(w, p, "Nearby", 60);
        FragmentFound(p);
        Seconds(w, 2);
        Assert.Equal((Settlement, "Nearby"), Line(w));

        w.Transport.Sent.Clear();
        Launch(w, p);
        Assert.Empty(Targets(w, p));
        Assert.StartsWith("Nearby (", Line(w).Arg, StringComparison.Ordinal);

        w.Server.Travel(Ann, other); // the normal way: from home to another planet …
        Assert.Equal(new[] { home }, Targets(w, p));
        Launch(w, p); // … and up again
        Assert.Equal(new[] { home }, Targets(w, p));
        Assert.Empty(Targets(w, p)); // once per place

        var station = w.Server.SpaceEntitiesFor(Ann).First(e => e.Kind == CombatEntityKind.SpaceStation);
        w.Server.ShipMove(Ann, station.Position.X, station.Position.Y, station.Position.Z - 8f);
        w.Server.BoardStation(Ann, station.Id);
        Assert.True(w.Server.InStation(Ann));
        Assert.All(Targets(w, p), id => Assert.Equal(home, id));
        w.Server.LeaveStation(Ann);
        Assert.True(w.Server.InSpace(Ann));
        Assert.Equal(new[] { home }, Targets(w, p));

        p.Ships[p.ActiveShipId].Modules.Add("jump_generator"); // and a flight in another system does not know it at all
        string system = w.Server.Galaxy.FindBody(home)!.SystemId;
        w.Server.HyperjumpToSystem(Ann, w.Server.Galaxy.Systems.First(s => s.Id != system && s.Bodies.Count > 0).Id);
        Assert.NotEqual(system, w.Server.Galaxy.FindBody(p.CurrentLocationId!)!.SystemId);
        Assert.DoesNotContain(home, Targets(w, p));
    }

    [Fact]
    public void TheFragmentsWorld_IsTheFlightTargetAgainAfterTheLaunch_ButNotFromItself()
    {
        using var w = WithoutAFragment();
        var p = Arrive(w, 1, Ann);
        string body = w.Server.CurrentLeadForTest(p)!.WaypointId;
        Assert.Contains(body, Targets(w, p));
        Launch(w, p);
        Assert.Equal(new[] { body }, Targets(w, p));
        w.Server.Travel(Ann, body);
        Seconds(w, 2);
        Launch(w, p);
        Assert.DoesNotContain(body, Targets(w, p));
    }

    /// <summary>A job done at home used to hold the goal at home, past the villages of every other world.</summary>
    [Fact]
    public void AfterAJobThere_TheGoalStaysOnItsWorld_ButAnotherWorldNamesItsOwnSettlement()
    {
        using var w = new GuidedStoryWorld(Plain);
        var p = Arrive(w, 1, Ann);
        string other = AnotherPlanet(w, p.CurrentLocationId!);
        AddVillage(w, p, "Testvale", 60);
        FragmentFound(p);
        PickUpAll(w);
        Seconds(w, 2);
        HandIn(w, p, "Testvale", Hold(w, p, "Testvale", "_0"));
        p.Story.StoryLeads.Epoch++;
        Seconds(w, 2);
        Assert.Equal((SettlementAgain, "Testvale"), Line(w));
        Assert.True(p.State.StorySettlement!.Done);

        w.Server.Travel(Ann, other);
        w.Settle(p);
        p.State.AboardShip = false;
        PickUpAll(w);
        AddVillage(w, p, "Farvale", 60);
        p.Story.StoryLeads.Epoch++;
        Seconds(w, 2);
        Assert.Equal((SettlementAgain, "Farvale"), Line(w));
        Assert.Equal((other, false), (p.State.StorySettlement!.WorldId, p.State.StorySettlement.Done));
    }

    [Fact]
    public void AVillagePassedBeforeTheGoalIsOnTheLine_IsNotChosen()
    {
        using var w = new GuidedStoryWorld(Plain);
        var p = Arrive(w, 1, Ann);
        var start = p.State.Position;
        AddVillage(w, p, "Nearby", 60);
        AddVillage(w, p, "Farther", -260);
        p.State.Position = BoardOf(w, "Farther"); // the line still asks for the fragment here
        Seconds(w, 2);
        Assert.NotEqual(Settlement, Line(w).Key);
        Assert.Null(p.State.StorySettlement);
        p.State.Position = start;
        FragmentFound(p);
        Seconds(w, 2);
        Assert.Equal((Settlement, "Nearby"), Line(w));
    }

    /// <summary>The jump is booked before its game event is raised: who jumped has to be known by then. The save's first jump is
    /// worth a point and the new system another one; each of them may be the one that turns the chapter.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void WhoJumpsIntoTheNextChapter_IsNamedToTheOthers(int pointsMissing)
    {
        int points = 0;
        using (var count = new GuidedStoryWorld(Plain))
        {
            var (_, looker) = Crew(count);
            string first = count.Server.TrackChapterIdForTest(looker);
            for (; count.Server.TrackChapterIdForTest(looker) == first; points++)
            {
                Assert.True(points < 400);
                count.Server.RecordStoryMilestoneForTest();
            }
        }

        using var w = new GuidedStoryWorld(Plain);
        var (ann, ben) = Crew(w);
        string before = w.Server.TrackChapterIdForTest(ben);
        for (int i = pointsMissing; i < points; i++)
        {
            w.Server.RecordStoryMilestoneForTest();
        }

        Assert.Equal(before, w.Server.TrackChapterIdForTest(ben));
        ann.Ships[ann.ActiveShipId].Modules.Add("jump_generator");
        Launch(w, ann);
        string system = w.Server.Galaxy.FindBody(ann.CurrentLocationId!)!.SystemId;
        w.Server.AdvanceUptimeForTest(1.0);
        w.Server.HyperjumpToSystem(Ann, w.Server.Galaxy.Systems.First(s => s.Id != system && s.Bodies.Count > 0 && !ann.State.KnownSystems.Contains(s.Id)).Id);
        Assert.NotEqual(before, w.Server.TrackChapterIdForTest(ben));
        Assert.StartsWith("Ann ", Assert.Single(MovedOn(w, ben)), StringComparison.Ordinal);
        Assert.Empty(MovedOn(w, ann));
    }

    private static (PlayerSession Ann, PlayerSession Ben) Crew(GuidedStoryWorld w) => (Arrive(w, 1, Ann), Arrive(w, 2, Ben));

    private static string[] MovedOn(GuidedStoryWorld w, PlayerSession p)
        => w.Transport.TextsTo(p).Where(t => t.Contains("moved VEGA's story on", StringComparison.Ordinal)).ToArray();

    [Fact]
    public void ACrewThatMovesTheStoryOn_IsNamedOnce_ToTheOthersOnly()
    {
        using var w = new GuidedStoryWorld(Plain);
        var ann = Arrive(w, 1, Ann);
        var ben = Arrive(w, 2, Ben);
        string before = w.Server.TrackChapterIdForTest(ben);
        for (int i = 0; i < 400 && w.Server.TrackChapterIdForTest(ben) == before; i++)
        {
            w.Server.RaiseGameEventForTest(ann, GameEventKeys.MissionTurnedIn, "anything"); // Ann's deed …
            w.Server.RecordStoryMilestoneForTest();                                           // … and what it is worth
            Seconds(w, 1);
        }

        Seconds(w, 5);
        Assert.NotEqual(before, w.Server.TrackChapterIdForTest(ben));
        Assert.StartsWith("Ann ", Assert.Single(MovedOn(w, ben)), StringComparison.Ordinal);
        Assert.Empty(MovedOn(w, ann));
    }

    [Fact]
    public void AMissionBesideTheLine_KeepsItsMarker_ButIsNotTheGoal()
    {
        using var w = new GuidedStoryWorld(Plain);
        var p = Arrive(w, 1, Ann);
        AddVillage(w, p, "Testvale", 60);
        FragmentFound(p);
        Seconds(w, 2);
        Assert.Equal(NetMarker.GoalLineOn, Marker(w).GoalLine);
        int lists = w.Transport.To<MarkerList>(p).Count;

        w.Story(p, new StoryPackIntent { PackId = SvGameServer.QuestPackId, Action = StoryPackActions.StartChapter, ChapterId = "bio" });
        w.Story(p, new StoryPackIntent { PackId = SvGameServer.QuestPackId, Action = StoryPackActions.Track }); // now that is on the line
        Seconds(w, 2);
        Assert.Equal(SvGameServer.QuestPackId, w.Server.ObjectivePackForTest(Ann));
        Assert.Equal(NetMarker.GoalLineBeside, w.Server.StoryMarkersForTest(Ann).Single(m => m.PackId == V).GoalLine);
        Assert.True(w.Transport.To<MarkerList>(p).Count > lists); // and the client was told
    }

    // ---------------- #4910: the job counted, and what comes next ----------------

    [Fact]
    public void AJobThatCounts_SaysSo_AndTheNextGoalHasItsOwnWords()
    {
        using var w = new GuidedStoryWorld(Plain);
        var p = Arrive(w, 1, Ann);
        AddVillage(w, p, "Testvale", 60);
        FragmentFound(p);
        Seconds(w, 2);

        HandIn(w, p, "Testvale", Hold(w, p, "Testvale", "_7", counts: false));
        Assert.DoesNotContain(Counts, LastResult(w, p).Thanks, StringComparison.Ordinal);
        HandIn(w, p, "Testvale", Hold(w, p, "Testvale", "_8"));
        Assert.EndsWith(Counts, LastResult(w, p).Thanks, StringComparison.Ordinal);

        PickUpAll(w);
        p.Story.StoryLeads.Epoch++;
        Seconds(w, 2);
        Assert.Equal((SettlementAgain, "Testvale"), Line(w));
        Assert.Equal(NetMarker.GoalLineOn, Marker(w).GoalLine);
    }

    [Fact]
    public void JobsAlreadyHeld_ComeBeforeAnotherOne_AndBringTheirMarker()
    {
        using var w = new GuidedStoryWorld(Plain);
        var p = Arrive(w, 1, Ann);
        AddVillage(w, p, "Testvale", 60);
        FragmentFound(p);
        PickUpAll(w);
        HandIn(w, p, "Testvale", Hold(w, p, "Testvale", "_0"));
        p.Story.StoryLeads.Epoch++;
        string first = Hold(w, p, "Testvale", "_1"), second = Hold(w, p, "Testvale", "_2");
        p.State.Position = new Vector3f(p.State.Position.X - 80f, p.State.Position.Y, p.State.Position.Z);
        for (int held = 2; held > 0; held--)
        {
            w.Server.LookAtNextGoalAgainForTest(p);
            Seconds(w, 2);
            Assert.StartsWith("vega.goal.hand_in", Line(w).Key, StringComparison.Ordinal);
            var marker = Marker(w);
            Assert.StartsWith("story:goal:mission:", marker.Id, StringComparison.Ordinal);
            Assert.Equal(NetMarker.GoalLineOn, marker.GoalLine);
            HandIn(w, p, "Testvale", held == 2 ? first : second);
        }

        w.Server.LookAtNextGoalAgainForTest(p);
        Seconds(w, 2);
        Assert.Equal((SettlementAgain, "Testvale"), Line(w));
    }

    private static void PickUpAll(GuidedStoryWorld w)
    {
        while (w.Server.NetFragmentCount > 0)
        {
            Assert.True(w.Server.PickUpNetFragmentForTest(w.Server.NetFragmentSnapshots[0].Id));
        }
    }

    /// <summary>A client of v2027.1.1 reads the sentence it has; it never gets a key it does not know.</summary>
    [Fact]
    public void AShippedClient_KeepsTheOlderWords()
    {
        using var w = new GuidedStoryWorld(Plain);
        var p = Arrive(w, 1, Ann, steps: false);
        AddVillage(w, p, "Testvale", 60);
        FragmentFound(p);
        Seconds(w, 2);
        Assert.Equal(("story.vega.obj.settlement_help", string.Empty), Line(w));
        Assert.Single(w.Server.StoryMarkersForTest(Ann));
        HandIn(w, p, "Testvale", Hold(w, p, "Testvale", "_0"));
        Assert.EndsWith(Counts, LastResult(w, p).Thanks, StringComparison.Ordinal); // the server writes that one
    }

    [Theory]
    [InlineData(GameLocale.English)]
    [InlineData(GameLocale.German)]
    public void TheSettlementsName_HasItsPlaceInEveryText(GameLocale locale)
    {
        var loc = TestContent.Shared.CreateLocalizer(locale);
        Assert.All(new[] { Settlement, SettlementFragment, SettlementAgain }, key => Assert.Contains("{0}", loc.Get(key), StringComparison.Ordinal));
        Assert.Contains("{name}", loc.Get("srv.story.crew_moved_on"), StringComparison.Ordinal);
    }
}
