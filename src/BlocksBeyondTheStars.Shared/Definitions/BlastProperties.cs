// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4096: the blast numbers of a block that goes off when it is armed — the Blast Cube. Set in <c>data/blocks.json</c>
/// (<c>"blast": { … }</c>) so balancing the crater, the countdown, the chain and the yield needs no code. Null on every
/// other block. The rules that read it live in <c>GameServerBlastCubes.cs</c>; the fixed numbers (the key, the effect
/// kinds, the chain cap) in <see cref="BlastCubeRules"/>.
/// </summary>
public sealed class BlastProperties
{
    /// <summary>The crater: every cell within this many blocks of the cube (a sphere, like the terrain blaster's).</summary>
    public int Radius { get; set; } = 2;

    /// <summary>Seconds from the use key to the blast — the detonator's countdown.</summary>
    public float FuseSeconds { get; set; } = 3f;

    /// <summary>#4097: seconds a cube caught in another cube's crater waits before it goes off on its own.</summary>
    public float ChainSeconds { get; set; } = 0.5f;

    /// <summary>#4098: the share of the removed cells that yields its drop (0..1), picked evenly — every third cell at
    /// 0.34, never a dice roll — and spilled as one pile in the crater.</summary>
    public float LootShare { get; set; } = 0.34f;

    /// <summary>#4098: the hardest blocks the blast removes — a block that needs a tool of a higher tier stays standing.</summary>
    public int MaxToolTier { get; set; } = 1;

    /// <summary>#4099: hostile creatures, machines and bandits within this many blocks of the cube are shoved and dazed.</summary>
    public float ShoveRadius { get; set; } = 3f;

    /// <summary>#4099: how far (blocks) the shockwave shoves a target of body mass 1, away from the cube.</summary>
    public float Shove { get; set; } = 2.5f;

    /// <summary>#4099: seconds a shoved target stays dazed (the shock gloves' daze — it never hurts).</summary>
    public float DazeSeconds { get; set; } = 2f;

    /// <summary>What is wrong with these numbers (empty = fine) — the content validation's check, kept here so the
    /// validator stays one line per block.</summary>
    public List<string> Problems(string blockKey)
    {
        var problems = new List<string>();
        string ctx = $"Block '{blockKey}' blast";
        if (Radius < 1 || Radius > BlastCubeRules.MaxRadius)
        {
            problems.Add($"{ctx}: radius {Radius} must be 1..{BlastCubeRules.MaxRadius}.");
        }

        if (FuseSeconds < 0.5f || FuseSeconds > 30f || ChainSeconds < 0.1f || ChainSeconds > FuseSeconds)
        {
            problems.Add($"{ctx}: fuseSeconds must be 0.5..30 and chainSeconds 0.1..fuseSeconds.");
        }

        if (LootShare < 0f || LootShare > 1f || MaxToolTier < 0)
        {
            problems.Add($"{ctx}: lootShare must be 0..1 and maxToolTier at least 0.");
        }

        if (ShoveRadius < 0f || ShoveRadius > BlastCubeRules.MaxRadius + 4 || Shove < 0f || DazeSeconds < 0f)
        {
            problems.Add($"{ctx}: shoveRadius, shove and dazeSeconds must not be negative (shoveRadius at most radius cap + 4).");
        }

        return problems;
    }
}
