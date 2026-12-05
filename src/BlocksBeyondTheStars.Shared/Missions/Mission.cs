// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Missions;

/// <summary>Server-validatable objective kinds. MVP fully supports Mine, Collect and Deliver.</summary>
public enum MissionObjectiveType
{
    Collect,  // have N of an item in inventory/cargo
    Mine,     // mine N of a block (tracked as it happens)
    Deliver,  // hand in N of an item at the mission computer (consumed on turn-in)
    Travel,   // reach a location
    Scan,     // scan something — target grammar in ScanTargets (#1205)
    Build,    // place blocks (#1116)
    Defeat,   // drive off N foes / clear a bandit camp (event-tracked, system missions only)
    Contribute, // hand N of an item to a shared build — today the relay network (#1213)
    Circuit,  // a Crystal Net circuit WORKED (#2258) — the target is one of CircuitEvents, reported by the net itself
}

/// <summary>#2258: what the Crystal Net reports when a circuit of a player's actually works — the targets of a
/// <see cref="MissionObjectiveType.Circuit"/> objective and the <c>crystal:&lt;event&gt;</c> achievement counters.</summary>
public static class CircuitEvents
{
    /// <summary>A switch turned a lamp on.</summary>
    public const string LampBySwitch = "lamp_by_switch";

    /// <summary>Someone stepped on a step plate and a chime rang.</summary>
    public const string ChimeByPlate = "chime_by_plate";

    /// <summary>A daylight sensor switched a lamp.</summary>
    public const string LampByDaylight = "lamp_by_daylight";

    /// <summary>A logic block locked or opened a door.</summary>
    public const string DoorByGate = "door_by_gate";

    /// <summary>A machine started by a signal finished a job.</summary>
    public const string MachineJob = "machine_job";

    /// <summary>A phase block opened on a signal.</summary>
    public const string PhaseOpen = "phase_open";

    // Achievement-only events (no mission objective names them; the story event bus raises them as crystal:<event> too).

    /// <summary>A crystal source of the player's put power on its network for the first time ("First circuit").</summary>
    public const string NetOn = "net_on";

    /// <summary>A chime of the player's rang.</summary>
    public const string Chime = "chime";

    /// <summary>A logic gate was placed on a network.</summary>
    public const string GatePlaced = "gate_placed";

    /// <summary>A fabricator of the player's crafted something by itself ("Assembly line").</summary>
    public const string Craft = "craft";

    /// <summary>A drill laser of the player's reached its full depth ("Deep driller").</summary>
    public const string LaserDeep = "laser_deep";

    /// <summary>The player rode a lift ("Going up").</summary>
    public const string LiftRide = "lift_ride";

    /// <summary>A vault's phase door opened with the player in the chamber.</summary>
    public const string Vault = "vault";

    /// <summary>The events a mission objective may name.</summary>
    public static readonly string[] Objectives = { LampBySwitch, ChimeByPlate, LampByDaylight, DoorByGate, MachineJob, PhaseOpen };

    public static bool IsObjective(string? target) => target is not null && System.Array.IndexOf(Objectives, target) >= 0;
}

public enum MissionStatus
{
    Available,
    Active,
    Completed,
    TurnedIn,
}

/// <summary>Where a mission came from (technical requirements / `anf_mission_editor.md`).</summary>
public enum MissionSource
{
    System,
    Player,
    Admin,
}

/// <summary>A single objective within a mission.</summary>
public sealed class MissionObjective
{
    public MissionObjectiveType Type { get; set; } = MissionObjectiveType.Collect;

    /// <summary>Item key / block key / location id depending on <see cref="Type"/>; for
    /// <see cref="MissionObjectiveType.Scan"/> a <see cref="ScanTargets"/> expression.</summary>
    public string Target { get; set; } = string.Empty;

    /// <summary>#2958: a Collect / Deliver objective that takes any member of this item group, <see cref="Target"/>
    /// being its representative (a villager's firewood wish: logs of any tree). Empty for exactly the target.</summary>
    public string TargetGroup { get; set; } = string.Empty;

    public int Required { get; set; } = 1;

    /// <summary>#2958: a Collect / Deliver objective as the amount it counts and takes — the target, its group included.</summary>
    public BlocksBeyondTheStars.Shared.Definitions.ItemAmount AsItemAmount() => new(Target, Required) { Group = TargetGroup };

    /// <summary>Scan objectives (#1205): when true only FIRST-TIME scans (a new Codex discovery) advance the
    /// count — "discover two plant species"; when false (the default) every matching scan counts, so a kid can
    /// finish "survey the wildlife" on the herd next to the village without hunting for new species.</summary>
    public bool FirstOnly { get; set; }
}

/// <summary>
/// A mission definition. System/admin missions use localization keys; player-created
/// missions use free-text title/description (user content, not localized).
/// </summary>
public sealed class MissionDefinition
{
    public string Id { get; set; } = string.Empty;

    public MissionSource Source { get; set; } = MissionSource.System;

    /// <summary>Localization keys (system/admin missions).</summary>
    public string NameKey { get; set; } = string.Empty;
    public string DescriptionKey { get; set; } = string.Empty;

    /// <summary>Free text (player-created missions).</summary>
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    /// <summary>Player id of the creator (player/admin missions).</summary>
    public string? CreatorId { get; set; }

    /// <summary>Name of the mission-giver NPC offering this (item 13) — shown as "Mission from {GiverName}".
    /// Empty for non-board missions.</summary>
    public string GiverName { get; set; } = string.Empty;

    public List<MissionObjective> Objectives { get; set; } = new();

    /// <summary>Reward paid to the player who completes and turns the mission in.</summary>
    public List<ItemAmount> Rewards { get; set; } = new();

