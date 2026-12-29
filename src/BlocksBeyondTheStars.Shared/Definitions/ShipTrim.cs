// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4762: the trim of a hull, loaded from <c>data/ship_trims/&lt;key&gt;.json</c>: forms (sloped edges, gun barrels), dye
/// (the dark belly line, the accent stripe) and a few small parts, laid over the unchanged layout when the hull is built
/// (see docs/developer/SHIP_TRIMS.md). The layout stays the reference for the air, the walkway and every save. The files are
/// written by <c>tools/ships/gen_ship_trims.py</c>.
/// <para>The key names the hull: a ship type's key (<c>starter</c> for the box ship), or the key of a layout that is no ship
/// type of its own (the Guardian commander's drone).</para>
/// </summary>
public sealed class ShipTrim
{
    /// <summary>Set from the file name on load.</summary>
    public string Key { get; set; } = string.Empty;

    public List<ShipTrimCell> Cells { get; set; } = new();
}

/// <summary>One trimmed cell in layout coordinates. Everything that is left out keeps what the hull has there.</summary>
public sealed class ShipTrimCell
{
    public int X { get; set; }

    public int Y { get; set; }

    public int Z { get; set; }

    /// <summary>The form index (<see cref="World.BlockShape"/>); null keeps the hull's.</summary>
    public int? Form { get; set; }

    /// <summary>The yaw of <see cref="Form"/> (0 to 3).</summary>
    public int Yaw { get; set; }

    /// <summary>The face the form's up side points to (<see cref="World.ShapeCode"/>, 0 = up).</summary>
    public int Up { get; set; }

    /// <summary>The block key; null keeps the hull's block. A <see cref="Part"/> always names one.</summary>
    public string? Block { get; set; }

    /// <summary>The dye (0xRRGGBB); null keeps the hull's.</summary>
    public int? Tint { get; set; }

    /// <summary>The glow (0xRRGGBB); null keeps the hull's.</summary>
    public int? Glow { get; set; }

    /// <summary>A small part (#4765) that fills a cell the plain hull leaves empty. It is no hull: it does not hold air, it is
    /// not laid where a player built beside it, and a hull without it is whole.</summary>
    public bool Part { get; set; }

    /// <summary>The packed form, or null when the cell keeps the hull's.</summary>
    public int? PackedShape() => Form is { } form ? World.ShapeCode.Pack(form, Yaw, Up) : null;
}
