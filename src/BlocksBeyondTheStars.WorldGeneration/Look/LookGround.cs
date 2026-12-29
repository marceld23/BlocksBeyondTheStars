// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>What lies below a structure. The floor is the row of the ground blocks a visitor walks ON; what is below it is rock and
/// never open.</summary>
internal readonly struct LookGround
{
    private readonly sbyte[]? _floors;
    private readonly int _width;
    private readonly int _length;
    private readonly int _row;

    private LookGround(bool grounded, int row, sbyte[]? floors, int width, int length)
        => (Grounded, _row, _floors, _width, _length) = (grounded, row, floors, width, length);

    /// <summary>Nothing below: a station, a bridge — open on all sides.</summary>
    public static LookGround Free => default;

    /// <summary>Whether the structure stands on ground.</summary>
    public bool Grounded { get; }

    /// <summary>One floor row for the whole box (a landmark's ground row, 0 for a camp or a hall).</summary>
    public static LookGround Row(int groundRow) => new(true, groundRow, null, 0, 0);

    /// <summary>The floor row of every column (<c>x * length + z</c>, -1 = a column the structure does not own), as
    /// <see cref="SettlementStructure.ColumnFloors"/>.</summary>
    public static LookGround Columns(sbyte[] floors, int width, int length) => new(true, 0, floors, width, length);

    /// <summary>The floor row of a column, -1 where there is none.</summary>
    public int FloorAt(int x, int z)
        => !Grounded ? -1 : _floors is null ? _row : x < 0 || z < 0 || x >= _width || z >= _length ? -1 : _floors[(x * _length) + z];

    /// <summary>Whether the structure owns the column: only there may a cell be added, or the stamp would never write it.</summary>
    public bool Owns(int x, int z) => !Grounded || FloorAt(x, z) >= 0;
}
