// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// The built-in forms that are drawn from an 8×8×8 bitmap instead of hand-written geometry (#4336): the armchair, the two
/// sofa ends, the stool, the wall shelf, the bookcase, the counter, the planter box and the window frame. Each one is a
/// row of this table — its form index from the built-in reserve (<see cref="ShapeCode.FirstReservedBuiltIn"/>..255,
/// handed out from 255 downward), its name key, whether it is a seat and its bitmap in the player forms' format
/// (<see cref="CustomShape"/>: one char per micro cell, x fastest, then z, then y; <c>0</c> empty, <c>1</c>..<c>5</c> the
/// colour slots main, second, accent, dark, glow). The client draws, collides, softens and icons them on the path the
/// player forms use; to the server they are built-in forms like the chair (crafted, placed and mined by index, never
/// registered). They are NOT player forms: no world's registry holds, sends, stores, edits, wipes or counts them.
/// <para>
/// The bitmaps are written as layers seen from above, so they can be read and reviewed here: one source line per depth
/// row, the BACK row (local +Z — the backrest, the wall a shelf hangs on) first and the FRONT row (local −Z, where a
/// sitter's feet are) last; on each line the eight layers y0 (floor) .. y7 (top) side by side, each eight chars x0..x7
/// left to right as seen from the front; <c>.</c> is empty. Seat tops are at 0.5 (layer y3), like the chair and the bench,
/// so the one sitting pose fits every seat; legs are one micro cell (12.5 cm) thick, like the chair's.
/// </para>
/// <para>
/// To add a form: take the next free index below the lowest one here (and above <see cref="ShapeCode.LastHighCustom"/>),
/// add a <see cref="BlockShape"/> member, a row below, its <c>ui.shape.*</c> name in <c>en.json</c> + <c>de.json</c> and
/// <see cref="Localization.ItemNames.BuiltInShapeKey"/>, a <see cref="BuiltInForms.Options"/> entry, and decide the
/// hand-kept facts (<see cref="FurnitureShapes.IsSeat"/> via the table, <see cref="BlockShapeFacts.CanEnclosePlayer"/>).
/// <c>BuiltInBitmapFormsTests</c> holds the numbering, the box budget and the mirror symmetry.
/// </para>
/// </summary>
public static class BuiltInBitmapForms
{
    /// <summary>One bitmap form: its index, enum name, name key, whether it is a seat and its 8³ bitmap.</summary>
    public sealed class Form
    {
        internal Form(BlockShape shape, string locKey, bool isSeat, string voxels)
        {
            Shape = shape;
            LocKey = locKey;
            IsSeat = isSeat;
            Voxels = voxels;
        }

        /// <summary>The form index (the enum value).</summary>
        public int Index => (int)Shape;

        public BlockShape Shape { get; }

        /// <summary>The <c>ui.shape.*</c> key of its name.</summary>
        public string LocKey { get; }

        /// <summary>True when the form can be sat on (<see cref="FurnitureShapes.IsSeat"/>).</summary>
        public bool IsSeat { get; }

        /// <summary>The 512-char bitmap (<see cref="CustomShape"/> format, colour slots as cell values).</summary>
        public string Voxels { get; }
    }

    private const int Grid = CustomShape.GridLarge;

    //                     y0       y1       y2       y3       y4       y5       y6       y7
    private static readonly string ArmchairVoxels = Layers(
        "........ ........ ........ ........ ........ ........ ........ ........", // z7 back
        "4......4 4......4 11111111 11111111 11111111 11111111 .111111. .111111.", // z6 backrest
        "........ ........ 11111111 11111111 1......1 1......1 ........ ........",
        "........ ........ 11111111 11111111 1......1 1......1 ........ ........",
        "........ ........ 11111111 11111111 1......1 1......1 ........ ........",
        "........ ........ 11111111 11111111 1......1 1......1 ........ ........",
        "4......4 4......4 11111111 11111111 1......1 1......1 ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........"); // z0 front

    // The bench's seat and backrest across the whole width (so benches join on), one armrest at the LEFT end as seen
    // from the front (x0), two bench legs at the open end; the right end is its mirror image.
    private static readonly string SofaLeftVoxels = Layers(
        "........ ........ ........ ........ ........ ........ ........ ........",
        "1.....4. 1.....4. 1.....4. 11111111 11111111 11111111 ........ ........",
        "1....... 1....... 1....... 11111111 1....... 1....... ........ ........",
        "1....... 1....... 1....... 11111111 1....... 1....... ........ ........",
        "1....... 1....... 1....... 11111111 1....... 1....... ........ ........",
        "1....... 1....... 1....... 11111111 1....... 1....... ........ ........",
        "1.....4. 1.....4. 1.....4. 11111111 1....... 1....... ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........");

    private static readonly string StoolVoxels = Layers(
        "........ ........ ........ ........ ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........",
        "..4444.. ........ ........ ...11... ........ ........ ........ ........",
        "..4444.. ...44... ...44... ..1111.. ........ ........ ........ ........",
        "..4444.. ...44... ...44... ..1111.. ........ ........ ........ ........",
        "..4444.. ........ ........ ...11... ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........");

