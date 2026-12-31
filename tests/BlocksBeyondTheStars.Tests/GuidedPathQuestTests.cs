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
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using static BlocksBeyondTheStars.Tests.GuidedStoryWorld;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>VEGA's projects on the guided path (#4874) with a small pack of their own — which one comes, what waits and what is
/// behind the player, and how one is left — and the Crystal workshop, whose jobs bring their blueprints along (#4875).</summary>
public sealed class GuidedPathQuestTests
{
    private const string Pack = "test_projects";
    private const string Tools = "m_tools";

    // ---------------- A small path ----------------

    private static StoryChapter Project(string id, Action<StoryChapter>? more = null)
    {
        var chapter = new StoryChapter { Id = id, TitleKey = "ui.close", Optional = true };
        foreach (int n in new[] { 1, 2 })
        {
            chapter.Steps.Add(new StoryStep
            {
                Id = $"{id}.{n}",
                Objective = new StoryStepObjective { Event = GameEventKeys.ScanAny, Arg = $"{id}_{n}" },
                Explain = new StoryStepExplain { StartKey = $"test.{id}.{n}.start", ChipKey = $"test.{id}.{n}.obj" },
            });
        }

        more?.Invoke(chapter);
        return chapter;
    }

    /// <summary>The shipped content with these projects instead of the real ones: one after the other from chapter 3 on.</summary>
    private static GameContent Content(Action<GuidedPathDefinition>? path, params StoryChapter[] projects)
    {
        var content = TestContent.Fresh();
        content.SetStories(content.Stories.Values.Append(new StoryDefinition
        {
            Id = Pack,
            NameKey = "ui.close",
            Kind = "side",
            Scope = StoryRegistry.ScopePlayer,
            Start = new StoryStartRule { After = { "world:creative" }, EarlyOptIn = true }, // never by itself: VEGA starts it
            Chapters = projects.ToList(),
        }).ToList());
        content.GuidedPath.Quests = projects.Select(p => new GuidedPathQuest { Id = p.Id, Pack = Pack, Chapter = p.Id, From = "ch3" }).ToList();
        path?.Invoke(content.GuidedPath);
        return content;
    }

    /// <summary>A guided player in chapter 3 whose order is behind them.</summary>
    private static PlayerSession InChapterThree(GuidedStoryWorld w, int conn = 1, string name = "Ada")
    {
        var p = w.Join(conn, name);
        w.Reach("guardian");
        w.Settle(p, rounds: 1);
        w.SkipMission(p, Tools);
        w.Settle(p, rounds: 2);
        return p;
    }

    private static void Work(GuidedStoryWorld w, PlayerSession p, string project)
    {
        w.Event(p, GameEventKeys.ScanAny, project + "_1");
        w.Event(p, GameEventKeys.ScanAny, project + "_2");
    }

    private static bool Behind(PlayerSession p, string quest) => p.State.Milestones.Contains(SvGameServer.PathQuestPrefix + quest);

    private static StoryPackIntent Skip(string step) => new() { PackId = Pack, Action = StoryPackActions.SkipStep, StepId = step };

    // ---------------- Which one ----------------

    [Fact]
    public void OneProjectAtATime_InTheOrderOfTheFile()
    {
        using var w = new GuidedStoryWorld(content: Content(null, Project("one"), Project("two")));
        var early = w.Join(2, "Ben");
        w.Settle(early);
        Assert.Null(w.Server.RunningQuestForTest(early)); // chapter 1
        w.Reach("guardian");
        w.Settle(early);
        Assert.Null(w.Server.RunningQuestForTest(early)); // their order of chapter 2 is open

        var ada = InChapterThree(w);
        Assert.Equal("one", w.Server.RunningQuestForTest(ada));
        Assert.Contains(w.State(ada).Orders, o => o.StepId == "one.1");
        Work(w, ada, "one");
        w.Settle(ada);
        Assert.True(Behind(ada, "one"));
        Assert.Equal("two", w.Server.RunningQuestForTest(ada));
        Assert.Equal(new[] { "one" }, w.State(ada).QuestsThrough);

        w.Choose(ada, false);
        Assert.Null(w.Server.RunningQuestForTest(ada));
        Assert.Empty(w.State(ada).QuestsThrough);
    }

