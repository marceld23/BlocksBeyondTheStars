// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4806: the hand list of a structure template, loaded from <c>data/structure_trims/&lt;template key&gt;.json</c>: what the look of a
/// refined world must leave alone on it, and the cells it cannot find by rule (the curve of a dome, the hem of a robe). Everything is
/// optional; a template without a file is refined by rule alone. The files are written by scripts under <c>tools/landmarks/</c>. The
/// template itself stays as it is, so worlds from before keep it bit for bit.
/// </summary>
public sealed class StructureTrim
{
    /// <summary>At most this many cells in one list.</summary>
    public const int MaxCells = 6000;

    /// <summary>What a cell's <see cref="StructureTrimCell.Expect"/> says for a cell that must be free: the entry adds a part.</summary>
    public const string FreeCell = "air";

    /// <summary>The names of the box sides in <see cref="Joints"/>, in the order of the up faces.</summary>
    public static readonly string[] SideNames = { "+y", "-y", "+x", "-x", "+z", "-z" };

    /// <summary>Set from the file name on load.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>The profile that refines this template instead of its kind's; empty = its kind's.</summary>
    public string Profile { get; set; } = string.Empty;

    /// <summary>No rules at all on this template: only the cells listed here.</summary>
    public bool Off { get; set; }

    /// <summary>Sides of the box (<see cref="SideNames"/>) where another part joins: nothing is cut toward them.</summary>
    public List<string> Joints { get; set; } = new();

    /// <summary>Boxes (x0, y0, z0, x1, y1, z1, inclusive) no rule touches: a dial, a face, a flag.</summary>
    public List<List<int>> Masks { get; set; } = new();

    public List<StructureTrimCell> Cells { get; set; } = new();
}

/// <summary>One cell set by hand, in the coordinates of the unturned template.</summary>
public sealed class StructureTrimCell
{
    public int X { get; set; }

    public int Y { get; set; }

    public int Z { get; set; }

    /// <summary>The block that must stand here (a key, or <see cref="StructureTrim.FreeCell"/> for an added part). When another one
    /// does, the entry is skipped, so a later change of the template never breaks a list. Empty = any block.</summary>
    public string Expect { get; set; } = string.Empty;

    /// <summary>The form index (<see cref="World.BlockShape"/>); 0 = a plain cube.</summary>
    public int Form { get; set; }

    /// <summary>The yaw of <see cref="Form"/> (0 to 3).</summary>
    public int Yaw { get; set; }

    /// <summary>The face the form's up side points to (<see cref="World.ShapeCode"/>, 0 = up).</summary>
    public int Up { get; set; }

    /// <summary>The block key; null keeps the block. An added part always names one.</summary>
    public string? Block { get; set; }

    /// <summary>The dye (0xRRGGBB); null keeps the block's.</summary>
    public int? Tint { get; set; }

    public int PackedShape() => World.ShapeCode.Pack(Form, Yaw, Up);
}
