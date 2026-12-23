// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The light switch (#4587): a slim block on the wall that turns the lamps its builder picked on and off — without a
/// conduit. The rules both sides read: which blocks it can switch, how far it reaches and how many lamps it holds. The
/// switch itself has no on/off state; the lamps decide (one of them is lit → all go dark, else all light up), so a lamp that
/// hangs on two switches or was switched some other way never gets out of step.
/// </summary>
public static class LightSwitchRules
{
    /// <summary>The switch's block and item key.</summary>
    public const string BlockKey = "light_switch";

    /// <summary>How many lamps one switch holds.</summary>
    public const int MaxLamps = 16;

    /// <summary>How far from the switch a lamp may be (blocks, cell to cell).</summary>
    public const int Range = 16;

    /// <summary>How many lamps the list names at most: the picked ones first, then the nearest others.</summary>
    public const int MaxListed = 64;

    /// <summary>A switch answers one press per this many seconds, so nobody can flood a world with lamp swaps.</summary>
    public const double FlipSeconds = 0.25;

    /// <summary>Whether a block is a lamp the switch works: a light with an unlit twin, lit or unlit. A failing lamp of a
    /// wreck and a light without a twin (the beam block, a festival lantern) are not.</summary>
    public static bool IsSwitchable(GameContent content, BlockDefinition? def) => def is not null && TwinOf(content, def) is not null;

    /// <summary>Whether a switchable lamp block is its lit twin.</summary>
    public static bool IsLit(BlockDefinition def) => def.Category == "light";

    /// <summary>The other twin of a lamp (lit → unlit, unlit → lit), or null for a block that is no switchable lamp. A
    /// switched-off fire or force field carries the same suffix, but its lit block is no light.</summary>
    public static BlockDefinition? TwinOf(GameContent content, BlockDefinition def)
    {
        if (IsLit(def))
        {
            return content.GetBlock(CrystalNetRules.LightOffKey(def.Key));
        }

        return CrystalNetRules.IsLightOffKey(def.Key) && content.GetBlock(CrystalNetRules.LightOnKey(def.Key)) is { } lit && IsLit(lit)
            ? lit
            : null;
    }

    /// <summary>Whether a lamp <paramref name="dx"/>, <paramref name="dy"/>, <paramref name="dz"/> cells away is in reach of
    /// the switch.</summary>
    public static bool InRange(int dx, int dy, int dz) => ((long)dx * dx) + ((long)dy * dy) + ((long)dz * dz) <= (long)Range * Range;
}
