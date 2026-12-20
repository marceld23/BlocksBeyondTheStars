// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The Guardian train (#4505–#4507) as numbers both sides share. A Guardian line is a generated intercity line with two
/// dark Guardian stations and a red energy line; its train is a locomotive head and ten dark wagons, three blocks wide
/// inside (five with the walls). It waits at its station until the Guardian robots aboard are beaten, then shuttles; a
/// player with a jetpack can chase it, shoot down the roof cannons and then break the head.
/// See docs/developer/GUARDIAN_TRAIN.md.
/// </summary>
public static class GuardianTrainRules
{
    /// <summary>The wagon items of the Guardian train. They are no inventory items: nothing grants them, only the server's
    /// generated train carries them.</summary>
    public const string HeadItem = "guardian_head";
    public const string WagonItem = "guardian_wagon";
    public const string CannonItem = "guardian_cannon_wagon";

    /// <summary>The suffix a wagon item gets when its roof cannon (or the head) was destroyed — the burnt-out look.</summary>
    public const string BrokenSuffix = "_broken";

    /// <summary><c>NetRailLine.Style</c> of a Guardian line: the client draws it red.</summary>
    public const string LineStyle = "guardian";

    /// <summary><c>NetTrain.Kind</c> of the Guardian train.</summary>
    public const string TrainKind = "guardian";

    /// <summary>The train from the head backwards: the head, then ten wagons with a roof cannon on every third one (four).</summary>
    public static readonly string[] Wagons =
    {
        HeadItem, CannonItem, WagonItem, WagonItem, CannonItem, WagonItem, WagonItem, CannonItem, WagonItem, WagonItem, CannonItem,
    };

    /// <summary>The wagon grid's width in cells, walls included (the passenger wagons have <see cref="RailWagonLayout.Width"/>).</summary>
    public const int GridWidth = 5;

    /// <summary>How far a rider's middle may stand from the wagon's centre line (the inside is three blocks wide).</summary>
    public const float RiderHalfWidth = 1.2f;

    /// <summary>The line index the Guardian line is recorded under (below the listed lines' base 100, above every rolled
    /// further line).</summary>
    public const int LineIndex = 90;

    /// <summary>The share of new worlds with air that get a Guardian line (owner: "about every second planet").</summary>
    public const double Chance = 0.5;

    /// <summary>The distance band between the two stations, in blocks.</summary>
    public const float MinStationDistance = 260f, MaxStationDistance = 520f;

    /// <summary>How far station A keeps from the landing pad.</summary>
    public const float PadClearance = 120f;

    // ---- The interior fight (#4506) -----------------------------------------------------------------------------------

    /// <summary>The Archive Guardians aboard (the rest of the guards are sword or laser robots, one per wagon).</summary>
    public const int ArchiveGuardsAboard = 2;

    /// <summary>Within this distance of the train a player wakes the guards (they hold still otherwise).</summary>
    public const float WakeRange = 40f;

    /// <summary>How fast a guard walks along its wagon, blocks per second.</summary>
    public const float GuardWalkSpeed = 1.6f;

    /// <summary>Nobody within <see cref="WakeRange"/> × 2 for this long: a chase or a cleared train resets to its station.</summary>
    public const double ResetSeconds = 90.0;

    /// <summary>A beaten Guardian train comes back after this long (unix seconds, kept per world).</summary>
    public const long CooldownSeconds = 20 * 60;

    // ---- The station guard (#4506) -------------------------------------------------------------------------------------

    /// <summary>Robots posted in each Guardian station, plus one Archive Guardian.</summary>
    public const int StationRobots = 4;

    /// <summary>A player this close to a Guardian station wakes its posted guards.</summary>
    public const float StationWakeRange = 72f;

    /// <summary>A beaten station guard comes back after this long without a player near.</summary>
    public const double StationRespawnSeconds = 120.0;

    // ---- The chase (#4507) ---------------------------------------------------------------------------------------------

    /// <summary>The train's speed setting while chased (8 blocks/s) — slow enough to fly along with a jetpack.</summary>
    public const int ChaseSpeed = 1;

    /// <summary>The speed setting of the shuttle once the guards are beaten.</summary>
    public const int RunSpeed = 2;

    /// <summary>Where a chase starts, in the head's frame: beside the head, a little above the roof.</summary>
    public static readonly Vector3f ChaseStart = new(4f, 2f, 0f);