    [Fact]
    public void AProjectThatWaits_IsNotBehind_AndIsLookedAtAgain()
    {
        var content = Content(
            path => path.Themes = new List<GuidedPathTheme> { new() { Id = "one", Opens = "quest:one" }, new() { Id = "gone", Opens = "quest:gone" } },
            Project("one", c => c.Requires.Add("blueprint:terrain_scanner")),
            Project("gone", c => c.VisibleIf.Add("world:creative")),
            Project("two"),
            Project("three"));
        using var w = new GuidedStoryWorld(content: content);
        var ada = InChapterThree(w);
        Assert.Equal("two", w.Server.RunningQuestForTest(ada));
        Assert.False(Behind(ada, "one")); // it waits
        Assert.True(Behind(ada, "gone")); // this world does not have it
        Assert.Equal(new[] { "gone" }, w.State(ada).OpenThemes);
        IGuidedPathHost host = w.Server;
        Assert.Equal((false, false), (host.QuestRuns(ada, "one"), host.QuestPassed(ada, "one")));
        Assert.Equal((false, true), (host.QuestRuns(ada, "gone"), host.QuestPassed(ada, "gone")));
        Assert.Equal((true, false), (host.QuestRuns(ada, "two"), host.QuestPassed(ada, "two")));

        ada.State.UnlockedBlueprints.Add("terrain_scanner");
        w.Settle(ada);
        Assert.Equal("two", w.Server.RunningQuestForTest(ada)); // what runs goes on
        Work(w, ada, "two");
        w.Settle(ada);
        Assert.Equal("one", w.Server.RunningQuestForTest(ada)); // before the third
    }

    [Fact]
    public void StartGifts_ComeBeforeTheConditions()
    {
        var content = Content(path => path.Quests[0].StartGifts.Add("comm_radio"), Project("one", c => c.Requires.Add("blueprint:comm_radio")));
        using var w = new GuidedStoryWorld(content: content);
        var ada = InChapterThree(w);
        Assert.Equal("one", w.Server.RunningQuestForTest(ada));
        Assert.Contains("comm_radio", ada.State.UnlockedBlueprints);
    }

    /// <summary>A pack that is not there, and one the player switched off, count as behind: their themes would never open.</summary>
    [Fact]
    public void WithoutThePack_TheProjectIsBehind()
    {
        var content = Content(path => path.Quests[0].Pack = "no_such_pack", Project("one"), Project("two"));
        using var w = new GuidedStoryWorld(content: content);
        var ada = InChapterThree(w);
        Assert.True(Behind(ada, "one"));
        Assert.Equal("two", w.Server.RunningQuestForTest(ada));

        ada.State.Milestones.Add(StoryPackKeys.OptOut(Pack));
        w.Settle(ada);
        Assert.Null(w.Server.RunningQuestForTest(ada));
        Assert.True(Behind(ada, "two"));
    }

    /// <summary>In a world where the Guardian is beaten the orders are over, the projects are not.</summary>
    [Fact]
    public void WhoComesAfterTheWin_GetsTheProjectsAllTheSame()
    {
        using var w = new GuidedStoryWorld(content: Content(path => path.Quests[1].From = "after", Project("one"), Project("two")));
        w.Reach("core");
        w.Server.AdminRevealFinale();
        w.Server.MarkGuardianDefeatedForTest();
        var ada = w.Join(1, "Ada");
        w.Settle(ada);
        Assert.Equal("after", w.State(ada).Section);
        Assert.Equal("one", w.Server.RunningQuestForTest(ada));
        Work(w, ada, "one");
        w.Settle(ada);
        Assert.Equal("two", w.Server.RunningQuestForTest(ada));
    }

    // ---------------- The objective line ----------------

