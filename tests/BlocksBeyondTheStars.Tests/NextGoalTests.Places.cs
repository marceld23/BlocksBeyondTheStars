// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4839: where a goal sends the player — the place a mission is handed in at, the way there, and what cannot be done on
/// this world.</summary>
public sealed partial class NextGoalTests
{
    private static readonly Vector3i VillageAt = new(400, 60, 400);

    /// <summary>An inhabited village with a mission board on the active world; returns its place key.</summary>
    private static string Village(SvGameServer server, string name = "Kaldheim")
    {
        server.RegisterTestSettlementForTest(name, VillageAt, new Vector3i(VillageAt.X + 30, 70, VillageAt.Z + 30));
        server.AddSettlementMarkerForTest(name, "mission_board", new Vector3f(VillageAt.X + 5, 61, VillageAt.Z + 5));
        return server.SettlementLocationKeyForTest(name);
    }

    private static MissionDefinition Job(string id, MissionObjectiveType type, string target, int required = 1) => new()
    {
        Id = id,
        NameKey = "mission.first_iron.name",
        GiverName = "Mira",
        Objectives = { new MissionObjective { Type = type, Target = target, Required = required } },
    };

    private static MissionProgress Hold(SvGameServer server, PlayerSession p, MissionDefinition def, params int[] progress)
    {
        server.AddMissionDefForTest(def);
        var held = new MissionProgress { MissionId = def.Id, ChainId = def.ChainId, ObjectiveProgress = progress.ToList() };
        p.State.Missions.Add(held);
        return held;
    }

    private static List<NextGoal> Goals(SvGameServer server, PlayerSession p) => NextGoalRules.Candidates(server.NextGoalFactsForTest(p));

    private static NextGoal? GoalOf(SvGameServer server, PlayerSession p, string missionId)
        => Goals(server, p).Where(g => g.Id == "mission:" + missionId).Select(g => (NextGoal?)g).FirstOrDefault();

    private static int RankOf(List<NextGoal> goals, string key) => goals.FindIndex(g => g.Key == key);

    private static CelestialBody OtherWorld(SvGameServer server, PlayerSession p)
        => server.Galaxy.Systems.SelectMany(s => s.Bodies).First(b => b.Kind == CelestialKind.Planet && b.Id != p.CurrentLocationId);

    // ---------------- Handing in ----------------

    [Fact]
    public void AVillageJob_NamesItsVillage_AndOnAnotherWorldTheMissionsTab()
    {
        var (server, _) = World("village_job", NoStory);
        var p = Join(server, 1, "Ann");
        string key = Village(server);
        var here = Job(key + "_1", MissionObjectiveType.Scan, "creature:any");
        server.AddSettlementBoardMissionForTest("Kaldheim", here);
        Hold(server, p, here, 1);
        var goal = GoalOf(server, p, here.Id)!.Value;
        Assert.Equal((NextGoalRank.HandIn, NextGoalRules.HandInKey), (goal.Rank, goal.Key));
        Assert.EndsWith("mission board in Kaldheim", goal.Arg, StringComparison.Ordinal);
        Assert.NotNull(goal.Spot);
        server.TurnInMission(Id(p), here.Id);
        Assert.NotEqual(MissionStatus.TurnedIn, p.State.Missions.Single(m => m.MissionId == here.Id).Status); // only at that board

        var away = Hold(server, p, Job("settle_99999_1", MissionObjectiveType.Scan, "creature:any"), 1);
        Assert.Equal(NextGoalRules.HandInMenuKey, GoalOf(server, p, away.MissionId)!.Value.Key);
        server.TurnInMission(Id(p), away.MissionId); // what the line says is true
        Assert.Equal(MissionStatus.TurnedIn, away.Status);
    }

