// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>One cell of a <see cref="VehicleDesign"/>: the block's key and its dye. <c>default</c> (a null key) is an
/// empty cell.</summary>
public readonly struct VehicleDesignCell
{
    public VehicleDesignCell(string key, int tint = 0, int glow = 0)
    {
        Key = key;
        Tint = tint;
        Glow = glow;
    }

    /// <summary>The block key, null for an empty cell.</summary>
    public string? Key { get; }

    /// <summary>The cell's dye (the world's block modifier), 0 = undyed.</summary>
    public int Tint { get; }

    /// <summary>The cell's glow paint (the world's block modifier), 0 = none.</summary>
    public int Glow { get; }

    public bool IsEmpty => string.IsNullOrEmpty(Key);
}

/// <summary>
/// A player's own speeder or boat, built from blocks at a vehicle workshop (#4260): the build box, its place in the world
/// and the text code a design is stored and sent as. Pure data, shared by the server (which reads the box, validates it
/// and stores the code in the player record) and the client (which draws the box frame and meshes the code).
/// <para>
/// <b>The box</b> is <see cref="Width"/> × <see cref="Height"/> × <see cref="Length"/> cells in the vehicle's own axes:
/// x across (0 = port … 2 = starboard), y up, z from the stern (0) to the bow (4) — the axes of the hand-authored designs
/// (<c>VehicleVoxels</c>), one layer higher. It stands BEHIND the workshop block: the stern row touches the block's back,
/// the bow points away from it, the bottom layer is level with the block (<see cref="BoxCell"/>).
/// </para>
/// <para>
/// <b>The code</b> is <c>1;key~tint~glow,key,…;cells</c>: a version, the list of distinct materials (tint and glow left
/// out when 0), and one symbol per cell in <see cref="Index"/> order — <c>.</c> for empty, else the material's letter.
/// Block KEYS, not numeric ids, so a later change of the block set needs no remap; a key the content no longer has is
/// simply not drawn.
/// </para>
/// </summary>
public static class VehicleDesign
{
    /// <summary>The block that marks a build box.</summary>
    public const string WorkshopBlock = "vehicle_workshop";

    public const int Width = 3;
    public const int Height = 3;
    public const int Length = 5;
    public const int CellCount = Width * Height * Length;

    /// <summary>The fewest blocks a design may have — fewer is a couple of loose blocks, not a vehicle.</summary>
    public const int MinBlocks = 6;

    /// <summary>The vehicle kinds a design can be built for (the items' <c>vehicle.kind</c>).</summary>
    public const string SpeederKind = "speeder";
    public const string BoatKind = "boat";

    /// <summary>The longest code <see cref="TryDecode"/> looks at — far above anything <see cref="Encode"/> writes.</summary>
    public const int MaxCodeLength = 4096;

    private const string Version = "1";
    private const string Symbols = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const char EmptySymbol = '.';

    /// <summary><see cref="BoatKind"/> for the boat, <see cref="SpeederKind"/> for everything else (an empty kind is a
    /// speeder, as on the vehicle records).</summary>
    public static string NormalizeKind(string? kind) => kind == BoatKind ? BoatKind : SpeederKind;

    /// <summary>#4504: whether a workshop design applies to vehicles of <paramref name="kind"/> at all — only the plain
    /// speeder (also an empty kind, an old record) and the boat. A vehicle with an authored look of its own (the Guardian
    /// speeder) keeps it: no design is stored on it and none is drawn.</summary>
    public static bool Designable(string? kind) => string.IsNullOrEmpty(kind) || kind == SpeederKind || kind == BoatKind;

    /// <summary>The flat index of the cell (x, y, z).</summary>
    public static int Index(int x, int y, int z) => x + Width * (y + Height * z);

    /// <summary>Whether (x, y, z) lies in the box.</summary>
    public static bool InBox(int x, int y, int z)
        => x >= 0 && x < Width && y >= 0 && y < Height && z >= 0 && z < Length;

    /// <summary>The driver's place: the two cells above the middle of the floor. They stay empty — the driver sits
    /// there, on the vehicle's root.</summary>
    public static bool IsSeat(int x, int y, int z) => x == 1 && z == 2 && y >= 1;

    /// <summary>The floor cell under the seat. It must be filled, so the driver sits on something.</summary>
    public static bool IsSeatFloor(int x, int y, int z) => x == 1 && y == 0 && z == 2;

    /// <summary>
    /// The world cell of the box cell (x, y, z) for a workshop block at (<paramref name="wx"/>, <paramref name="wy"/>,
    /// <paramref name="wz"/>) whose front is <paramref name="frontFace"/> (<c>CubeFacing</c>: 2 = +X, 3 = −X, 4 = +Z,
    /// 5 = −Z; anything else reads as −Z). The bow looks away from the front; x grows to the right of someone looking
    /// from the stern to the bow, so the design keeps its left and right when it drives.
    /// </summary>
    public static (int X, int Y, int Z) BoxCell(int wx, int wy, int wz, int frontFace, int x, int y, int z)
    {
        Axes(frontFace, out int bx, out int bz, out int rx, out int rz);
        int along = 1 + z;
        int across = x - 1;
        return (wx + bx * along + rx * across, wy + y, wz + bz * along + rz * across);
    }

