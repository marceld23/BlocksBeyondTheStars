// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The rules of a vehicle's own weapon (#4504, the Guardian speeder's laser — <see cref="VehicleProperties.Weapon"/>), pure
/// so the server and the tests read the same numbers. The driver does not aim: the shot goes to the nearest valid target in
/// a cone in front of the vehicle's heading. A target right beside the bow counts even outside the cone, so something close
/// is not missed only because it stands a little to the side. With no valid target the beam still shows, straight ahead
/// (#4523): it harms nothing and costs nothing.
/// </summary>
public static class VehicleWeaponRules
{
    /// <summary>Half the opening of the forward cone in degrees (a ~30° cone).</summary>
    public const float ConeHalfAngleDegrees = 15f;

    /// <summary>A target ahead of the vehicle whose sideways distance from the heading line is at most this (blocks) counts
    /// as in front, whatever the angle — the cone is only a few blocks wide close to the bow.</summary>
    public const float CloseSideways = 1.5f;

    /// <summary>The tracer colour when the weapon's FX names none: the escort wing's blue.</summary>
    public const int DefaultTracerRgb = 0x3D8CFF;

    /// <summary>How far in front of the driver's seat (the vehicle root) the barrel's tip sits, and how high.</summary>
    public const float MuzzleAhead = 3.3f;

    public const float MuzzleUp = 0.8f;

    /// <summary>#4523: the server lets a shot through this much (seconds) before the weapon's cooldown has run out. The
    /// client repeats a held trigger once per cooldown by its own clock, and the server reads the presses once per tick:
    /// at 15 ticks a second half a second is 7.5 ticks, so every other press came 7 ticks (0.47 s) after the one before and
    /// was swallowed — one shot a second instead of two. The slack is one tick at the slowest recommended rate (10 a
    /// second) plus a little network jitter. A press let through early starts its cooldown at the time the weapon was
    /// due, not at the press, so the rate over time stays at one shot per cooldown.</summary>
    public const float CooldownSlack = 0.15f;

    /// <summary>#4523: the shortest free beam (blocks), for a barrel that pokes into a wall — the client always gets a
    /// beam with a direction.</summary>
    public const float MinFreeBeam = 0.5f;

    /// <summary>The barrel's tip of a vehicle whose seat is at <paramref name="seat"/> and which heads
    /// <paramref name="yawDegrees"/> (0 = +Z, 90 = +X).</summary>
    public static Vector3f Muzzle(Vector3f seat, float yawDegrees)
    {
        double yaw = yawDegrees * Math.PI / 180.0;
        return new Vector3f(
            seat.X + (float)Math.Sin(yaw) * MuzzleAhead,
            seat.Y + MuzzleUp,
            seat.Z + (float)Math.Cos(yaw) * MuzzleAhead);
    }

    /// <summary>When the weapon is ready again after a shot let through at <paramref name="now"/>: one cooldown after the
    /// press, or after the time it was due (<paramref name="readyAt"/>) when the press came early inside
    /// <see cref="CooldownSlack"/>.</summary>
    public static double NextReadyAt(double now, double readyAt, float cooldownSeconds)
        => Math.Max(now, readyAt) + Math.Max(0f, cooldownSeconds);

    /// <summary>Whether a target at the horizontal offset (<paramref name="dx"/>, <paramref name="dz"/>) from the vehicle is in
    /// front of a vehicle heading <paramref name="yawDegrees"/> (0 = +Z, 90 = +X, the game's yaw): ahead of it, and inside
    /// the cone or within <see cref="CloseSideways"/> of the heading line.</summary>
    public static bool InFront(float yawDegrees, float dx, float dz)
    {
        double yaw = yawDegrees * Math.PI / 180.0;
        double fx = Math.Sin(yaw), fz = Math.Cos(yaw);
        double ahead = dx * fx + dz * fz;
        if (ahead <= 0.0)
        {
            return false;
        }

        double sideways = Math.Abs(dx * fz - dz * fx);
        if (sideways <= CloseSideways)
        {
            return true;
        }

        return Math.Atan2(sideways, ahead) <= ConeHalfAngleDegrees * Math.PI / 180.0;
    }

    /// <summary>The cell charge one shot costs: the weapon's <c>energyPerUse</c>, or nothing where energy is free (a world
    /// whose crafting costs nothing, instant build) or the vehicle has no cell at all.</summary>
    public static float ShotCost(ToolProperties weapon, bool free, bool hasCell)
        => free || !hasCell ? 0f : Math.Max(0f, weapon.EnergyPerUse);

    /// <summary>The tracer colour (0xRRGGBB) of the weapon's shot: its FX colour, else <see cref="DefaultTracerRgb"/>.</summary>
    public static int TracerRgb(ToolProperties weapon)
    {
        if (!HeldModelPart.TryParseColor(weapon.Fx?.Color, out float r, out float g, out float b))
        {
            return DefaultTracerRgb;
        }

        return ((int)Math.Round(r * 255f) << 16) | ((int)Math.Round(g * 255f) << 8) | (int)Math.Round(b * 255f);
    }
}