    [Fact]
    public void AChainStepOfAnotherWorld_NamesThatWorld_AndComesAfterWhatCanBeDoneHere()
    {
        var (server, _) = World("chain_away", NoStory);
        var p = Join(server, 1, "Ann");
        Village(server);
        var body = OtherWorld(server, p);
        var def = Job("chain_test_1", MissionObjectiveType.Scan, "creature:any");
        def.ChainId = "chain_test";
        def.Surface = MissionChains.SurfaceBoard;
        var held = Hold(server, p, def, 1);
        (held.AcceptedFrom, held.AcceptedBodyId) = ("settle_99999", body.Id);

        var goals = Goals(server, p);
        int at = goals.FindIndex(g => g.Id == "mission:" + def.Id);
        Assert.Equal(NextGoalRules.HandInKey, goals[at].Key);
        Assert.Contains($"mission board on {body.Name}, in the village", goals[at].Arg, StringComparison.Ordinal);
        Assert.InRange(at, RankOf(goals, NextGoalRules.VillageKey) + 1, RankOf(goals, NextGoalRules.WorldKey) - 1);
        Assert.NotEqual(NextGoalRules.HandInKey, SettledKey(server, p));

        held.AcceptedFrom = "station_12345";
        Assert.EndsWith("the station where you got it", GoalOf(server, p, def.Id)!.Value.Arg, StringComparison.Ordinal);
        held.AcceptedFrom = server.SettlementLocationKeyForTest("Kaldheim");
        var near = GoalOf(server, p, def.Id)!.Value;
        Assert.Equal(NextGoalRank.HandIn, near.Rank);
        Assert.EndsWith("mission board in Kaldheim", near.Arg, StringComparison.Ordinal);
    }

    [Fact]
    public void AStationJob_CanBeHandedInAtAnyStation()
    {
        var (server, _) = World("station_job", NoStory);
        var p = Join(server, 1, "Ann");
        Dock(server, p);
        string id = server.StationMissionIds.First();
        var def = server.MissionDefForTest(id)!;
        p.State.Missions.Add(new MissionProgress { MissionId = id, ChainId = def.ChainId, ObjectiveProgress = def.Objectives.Select(o => o.Required).ToList() });
        foreach (var o in def.Objectives.Where(o => o.Type is MissionObjectiveType.Collect or MissionObjectiveType.Deliver))
        {
            p.State.Inventory.Add(o.Target, o.Required, 999);
        }

        var goal = GoalOf(server, p, id)!.Value;
        Assert.Equal((NextGoalRank.HandIn, NextGoalRules.HandInKey), (goal.Rank, goal.Key));
        Assert.EndsWith("the mission board of any space station", goal.Arg, StringComparison.Ordinal);
        server.LeaveStation(Id(p));
        Assert.Equal(NextGoalRank.HandInAway, GoalOf(server, p, id)!.Value.Rank);
    }

    [Fact]
    public void GoodsInTheHold_AreToBeTakenOut_AboardAndOutside()
    {
        var (server, _) = World("hold", NoStory);
        var p = Join(server, 1, "Ann");
        var def = Job(Village(server) + "_1", MissionObjectiveType.Deliver, "iron_ore", 10);
        server.AddSettlementBoardMissionForTest("Kaldheim", def);
        Hold(server, p, def, 0);
        var cargo = p.Ships[p.ActiveShipId].Cargo;
        cargo.Add("iron_ore", 10, 99);
        p.State.Inventory.Add("iron_ore", 3, 99);
        foreach (bool aboard in new[] { true, false })
        {
            p.State.AboardShip = aboard;
            var goal = GoalOf(server, p, def.Id)!.Value;
            Assert.Equal((NextGoalRules.MissionFromHoldKey, 3, 10), (goal.Key, goal.Progress, goal.Target));
        }

        cargo.Remove("iron_ore", 10);
        Assert.Equal(NextGoalRules.MissionGetKey, GoalOf(server, p, def.Id)!.Value.Key);
        p.State.Inventory.Add("iron_ore", 7, 99);
        Assert.Equal(NextGoalRules.HandInKey, GoalOf(server, p, def.Id)!.Value.Key);
    }

    /// <summary>The board in the ship takes the goods out of the hold; the Missions tab does only while the player is aboard.</summary>
    [Fact]
    public void GoodsInTheHold_AreThere_ForTheShipsOwnBoard_AndTheMissionsTabAboard()
    {
        var (server, _) = World("hold_ship", NoStory);
        var p = Join(server, 1, "Ann");
        var order = Job("shipboard_1_1", MissionObjectiveType.Deliver, "iron_ore", 10);
        var plain = Job("plain_delivery", MissionObjectiveType.Deliver, "iron_ore", 10);
        Hold(server, p, order, 0);
        Hold(server, p, plain, 0);
        p.Ships[p.ActiveShipId].Cargo.Add("iron_ore", 10, 99);

        foreach (bool aboard in new[] { true, false })
        {
            p.State.AboardShip = aboard;
            var atTheBoard = GoalOf(server, p, order.Id)!.Value;
            Assert.Equal((NextGoalRank.HandIn, NextGoalRules.HandInKey), (atTheBoard.Rank, atTheBoard.Key));
            Assert.EndsWith("mission board in your ship", atTheBoard.Arg, StringComparison.Ordinal);
            Assert.Equal(aboard ? NextGoalRules.HandInMenuKey : NextGoalRules.MissionFromHoldKey, GoalOf(server, p, plain.Id)!.Value.Key);
        }
    }