    [Fact]
    public void TheMissionOfTheChapter_StandsBeforeTheProject_TheProjectBeforeTheLeads()
    {
        using var w = new GuidedStoryWorld(content: Content(null, Project("one")));
        var ada = InChapterThree(w);
        var order = w.Server.ObjectiveOrderForTest(ada).Select(o => o.Key).ToList();
        Assert.StartsWith("story.vega.", order[0], StringComparison.Ordinal);
        Assert.Equal("test.one.1.obj", order[1]);

        foreach (string mission in w.Running(ada).ToList())
        {
            w.SkipMission(ada, mission);
        }

        w.Settle(ada);
        Assert.Empty(w.Running(ada));
        order = w.Server.ObjectiveOrderForTest(ada).Select(o => o.Key).ToList();
        Assert.Equal("test.one.1.obj", order[0]);
        Assert.Contains(order.Skip(1), k => k.StartsWith("story.vega.", StringComparison.Ordinal)); // the chapter's lead behind it
    }

    // ---------------- Leaving it ----------------

    [Fact]
    public void AProjectIsLeftAsAWhole_AndCanBeStartedAgain()
    {
        using var w = new GuidedStoryWorld(content: Content(null, Project("one"), Project("two")));
        var ada = InChapterThree(w);
        w.Story(ada, Skip("one.1"));
        Assert.Contains(StoryPackKeys.ChapterSkipped(Pack, "one"), ada.State.Milestones);
        w.Settle(ada);
        Assert.Equal("two", w.Server.RunningQuestForTest(ada));
        Work(w, ada, "two");

        w.Story(ada, new() { PackId = Pack, Action = StoryPackActions.StartChapter, ChapterId = "one" });
        Assert.Equal("one", w.Server.RunningQuestForTest(ada));
        Assert.True(Behind(ada, "one")); // what opened with it stays open
    }

    [Fact]
    public void AfterTenMinutesWithoutProgress_VegaOffersOnce_ToLeaveIt()
    {
        using var w = new GuidedStoryWorld(content: Content(null, Project("one")));
        var ada = InChapterThree(w);
        foreach (string mission in w.Running(ada).ToList())
        {
            w.SkipMission(ada, mission);
        }

        w.Settle(ada);
        w.Play(ada, 300);
        w.Event(ada, GameEventKeys.ScanAny, "one_1"); // progress: the time counts anew
        w.Play(ada, SvGameServer.QuestLeaveAfterSeconds - 60);
        Assert.Empty(w.Transport.Lines(ada, SvGameServer.LeaveQuestLine));
        for (int i = 0; i < 300; i++)
        {
            w.Server.AdvanceUptimeForTest(1.0); // the player is away: nothing counts
            w.Server.TickStoryPacksForTest(ada);
            w.Server.TickGuidedPathStoryForTest(ada);
        }

        w.Play(ada, 1200);
        var offer = Assert.Single(w.Transport.Lines(ada, SvGameServer.LeaveQuestLine));
        Assert.Contains(offer.Choices, c => c.Contains(StoryPackActions.SkipStep, StringComparison.Ordinal) && c.Contains("one.2", StringComparison.Ordinal));
        Assert.Empty(w.Transport.Lines(ada, SvGameServer.StepOfferSkipLine)); // never step by step
        Assert.Equal("one", w.Server.RunningQuestForTest(ada)); // an offer is no answer
    }

    // ---------------- The Crystal workshop (#4875) ----------------

    private static void Courses(ServerConfig config) => config.Rules.TutorialPolicy = TutorialPolicy.Courses;

    private static GameContent WorkshopOnly()
    {
        var content = TestContent.Fresh();
        content.GuidedPath.Quests.RemoveAll(q => q.Id != "crystal");
        return content;
    }

    private static void HandIn(GuidedStoryWorld w, PlayerSession p, string job)
    {
        w.Server.AcceptMission(p.State.PlayerId, job);
        var row = p.State.Missions.Single(m => m.MissionId == job);
        for (int i = 0; i < row.ObjectiveProgress.Count; i++)
        {
            row.ObjectiveProgress[i] = 1;
        }

        w.Server.TurnInMission(p.State.PlayerId, job);
        Assert.Equal(MissionStatus.TurnedIn, row.Status);
        w.Pass(p);
    }