    /// <summary>Knowledge points paid on turn-in besides the items (#1205) — small (2–4) and used by the scan
    /// (survey) missions, so research-minded players get research currency for research work. 0 = none.</summary>
    public int KnowledgeReward { get; set; }

    /// <summary>#4238: the credits the poster of a player mission staked beside its item reward — taken from their wallet at
    /// posting and held here (saved with the mission, so a restart loses nothing) until somebody completes it. 0 = none; only
    /// player missions carry a stake (board and bounty credits are worked out from the mission, never stored).</summary>
    public int CreditStake { get; set; }

    /// <summary>#3180: locale key of the thank-you the hand-in is answered with — what came of the delivery ("thanks to
    /// your copper the radio works again"), shown with the "complete" message. Empty = none. A board delivery takes it
    /// from its <see cref="BoardStory"/>.</summary>
    public string ThanksKey { get; set; } = string.Empty;

    /// <summary>#3180: a few English words on the story behind the job — the AI wording's brief, so a generated text tells
    /// the same story in its own words. Never shown to the player; empty = none.</summary>
    public string Brief { get; set; } = string.Empty;

    public bool Repeatable { get; set; }

    /// <summary>Whether the mission is currently offered on the board.</summary>
    public bool Active { get; set; } = true;

    // ---- Mission chains (#1212) — all additive; a stand-alone mission leaves them empty. See MissionChains. ----

    /// <summary>Groups the steps of one chain; empty = a stand-alone mission.</summary>
    public string ChainId { get; set; } = string.Empty;

    /// <summary>1-based step inside <see cref="ChainId"/> (0 = stand-alone). Two definitions sharing ChainId AND
    /// Step are ALTERNATIVES — the server offers the first feasible one (lowest id).</summary>
    public int Step { get; set; }

    /// <summary>Mission ids that must be turned in before this one is offered.</summary>
    public List<string> Prerequisites { get; set; } = new();

    /// <summary>The step that follows (informational — the giver's radio nudge looks for it); empty at the end.</summary>
    public string NextMissionId { get; set; } = string.Empty;

    /// <summary>Who hands the step out: quartermaster (default) | vendor | settler | vega (#2481: VEGA, radio only) |
    /// character:&lt;id&gt;.</summary>
    public string GiverRole { get; set; } = string.Empty;

    /// <summary>Minimum relationship stage with the giver: "" | known | trusted.</summary>
    public string MinStage { get; set; } = string.Empty;

    /// <summary>Where the step surfaces: board (default — at a mission board) | dialog (handed out in
    /// conversation through the <c>mission:&lt;id&gt;</c> consequence) | radio (offered anywhere). On a mission that is no
    /// chain step only an explicit <c>board</c> means something (#2491, supply_cables): offered and accepted at a mission
    /// board of its <see cref="OfferAt"/> kind only; empty keeps a stand-alone mission available anywhere.</summary>
    public string Surface { get; set; } = string.Empty;

    /// <summary>Which kind of place offers a board step (or a stand-alone board job): settlement (default) | station | any.</summary>
    public string OfferAt { get; set; } = string.Empty;

    /// <summary>Story flag the world must have reached before this mission is offered at all (#1213):
    /// "" (default — no gate) | guardian_defeated. Unlike <see cref="MinStage"/>, which is about ONE
    /// giver's opinion of the player, this is about the world: the SPS survey orders only make sense
    /// once the Guardian is down and the relay network is the thing left to build.</summary>
    public string RequiresStory { get; set; } = string.Empty;

    /// <summary>#2258: "" (no gate) or a blueprint the player must have researched before the mission is offered — the
    /// Crystal workshop chain appears once the conduit is researched.</summary>
    public string RequiresBlueprint { get; set; } = string.Empty;

    /// <summary>#2475 (synthesis §4.9, E21): whether turning this mission in helps the world story — a story milestone and the
    /// story's mission threads. Default true (every mission did so far). A teaching chain sets false (the Crystal workshop:
    /// learning circuits is not story progress; the chapter-lead bonus balances the points it no longer brings).</summary>
    public bool CountsForStory { get; set; } = true;
}

/// <summary>Per-player progress on an accepted mission.</summary>
public sealed class MissionProgress
{
    public string MissionId { get; set; } = string.Empty;
    public MissionStatus Status { get; set; } = MissionStatus.Active;

    /// <summary>Progress per objective index (parallel to the definition's objectives).</summary>
    public List<int> ObjectiveProgress { get; set; } = new();

    /// <summary>Chain membership copied from the definition at accept time (#1212); empty for stand-alone missions.</summary>
    public string ChainId { get; set; } = string.Empty;

    /// <summary>The place (board location key, <c>settle_&lt;hash&gt;</c> / <c>station_&lt;hash&gt;</c>) a chain step
    /// was taken at — the chain's later steps are offered and turned in there. Empty for stand-alone missions.</summary>
    public string AcceptedFrom { get; set; } = string.Empty;

    /// <summary>The body the player was on when a chain step was taken — drives the relative
    /// <see cref="MissionChains.TravelOtherBody"/> travel target. Empty for stand-alone missions.</summary>
    public string AcceptedBodyId { get; set; } = string.Empty;

    /// <summary>The star system the step was taken in, resolved by the server at accept time (#1291) —
    /// drives the relative <see cref="MissionChains.TravelUnlinkedSystem"/> travel target. It cannot be
    /// derived from <see cref="AcceptedBodyId"/>, because a station board's location id is
    /// <c>station:&lt;id&gt;</c>, which the galaxy's body lookup does not resolve. Empty for stand-alone
    /// missions and for rows written before this field existed (those keep the old body-derived
    /// behaviour).</summary>
    public string AcceptedSystemId { get; set; } = string.Empty;
}
