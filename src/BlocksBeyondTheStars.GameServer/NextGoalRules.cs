// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Missions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>One goal for the objective line (#4839). <paramref name="Id"/> says what it is about: the same id is the same goal,
/// also when its text or its rank moves on. <paramref name="Spot"/> is a place on the player's world for the map and the
/// compass, <paramref name="BodyId"/> a body to fly to.</summary>
internal readonly record struct NextGoal(NextGoalRank Rank, string Id, string Key, string Arg = "", int Progress = 0, int Target = 0,
    Vector3f? Spot = null, string SpotName = "", string BodyId = "");

/// <summary>How important a goal is; the lowest value wins.</summary>
internal enum NextGoalRank
{
    /// <summary>On the other side of a rune gate nothing else can be done.</summary>
    OtherSide,

    /// <summary>The training waits for the player to stand on a world again.</summary>
    Training,

    /// <summary>Only the reward is missing, and it can be fetched here.</summary>
    HandIn,

    /// <summary>A job the player took on.</summary>
    Mission,

    /// <summary>A job that can be taken in the Missions tab, wherever the player is.</summary>
    Offer,

    /// <summary>A better drill, weapon, suit or ship: first the plan, then the thing.</summary>
    Blueprint,
    Craft,

    /// <summary>What to fetch for the next thing on the guided path.</summary>
    PathPart,

    /// <summary>A home — before the travelling only where nothing is a duty.</summary>
    Home,

    /// <summary>A mission board the player stands near, or in a village they do not know yet.</summary>
    Board,

    /// <summary>A finished mission for a place the player has to fly to.</summary>
    HandInAway,
    World,
    System,

    /// <summary>A village the player has been to.</summary>
    KnownBoard,

    /// <summary>Always possible. The story's own "explore" comes before it.</summary>
    Free,
}

/// <summary>An accepted mission as the goal rules read it: its first open objective, and whether it can be done here at all is
/// already settled (a mission that cannot is not in the list). <paramref name="HandInHere"/>: no flight to another world or a
/// station first; <paramref name="InHold"/>: everything is there, but in the ship's hold.</summary>
internal readonly record struct GoalMission(string Id, string Title, bool Ready, MissionObjectiveType Type = MissionObjectiveType.Collect,
    string What = "", int Have = 0, int Need = 0, string HandInAt = "", bool HandInHere = true, bool InHold = false, Vector3f? Spot = null,
    string SpotName = "");

/// <summary>Something with a name.</summary>
internal readonly record struct GoalThing(string Id, string Name);

/// <summary>The next step towards something on the guided path (#4871). <paramref name="Target"/> is its target word, so the goal
/// stays the same while its parts fill up. An empty <paramref name="Part"/> = everything is there, the module only has to be
/// fitted.</summary>
internal readonly record struct GoalPart(string Target, string Name, string Part, int Have, int Need);

/// <summary>A village with a mission board; <paramref name="New"/> = the player was never in it, or is in it now.</summary>
internal readonly record struct GoalVillage(string Id, string Name, Vector3f Spot, bool New);

/// <summary>What the player really has and can do right now. Everything in it is possible for this player, in this world.</summary>
internal sealed class NextGoalFacts
{
    /// <summary>Nothing is a duty any more: a sandbox, or the story is won.</summary>
    public bool Relaxed { get; set; }

    public bool TrainingWaits { get; set; }

    public List<GoalMission> Missions { get; } = new();

    public GoalThing? Offer { get; set; }

    public GoalThing? Blueprint { get; set; }

    public GoalThing? Craft { get; set; }

    /// <summary>Where <see cref="Craft"/> is made; empty = in the hand.</summary>
    public string CraftAt { get; set; } = string.Empty;

    /// <summary>Only for a guided player (#4871).</summary>
    public GoalPart? PathPart { get; set; }

    public bool StationBoard { get; set; }

    public GoalVillage? Village { get; set; }

    public GoalThing? World { get; set; }

    public GoalThing? System { get; set; }

    public bool NeedsJumpGenerator { get; set; }

    /// <summary>What to research first for the jump generator; null when its blueprint is known.</summary>
    public GoalThing? JumpBlueprint { get; set; }

    public bool MayFoundBase { get; set; }
}

/// <summary>
/// The rules of the next goal (#4839), without a server: which goals the facts allow, in which order, and when the line may
/// change.
/// </summary>
internal static class NextGoalRules
{
    internal const string Prefix = "vega.goal.";

    internal const string TrainingKey = Prefix + "training_waits";

    /// <summary>What a course that waits needs first. A course's own row, not one of the goals below (<c>GameServerCourseWaits.cs</c>).</summary>
    internal const string CourseKey = Prefix + "course_first";
    internal const string CourseBlueprintKey = Prefix + "course_blueprint";