    /// <summary>The box a chaser may fly in, in the head's frame (X across, Y up, Z toward the front).</summary>
    public const float ChaseHalfWidth = 10f, ChaseLow = -3f, ChaseHigh = 12f, ChaseAhead = 10f, ChaseBehindExtra = 8f;

    /// <summary>A roof cannon's hull, fire interval (seconds), damage per hit and reach.</summary>
    public const float CannonHealth = 80f, CannonInterval = 2.5f, CannonDamage = 4f, CannonRange = 28f;

    /// <summary>The head's hull.</summary>
    public const float HeadHealth = 400f;

    /// <summary>The cannon's place on its wagon (on the roof, in the wagon frame).</summary>
    public static readonly Vector3f CannonLocal = new(0f, 4.4f, 0f);

    /// <summary>The head's hit point in its own frame (the front, at chest height).</summary>
    public static readonly Vector3f HeadLocal = new(0f, 1.6f, 1.5f);

    /// <summary>The blackout a turn at a stop or the line's end shows the chasers, in seconds.</summary>
    public const float BlackoutSeconds = 1.2f;

    /// <summary>The boss bar's source of the chase.</summary>
    public const string BossSource = "guardian_train";

    /// <summary>The combat variants of the train's parts (no codex entries: they are part of the train).</summary>
    public const string CannonVariant = "guardian_train_cannon", HeadVariant = "guardian_train_head";

    /// <summary>The achievement counter the head's defeat advances.</summary>
    public const string DefeatCounter = "defeat:guardian_train";

    /// <summary>The train's phases on the wire (<c>GuardianTrainStatus.Phase</c>).</summary>
    public const byte PhaseWaiting = 0, PhaseRunning = 1, PhaseChase = 2, PhaseBroken = 3;

    /// <summary>Whether <paramref name="item"/> is one of the Guardian train's wagons (broken ones included).</summary>
    public static bool IsGuardianWagon(string? item)
        => item != null && (item.StartsWith(HeadItem, StringComparison.Ordinal) || item.StartsWith(WagonItem, StringComparison.Ordinal)
                            || item.StartsWith(CannonItem, StringComparison.Ordinal));

    /// <summary>Whether a wagon item is the head (broken or not).</summary>
    public static bool IsHead(string? item) => item != null && item.StartsWith(HeadItem, StringComparison.Ordinal);

    /// <summary>Whether a wagon item carries a roof cannon (broken or not).</summary>
    public static bool IsCannonWagon(string? item) => item != null && item.StartsWith(CannonItem, StringComparison.Ordinal);

    /// <summary>Whether a wagon item is a broken one.</summary>
    public static bool IsBroken(string? item) => item != null && item.EndsWith(BrokenSuffix, StringComparison.Ordinal);

    /// <summary>The broken form of a wagon item.</summary>
    public static string Broken(string item) => IsBroken(item) ? item : item + BrokenSuffix;

    /// <summary>The combat id of the roof cannon on wagon <paramref name="wagon"/>.</summary>
    public static string CannonId(string trainId, int wagon) => trainId + ":cannon:" + wagon;

    /// <summary>The combat id of the head.</summary>
    public static string HeadId(string trainId) => trainId + ":head";

    /// <summary>Reads a train part's combat id: the train, and the wagon (0 for the head).</summary>
    public static bool TryParsePart(string? id, out string trainId, out int wagon, out bool head)
    {
        trainId = string.Empty;
        wagon = -1;
        head = false;
        if (string.IsNullOrEmpty(id))
        {
            return false;
        }

        if (id!.EndsWith(":head", StringComparison.Ordinal))
        {
            trainId = id.Substring(0, id.Length - ":head".Length);
            wagon = 0;
            head = true;
            return trainId.Length > 0;
        }

        int at = id.LastIndexOf(":cannon:", StringComparison.Ordinal);
        if (at <= 0 || !int.TryParse(id.Substring(at + ":cannon:".Length), out wagon) || wagon < 0)
        {
            wagon = -1;
            return false;
        }

        trainId = id.Substring(0, at);
        return true;
    }

    /// <summary>A chaser's point clamped into the chase box of a train spanning <paramref name="span"/> blocks behind the head.</summary>
    public static Vector3f ClampChase(Vector3f local, float span)
        => new(Math.Clamp(local.X, -ChaseHalfWidth, ChaseHalfWidth), Math.Clamp(local.Y, ChaseLow, ChaseHigh),
            Math.Clamp(local.Z, -(Math.Max(0f, span) + ChaseBehindExtra), ChaseAhead));
}