    // Two half-deep boards on the back wall, each on two small dark brackets; the boards span the width, so shelves join.
    private static readonly string ShelfVoxels = Layers(
        "........ ........ .4....4. 11111111 ........ .4....4. 11111111 ........",
        "........ ........ .4....4. 11111111 ........ .4....4. 11111111 ........",
        "........ ........ ........ 11111111 ........ ........ 11111111 ........",
        "........ ........ ........ 11111111 ........ ........ 11111111 ........",
        "........ ........ ........ ........ ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........");

    // Half deep, full height: two side walls, a dark back panel, a dark plinth set back under the bottom board, and three
    // boards (bottom, middle, top) with two 25 cm compartments between them.
    private static readonly string BookcaseVoxels = Layers(
        "14444441 14444441 14444441 14444441 14444441 14444441 14444441 14444441",
        "14444441 11111111 1......1 1......1 11111111 1......1 1......1 11111111",
        "14444441 11111111 1......1 1......1 11111111 1......1 1......1 11111111",
        "1......1 11111111 1......1 1......1 11111111 1......1 1......1 11111111",
        "........ ........ ........ ........ ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........");

    // A full-width body on a dark plinth set back by two cells, under a lighter top that overhangs the body at the front.
    private static readonly string CounterVoxels = Layers(
        "44444444 11111111 11111111 11111111 11111111 11111111 11111111 22222222",
        "44444444 11111111 11111111 11111111 11111111 11111111 11111111 22222222",
        "44444444 11111111 11111111 11111111 11111111 11111111 11111111 22222222",
        "44444444 11111111 11111111 11111111 11111111 11111111 11111111 22222222",
        "44444444 11111111 11111111 11111111 11111111 11111111 11111111 22222222",
        "44444444 11111111 11111111 11111111 11111111 11111111 11111111 22222222",
        "........ 11111111 11111111 11111111 11111111 11111111 11111111 22222222",
        "........ ........ ........ ........ ........ ........ ........ 22222222");

    // A low box over the full width — open at both ends, so planter boxes in a row are one long box — with a rim at the
    // front and the back and dark soil between them.
    private static readonly string TroughVoxels = Layers(
        "........ ........ ........ ........ ........ ........ ........ ........",
        "........ 11111111 11111111 11111111 ........ ........ ........ ........",
        "11111111 11111111 44444444 ........ ........ ........ ........ ........",
        "11111111 11111111 44444444 ........ ........ ........ ........ ........",
        "11111111 11111111 44444444 ........ ........ ........ ........ ........",
        "11111111 11111111 44444444 ........ ........ ........ ........ ........",
        "........ 11111111 11111111 11111111 ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........");

    // A frame in the plane across the middle of the cell, its border on the cell's edge so it meets the wall around it,
    // with a sill that stands out on both sides.
    private static readonly string WindowFrameVoxels = Layers(
        "........ ........ ........ ........ ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........",
        "11111111 ........ ........ ........ ........ ........ ........ ........",
        "11111111 1......1 1......1 1......1 1......1 1......1 1......1 11111111",
        "11111111 1......1 1......1 1......1 1......1 1......1 1......1 11111111",
        "11111111 ........ ........ ........ ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........",
        "........ ........ ........ ........ ........ ........ ........ ........");

    /// <summary>Every bitmap form, highest index first (the order the reserve hands them out).</summary>
    public static IReadOnlyList<Form> All { get; } = new[]
    {
        new Form(BlockShape.Armchair, "ui.shape.armchair", true, ArmchairVoxels),
        new Form(BlockShape.SofaLeft, "ui.shape.sofaleft", true, SofaLeftVoxels),
        new Form(BlockShape.SofaRight, "ui.shape.sofaright", true, MirrorX(SofaLeftVoxels)),
        new Form(BlockShape.Stool, "ui.shape.stool", true, StoolVoxels),
        new Form(BlockShape.Shelf, "ui.shape.shelf", false, ShelfVoxels),
        new Form(BlockShape.Bookcase, "ui.shape.bookcase", false, BookcaseVoxels),
        new Form(BlockShape.Counter, "ui.shape.counter", false, CounterVoxels),
        new Form(BlockShape.Trough, "ui.shape.trough", false, TroughVoxels),
        new Form(BlockShape.WindowFrame, "ui.shape.windowframe", false, WindowFrameVoxels),
    };

    private static readonly Form?[] ByIndex = Index(All);

    private static readonly int[] SeatIndices = SeatsOf(All);

    /// <summary>The indices of every bitmap form, highest first — the reserve indices this build defines
    /// (<see cref="ShapeCode.IsBuiltIn"/>).</summary>
    internal static int[] Indices()
    {
        var result = new int[All.Count];
        for (int i = 0; i < All.Count; i++)
        {
            result[i] = All[i].Index;
        }

        return result;
    }

