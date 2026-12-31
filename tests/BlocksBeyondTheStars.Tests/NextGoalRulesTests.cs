// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4839: the order of the next goals and how long one keeps the line. No server.</summary>
public sealed class NextGoalRulesTests
{
    private static NextGoalFacts Everything(bool relaxed = false)
    {
        var facts = new NextGoalFacts
        {
            Relaxed = relaxed,
            TrainingWaits = true,
            Offer = new GoalThing("o", "Offer"),
            Blueprint = new GoalThing("b", "Plan"),
            Craft = new GoalThing("c", "Drill"),
            CraftAt = "Workshop",
            StationBoard = true,
            Village = new GoalVillage("v", "Village", new Vector3f(1f, 2f, 3f), New: true),
            World = new GoalThing("w", "World"),
            System = new GoalThing("s", "System"),
            NeedsJumpGenerator = true,
            MayFoundBase = true,
        };
        facts.Missions.Add(new GoalMission("open", "Open", Ready: false, MissionObjectiveType.Mine, "Iron", 3, 10));
        facts.Missions.Add(new GoalMission("done", "Done", Ready: true));
        return facts;
    }

    [Fact]
    public void TheOrder_IsTrainingThenWhatIsAlmostDone_ThenWork_ThenGear_ThenPlaces()
    {
        Assert.Equal(
            new[]
            {
                NextGoalRules.TrainingKey, NextGoalRules.HandInMenuKey, NextGoalRules.MissionMineKey, NextGoalRules.OfferKey,
                NextGoalRules.BlueprintKey, NextGoalRules.CraftKey, NextGoalRules.StationKey, NextGoalRules.VillageKey,
                NextGoalRules.WorldKey, NextGoalRules.SystemKey, NextGoalRules.HomeKey,
            },
            NextGoalRules.Candidates(Everything()).Select(g => g.Key));
    }

    [Fact]
    public void WhereNothingIsADuty_AHomeComesFirst_AndNoWork()
    {
        Assert.Equal(
            new[]
            {
                NextGoalRules.TrainingKey, NextGoalRules.HandInMenuKey, NextGoalRules.MissionMineKey,
                NextGoalRules.HomeKey, NextGoalRules.WorldKey, NextGoalRules.SystemKey, NextGoalRules.FreeKey,
            },
            NextGoalRules.Candidates(Everything(relaxed: true)).Select(g => g.Key));
    }

    [Fact]
    public void WithNothingAtAll_ThereIsStillAGoal()
    {
        Assert.Equal(NextGoalRules.FreeKey, Assert.Single(NextGoalRules.Candidates(new NextGoalFacts())).Key);
        Assert.Equal(NextGoalRules.HomeKey, Assert.Single(NextGoalRules.Candidates(new NextGoalFacts { MayFoundBase = true })).Key);
    }

    [Fact]
    public void AKnownVillage_ComesAfterNewPlaces()
    {
        var facts = new NextGoalFacts { World = new GoalThing("w", "World"), Village = new GoalVillage("v", "Village", default, New: false) };
        Assert.Equal(new[] { NextGoalRules.WorldKey, NextGoalRules.VillageKey, NextGoalRules.FreeKey }, NextGoalRules.Candidates(facts).Select(g => g.Key));
    }

    /// <summary>A reward on another world hides nothing that can be done here; goods for it neither.</summary>
    [Fact]
    public void AMissionToHandInFarAway_ComesAfterWhatCanBeDoneHere_ButBeforeNewWorlds()
    {
        var facts = Everything();
        facts.TrainingWaits = false;
        facts.Missions.Clear();
        facts.Missions.Add(new GoalMission("far", "Far", Ready: true, HandInAt: "Kepler", HandInHere: false));
        facts.Missions.Add(new GoalMission("far2", "Far too", Ready: false, HandInHere: false, InHold: true));
        var ids = NextGoalRules.Candidates(facts).Select(g => g.Id).ToList();
        Assert.Equal(new[] { "offer:o", "blueprint:b", "craft:c", "board:station", "board:v", "mission:far", "mission:far2", "world:w" }, ids.Take(8));
    }

    [Fact]
    public void AMoreImportantGoal_WaitsForTheHold_AndAGoalThatIsGoneLeavesAtOnce()
    {
        var goals = NextGoalRules.Candidates(new NextGoalFacts { World = new GoalThing("w", "World"), Craft = new GoalThing("c", "Drill") });
        var world = goals.Single(g => g.Key == NextGoalRules.WorldKey);
        Assert.Equal(world, NextGoalRules.Choose(world, NextGoalRules.HoldSeconds - 0.1, goals));
        Assert.Equal(goals[0], NextGoalRules.Choose(world, NextGoalRules.HoldSeconds, goals));
        Assert.Equal(goals[0], NextGoalRules.Choose(world with { Id = "world:landed" }, 0.0, goals));
        Assert.Equal(goals[0], NextGoalRules.Choose(null, 0.0, goals));
        var training = NextGoalRules.Candidates(new NextGoalFacts { TrainingWaits = true, World = new GoalThing("w", "World") });
        Assert.Equal(NextGoalRules.TrainingKey, NextGoalRules.Choose(world, 0.0, training).Key); // the pilot took off: at once
    }

    /// <summary>Two worlds of the same rank do not take turns: the nearer one changes while the ship flies, the line does not.</summary>
    [Fact]
    public void AGoalOfTheSameRank_NeverTakesTheLine()
    {
        var facts = new NextGoalFacts();
        facts.Missions.Add(new GoalMission("a", "A", false, MissionObjectiveType.Collect, "Iron", 1, 5));
        facts.Missions.Add(new GoalMission("b", "B", false, MissionObjectiveType.Collect, "Gold", 1, 5));
        var goals = NextGoalRules.Candidates(facts);
        Assert.Equal("mission:b", NextGoalRules.Choose(goals[1], 1000.0, goals).Id);
    }

    [Fact]
    public void ACounter_IsShownOnlyForMoreThanOne()
    {
        var facts = new NextGoalFacts();
        facts.Missions.Add(new GoalMission("a", "A", false, MissionObjectiveType.Scan, "Scan", 0, 1));
        var goal = NextGoalRules.Candidates(facts)[0];
        Assert.Equal((0, 0), (goal.Progress, goal.Target));
        Assert.Equal(NextGoalRules.MissionOtherKey, goal.Key);
    }
}