    /// <summary>The box's bow direction (<paramref name="bx"/>, <paramref name="bz"/>) and its right-hand direction
    /// (<paramref name="rx"/>, <paramref name="rz"/>) for a workshop whose front is <paramref name="frontFace"/>.</summary>
    public static void Axes(int frontFace, out int bx, out int bz, out int rx, out int rz)
    {
        switch (frontFace)
        {
            case 2: bx = -1; bz = 0; break;  // front +X → the box lies toward −X
            case 3: bx = 1; bz = 0; break;   // front −X → toward +X
            case 4: bx = 0; bz = -1; break;  // front +Z → toward −Z
            default: bx = 0; bz = 1; break;  // front −Z (or none stored) → toward +Z
        }

        // The right of a heading (bx, bz) in the game's left-handed, y-up axes: forward +Z has +X on its right.
        rx = bz;
        rz = -bx;
    }

    /// <summary>The box as a world-axis box: its lowest cell <paramref name="min"/> and its size in cells
    /// (<paramref name="sizeX"/> and <paramref name="sizeZ"/> swap with the workshop's front; the height never does).</summary>
    public static void BoxBounds(int wx, int wy, int wz, int frontFace, out (int X, int Y, int Z) min, out int sizeX, out int sizeZ)
    {
        var a = BoxCell(wx, wy, wz, frontFace, 0, 0, 0);
        var b = BoxCell(wx, wy, wz, frontFace, Width - 1, 0, Length - 1);
        min = (System.Math.Min(a.X, b.X), wy, System.Math.Min(a.Z, b.Z));
        sizeX = System.Math.Abs(a.X - b.X) + 1;
        sizeZ = System.Math.Abs(a.Z - b.Z) + 1;
    }

    /// <summary>The number of filled cells.</summary>
    public static int BlockCount(IReadOnlyList<VehicleDesignCell> cells)
    {
        int n = 0;
        for (int i = 0; i < cells.Count; i++)
        {
            if (!cells[i].IsEmpty)
            {
                n++;
            }
        }

        return n;
    }

    /// <summary>The code of <paramref name="cells"/> (<see cref="CellCount"/> entries in <see cref="Index"/> order), or
    /// an empty string when they are not a full box, hold nothing, or use more materials than there are symbols.</summary>
    public static string Encode(IReadOnlyList<VehicleDesignCell> cells)
    {
        if (cells.Count != CellCount)
        {
            return string.Empty;
        }

        var palette = new List<string>();
        var symbols = new StringBuilder(CellCount);
        foreach (var cell in cells)
        {
            if (cell.IsEmpty)
            {
                symbols.Append(EmptySymbol);
                continue;
            }

            if (!IsValidKey(cell.Key!))
            {
                return string.Empty;
            }

            string entry = PaletteEntry(cell);
            int at = palette.IndexOf(entry);
            if (at < 0)
            {
                at = palette.Count;
                palette.Add(entry);
            }

            if (at >= Symbols.Length)
            {
                return string.Empty;
            }

            symbols.Append(Symbols[at]);
        }

        return palette.Count == 0 ? string.Empty : Version + ";" + string.Join(",", palette) + ";" + symbols;
    }

    /// <summary>Reads a code back into its <see cref="CellCount"/> cells. False (and an all-empty box) for anything that
    /// is not a well-formed code — the caller then shows the standard design.</summary>
    public static bool TryDecode(string? code, out VehicleDesignCell[] cells)
    {
        cells = new VehicleDesignCell[CellCount];
        if (string.IsNullOrEmpty(code) || code!.Length > MaxCodeLength)
        {
            return false;
        }

        string[] parts = code.Split(';');
        if (parts.Length != 3 || parts[0] != Version || parts[2].Length != CellCount)
        {
            return false;
        }

        string[] entries = parts[1].Split(',');
        var palette = new VehicleDesignCell[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            if (!TryParseEntry(entries[i], out palette[i]))
            {
                return false;
            }
        }

        var read = new VehicleDesignCell[CellCount];
        bool any = false;
        for (int i = 0; i < CellCount; i++)
        {
            char symbol = parts[2][i];
            if (symbol == EmptySymbol)
            {
                continue;
            }

            int at = Symbols.IndexOf(symbol);
            if (at < 0 || at >= palette.Length)
            {
                return false;
            }

            read[i] = palette[at];
            any = true;
        }

        if (!any)
        {
            return false;
        }

        cells = read;
        return true;
    }

    private static string PaletteEntry(VehicleDesignCell cell)
    {
        if (cell.Tint == 0 && cell.Glow == 0)
        {
            return cell.Key!;
        }

        string tint = cell.Tint.ToString(CultureInfo.InvariantCulture);
        return cell.Glow == 0
            ? cell.Key + "~" + tint
            : cell.Key + "~" + tint + "~" + cell.Glow.ToString(CultureInfo.InvariantCulture);
    }

    private static bool TryParseEntry(string entry, out VehicleDesignCell cell)
    {
        cell = default;
        string[] fields = entry.Split('~');
        if (fields.Length > 3 || !IsValidKey(fields[0]))
        {
            return false;
        }

        int tint = 0;
        int glow = 0;
        if (fields.Length > 1 && !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out tint))
        {
            return false;
        }

        if (fields.Length > 2 && !int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out glow))
        {
            return false;
        }

        cell = new VehicleDesignCell(fields[0], tint, glow);
        return true;
    }

    /// <summary>A block key as the data files write them: lower-case letters, digits and underscores.</summary>
    private static bool IsValidKey(string key)
    {
        if (key.Length == 0 || key.Length > 64)
        {
            return false;
        }

        foreach (char c in key)
        {
            if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_'))
            {
                return false;
            }
        }

        return true;
    }
}