    /// <summary>True when <paramref name="shapeIndex"/> names one of these forms.</summary>
    public static bool IsDefined(int shapeIndex) => Of(shapeIndex) is not null;

    /// <summary>The form at <paramref name="shapeIndex"/>, or null for any other index (out of range included).</summary>
    public static Form? Of(int shapeIndex)
        => shapeIndex >= 0 && shapeIndex < ByIndex.Length ? ByIndex[shapeIndex] : null;

    /// <summary>The bitmap of a form of this table; false (and empty) for any other index.</summary>
    public static bool TryGetVoxels(int shapeIndex, out string voxels)
    {
        voxels = Of(shapeIndex)?.Voxels ?? string.Empty;
        return voxels.Length != 0;
    }

    /// <summary>The seat forms of this table (armchair, both sofa ends, stool).</summary>
    public static IReadOnlyList<int> Seats => SeatIndices;

    /// <summary>The form a template mirrored left to right shows in place of <paramref name="shapeIndex"/>: the two sofa
    /// ends swap, every other form (all of them symmetric across X) stays itself.</summary>
    public static int MirrorOf(int shapeIndex) => shapeIndex switch
    {
        (int)BlockShape.SofaLeft => (int)BlockShape.SofaRight,
        (int)BlockShape.SofaRight => (int)BlockShape.SofaLeft,
        _ => shapeIndex,
    };

    /// <summary>
    /// The Auto orientation of a bitmap form (the placement with no up-face chosen on the rotate key): it always stands
    /// UPRIGHT — a wall shelf, a bookcase or a sofa never tips onto a wall the way a chair or a ramp does. Placed against
    /// the SIDE face of a block (<paramref name="clickedFace"/> 2..5, the step from that block to the filled cell as
    /// <see cref="ShapeCode.FaceFromDirection"/> gives it) it turns its back (local +Z) to that block: the shelf hangs on the
    /// wall it was put on, the bookcase stands with its back to it. On a floor or ceiling face, or without a face (-1), the
    /// yaw is <paramref name="headingYaw"/> — the player's look heading, exactly as for the chair and the bench. One rule for
    /// the server and the client's placement ghost. False for every other form, which keeps the general Auto rule.
    /// </summary>
    public static bool TryAutoOrientation(int shapeIndex, int clickedFace, int headingYaw, out int yaw, out int upFace)
    {
        yaw = headingYaw & 3;
        upFace = ShapeCode.UpPlusY;
        if (!IsDefined(shapeIndex))
        {
            return false;
        }

        if (clickedFace >= 2 && clickedFace <= 5)
        {
            var (dx, _, dz) = ShapeCode.FaceDirection(clickedFace);
            yaw = ShapeCode.YawToward(-dx, -dz); // the back toward the block that was clicked
        }

        return true;
    }

    /// <summary>The bitmap mirrored left to right (x → 7 − x).</summary>
    public static string MirrorX(string voxels)
    {
        var cells = new char[voxels.Length];
        for (int y = 0; y < Grid; y++)
        {
            for (int z = 0; z < Grid; z++)
            {
                for (int x = 0; x < Grid; x++)
                {
                    cells[CustomShape.IndexOf(Grid - 1 - x, y, z, Grid)] = voxels[CustomShape.IndexOf(x, y, z, Grid)];
                }
            }
        }

        return new string(cells);
    }

    /// <summary>Turns the eight readable source lines (back row first, layers y0..y7 side by side) into a bitmap.</summary>
    private static string Layers(params string[] rowsBackToFront)
    {
        if (rowsBackToFront.Length != Grid)
        {
            throw new System.InvalidOperationException("A bitmap form needs eight depth rows.");
        }

        var cells = new char[CustomShape.LargeChars];
        for (int row = 0; row < Grid; row++)
        {
            int z = Grid - 1 - row;
            string[] layers = rowsBackToFront[row].Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            if (layers.Length != Grid)
            {
                throw new System.InvalidOperationException($"Depth row {row} needs eight layers.");
            }

            for (int y = 0; y < Grid; y++)
            {
                if (layers[y].Length != Grid)
                {
                    throw new System.InvalidOperationException($"Depth row {row}, layer {y} needs eight cells.");
                }

                for (int x = 0; x < Grid; x++)
                {
                    char c = layers[y][x];
                    cells[CustomShape.IndexOf(x, y, z, Grid)] = c == '.' ? '0' : c;
                }
            }
        }

        return new string(cells);
    }

    private static Form?[] Index(IReadOnlyList<Form> forms)
    {
        var byIndex = new Form?[ShapeCode.MaxShapeIndex + 1];
        foreach (var f in forms)
        {
            byIndex[f.Index] = f;
        }

        return byIndex;
    }

    private static int[] SeatsOf(IReadOnlyList<Form> forms)
    {
        var seats = new List<int>();
        foreach (var f in forms)
        {
            if (f.IsSeat)
            {
                seats.Add(f.Index);
            }
        }

        return seats.ToArray();
    }
}
