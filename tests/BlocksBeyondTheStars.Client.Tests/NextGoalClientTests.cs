// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4839 on the client: which goals the hints mute hides, the full instruction and the hint in the Journal with the button
/// that lets VEGA say it again, and the goal's own place in the head of the Tab menu.</summary>
public sealed class NextGoalClientTests
{
    internal static string Script(string name)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

    private static string Loc(string key) => key == "ui.journal.hint_row" ? "Hint: {0}" : "<" + key + ">";

    [Fact]
    public void AGoalFollowsTheHintsMute_TheWayBackOfAFallenPlayerNever()
    {
        Assert.True(ObjectiveSourceRules.HiddenByHintsMute(ObjectiveSources.Goal, hintsOn: false));
        Assert.False(ObjectiveSourceRules.HiddenByHintsMute(ObjectiveSources.Goal, hintsOn: true));
        Assert.False(ObjectiveSourceRules.HiddenByHintsMute(ObjectiveSources.Rescue, hintsOn: false));
    }

    [Fact]
    public void TheGame_AnnouncesThatItKnowsTheGoals()
    {
        using var h = new ClientServerHarness(TestContent.Shared);
        Assert.False(h.Client.ShowsNextGoal);
        h.Client.ShowsNextGoal = true;
        Assert.Contains(ClientFeatures.Goals1, h.Client.Features);
        Assert.Contains("Network.ShowsNextGoal = true;", Script("GameBootstrap.cs"));
    }

    /// <summary>#4908: the later texts of the line go only to a client that says it has them.</summary>
    [Fact]
    public void TheGame_AnnouncesThatItKnowsTheStepsToAGoal()
    {
        using var h = new ClientServerHarness(TestContent.Shared);
        Assert.False(h.Client.ShowsGoalSteps);
        h.Client.ShowsGoalSteps = true;
        Assert.Contains(ClientFeatures.Goals2, h.Client.Features);
        Assert.Contains("Network.ShowsGoalSteps = true;", Script("GameBootstrap.cs"));
    }

    [Fact]
    public void TheTaskThatIsUp_ShowsItsInstructionAndItsHint_AndTheButtonToHearItAgain()
    {
        Assert.Equal(new[] { "<a.start>", "Hint: <a.hint>" }, JournalPackPage.HelpLines("a.start", "a.hint", Loc));
        Assert.Equal(new[] { "[a.start]" }, JournalPackPage.HelpLines("a.start", string.Empty, Loc, x => x.Replace('<', '[').Replace('>', ']')));
        Assert.Empty(JournalPackPage.HelpLines("a.start", "a.hint", Loc, null, _ => false)); // a newer story: never a raw key

        var step = new NetStoryStep { Id = "b1.1", ChapterId = "b1", Skippable = true, OnChip = true, HintKey = "a.hint" };
        var actions = JournalPackPage.StepActions(step);
        Assert.Equal(new[] { StoryPackActions.SkipStep, StoryPackActions.ShowHint }, actions.Select(a => a.Action));
        Assert.Equal(("b1.1", "ui.journal.show_hint"), (actions[1].StepId, actions[1].LabelKey));
        step.OnChip = false;
        Assert.Single(JournalPackPage.StepActions(step)); // only for the task that is up
        step.OnChip = true;
        step.HintKey = string.Empty;
        Assert.Single(JournalPackPage.StepActions(step)); // nothing to say: no button
    }

    [Fact]
    public void ACourseThatWaits_NamesWhatComesFirst()
    {
        static string Loc(string key) => key == "ui.journal.needs" ? "needs: {0}" : $"<{key}>";
        var course = new NetStoryChapter { Id = "c6", State = StoryChapterStates.Active, Optional = true };
        Assert.Equal("<ui.journal.state.active>", JournalPackPage.StateText(course, Loc));
        course.RequiresKeys = new[] { "ch.c1" };
        Assert.Equal("<ui.journal.state.active> — needs: <ch.c1>", JournalPackPage.StateText(course, Loc));
    }