    /// <summary>After a jump the pilot is over a body whose world is not loaded: the villages the server still holds are those of the
    /// world they left.</summary>
    [Fact]
    public void AfterAJump_TheVillagesOfTheOldWorld_AreNotHere()
    {
        var (server, _) = World("jump_villages", NoStory);
        var p = Join(server, 1, "Ann");
        string key = Village(server);
        var home = server.Galaxy.Systems.SelectMany(s => s.Bodies).Single(b => b.Id == p.CurrentLocationId);
        var job = Job(key + "_1", MissionObjectiveType.Scan, "creature:any");
        server.AddSettlementBoardMissionForTest("Kaldheim", job);
        var heldJob = Hold(server, p, job, 1);
        MissionDefinition Step(string id, string surface)
        {
            var def = Job(id, MissionObjectiveType.Scan, "creature:any");
            (def.ChainId, def.Surface) = ("chain_test", surface);
            var held = Hold(server, p, def, 1);
            (held.AcceptedFrom, held.AcceptedBodyId) = (key, home.Id);
            return def;
        }

        var board = Step("chain_test_1", MissionChains.SurfaceBoard);
        var talk = Step("chain_test_2", MissionChains.SurfaceDialog);
        server.EnterSpace(Id(p), skipLaunch: true);
        Assert.Equal(NextGoalRank.HandIn, GoalOf(server, p, board.Id)!.Value.Rank); // over their own world the village is still near
        Assert.EndsWith("mission board in Kaldheim", GoalOf(server, p, job.Id)!.Value.Arg, StringComparison.Ordinal);

        p.Ships[p.ActiveShipId].Modules.Add("jump_generator");
        server.HyperjumpToSystem(Id(p), server.Galaxy.Systems.First(s => s.Id != home.SystemId && s.Bodies.Any(b => !string.IsNullOrEmpty(b.PlanetType))).Id);
        Assert.NotEqual(home.Id, p.CurrentLocationId);
        Assert.Equal(1, server.SettlementCount); // still the old world's list

        var step = GoalOf(server, p, board.Id)!.Value;
        Assert.Equal(NextGoalRank.HandInAway, step.Rank);
        Assert.Contains($"mission board on {home.Name}, in the village", step.Arg, StringComparison.Ordinal);
        var person = GoalOf(server, p, talk.Id)!.Value;
        Assert.Equal(NextGoalRank.HandInAway, person.Rank);
        Assert.EndsWith("Mira, " + home.Name, person.Arg, StringComparison.Ordinal);
        Assert.Equal(NextGoalRules.HandInMenuKey, GoalOf(server, p, job.Id)!.Value.Key);
        server.TurnInMission(Id(p), job.Id); // what the line says is true
        Assert.Equal(MissionStatus.TurnedIn, heldJob.Status);
    }

    // ---------------- What cannot be done here ----------------

    [Fact]
    public void AFight_IsAGoalOnlyWhereItsEnemyIs()
    {
        var (server, _) = World("fights", c =>
        {
            NoStory(c);
            c.Rules.Bandits = AlienActivity.Normal;
            c.Rules.PlanetEnemies = AlienActivity.Normal;
            c.Rules.BaseVisitors = true;
        });
        var p = Join(server, 1, "Ann");
        string village = Village(server);
        string camp = server.SpawnBanditCampForTest(new Vector3f(600f, 60f, 600f), guards: 1);
        bool Shown(string id, string target)
        {
            Hold(server, p, Job(id, MissionObjectiveType.Defeat, target), 0);
            return GoalOf(server, p, id) is not null;
        }

        Assert.True(Shown("settle_1_bounty_" + camp, "bandit_camp"));
        Assert.False(Shown("settle_1_bounty_-9:-9", "bandit_camp")); // another world's camp
        Assert.True(Shown(village + "_police_0_3r", "wanted_robber"));
        Assert.False(Shown("settle_99999_police_0_3r", "wanted_robber"));
        Assert.False(Shown("guard", "base_scout")); // nobody comes to a player without a base
        server.PlaceBaseForTest(p, new Vector3i(300, 118, 0));
        Assert.NotNull(GoalOf(server, p, "guard"));
    }