    internal const string HandInKey = Prefix + "hand_in";
    internal const string HandInMenuKey = Prefix + "hand_in_menu";
    internal const string MissionMineKey = Prefix + "mission_mine";
    internal const string MissionGetKey = Prefix + "mission_get";
    internal const string MissionOtherKey = Prefix + "mission_other";
    internal const string MissionFromHoldKey = Prefix + "mission_from_hold";
    internal const string OfferKey = Prefix + "take_mission";
    internal const string BlueprintKey = Prefix + "blueprint";
    internal const string CraftKey = Prefix + "craft";
    internal const string CraftHandKey = Prefix + "craft_hand";
    internal const string PathGetKey = Prefix + "path_get";
    internal const string PathFitKey = Prefix + "path_fit";

    /// <summary>#4908: the steps between "get the parts" and "make it here": the station itself.</summary>
    internal const string PathMakeKey = Prefix + "path_make";
    internal const string PathPlaceKey = Prefix + "path_place";

    /// <summary>#4907/#4909/#4910: the story's settlement by its name, the fragment its people tell of, and another job once one is done.</summary>
    internal const string SettlementKey = Prefix + "settlement";
    internal const string SettlementFragmentKey = Prefix + "settlement_fragment";
    internal const string SettlementAgainKey = Prefix + "settlement_again";
    internal const string HomeKey = Prefix + "home";
    internal const string VillageKey = Prefix + "board_village";
    internal const string StationKey = Prefix + "board_station";
    internal const string WorldKey = Prefix + "world";
    internal const string SystemKey = Prefix + "system";
    internal const string JumpGeneratorKey = Prefix + "jump_generator";
    internal const string JumpBlueprintKey = Prefix + "jump_blueprint";
    internal const string FreeKey = Prefix + "free";

    /// <summary>What the crossing said: the server refuses everything else there.</summary>
    internal const string OtherSideKey = "srv.otherside.crossed";

    internal const string FallenWaitKey = Prefix + "fallen_wait";
    internal const string FallenSoonKey = Prefix + "fallen_soon";
    internal const string FallenShipKey = Prefix + "fallen_ship";

    /// <summary>The label of the goal's spot on the map and the compass.</summary>
    internal const string MarkerKey = Prefix + "marker";

    /// <summary>Every text the objective line can show for a goal.</summary>
    internal static readonly string[] AllKeys =
    {
        TrainingKey, CourseKey, CourseBlueprintKey, HandInKey, HandInMenuKey, MissionMineKey, MissionGetKey, MissionOtherKey, MissionFromHoldKey,
        OfferKey, BlueprintKey, CraftKey, CraftHandKey, PathGetKey, PathFitKey, HomeKey, VillageKey, StationKey, WorldKey, SystemKey, JumpGeneratorKey, JumpBlueprintKey,
        FreeKey, OtherSideKey, FallenWaitKey, FallenSoonKey, FallenShipKey, MarkerKey, PathMakeKey, PathPlaceKey,
        SettlementKey, SettlementFragmentKey, SettlementAgainKey,
    };

    /// <summary>A text of <c>goals2</c> for a client that has it, else the older one that says nearly the same.</summary>
    internal static string Known(PlayerSession s, string key, string older) => s.SupportsGoalSteps ? key : older;

    /// <summary>The only goal on the other side of a rune gate.</summary>
    internal static readonly NextGoal[] OtherSideGoals = { new(NextGoalRank.OtherSide, "other_side", OtherSideKey) };

    /// <summary>The id of the goal to craft a recipe.</summary>
    internal static string CraftId(string recipe) => "craft:" + recipe;

    /// <summary>How long a goal stays before a more important one may take the line. A goal that is done or no longer possible
    /// goes at once.</summary>
    internal const double HoldSeconds = 15.0;

    /// <summary>The goals the facts allow, the most important first. Never empty.</summary>
    internal static List<NextGoal> Candidates(NextGoalFacts facts)
    {
        var goals = new List<NextGoal>();
        if (facts.TrainingWaits)
        {
            goals.Add(new NextGoal(NextGoalRank.Training, "training", TrainingKey));
        }

        foreach (var mission in facts.Missions)
        {
            goals.Add(OfMission(mission));
        }

        if (!facts.Relaxed)
        {
            AddDuties(facts, goals);
        }

        if (facts.MayFoundBase && facts.Relaxed)
        {
            goals.Add(new NextGoal(NextGoalRank.Home, "home", HomeKey));
        }

        if (facts.World is { } world)
        {
            goals.Add(new NextGoal(NextGoalRank.World, "world:" + world.Id, WorldKey, world.Name, BodyId: world.Id));
        }

        if (facts.System is { } system)
        {
            goals.Add(new NextGoal(NextGoalRank.System, "system:" + system.Id, SystemKey, system.Name));
        }
        else if (facts.JumpBlueprint is { } plan)
        {
            goals.Add(new NextGoal(NextGoalRank.System, "jump_blueprint:" + plan.Id, JumpBlueprintKey, plan.Name));
        }
        else if (facts.NeedsJumpGenerator)
        {
            goals.Add(new NextGoal(NextGoalRank.System, "jump_generator", JumpGeneratorKey));
        }

        goals.Add(facts.MayFoundBase && !facts.Relaxed
            ? new NextGoal(NextGoalRank.Free, "home", HomeKey)
            : new NextGoal(NextGoalRank.Free, "free", FreeKey));
        return goals.OrderBy(static g => g.Rank).ToList(); // stable: two missions keep the player's order
    }

