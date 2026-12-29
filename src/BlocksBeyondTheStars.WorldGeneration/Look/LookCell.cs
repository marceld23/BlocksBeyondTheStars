// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>What a cell of the look is. The order of <see cref="LookPlan"/>'s limits goes by kind.</summary>
internal enum LookKind : byte
{
    Edge,
    Fill,
    Upright,
    Under,
    Awning,
    Canopy,
    Coping,
    Battlement,
    Band,
    SecondBand,
    Sill,
    Strut,
    Tip,
    Part,
    Base,
    Hand,
}

/// <summary>One cell of the look: what must stand there, and what it becomes.</summary>
internal sealed class LookCell
{
    public LookCell(int index, LookKind kind, int group, ushort expect, ushort block, int shape, int stand)
        => (Index, Kind, Group, Expect, Block, Shape, Stand) = (index, kind, group, expect, block, shape, stand);

    public int Index { get; }

    public LookKind Kind { get; }

    /// <summary>The run, row or group it belongs to: a limit drops a whole one or none.</summary>
    public int Group { get; }

    /// <summary>The block of the intact building; 0 = the cell is free and the look adds one.</summary>
    public ushort Expect { get; }

    /// <summary>The form the intact building has there.</summary>
    public int ExpectShape { get; init; }

    public ushort Block { get; }

    public int Shape { get; }

    /// <summary>The sides (bits, order of <see cref="HullEdgeForms.Sides"/>) where a block must still stand.</summary>
    public int Stand { get; }

    /// <summary>The cell whose dye and glow it takes when it is laid; -1 = it keeps its own.</summary>
    public int Source { get; init; } = -1;

    /// <summary>The dye it gets; null = none of its own.</summary>
    public int? Dye { get; init; }

    public bool Added => Expect == 0;
}