    [Fact]
    public void AStoryMission_HasTheButtonToo()
    {
        var mission = new NetStoryMission
        {
            Id = "m",
            State = StoryChapterStates.Active,
            Skippable = true,
            Steps = new[] { new NetStoryMissionStep { Id = "m.1", State = StoryChapterStates.Active, OnChip = true, HintKey = "m.hint" } },
        };
        var actions = JournalPackPage.MissionActions(mission);
        Assert.Equal(new[] { StoryPackActions.SkipChapter, StoryPackActions.ShowHint }, actions.Select(a => a.Action));
        Assert.Equal("m.1", actions[1].StepId);

        // While the story waits its step is not on the line, but it still runs: the help stays.
        mission.Steps[0].OnChip = false;
        Assert.Equal(StoryPackActions.ShowHint, JournalPackPage.MissionActions(mission)[^1].Action);
        Assert.Contains("if (step.State == StoryChapterStates.Active)", Script("CraftingTechShipUI.Journal.cs"));
        mission.Steps[0].State = StoryChapterStates.Upcoming;
        Assert.Single(JournalPackPage.MissionActions(mission));
    }

    /// <summary>An unread line folded into its tab would keep the hint behind it: the button opens it, and a hint asked for again
    /// is queued only once (<see cref="VegaLineQueueTests"/>).</summary>
    [Fact]
    public void TheButton_OpensTheFoldedLine()
    {
        Assert.Contains("Game.Views.Vega.OpenFoldedLine();", Script("CraftingTechShipUI.Journal.cs"));
        Assert.Contains("_queue.EnqueueOnce(line, _current.Length > 0 ? _currentKey : string.Empty, Now);", Script("VegaPanel.cs"));
    }

    /// <summary>The whole way: the server names the hint of the first lesson, the button asks for it, VEGA says it — as often as
    /// asked.</summary>
    [Fact]
    public void PressingTheButton_LetsVegaSayTheHint()
    {
        using var h = new ClientServerHarness(TestContent.Shared);
        var lines = new List<ShipAiLine>();
        StoryPackStates? states = null;
        h.Client.ShipAiLineReceived += lines.Add;
        h.Client.StoryPackStatesReceived += s => states = s;
        h.Join("Kid");
        NetStoryStep? Step() => states?.Packs.FirstOrDefault(p => p.Id == "tutorial")?.Steps.FirstOrDefault(s => s.OnChip);
        Assert.True(h.PumpUntil(() => Step() is { HintKey.Length: > 0, StartKey.Length: > 0 }));

        var ask = JournalPackPage.StepActions(Step()!).Single(a => a.Action == StoryPackActions.ShowHint);
        string hint = Step()!.HintKey;
        for (int times = 1; times <= 2; times++)
        {
            h.Client.SendStoryPack("tutorial", ask.Action, ask.ChapterId, ask.StepId);
            Assert.True(h.PumpUntil(() => lines.Count(l => l.LineKey == hint) == times), $"time {times}");
        }
    }

    [Fact]
    public void TheMenu_HasOneFixedPlaceForTheGoal_BetweenTheTitleAndTheCredits()
    {
        string line = Script("MenuGoalLine.cs");
        Assert.Contains("public const float X = 430f;", line);
        Assert.Contains("public const float Width = 676f;", line); // ends at 1106; the credits start at 1122
        Assert.Contains("vega.ObjectiveLine()", line);
        Assert.DoesNotContain("AddButton", line); // nothing a pad could stop at or a finger could hit
        Assert.Contains("MenuGoalLine.Add(root, Game, TitleY, TitleH);", Script("CraftingTechShipUI.cs"));
        Assert.Contains("if (_menu != null && !_menu.enabled)", line); // a closed menu builds no text
    }

    /// <summary>The hints switch clears the HUD; the menu the player opens on purpose still says what to do.</summary>
    [Fact]
    public void WithTheHintsOff_TheMenuStillNamesTheGoal()
    {
        string panel = Script("VegaPanel.cs");
        string body = panel[panel.IndexOf("public string ObjectiveLine()", StringComparison.Ordinal)..];
        body = body[..body.IndexOf(';', StringComparison.Ordinal)];
        Assert.Contains("!string.IsNullOrEmpty(_objectiveKey)", body);
        Assert.DoesNotContain("ObjectiveShown", body);
    }
}