    [Fact]
    public void EveryEnemyOfAMission_HasAName()
    {
        var targets = typeof(SvGameServer).GetFields(BindingFlags.NonPublic | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.Name.StartsWith("DefeatTarget", StringComparison.Ordinal)).Select(f => (string)f.GetRawConstantValue()!)
            .Concat(_content.Missions.Values.SelectMany(m => m.Objectives).Where(o => o.Type == MissionObjectiveType.Defeat).Select(o => o.Target))
            .Append(ArrestRules.WantedTarget).Distinct().ToList();
        Assert.True(targets.Count >= 6);
        Assert.All(targets, target => Assert.True(
            En.Value.ContainsKey("ui.missions.defeattarget." + target) && De.Value.ContainsKey("ui.missions.defeattarget." + target), target));
    }

    [Fact]
    public void OnTheOtherSide_TheOnlyGoalIsTheWayBack()
    {
        var (server, _) = World("other_side", NoStory);
        var p = Join(server, 1, "Ann");
        Village(server);
        string before = Key(server, p);
        p.OtherSide = true;
        Assert.Equal(NextGoalRules.OtherSideKey, server.ObjectiveKeyForTest(Id(p))); // at once, not at the next look
        Assert.Equal(new[] { (NextGoalRules.OtherSideKey, ObjectiveSources.Goal) }, server.ObjectiveOrderForTest(p));
        Assert.Null(p.Story.NextGoal.Goal!.Value.Spot);
        p.OtherSide = false;
        Assert.Equal(before, server.ObjectiveKeyForTest(Id(p)));
    }

    // ---------------- Villages ----------------

    /// <summary>Nothing is left to do before a village.</summary>
    private static void NoOffers(SvGameServer server, PlayerSession p)
    {
        while (server.NextGoalFactsForTest(p).Offer is { } offer)
        {
            p.State.Missions.Add(new MissionProgress { MissionId = offer.Id, Status = MissionStatus.TurnedIn });
        }
    }

    /// <summary>The terrain of a village is sent long before the player is there: seeing it is not having been there.</summary>
    [Fact]
    public void AVillage_StaysTheGoal_UntilThePlayerWasInIt_AndItsMarkerGoesWithIt()
    {
        var (server, _) = World("walk_there", NoStory);
        var p = Join(server, 1, "Ann");
        string key = Village(server);
        NoOffers(server, p);
        server.MarkExploredForTest(p, VillageAt.X + 5, VillageAt.Z + 5);
        Assert.Equal(NextGoalRules.VillageKey, SettledKey(server, p));
        server.TickForTest(1.05);
        var marker = Assert.Single(server.StoryMarkersForTest(Id(p)), m => m.LabelKey == NextGoalRules.MarkerKey);
        Assert.Equal(("Kaldheim", VillageAt.X + 15f), (marker.LabelArg, marker.X));

        var outside = p.State.Position;
        p.State.Position = new Vector3f(VillageAt.X + 5, 61, VillageAt.Z + 5);
        server.TickForTest(1.05);
        Assert.Contains("village:" + key, p.State.Milestones);
        Assert.Equal(NextGoalRules.VillageKey, Key(server, p)); // still there: the board is the goal
        p.State.Position = outside;
        Assert.NotEqual(NextGoalRules.VillageKey, SettledKey(server, p));
        server.TickForTest(1.05);
        Assert.DoesNotContain(server.StoryMarkersForTest(Id(p)), m => m.LabelKey == NextGoalRules.MarkerKey);
    }

    [Fact]
    public void AnOlderSave_KnowsItsVillages_ByTheirPeopleAndTheirJobs()
    {
        var (server, _) = World("old_villages", NoStory);
        var ann = Join(server, 1, "Ann");
        var ben = Join(server, 2, "Ben");
        string key = Village(server);
        Assert.True(server.NextGoalFactsForTest(ann).Village!.Value.New);
        ann.State.NpcMemory[key + ":vendor"] = new NpcRelationship();
        Assert.False(server.NextGoalFactsForTest(ann).Village!.Value.New);
        ben.State.Missions.Add(new MissionProgress { MissionId = key + "_4", Status = MissionStatus.TurnedIn });
        Assert.False(server.NextGoalFactsForTest(ben).Village!.Value.New);
    }

