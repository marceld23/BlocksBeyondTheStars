// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// A draw weapon (#4182, the energy bow): the fire control is HELD to draw and the weapon shoots when it is let go. How
/// long it was held decides the shot — its damage and its reach run in a straight line from the weapon's tap share
/// (<see cref="ToolProperties.DrawMinFactor"/>) to the full values as the draw fills over
/// <see cref="ToolProperties.DrawSeconds"/>. The numbers are the item's own; the rules around them are here, one place
/// the server and the client both read.
/// <para><b>Who decides.</b> The client measures the draw and claims it with the shot (0..1). The server never trusts
/// that claim further than its own clock: a draw can be no longer than the time since the player's last arrow
/// (<see cref="GrantedCharge"/>), so full draws cannot be claimed faster than they can be drawn. The shot then runs
/// down the path every shot takes, with <see cref="ShotProfile"/> standing in for the held weapon — there is no
/// second damage path.</para>
/// <para><b>Balance (the energy bow: 60 damage, 36 blocks, a full draw in 0.9 s, a tap at 30 %, 1 energy per arrow,
/// 0.4 s between arrows).</b> A full draw hits as hard as the hardest shot a player carries (the Guardian laser's 60;
/// the laser pistol does 35, the plasma blaster 55), reaches the farthest (the Guardian laser 34 blocks) and is the
/// cheapest per damage (60 for 1 energy; the pistol 35, the blaster 27.5, the Guardian laser 30). It pays for that
/// with time: about 67 damage a second from perfect full draws, where a quick finger does far more with a pistol —
/// a weapon that costs energy has no time between its shots at all. The next draw may begin the moment an arrow has left, and an arrow can leave at most every 0.4 s: arrows
/// at that shortest rhythm are drawn to 44 % and do more a second (about 92), but cost more than twice the energy
/// per damage and reach 22 blocks instead of 36. A tap is 18 damage over 10.8 blocks.</para>
/// </summary>
public static class DrawWeaponRules
{
    /// <summary>The tap share of a draw weapon whose data names none.</summary>
    public const float DefaultMinFactor = 0.3f;

    /// <summary>The shortest and the longest full draw the data may ask for.</summary>
    public const float MinDrawSeconds = 0.2f;
    public const float MaxDrawSeconds = 4f;

    /// <summary>How much longer than its own clock saw the server lets a draw be. The client measures the draw exactly,
    /// but the network can deliver two arrows closer together than they were shot.</summary>
    public const float JitterToleranceSeconds = 0.1f;

    /// <summary>From this draw on the weapon counts as fully drawn (the client's "ready" tone and glow).</summary>
    public const float FullCharge = 0.999f;

    /// <summary>True for a weapon that is drawn and shoots on release.</summary>
    public static bool IsDrawWeapon(ToolProperties? tool) => tool is { Kind: ToolKind.Weapon } && tool.DrawSeconds > 0f;

    /// <summary>The share of damage and reach this weapon's tap has.</summary>
    public static float MinFactor(ToolProperties tool)
        => tool.DrawMinFactor > 0f ? Math.Min(1f, tool.DrawMinFactor) : DefaultMinFactor;

    /// <summary>The draw (0..1) after holding the control for <paramref name="heldSeconds"/>.</summary>
    public static float Charge(ToolProperties tool, double heldSeconds)
    {
        if (tool.DrawSeconds <= 0f || double.IsNaN(heldSeconds) || heldSeconds <= 0.0)
        {
            return 0f;
        }

        return heldSeconds >= tool.DrawSeconds ? 1f : (float)(heldSeconds / tool.DrawSeconds);
    }

    /// <summary>The share of the weapon's damage and reach a shot at <paramref name="charge"/> has: the tap share at 0,
    /// everything at 1, a straight line between. A charge outside 0..1 (or not a number) is clamped.</summary>
    public static float Factor(ToolProperties tool, float charge)
    {
        float min = MinFactor(tool);
        return min + ((1f - min) * Clamp01(charge));
    }

    /// <summary>The damage of a shot at <paramref name="charge"/>.</summary>
    public static float Damage(ToolProperties tool, float charge) => tool.Damage * Factor(tool, charge);

    /// <summary>The reach in blocks of a shot at <paramref name="charge"/> — never down to a melee weapon's.</summary>
    public static float Range(ToolProperties tool, float charge)
        => Math.Max(tool.Range * Factor(tool, charge), MeleeRules.MeleeReach + 1f);

    /// <summary>The draw the server grants: what the client claims, but no more than
    /// <paramref name="secondsSinceLastShot"/> (plus <see cref="JitterToleranceSeconds"/>) can have drawn. A player's
    /// first arrow has no last shot (<see cref="double.PositiveInfinity"/>) and gets what it claims.</summary>
    public static float GrantedCharge(ToolProperties tool, float claimed, double secondsSinceLastShot)
        => Math.Min(Clamp01(claimed), Charge(tool, secondsSinceLastShot + JitterToleranceSeconds));

    /// <summary>The tool values of ONE shot at <paramref name="charge"/>, as a weapon the shot's own path can resolve:
    /// the draw's damage and reach, everything else — cost, cooldown, tier, ignition, push, daze, look — the weapon's.</summary>
    public static ToolProperties ShotProfile(ToolProperties tool, float charge) => new()
    {
        Kind = tool.Kind,
        Tier = tool.Tier,
        Ignites = tool.Ignites,
        Fx = tool.Fx,
        EnergyPerUse = tool.EnergyPerUse,
        CooldownSeconds = tool.CooldownSeconds,
        Knockback = tool.Knockback,
        StaggerSeconds = tool.StaggerSeconds,
        Damage = Damage(tool, charge),
        Range = Range(tool, charge),
        DrawSeconds = tool.DrawSeconds,
        DrawMinFactor = tool.DrawMinFactor,
    };

    /// <summary>Content check: an item that names a draw value must be a ranged weapon with its own damage and a draw
    /// time the game can keep, a tap share between 0 and 1 that still reaches farther than a melee weapon, and no held
    /// beam (holding the control can only mean one thing).</summary>
    public static void Validate(ItemDefinition item, List<string> problems)
    {
        if (item.Tool is not { } tool || (tool.DrawSeconds == 0f && tool.DrawMinFactor == 0f))
        {
            return;
        }

        if (tool.Kind != ToolKind.Weapon || !MeleeRules.IsRanged(tool) || tool.Damage <= 0f)
        {
            problems.Add($"Item '{item.Key}' has draw values but is not a ranged weapon with a damage of its own.");
        }

        if (!(tool.DrawSeconds >= MinDrawSeconds && tool.DrawSeconds <= MaxDrawSeconds))
        {
            problems.Add($"Item '{item.Key}': drawSeconds must lie between {MinDrawSeconds} and {MaxDrawSeconds} seconds.");
        }

        if (!(tool.DrawMinFactor >= 0f && tool.DrawMinFactor <= 1f))
        {
            problems.Add($"Item '{item.Key}': drawMinFactor must lie between 0 and 1.");
        }
        else if (tool.Range * MinFactor(tool) <= MeleeRules.MeleeReach)
        {
            problems.Add($"Item '{item.Key}': a tap (range × drawMinFactor) must still reach farther than a melee weapon.");
        }

        if (BeamWeaponRules.IsBeamWeapon(tool))
        {
            problems.Add($"Item '{item.Key}' cannot be both a draw weapon and a held-beam weapon.");
        }
    }

    private static float Clamp01(float v) => float.IsNaN(v) || v <= 0f ? 0f : v >= 1f ? 1f : v;
}
