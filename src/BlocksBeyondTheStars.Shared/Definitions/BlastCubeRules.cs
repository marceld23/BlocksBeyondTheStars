// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4096–#4100: the Blast Cube's fixed rules, shared by the server (which arms, counts down and carves) and the client
/// (which blinks, beeps and draws the blast). The tunable numbers are the block's <see cref="BlastProperties"/>.
/// </summary>
public static class BlastCubeRules
{
    /// <summary>The block (and the item that places it).</summary>
    public const string BlockKey = "blast_cube";

    /// <summary>The <c>WorldFx</c> kind of an armed cube: X/Y/Z the cube's centre, <c>Strength</c> the seconds until it
    /// goes off. The client blinks and beeps at the cube until then, or until the cube is gone (defused).</summary>
    public const string ArmFx = "blast_cube_arm";

    /// <summary>The <c>WorldFx</c> kind of the blast: X/Y/Z the crater's centre, <c>Strength</c> the crater radius.
    /// <c>Radius</c> stays 0 — a Blast Cube never pushes a player.</summary>
    public const string BlastFx = "blast_cube_blast";

    /// <summary>The detonator's beep (<c>Resources/audio</c>).</summary>
    public const string BeepCue = "blast_cube_beep";

    /// <summary>The blast's sound — the terrain blaster's.</summary>
    public const string BlastCue = "terrain_blast";

    /// <summary>#4097: at most this many cubes go off per second in one world; the rest wait their turn. Every removed
    /// cell is one block message to every player of the world, so an unbounded chain would flood a small server.</summary>
    public const int MaxBlastsPerSecond = 8;

    /// <summary>The largest crater the data may ask for (radius 4 = 257 cells).</summary>
    public const int MaxRadius = 4;

    /// <summary>
    /// #4098: whether the <paramref name="index"/>-th removed cell of a crater (0-based) yields its drop at
    /// <paramref name="share"/> — an even pick (an error accumulator), so a share of 0.34 takes every third cell and a
    /// crater's yield is the same every time.
    /// </summary>
    public static bool TakesLoot(int index, float share)
    {
        if (share <= 0f || index < 0)
        {
            return false;
        }

        return (int)System.Math.Floor((index + 1) * (double)share) > (int)System.Math.Floor(index * (double)share);
    }

    /// <summary>The countdown's beep interval at <paramref name="secondsLeft"/>: a beep every half second, quickening to a
    /// tenth of a second over the last second — the client's rhythm, kept here so it can be tested.</summary>
    public static float BeepInterval(float secondsLeft)
    {
        if (secondsLeft <= 1f)
        {
            return 0.1f + (0.15f * System.Math.Max(0f, secondsLeft));
        }

        return secondsLeft <= 2f ? 0.25f : 0.5f;
    }
}