    // ---------------- Flying ----------------

    [Fact]
    public void AfterAJump_TheWorldBelowIsTheGoal_AndBecomesTheWaypointOnce()
    {
        var (server, transport) = World("jump", c =>
        {
            WorldModes.Apply(c.Rules, WorldModes.Sandbox, WorldModes.Explorer); // no duty comes before a world
            NoStory(c);
        });
        var p = Join(server, 1, "Ann");
        server.PlaceBaseForTest(p, new Vector3i(300, 118, 0));
        p.Ships[p.ActiveShipId].Modules.Add("jump_generator");
        string home = server.Galaxy.Systems.Single(s => s.Bodies.Any(b => b.Id == p.CurrentLocationId)).Id;
        var system = server.Galaxy.Systems.First(s => s.Id != home && s.Bodies.Count > 0
            && s.Bodies.FirstOrDefault(b => !string.IsNullOrEmpty(b.PlanetType)) is { Kind: CelestialKind.Planet or CelestialKind.Moon });
        server.HyperjumpToSystem(Id(p), system.Id);
        Assert.True(server.InSpace(Id(p)));

        Assert.Equal(NextGoalRules.WorldKey, SettledKey(server, p));
        AssertHasGoal(server, p, "after the jump");
        Assert.Equal("world:" + p.CurrentLocationId, p.Story.NextGoal.Goal!.Value.Id);
        for (int i = 0; i < 4; i++)
        {
            server.TickForTest(1.05);
        }

        Assert.Single(transport.To<ShipAiLine>(p), l => l.SpaceWaypointId == p.CurrentLocationId);
    }

    /// <summary>The client drops its target at every jump, so a pilot who comes back without having landed gets it again.</summary>
    [Fact]
    public void AfterJumpingThereAndBack_TheGoalBecomesTheWaypointAgain()
    {
        var (server, transport) = World("jump_back", c =>
        {
            WorldModes.Apply(c.Rules, WorldModes.Sandbox, WorldModes.Explorer); // no duty comes before a world
            NoStory(c);
        });
        var p = Join(server, 1, "Ann");
        server.PlaceBaseForTest(p, new Vector3i(300, 118, 0));
        p.Ships[p.ActiveShipId].Modules.Add("jump_generator");
        string home = server.Galaxy.Systems.Single(s => s.Bodies.Any(b => b.Id == p.CurrentLocationId)).Id;
        var away = server.Galaxy.Systems.Where(s => s.Id != home && s.Bodies.Count > 0
            && s.Bodies.FirstOrDefault(b => !string.IsNullOrEmpty(b.PlanetType)) is { Kind: CelestialKind.Planet or CelestialKind.Moon }).Take(2).ToArray();
        p.State.LandedBodies.UnionWith(away[1].Bodies.Select(b => b.Id)); // nothing left to discover there

        JumpAndSettle(server, p, away[0].Id);
        string first = p.CurrentLocationId!;
        Assert.Single(transport.To<ShipAiLine>(p), l => l.SpaceWaypointId == first);

        JumpAndSettle(server, p, away[1].Id);
        Assert.NotEqual(NextGoalRules.WorldKey, SettledKey(server, p));
        JumpAndSettle(server, p, away[0].Id);
        Assert.Equal((first, NextGoalRules.WorldKey), (p.CurrentLocationId, SettledKey(server, p)));
        Assert.Equal(2, transport.To<ShipAiLine>(p).Count(l => l.SpaceWaypointId == first));
    }

    private static void JumpAndSettle(SvGameServer server, PlayerSession p, string systemId)
    {
        server.HyperjumpToSystem(Id(p), systemId);
        Assert.True(server.InSpace(Id(p)));
        Assert.Contains(server.Galaxy.Systems.Single(s => s.Id == systemId).Bodies, b => b.Id == p.CurrentLocationId);
        _ = SettledKey(server, p);
        for (int i = 0; i < 3; i++)
        {
            server.TickForTest(1.05);
        }
    }

