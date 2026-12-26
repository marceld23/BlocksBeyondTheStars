// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// The growth forms of terrain generation 62: plants of which ONE block is a whole bundle — a crystal group, a ball plant, a
/// thick grass tuft, a finger coral, and two that hang: the ledge vine beside a rock face, the blossom vine under a crown. What
/// server, world generation and client must agree on about them stands here, as pure functions: which blocks they are, which way
/// and how far the bundle in a cell reaches, and how long it takes to come back.
/// <para>
/// The height is one of <see cref="Steps"/> values per form, taken from the cell: the client builds one mesh per step, so the
/// body, the far picture and every graphics tier show the same plant, and nothing about it is stored or sent.
/// </para>
/// </summary>
public static class GrowthForms
{
    /// <summary>The crystal group: one big cut stone, small ones at its foot. A mineral: never toxic, never food.</summary>
    public const string PrismClusterKey = "flora_prismcluster";

    /// <summary>The ball plant: stalks with one or two big heads made of many small balls.</summary>
    public const string OrbClusterKey = "flora_orbcluster";

    /// <summary>The thick grass tuft.</summary>
    public const string BigTuftKey = "flora_bigtuft";

    /// <summary>The ledge vine: thin leafy strands close to a rock face. Every cell holds on to the solid block BESIDE it, never to
    /// the vine above, so cutting one cell drops no other.</summary>
    public const string LedgeVineKey = "flora_ledgevine";

    /// <summary>The finger coral: thick round fingers, on warm shores, on the sea floor and beside lava. Grows like a stone: never
    /// toxic, never food.</summary>
    public const string FingerCoralKey = "flora_fingercoral";

    /// <summary>The blossom vine: one strand of small blossoms under a tree crown.</summary>
    public const string BlossomVineKey = "flora_blossomvine";

    /// <summary>Every growth form, in the order they stand in the flora catalog.</summary>
    public static readonly IReadOnlyList<string> Keys = new[]
    {
        PrismClusterKey, OrbClusterKey, BigTuftKey, LedgeVineKey, FingerCoralKey, BlossomVineKey,
    };

    /// <summary>The number of heights a form comes in.</summary>
    public const int Steps = 4;

    /// <summary>The most bundles one heart of a plant group may hold, its rim included.</summary>
    public const int MaxBundles = 11;

    /// <summary>Seconds a picked crystal group or coral takes to come back — twenty times a plant's half minute, or crystal and salt
    /// lying at the player's feet would be worth nothing.</summary>
    public const double MineralRegrowSeconds = 600.0;

    /// <summary>Seconds a picked blossom vine takes to come back, as long as a tree's fruit: it gives a berry as well.</summary>
    public const double BlossomRegrowSeconds = 120.0;

    /// <summary>How long a growth form with a pace of its own takes to come back; 0 = as long as any other plant.</summary>
    public static double RegrowSeconds(string blockKey)
        => IsMineral(blockKey) ? MineralRegrowSeconds : blockKey is BlossomVineKey ? BlossomRegrowSeconds : 0.0;

    /// <summary>Whether a block is one of the growth forms.</summary>
    public static bool IsGrowthForm(string blockKey) => IndexOf(blockKey) >= 0;

    /// <summary>Whether a growth form is a stone or a coral and no plant: it is neither edible nor toxic, no gatherer picks it, and
    /// it comes back after <see cref="MineralRegrowSeconds"/>.</summary>
    public static bool IsMineral(string blockKey) => blockKey is PrismClusterKey or FingerCoralKey;

    /// <summary>Whether a form is a heart of its own in the middle of a plant group, drawn by a world's shares. The others follow
    /// rules of their own: the coral at the sea and beside lava, the vines before walls and under crowns.</summary>
    public static bool DrawsHearts(string blockKey) => blockKey is PrismClusterKey or OrbClusterKey or BigTuftKey;

    /// <summary>Whether a growth form hangs: its <see cref="Height"/> is then the length drawn DOWNWARD from the top of its cell. The
    /// others stand and reach upward from the bottom of theirs.</summary>
    public static bool Hangs(string blockKey) => blockKey is LedgeVineKey or BlossomVineKey;

    /// <summary>The lowest and the highest bundle of a form in blocks (for a hanging form its shortest and longest strand); (0, 0)
    /// for every other block.</summary>
    public static (float Min, float Max) HeightRange(string blockKey) => IndexOf(blockKey) switch
    {
        0 => (0.95f, 1.45f), // below a standing player's eye (1.6), so the camera of one who walks through ends up inside no stone
        1 => (0.6f, 1.1f),
        2 => (0.7f, 1.1f),
        3 => (1f, 1f), // the whole cell, so that cells below each other join into one strand
        4 => (0.5f, 1.1f),
        5 => (0.9f, 1.7f),
        _ => (0f, 0f),
    };

    /// <summary>Which of the <see cref="Steps"/> heights the bundle in a cell has. Takes the world's canonical cell (x and z wrapped
    /// into the world), as <see cref="FloraTints.RainbowAt"/> does.</summary>
    public static int StepAt(string blockKey, int x, int y, int z)
    {
        unchecked
        {
            ulong h = ((ulong)(uint)x * 0x9E3779B97F4A7C15UL) ^ ((ulong)(uint)y * 0xC2B2AE3D27D4EB4FUL)
                ^ ((ulong)(uint)z * 0x165667B19E3779F9UL) ^ ((ulong)(uint)(IndexOf(blockKey) + 1) * 0xD6E8FEB86659FD93UL);
            return StableHashing.Index(StableHashing.Mix64(h), Steps);
        }
    }

    /// <summary>The height in blocks of one of a form's steps (clamped into 0..<see cref="Steps"/> − 1).</summary>
    public static float HeightOfStep(string blockKey, int step)
    {
        var (min, max) = HeightRange(blockKey);
        return min + ((max - min) * Math.Clamp(step, 0, Steps - 1) / (Steps - 1));
    }

    /// <summary>The height in blocks of the bundle in a cell (0 for a block that is no growth form) — always exactly one of
    /// <see cref="HeightOfStep"/>'s values.</summary>
    public static float Height(string blockKey, int x, int y, int z)
        => IsGrowthForm(blockKey) ? HeightOfStep(blockKey, StepAt(blockKey, x, y, z)) : 0f;

    private static int IndexOf(string blockKey) => blockKey switch
    {
        PrismClusterKey => 0,
        OrbClusterKey => 1,
        BigTuftKey => 2,
        LedgeVineKey => 3,
        FingerCoralKey => 4,
        BlossomVineKey => 5,
        _ => -1,
    };
}
