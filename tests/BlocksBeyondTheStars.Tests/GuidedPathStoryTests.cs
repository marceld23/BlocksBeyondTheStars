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
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using static BlocksBeyondTheStars.Tests.GuidedStoryWorld;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The story on the guided path: the blueprints VEGA gives (#4872), the orders that wait for the player, the rewards
/// (#4873), the start beside an open training (#4874) and what stands on the objective line (#4871). In every case a free player
/// beside them gets none of it.</summary>
public sealed class GuidedPathStoryTests
{
    private const string Tools = "m_tools";
    private const string Radar = "m_radar";
    private const string Jump = "m_jump";

    private static readonly string[] Gifts = { "titanium_drill", "radar_array", "jump_generator" };

    private static int Known(PlayerSession p) => Gifts.Count(p.State.UnlockedBlueprints.Contains);

    private static bool Rewarded(PlayerSession p, string section) => p.State.Milestones.Contains(SvGameServer.PathRewardPrefix + section);

    // ---------------- Orders (#4872) ----------------

    [Fact]
    public void AnOrderOutlivesItsChapter_AndTheNextOneComesAfterIt()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        w.Reach("service");
        w.Settle(ada);
        Assert.Contains(Tools, w.Running(ada));
        Assert.Contains("titanium_drill", ada.State.UnlockedBlueprints);
        Assert.Contains("story.vega.m.tools.1.start_guided", w.Transport.LineKeys(ada));

        w.Reach("what_you_are"); // the world is three chapters on
        w.Settle(ada);
        Assert.Contains(Tools, w.Running(ada));
        Assert.DoesNotContain(Radar, w.Running(ada)); // one at a time
        Assert.Equal("m_tools.1", w.Server.MissionChipStepForTest(ada));
        Assert.Equal("ch2", w.State(ada).Section);

        w.Event(ada, GameEventKeys.CraftAny, "titanium_plate");
        w.Event(ada, GameEventKeys.CraftAny, "titanium_drill");
        Assert.True(Done(ada, Tools));
        w.Settle(ada);
        Assert.Equal("m_radar.2", w.Server.MissionChipStepForTest(ada)); // the blueprint was a gift: nothing to research
        Assert.Equal("ch5", w.State(ada).Section);
        Assert.Contains("story.vega.m.radar.2.start_guided", w.Transport.LineKeys(ada));
        Assert.DoesNotContain(w.Transport.LineKeys(ada), k => k is "story.vega.m.radar.1.start" or "story.vega.m.jump.1.start");

        w.Event(ada, GameEventKeys.ModuleBuilt, "radar_array");
        Assert.True(Done(ada, Radar));
    }

    [Fact]
    public void ForAFreePlayer_TheOrdersLapse_AndNothingIsGiven()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        var ben = w.Join(2, "Ben", guided: false);
        w.Reach("service");
        w.Settle(ada);
        w.Settle(ben);
        Assert.Contains(Tools, w.Running(ben));
        Assert.Contains("story.vega.m.tools.1.start", w.Transport.LineKeys(ben));

        w.Reach("sleeps");
        w.Settle(ada);
        w.Settle(ben);
        Assert.True(Skipped(ben, Tools));
        Assert.Contains(Jump, w.Running(ben));
        Assert.Contains("story.vega.m.jump.1.start", w.Transport.LineKeys(ben));
        Assert.Equal(0, Known(ben));
        Assert.Empty(w.GiftToasts(ben));
        Assert.DoesNotContain(ben.State.Milestones, m => m.StartsWith("path:", StringComparison.Ordinal));

        Assert.Equal(3, Known(ada));
        Assert.Contains(Tools, w.Running(ada));
        Assert.DoesNotContain(Jump, w.Running(ada));
    }

    [Fact]
    public void AnOrderStaysOpenInTheFinale_AndLeadsThereUntilTheShipCanJump_AndEndsWithTheWin()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        w.Reach("sleeps");
        w.Settle(ada);
        w.Server.AdminRevealFinale();
        w.Settle(ada);
        Assert.Contains(Tools, w.Running(ada));
        AssertWayToThePlate(w, ada);

        ada.Ships[ada.ActiveShipId].Modules.Add("jump_generator");
        w.Settle(ada);
        Assert.Equal(StoryLeads.FinaleKey, w.Server.ObjectiveKeyForTest(ada.State.PlayerId));
        Assert.Contains(Tools, w.Running(ada));

        w.Server.MarkGuardianDefeatedForTest();
        w.Settle(ada);
        Assert.DoesNotContain(Tools, w.Running(ada));
        Assert.True(Skipped(ada, Tools));
    }

    [Fact]
    public void ALapsedOrderComesBackWithTheSwitch_AHandSkippedOneDoesNot()
    {
        using var w = new GuidedStoryWorld();
        var lapsed = w.Join(1, "Ada", guided: false);
        var skipper = w.Join(2, "Ben", guided: false);
        w.Reach("service");
        w.Settle(lapsed);
        w.Settle(skipper);
        w.SkipMission(skipper, Tools);
        w.Reach("guardian");
        w.Settle(lapsed);
        w.Settle(skipper);
        Assert.True(Skipped(lapsed, Tools));
        Assert.True(Skipped(skipper, Tools));

        w.Choose(lapsed, true);
        w.Choose(skipper, true);
        w.Settle(lapsed);
        w.Settle(skipper);
        Assert.Contains(Tools, w.Running(lapsed));
        Assert.Equal("ch2", w.State(lapsed).Section);
        Assert.DoesNotContain(Tools, w.Running(skipper));
        Assert.Equal("ch3", w.State(skipper).Section);
    }

    [Fact]
    public void AnEveningWithAnOlderClient_CostsNoOrder()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        w.Reach("service");
        w.Settle(ada);
        w.Restart();

        ada = w.Join(1, "Ada", path: false);
        Assert.False(w.Server.GuidedPathForTest.GuidedFor(ada));
        w.Reach("guardian");
        w.Settle(ada);
        Assert.Contains(Tools, w.Running(ada));
        w.Restart();

        ada = w.Join(1, "Ada", guided: false); // the setting is still theirs
        w.Settle(ada);
        Assert.True(w.Server.GuidedPathForTest.GuidedFor(ada));
        Assert.Contains(Tools, w.Running(ada));
        Assert.False(Skipped(ada, Tools));
    }

    // ---------------- Gifts ----------------

    /// <summary>Whenever the player comes, and whatever they do with the orders: every blueprint the story reached is there, told
    /// once, and never asked for.</summary>
    [Theory]
    [InlineData("signature", 0)]
    [InlineData("service", 1)]
    [InlineData("guardian", 1)]
    [InlineData("verdict", 1)]
    [InlineData("what_you_are", 2)]
    [InlineData("sleeps", 3)]
    [InlineData("core", 3)]
    [InlineData("won", 3)]
    public void WhoComesLate_GetsWhatTheStoryReached_Once(string chapter, int gifts)
    {
        using var w = new GuidedStoryWorld();
        Assert.Equal(0, w.Server.StorySnapshot.Milestones);
        w.Reach(chapter == "won" ? "core" : chapter);
        if (chapter == "won")
        {
            w.Server.AdminRevealFinale();
            w.Server.MarkGuardianDefeatedForTest();
        }

        int points = w.Server.StorySnapshot.Milestones;
        var ada = w.Join(1, "Ada");
        w.Settle(ada);
        Assert.Equal(gifts, Known(ada));
        Assert.Equal(gifts, w.GiftToasts(ada).Count);
        Assert.Equal(points, w.Server.StorySnapshot.Milestones); // a gift moves nobody's story

        w.Restart();
        ada = w.Join(1, "Ada");
        w.Settle(ada);
        w.Choose(ada, false);
        w.Choose(ada, true);
        w.Settle(ada);
        Assert.Empty(w.GiftToasts(ada));
        Assert.Equal(gifts, Known(ada));
    }

    /// <summary>Whoever knew the blueprints before gets the ordinary lines: VEGA does not hand over what the player paid for.</summary>
    [Fact]
    public void WhoKnewTheBlueprints_IsNotToldOfAGift()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        ada.State.UnlockedBlueprints.UnionWith(Gifts);
        w.Reach("sleeps");
        w.Settle(ada);
        w.Event(ada, GameEventKeys.CraftAny, "titanium_plate");
        w.Event(ada, GameEventKeys.CraftAny, "titanium_drill");
        w.Settle(ada);
        w.Event(ada, GameEventKeys.ModuleBuilt, "radar_array");
        w.Settle(ada);

        var lines = w.Transport.LineKeys(ada);
        foreach (string step in new[] { "tools.1", "radar.2", "jump.2" })
        {
            Assert.Contains($"story.vega.m.{step}.start", lines);
            Assert.DoesNotContain($"story.vega.m.{step}.start_guided", lines);
        }

        Assert.Empty(w.GiftToasts(ada));
    }

    [Fact]
    public void WhoSkipsEveryOrder_StillHasEveryBlueprint_AndNoReward()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        w.Reach("sleeps");
        foreach (string order in new[] { Tools, Radar, Jump })
        {
            w.Settle(ada);
            Assert.Contains(order, w.Running(ada));
            w.SkipMission(ada, order);
            Assert.True(Skipped(ada, order));
        }

        w.Settle(ada);
        Assert.Equal(3, Known(ada));
        Assert.Empty(w.RewardToasts(ada));
        w.Choose(ada, false);
        w.Choose(ada, true);
        w.Settle(ada);
        Assert.DoesNotContain(w.Running(ada), m => m is Tools or Radar or Jump);
    }

    [Fact]
    public void WhileTheStoryIsOff_ThereIsNoPath_AndAfterwardsEverythingGoesOn()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        w.Reach("service");
        w.Settle(ada);
        w.Server.SetActiveStoryForTest(StoryRegistry.NoneStoryId);
        w.Pass(ada);
        Assert.False(w.State(ada).Available);
        Assert.Equal(string.Empty, w.State(ada).Section);

        w.Server.SetActiveStoryForTest(Vega);
        w.Settle(ada);
        Assert.Contains(Tools, w.Running(ada));
        Assert.Single(w.GiftToasts(ada));
    }

    /// <summary>What a gift closes, the chapter's leads included, never asks for research: also when the world's pace is another.</summary>
    [Theory]
    [InlineData(StoryDensity.Dense)]
    [InlineData(StoryDensity.Sparse)]
    public void AtEveryPace_TheThreeOrdersComeOneByOne(StoryDensity density)
    {
        using var w = new GuidedStoryWorld(c => c.Rules.StoryDensity = density);
        var ada = w.Join(1, "Ada");
        w.Settle(ada); // chapter 1
        w.Reach("service");
        w.Settle(ada);
        w.Event(ada, GameEventKeys.CraftAny, "titanium_drill");
        w.Event(ada, GameEventKeys.CraftAny, "titanium_drill");
        Assert.True(Done(ada, Tools));
        w.Reach("what_you_are");
        w.Settle(ada);
        w.Event(ada, GameEventKeys.ModuleBuilt, "radar_array");
        Assert.True(Done(ada, Radar));
        w.Reach("sleeps");
        w.Settle(ada);
        w.Event(ada, GameEventKeys.ModuleBuilt, "jump_generator");
        Assert.True(Done(ada, Jump));

        Assert.Equal(3, w.GiftToasts(ada).Count);
        Assert.Equal(4, w.RewardToasts(ada).Count); // chapter 1 and the three orders
        Assert.DoesNotContain(w.Transport.LineKeys(ada), k => k is "story.vega.m.tools.2.start" or "story.vega.m.radar.1.start" or "story.vega.m.jump.1.start");
    }

    [Fact]
    public void AGiftPaysNoBonus_TheModuleDoes()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        w.Reach("sleeps");
        w.Settle(ada);
        Assert.False(w.Server.LeadBonusPaidForTest("what_you_are"));
        Assert.False(w.Server.LeadBonusPaidForTest("sleeps"));

        w.Event(ada, GameEventKeys.ModuleBuilt, "jump_generator");
        Assert.True(w.Server.LeadBonusPaidForTest("sleeps"));
    }

    /// <summary>The first step was closed by the gift, the second skipped by hand: that is not playing it.</summary>
    [Fact]
    public void SkippingTheStepThatIsLeft_IsSkippingTheOrder()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        w.Reach("what_you_are");
        w.Settle(ada);
        w.SkipMission(ada, Tools);
        w.Settle(ada);
        Assert.Equal("m_radar.2", w.Server.MissionChipStepForTest(ada));
        w.Story(ada, new() { PackId = Vega, Action = StoryPackActions.SkipStep, StepId = "m_radar.2" });

        Assert.True(Skipped(ada, Radar));
        Assert.False(w.Server.LeadBonusPaidForTest("what_you_are"));
        Assert.False(Rewarded(ada, "ch5"));
    }

    // ---------------- Rewards (#4873) ----------------

    [Fact]
    public void AnOrderThatWasPlayed_PaysOnce_AndWaitsForRoom()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        w.Reach("service");
        w.Settle(ada);
        int plates = Count(ada, "titanium_plate");
        var slots = ada.State.Inventory.Slots.ToList();
        FillEverything(ada);
        w.Event(ada, GameEventKeys.CraftAny, "titanium_plate");
        w.Event(ada, GameEventKeys.CraftAny, "titanium_drill");
        w.Settle(ada);
        Assert.True(Done(ada, Tools));
        Assert.False(Rewarded(ada, "ch2"));
        Assert.Empty(w.RewardToasts(ada));
        Assert.Single(w.Transport.TextsTo(ada), x => x.StartsWith("VEGA has something for you", StringComparison.Ordinal));

        for (int i = 0; i < slots.Count; i++)
        {
            ada.State.Inventory.SetSlot(i, slots[i]);
        }

        w.Settle(ada);
        Assert.True(Rewarded(ada, "ch2"));
        Assert.Equal(plates + 6, Count(ada, "titanium_plate"));
        Assert.Contains(w.RewardToasts(ada), x => x.Contains('6', StringComparison.Ordinal));

        w.Choose(ada, false);
        w.Choose(ada, true);
        w.Settle(ada);
        Assert.Equal(plates + 6, Count(ada, "titanium_plate"));
    }

    /// <summary>The backpack is full, so the reward goes into the hold: when the server dies right after, it is still there.</summary>
    [Fact]
    public void ARewardInTheHold_OutlivesACrash()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        w.Reach("service");
        w.Settle(ada);
        int plates = ada.Ships[ada.ActiveShipId].Cargo.CountOf("titanium_plate");
        Fill(ada.State.Inventory);
        w.Event(ada, GameEventKeys.CraftAny, "titanium_plate");
        w.Event(ada, GameEventKeys.CraftAny, "titanium_drill");
        w.Settle(ada);
        Assert.True(Rewarded(ada, "ch2"));
        Assert.Equal(plates + 6, ada.Ships[ada.ActiveShipId].Cargo.CountOf("titanium_plate"));

        // Outside, the path says what lies in the hold; aboard, the inventory does.
        ada.State.AboardShip = false;
        Assert.True(w.State(ada).HoldTold);
        Assert.Equal(plates + 6, w.State(ada).Hold.Where(x => x.Item == "titanium_plate").Sum(x => x.Count));
        ada.State.AboardShip = true;
        Assert.False(w.State(ada).HoldTold);
        Assert.Empty(w.State(ada).Hold);

        w.Restart(crash: true);
        ada = w.Join(1, "Ada");
        Assert.True(Rewarded(ada, "ch2"));
        Assert.Equal(plates + 6, ada.Ships[ada.ActiveShipId].Cargo.CountOf("titanium_plate"));
    }

    [Fact]
    public void TheFirstChapterPays_WhoPlayedItOnThePath()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        w.Settle(ada);
        Assert.Equal("ch1", w.State(ada).Section);
        w.Reach("service");
        w.Settle(ada);
        var late = w.Join(2, "Ben");
        w.Settle(late);

        Assert.True(Rewarded(ada, "ch1"));
        Assert.Equal(6, Count(ada, "data_fragment"));
        Assert.Equal(0, Count(late, "data_fragment"));
    }

    /// <summary>Whoever has it all already is not paid for switching the path on.</summary>
    [Fact]
    public void AVeteranGetsNothingForOldDeeds()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada", guided: false);
        w.Reach("sleeps");
        w.Settle(ada);
        ada.State.Inventory.Add("titanium_drill", 1, 1);
        ada.Ships[ada.ActiveShipId].Modules.Add("radar_array");
        ada.Ships[ada.ActiveShipId].Modules.Add("jump_generator");
        int plates = Count(ada, "titanium_plate");

        w.Choose(ada, true);
        w.Settle(ada);
        Assert.Equal(plates, Count(ada, "titanium_plate"));
        Assert.Empty(w.RewardToasts(ada));
        Assert.DoesNotContain(w.Running(ada), m => m is Tools or Radar or Jump);
    }

    /// <summary>#4873: what a guided player makes for the story and the recommended gear, less what VEGA adds, is about what the
    /// bare story costs a free player. Moves a price? Then move the rewards in <c>data/guided_path.json</c>.</summary>
    [Fact]
    public void TheGearOfThePath_CostsAboutWhatTheBareStoryDoes()
    {
        var content = TestContent.Shared;
        string[] story = { PathTargets.Craft("titanium_drill"), PathTargets.Module("radar_array"), PathTargets.Module("jump_generator") };
        string chips = PathTargets.Craft("hacking_chip");
        foreach (var (item, slack) in new[] { ("titanium_plate", 10), ("data_fragment", 4) })
        {
            int chipCost = Cost(content, chips, item, 3);
            int build = story.Sum(t => Cost(content, t, item)) + chipCost;
            int free = build + Gifts.Sum(b => Cost(content, PathTargets.Research(b), item));
            var sections = content.GuidedPath.Sections;
            int gear = sections.SelectMany(x => x.Gear)
                .Sum(b => Cost(content, PathTargets.Research(b), item) + (content.PathPlanner.TargetOf(b) is { } t ? Cost(content, t, item) : 0));
            int rewards = sections.SelectMany(x => x.Reward).Where(r => r.Item == item).Sum(r => r.Count);

            Assert.True(free > 0 && gear > 0, item);
            Assert.True(Math.Abs(build + gear - rewards - free) <= slack, $"{item}: free {free}, guided {build} + {gear} - {rewards}");
        }

        static int Cost(GameContent content, string target, string item, int count = 1)
        {
            var plan = content.PathPlanner.ForTarget(target, count);
            return plan.Parts.Where(x => x.Kind != PathPartKind.Target).Concat(plan.Materials).Where(x => x.Item == item).Sum(x => x.Need);
        }
    }

    [Fact]
    public void EveryOrder_IsAMissionOfItsSection_AndNeedsTheGiftOfItsSection()
    {
        var content = TestContent.Shared;
        foreach (var section in content.GuidedPath.Sections.Where(x => x.Order is not null))
        {
            var chapter = content.Stories[Vega].Chapters.Single(c => c.Missions.Exists(m => m.Id == section.Order));
            Assert.Contains(chapter.Id, section.Chapters);
            string last = chapter.Missions.Single(m => m.Id == section.Order).Steps[^1].Objective.Target ?? string.Empty;
            string gift = Assert.Single(section.Gifts);
            if (last.StartsWith("module:", StringComparison.Ordinal))
            {
                Assert.Equal(gift, content.GetShipModule(last.Substring("module:".Length))!.RequiredBlueprint);
            }
            else
            {
                Assert.Equal(gift, content.GetRecipe("titanium_drill")!.RequiredBlueprint);
            }
        }
    }

    // ---------------- The start beside the training (#4874) ----------------

    private static void WithTraining(ServerConfig config) => config.Rules.TutorialPolicy = TutorialPolicy.Auto;

    [Theory]
    [InlineData(SvGameServer.PathStoryAfterSeconds, 0, true)]
    [InlineData(SvGameServer.PathStoryAfterSeconds - 60, 0, false)]
    [InlineData(SvGameServer.PathStoryEarlySeconds, SvGameServer.PathStoryKnowledge, true)]
    [InlineData(SvGameServer.PathStoryEarlySeconds, SvGameServer.PathStoryKnowledge - 1, false)]
    public void WhoIsStuckInTheTraining_GetsTheStoryAllTheSame(int played, int knowledge, bool starts)
    {
        using var w = new GuidedStoryWorld(WithTraining);
        var ada = w.Join(1, "Ada");
        var ben = w.Join(2, "Ben", guided: false);
        foreach (var p in new[] { ada, ben })
        {
            p.State.ActivePlaySeconds = played;
            p.State.KnowledgePoints = knowledge;
            w.Settle(p);
        }

        Assert.Equal(starts ? 1 : 0, w.Transport.Lines(ada, SvGameServer.PathStoryStartsLine).Count);
        Assert.Empty(w.Transport.Lines(ben, SvGameServer.PathStoryStartsLine));
        Assert.Equal(starts, ada.State.Milestones.Contains(StoryPackKeys.Started(Vega)));
        Assert.DoesNotContain(StoryPackKeys.Started(Vega), ben.State.Milestones);
        Assert.Equal(string.Empty, ada.State.TrackedStoryId);
        Assert.NotNull(w.Server.ChipStepForTest(ada, Training)); // the lessons stay open
        Assert.Equal((starts, false), (w.Server.OpportunityTipsOpenForTest(ada), w.Server.OpportunityTipsOpenForTest(ben))); // the tips go with the story

        if (starts)
        {
            w.Reach("service");
            w.Settle(ada);
            Assert.Contains(Tools, w.Running(ada)); // the open lesson holds nothing back
            AssertWayToThePlate(w, ada);
        }
    }

    /// <summary>"Better Tools" is on the line: the first thing on the way to its titanium plate (#4908, guided or not).</summary>
    private static void AssertWayToThePlate(GuidedStoryWorld w, PlayerSession p)
    {
        Assert.Equal(Vega, w.Server.ObjectivePackForTest(p.State.PlayerId));
        Assert.StartsWith("vega.goal.path_", w.Server.ObjectiveKeyForTest(p.State.PlayerId), StringComparison.Ordinal);
        Assert.StartsWith("Titanium Plate", w.Server.ObjectiveArgForTest(p.State.PlayerId), StringComparison.Ordinal);
    }

    // ---------------- What the client is told ----------------

    [Fact]
    public void ThePathNames_TheOrder_ItsParts_AndTheGearOfTheSection()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        w.Reach("what_you_are");
        w.Settle(ada);
        w.Event(ada, GameEventKeys.CraftAny, "titanium_plate");

        var state = w.State(ada);
        Assert.Equal("ch2", state.Section);
        Assert.Contains("research:armor_legs", state.Helpful);
        Assert.Contains("research:comm_radio", state.Earlier);
        Assert.DoesNotContain("research:armor_legs", state.Earlier);
        var now = state.Orders[0];
        Assert.Equal((Vega, "m_tools", "m_tools.2"), (now.PackId, now.ChapterId, now.StepId));
        Assert.Equal("story.vega.m.tools.title", now.TitleKey);
        Assert.Equal(new[] { "craft:titanium_drill" }, now.Targets);
        Assert.Equal(new[] { 1 }, now.Counts);
        Assert.DoesNotContain("tools", state.OpenThemes); // opens with chapter 3

        w.Event(ada, GameEventKeys.CraftAny, "titanium_drill");
        w.Settle(ada);
        state = w.State(ada);
        Assert.Equal("ch5", state.Section);
        Assert.Contains("tools", state.OpenThemes); // chapter 3 went by on the way
        foreach (string section in new[] { "ch1", "ch2", "ch3", "ch4", "ch5" })
        {
            Assert.Contains(SvGameServer.PathSectionPrefix + section, ada.State.Milestones);
        }

        Assert.DoesNotContain("weapons", state.OpenThemes);
        Assert.Equal(new[] { "module:radar_array" }, state.Orders[0].Targets);
        Assert.Equal("module:radar_array", w.Server.RunningTargetsForTest(ada)[0].Target);
        Assert.Equal("radar_array", w.Server.RunningTargetsForTest(ada)[0].Blueprint);

        w.Choose(ada, false);
        state = w.State(ada);
        Assert.Equal((false, string.Empty), (state.Guided, state.Section));
        Assert.Empty(state.Orders);
    }

    [Fact]
    public void ThePin_KeepsItsMeaning()
    {
        using var w = new GuidedStoryWorld(WithTraining);
        var ada = w.Join(1, "Ada");
        ada.State.ActivePlaySeconds = SvGameServer.PathStoryAfterSeconds;
        w.Settle(ada);
        w.Reach("service");
        w.Settle(ada);
        AssertWayToThePlate(w, ada);

        bool TrainingHelps() => w.Transport.PackLines(ada, Training).Exists(l => l.LineKey.EndsWith(".hint", StringComparison.Ordinal)
                                                                              || l.LineKey is SvGameServer.StepOfferSkipLine or SvGameServer.StepOfferSkipNamedLine);
        w.Transport.Sent.Clear();
        w.Play(ada, 600);
        Assert.False(TrainingHelps()); // the order speaks

        ada.State.TrackedStoryId = Training;
        Assert.StartsWith("story.tutorial.", w.Server.ObjectiveKeyForTest(ada.State.PlayerId), StringComparison.Ordinal);
        w.Play(ada, 600);
        Assert.True(TrainingHelps()); // the lesson on the line gets its help
    }

    /// <summary>The Journal names what is really missing: the path has waived the lesson, not the comm radio.</summary>
    [Fact]
    public void TheLockedWorkshop_NamesOnlyWhatThePathStillAsksFor()
    {
        using var w = new GuidedStoryWorld(WithTraining);
        string[] Needs(PlayerSession p) => w.Server.StoryPackStatesForTest(p).Packs.Single(x => x.Id == Training).Chapters.Single(c => c.Id == "c8").RequiresKeys;
        Assert.Equal(new[] { "blueprint.comm_radio.name" }, Needs(w.Join(1, "Ada")));
        Assert.Equal(2, Needs(w.Join(2, "Ben", guided: false)).Length);
    }

    /// <summary>What a mission asks for is a target; what it asks to be done is none.</summary>
    [Theory]
    [InlineData("m_tools.1", "craft:titanium_plate")]
    [InlineData("m_tools.2", "craft:titanium_drill")]
    [InlineData("m_radar.1", "research:radar_array")]
    [InlineData("m_radar.2", "module:radar_array")]
    [InlineData("m_sleeper.1", "craft:hacking_chip")]
    [InlineData("m_runes.1", "")]
    public void AStepsTarget_ComesFromItsObjective(string step, string target)
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        Assert.Equal(target, string.Join(",", w.Server.TargetsOfStepForTest(ada, Vega, step).Select(t => t.Target)));
    }

    /// <summary>The lab and the sampler are tools: a target until the player has one, whatever became of it.</summary>
    [Fact]
    public void AStepDoneWithATool_AsksForTheTool_UntilItIsThere()
    {
        using var w = new GuidedStoryWorld();
        var ada = w.Join(1, "Ada");
        string Target(string step) => string.Join(",", w.Server.TargetsOfStepForTest(ada, SvGameServer.QuestPackId, step).Select(t => t.Target + " x" + t.Count));
        Assert.Equal(string.Empty, Target("bio.1")); // plants are sampled by hand
        Assert.Equal("craft:bio_lab x1", Target("bio.3"));
        Assert.Equal("craft:bio_sampler x1", Target("bio.5"));

        ada.State.AchievementCounters[AchievementCounters.Craft("bio_lab")] = 1; // it stands somewhere
        ada.State.Inventory.Add("bio_sampler", 1, 1);
        Assert.Equal(string.Empty, Target("bio.3"));
        Assert.Equal(string.Empty, Target("bio.5"));
    }
}