    private static void AddDuties(NextGoalFacts facts, List<NextGoal> goals)
    {
        if (facts.Offer is { } offer)
        {
            goals.Add(new NextGoal(NextGoalRank.Offer, "offer:" + offer.Id, OfferKey, offer.Name));
        }

        if (facts.Blueprint is { } blueprint)
        {
            goals.Add(new NextGoal(NextGoalRank.Blueprint, "blueprint:" + blueprint.Id, BlueprintKey, blueprint.Name));
        }

        if (facts.Craft is { } craft)
        {
            goals.Add(facts.CraftAt.Length > 0
                ? new NextGoal(NextGoalRank.Craft, CraftId(craft.Id), CraftKey, Pack(craft.Name, facts.CraftAt))
                : new NextGoal(NextGoalRank.Craft, CraftId(craft.Id), CraftHandKey, craft.Name));
        }

        if (facts.PathPart is { } part)
        {
            string id = "path:" + part.Target;
            goals.Add(part.Part.Length > 0
                ? new NextGoal(NextGoalRank.PathPart, id, PathGetKey, Pack(part.Name, part.Part), part.Need > 1 ? part.Have : 0, part.Need > 1 ? part.Need : 0)
                : new NextGoal(NextGoalRank.PathPart, id, PathFitKey, part.Name));
        }

        if (facts.StationBoard)
        {
            goals.Add(new NextGoal(NextGoalRank.Board, "board:station", StationKey));
        }

        if (facts.Village is { } village)
        {
            goals.Add(new NextGoal(village.New ? NextGoalRank.Board : NextGoalRank.KnownBoard, "board:" + village.Id, VillageKey, village.Name,
                Spot: village.Spot, SpotName: village.Name));
        }
    }

    private const string MissionIdPrefix = "mission:";

    /// <summary>A job the player holds, in progress or to hand in.</summary>
    internal static bool IsHeldJob(NextGoal goal) => goal.Id.StartsWith(MissionIdPrefix, StringComparison.Ordinal);

    private static NextGoal OfMission(GoalMission m)
    {
        string id = MissionIdPrefix + m.Id;
        if (m.Ready)
        {
            return m.HandInAt.Length > 0
                ? new NextGoal(m.HandInHere ? NextGoalRank.HandIn : NextGoalRank.HandInAway, id, HandInKey, Pack(m.Title, m.HandInAt),
                    Spot: m.Spot, SpotName: m.SpotName)
                : new NextGoal(NextGoalRank.HandIn, id, HandInMenuKey, m.Title);
        }

        string key = m.Type switch
        {
            _ when m.InHold => MissionFromHoldKey,
            MissionObjectiveType.Mine => MissionMineKey,
            MissionObjectiveType.Collect or MissionObjectiveType.Deliver => MissionGetKey,
            _ => MissionOtherKey,
        };
        return new NextGoal(m.InHold && !m.HandInHere ? NextGoalRank.HandInAway : NextGoalRank.Mission, id, key, Pack(m.Title, m.What),
            m.Need > 1 ? m.Have : 0, m.Need > 1 ? m.Need : 0);
    }

    internal static string Pack(string first, string second) => first + LineText.ArgSeparator + second;

    /// <summary>The goal to show: the one on the line as long as it is still possible and nothing more important has waited out
    /// its hold (<see cref="HoldSeconds"/>), else the first of the list. The waiting training does not wait.</summary>
    internal static NextGoal Choose(NextGoal? shown, double shownFor, IReadOnlyList<NextGoal> goals)
    {
        var best = goals[0];
        if (shown is not { } current)
        {
            return best;
        }

        foreach (var goal in goals)
        {
            if (string.Equals(goal.Id, current.Id, StringComparison.Ordinal))
            {
                return best.Rank < goal.Rank && (shownFor >= HoldSeconds || best.Rank == NextGoalRank.Training) ? best : goal;
            }
        }

        return best;
    }

    /// <summary>What a worn piece does for its wearer, as one number to compare two pieces of the same slot; 0 for everything that
    /// is no protection.</summary>
    internal static float SuitWorth(ItemDefinition item)
        => item.EquipSlot is null || item.Body is not null
            ? 0f
            : item.ArmorResistance + item.ThermalInsulation + item.CorrosionResistance + (item.OxygenBonus / 200f);
}