    [Fact]
    public void TheWorkshop_StartsInChapterFour_AndEachJobBringsTheNextBlueprint()
    {
        var content = WorkshopOnly();
        var jobs = content.GuidedPath.Quests.Single().Orders;
        using var w = new GuidedStoryWorld(Courses, content);
        var ada = InChapterThree(w);
        Assert.Null(w.Server.RunningQuestForTest(ada));
        w.Reach("verdict");
        w.Settle(ada);
        Assert.Equal("crystal", w.Server.RunningQuestForTest(ada));
        Assert.Contains("comm_radio", ada.State.UnlockedBlueprints);

        for (int i = 0; i < jobs.Count; i++)
        {
            Assert.Contains(jobs[i].Gives, ada.State.UnlockedBlueprints);
            if (i + 1 < jobs.Count)
            {
                Assert.DoesNotContain(jobs[i + 1].Gives, ada.State.UnlockedBlueprints);
            }

            var now = w.State(ada).Orders.Single(o => o.StepId == "c8." + (i + 1));
            Assert.Equal(jobs[i].Build.Select(PathTargets.Craft), now.Targets);
            HandIn(w, ada, jobs[i].Mission);
        }

        w.Settle(ada);
        Assert.Null(w.Server.RunningQuestForTest(ada));
        Assert.True(Behind(ada, "crystal"));
        Assert.Contains(StoryPackKeys.ChapterDone(Training, "c8"), ada.State.Milestones);
        var lines = w.Transport.LineKeys(ada);
        Assert.DoesNotContain(lines, k => k == SvGameServer.VegaChainNextResearchLine || k.Contains(".start_research", StringComparison.Ordinal)
                                          || k == "story.tutorial.c8.net.start");
    }

    [Fact]
    public void APartThatWasMade_IsNotAskedForAgain()
    {
        using var w = new GuidedStoryWorld(Courses, WorkshopOnly());
        var ada = InChapterThree(w);
        w.Reach("verdict");
        w.Settle(ada);
        ada.State.Inventory.Add("crystal_switch", 1, 99);
        w.Pass(ada);
        ada.State.Inventory.Remove("crystal_switch", 1); // built in
        var targets = w.State(ada).Orders.Single(o => o.StepId == "c8.1").Targets;
        Assert.DoesNotContain("craft:crystal_switch", targets);
        Assert.Contains("craft:crystal_conduit", targets);
    }

    [Fact]
    public void ForAFreePlayer_TheJobsBringNoBlueprint()
    {
        using var w = new GuidedStoryWorld(Courses, WorkshopOnly());
        var ben = w.Join(1, "Ben", guided: false);
        w.Reach("verdict");
        w.Settle(ben);
        Assert.DoesNotContain("comm_radio", ben.State.UnlockedBlueprints);
        ben.State.UnlockedBlueprints.Add("comm_radio");
        ben.State.UnlockedBlueprints.Add("crystal_conduit");
        HandIn(w, ben, "crystal_workshop_1");
        w.Settle(ben);
        Assert.DoesNotContain("crystal_sound", ben.State.UnlockedBlueprints);
        Assert.Single(w.Transport.Lines(ben, SvGameServer.VegaChainNextResearchLine));
    }

    /// <summary>With the training switched off the workshop is not there, and nothing starts it.</summary>
    [Fact]
    public void WithoutTheTrainingPack_TheWorkshopIsBehind()
    {
        using var w = new GuidedStoryWorld(content: WorkshopOnly());
        var ada = InChapterThree(w);
        w.Reach("verdict");
        w.Settle(ada);
        Assert.Null(w.Server.RunningQuestForTest(ada));
        Assert.True(Behind(ada, "crystal"));
        Assert.DoesNotContain("comm_radio", ada.State.UnlockedBlueprints);
    }
}
