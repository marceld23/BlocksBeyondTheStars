// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How much a hull is dressed with, by graphics level.</summary>
    public enum HullDetailLevel : byte
    {
        /// <summary>A plain ring for a bell, no raised plates (the painted panels stay).</summary>
        Potato = 0,

        /// <summary>Low and the browser: hard edges, about half the plates.</summary>
        Low = 1,

        /// <summary>Round bells with soft edges, all plates with hard sides.</summary>
        Medium = 2,

        /// <summary>Round bells and plates with soft edges, the stepped plates on top.</summary>
        High = 3,
    }

    /// <summary>What a plan is made for (<see cref="HullDetailPlan.Build"/>).</summary>
    public sealed class HullDetailOptions
    {
        public HullDetailLevel Level { get; set; } = HullDetailLevel.High;

        /// <summary>False = bells only (a station a player built).</summary>
        public bool Plates { get; set; } = true;

        /// <summary>True for giant ships and stations: a smaller share of their faces carries plates.</summary>
        public bool Large { get; set; }

        /// <summary>False = the undersides of the rooms' floors keep their own faces (the ship editor shows the blocks as they were laid). Big
        /// hulls and stations without plates keep them anyway.</summary>
        public bool Belly { get; set; } = true;

        /// <summary>False = no flat panels on Potato either (a hull that never had them).</summary>
        public bool FlatPanels { get; set; } = true;

        /// <summary>The glow in the bells (0xRRGGBB): the colour of the ship's plumes.</summary>
        public int EngineRgb { get; set; } = HullDetailPlan.EngineBlue;

        /// <summary>Whether something hangs on a face (a poster): x, y, z of the block and the face. Null = nothing.</summary>
        public Func<int, int, int, int, bool>? FaceTaken { get; set; }
    }

    /// <summary>The bell of one engine: it stands on the rear faces (−Z) of a rectangle of engine cells and points astern.</summary>
    public readonly struct HullBell : IEquatable<HullBell>
    {
        public HullBell(int x, int y, int z, int w, int h)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
            H = h;
        }

        /// <summary>The lowest cell of the rectangle; its chunk draws the bell.</summary>
        public int X { get; }

        public int Y { get; }

        public int Z { get; }

        /// <summary>Size in cells along x and y.</summary>
        public int W { get; }

        public int H { get; }

        public Vector3i Anchor => new Vector3i(X, Y, Z);

        public bool Equals(HullBell o) => X == o.X && Y == o.Y && Z == o.Z && W == o.W && H == o.H;

        public override bool Equals(object? obj) => obj is HullBell o && Equals(o);

        public override int GetHashCode() => HashCode.Combine(X, Y, Z, W, H);
    }

    /// <summary>What a raised plate looks like.</summary>
    public enum HullPlatePattern : byte
    {
        Slab = 0,

        /// <summary>Two slabs with a groove between them.</summary>
        Groove = 1,

        /// <summary>A slab with a vent of slats at one end.</summary>
        Vent = 2,

        /// <summary>A slab with a smaller one on it.</summary>
        Step = 3,
    }

    /// <summary>
    /// One raised plate: a rectangle of block faces on one side of the hull. Its long lattice axis A runs along z on the sides, the top and
    /// the bottom and along y on the bow and the stern; B is the other axis in the face.
    /// </summary>
    public readonly struct HullPlate : IEquatable<HullPlate>
    {
        public HullPlate(int x, int y, int z, int face, int a, int b, HullPlatePattern pattern, bool turned, byte shade)
        {
            X = x;
            Y = y;
            Z = z;
            Face = face;
            A = a;
            B = b;
            Pattern = pattern;
            Turned = turned;
            Shade = shade;
        }

        /// <summary>The lowest of the blocks under it; its chunk draws the plate.</summary>
        public int X { get; }

        public int Y { get; }

        public int Z { get; }

        /// <summary>The side (0 = +Y, 1 = −Y, 2 = +X, 3 = −X, 4 = +Z, 5 = −Z).</summary>
        public int Face { get; }

        /// <summary>Size in blocks along A (up to 3) and B (up to 2).</summary>
        public int A { get; }

        public int B { get; }

        public HullPlatePattern Pattern { get; }

        /// <summary>The pattern lies the other way round along A.</summary>
        public bool Turned { get; }

        /// <summary>0..7: a little darker to a little lighter than the hull.</summary>
        public byte Shade { get; }

        public Vector3i Anchor => new Vector3i(X, Y, Z);

        /// <summary>The blocks under the plate.</summary>
        public Vector3i Cell(int a, int b)
        {
            HullFaces.Axes(Face, out var along, out var across);
            return new Vector3i(X + (along.X * a) + (across.X * b), Y + (along.Y * a) + (across.Y * b), Z + (along.Z * a) + (across.Z * b));
        }

        public bool Equals(HullPlate o) => X == o.X && Y == o.Y && Z == o.Z && Face == o.Face && A == o.A && B == o.B
            && Pattern == o.Pattern && Turned == o.Turned && Shade == o.Shade;

        public override bool Equals(object? obj) => obj is HullPlate o && Equals(o);

        public override int GetHashCode() => HashCode.Combine(X, Y, Z, Face, A, B, Pattern, Turned);
    }

    /// <summary>The six sides of a block as the mesher numbers them, with the plate axes in each.</summary>
    internal static class HullFaces
    {
        public const int Up = 0, Down = 1, Right = 2, Left = 3, Bow = 4, Stern = 5, Count = 6;

        public static Vector3i Normal(int face) => face switch
        {
            Up => new Vector3i(0, 1, 0),
            Down => new Vector3i(0, -1, 0),
            Right => new Vector3i(1, 0, 0),
            Left => new Vector3i(-1, 0, 0),
            Bow => new Vector3i(0, 0, 1),
            _ => new Vector3i(0, 0, -1),
        };

        public static void Axes(int face, out Vector3i along, out Vector3i across)
        {
            bool ends = face >= Bow, sides = face == Right || face == Left;
            along = ends ? new Vector3i(0, 1, 0) : new Vector3i(0, 0, 1);
            across = sides ? new Vector3i(0, 1, 0) : new Vector3i(1, 0, 0);
        }
    }
}