    /// <summary>The dive brings the pilot into the world, the landing makes it known: until then it stays the goal.</summary>
    [Fact]
    public void AWorldToFlyTo_StaysTheGoalInItsAir_UntilTheLanding()
    {
        var (server, _) = World("dive", c =>
        {
            WorldModes.Apply(c.Rules, WorldModes.Sandbox, WorldModes.Explorer); // no duty comes before a world
            NoStory(c);
        });
        var p = Join(server, 1, "Ann");
        server.PlaceBaseForTest(p, new Vector3i(300, 118, 0));
        server.EnterSpace(Id(p), skipLaunch: true);
        Assert.Equal(NextGoalRules.WorldKey, SettledKey(server, p));
        string goal = p.Story.NextGoal.Goal!.Value.Id;
        string body = goal["world:".Length..];

        server.EnterAtmosphereForTest(Id(p), body, 400, 100);
        Assert.Equal((body, false, true), (p.CurrentLocationId, server.InSpace(Id(p)), server.OffGround(Id(p))));
        _ = SettledKey(server, p);
        Assert.Equal(goal, p.Story.NextGoal.Goal!.Value.Id);

        server.LandFromAirForTest(p, GameEventKeys.AirLandedPad);
        Assert.Contains(body, p.State.LandedBodies);
        _ = SettledKey(server, p);
        Assert.NotEqual(goal, p.Story.NextGoal.Goal!.Value.Id);
    }

    /// <summary>The Ship page refuses a jump generator without its blueprint, and that one needs another first.</summary>
    [Fact]
    public void TheWayToOtherStars_StartsWithTheFirstMissingBlueprint()
    {
        var (server, _) = World("jump_plan", NoStory);
        var p = Join(server, 1, "Ann");
        foreach (var body in server.Galaxy.Systems.Single(s => s.Bodies.Any(b => b.Id == p.CurrentLocationId)).Bodies)
        {
            p.State.LandedBodies.Add(body.Id);
        }

        string plan = _content.GetShipModule("jump_generator")!.RequiredBlueprint!;
        string first = _content.Blueprints[plan].Prerequisites.First();
        NextGoal Way() => Goals(server, p).Single(g => g.Rank == NextGoalRank.System);
        Assert.Equal((NextGoalRules.JumpBlueprintKey, En.Value[_content.Blueprints[first].NameKey]), (Way().Key, Way().Arg));
        p.State.UnlockedBlueprints.Add(first);
        Assert.Equal((NextGoalRules.JumpBlueprintKey, En.Value[_content.Blueprints[plan].NameKey]), (Way().Key, Way().Arg));
        p.State.UnlockedBlueprints.Add(plan);
        Assert.Equal(NextGoalRules.JumpGeneratorKey, Way().Key);
    }

    // ---------------- Crafting ----------------

    [Fact]
    public void ACraftGoalAtABench_StaysWhenThePlayerWalksAway()
    {
        var (server, _) = World("bench", NoStory);
        var p = Join(server, 1, "Ann");
        NoOffers(server, p);
        p.Ships[p.ActiveShipId].Modules.Remove("workshop");
        p.State.AboardShip = false;
        var recipe = _content.Recipes.Values.First(r => r.Station == CraftingStation.Workshop && r.Outputs.Count > 0
            && _content.GetItem(r.Outputs[0].Item)?.Tool is { Kind: ToolKind.Drill, Tier: > 1 });
        p.State.UnlockedBlueprints.Add(recipe.RequiredBlueprint ?? string.Empty);
        foreach (var input in recipe.Inputs)
        {
            p.State.Inventory.Add(input.Item, input.Count, 99);
        }

        Assert.NotEqual(recipe.Key, server.NextGoalFactsForTest(p).Craft?.Id); // no bench anywhere
        var bench = new Vector3i(200, 100, 200);
        server.World.SetBlock(bench, _content.GetBlock("workbench")!.NumericId, 0, 0, 0, "Ann");
        p.State.Position = new Vector3f(201.5f, 100f, 200.5f);
        Assert.Equal(NextGoalRules.CraftKey, SettledKey(server, p));
        Assert.Equal("craft:" + recipe.Key, p.Story.NextGoal.Goal!.Value.Id);
        p.State.Position = new Vector3f(230.5f, 100f, 200.5f);
        Assert.Equal(NextGoalRules.CraftKey, SettledKey(server, p));
        p.State.Inventory.Remove(recipe.Inputs[0].Item, recipe.Inputs[0].Count);
        Assert.NotEqual(NextGoalRules.CraftKey, Key(server, p));
    }
}
