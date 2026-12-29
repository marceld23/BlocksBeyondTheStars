// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>What the look may do with a block, read once per content.</summary>
internal sealed class LookBlocks
{
    /// <summary>A plain cube closes a side.</summary>
    public const byte Full = 1;

    /// <summary>May take a form.</summary>
    public const byte Material = 2;

    public const byte Glass = 4;

    /// <summary>Iron or steel: takes the dark base.</summary>
    public const byte Plating = 8;

    /// <summary>A trunk shows its rings on a slope: an eave of it takes the block of the roof course above.</summary>
    public const byte Log = 16;

    private static readonly ConditionalWeakTable<GameContent, LookBlocks> Known = new();

    private static readonly HashSet<string> Logs = new(StringComparer.Ordinal)
    {
        "wood_log", "wood_log_b", "giant_log", "tainted_log", "fifi_stem", "paul_stem",
    };

    /// <summary>Shapeable blocks that keep their cube although they close a side: loose ground, and what carries a picture.</summary>
    private static readonly HashSet<string> CubesOnly = new(StringComparer.Ordinal)
    {
        "dirt", "sand", "mud", "grass", "snow", "salt", "mycelium", "alien_grass", "ash", "scree", "peat", "black_sand", "red_sand",
        "tainted_soil", "tainted_subsoil", "chime_moss", "scrap_pile", "scrap_metal", "dripstone", "burger_lettuce", "burger_tomato",
    };

    /// <summary>Shapeable blocks that are no wall: panes, furniture, props and carvings. What touches one keeps its cube.</summary>
    private static readonly HashSet<string> NoWall = new(StringComparer.Ordinal)
    {
        "glass", "glass_clear", "cushion", "mine_track", "mine_cart", "rune_stone", "glyph_stone", "glyph_stone_band", "carved_obsidian",
        "maze_stone_carved",
    };

    /// <summary>Full cubes that are not shapeable but close a side like a wall, beside the ores.</summary>
    private static readonly HashSet<string> OtherCubes = new(StringComparer.Ordinal) { "crystal", "bedrock", "bridge_deck", "core_pillar" };

    private static readonly HashSet<string> PlatingKeys = new(StringComparer.Ordinal)
    {
        "iron_wall", "steel_wall", "steel_floor", "metal_panel", "insulated_wall", "iron_block", "aluminium_block", "titanium_block",
    };

    private readonly byte[] _flags;

    private LookBlocks(GameContent content)
    {
        int last = 0;
        foreach (var block in content.Blocks.Values)
        {
            last = Math.Max(last, block.NumericId.Value);
        }

        _flags = new byte[last + 1];
        foreach (var block in content.Blocks.Values)
        {
            _flags[block.NumericId.Value] = FlagsOf(block);
        }
    }

    public static LookBlocks For(GameContent content) => Known.GetValue(content, c => new LookBlocks(c));

    public byte this[ushort block] => block < _flags.Length ? _flags[block] : (byte)0;

    public bool Is(ushort block, byte flag) => block < _flags.Length && (_flags[block] & flag) != 0;

    private static byte FlagsOf(BlockDefinition block)
    {
        string key = block.Key;
        if (key.StartsWith("glass", StringComparison.Ordinal))
        {
            return Glass;
        }

        bool wall = block.Shapeable && !NoWall.Contains(key);
        int flags = wall || OtherCubes.Contains(key) || (block.Solid && block.Category == "ore") || IsCubeLamp(block) ? Full : 0;
        flags |= wall && !Logs.Contains(key) && !CubesOnly.Contains(key) ? Material : 0;
        flags |= PlatingKeys.Contains(key) ? Plating : 0;
        flags |= Logs.Contains(key) ? Log : 0;
        return (byte)flags;
    }

    /// <summary>A lamp sunk into a wall or roof is a wall; a slim one (a torch, a table lamp) is not solid and hangs on it.</summary>
    private static bool IsCubeLamp(BlockDefinition block)
        => block.Solid && (block.Key.StartsWith("light_", StringComparison.Ordinal) || block.Key.StartsWith("strip_light_", StringComparison.Ordinal));
}
