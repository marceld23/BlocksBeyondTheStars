// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Flight;

/// <summary>One landing leg in ship-local cells: it runs down from <see cref="TopY"/> over <see cref="Length"/> cells.</summary>
public readonly record struct GearLeg(int X, int Z, int TopY, int Length);

/// <summary>One cell of the way out in ship-local cells: a ramp piece (<see cref="Shape"/> = <see cref="BlockShape.Ramp"/>) or, when
/// <see cref="LandingGear.IsLadder"/>, a rung of the ladder. <see cref="Yaw"/> = quarter turns.</summary>
public readonly record struct GearCell(int X, int Y, int Z, byte Shape, byte Yaw);

/// <summary>What a parked ship puts out: its legs and the ramp or ladder to the hatch.</summary>
public sealed record LandingGear(IReadOnlyList<GearLeg> Legs, IReadOnlyList<GearCell> Ramp, bool IsLadder)
{
    /// <summary>No legs and no ramp.</summary>
    public static LandingGear Empty { get; } = new(Array.Empty<GearLeg>(), Array.Empty<GearCell>(), false);
}

/// <summary>
/// Works out the landing legs and the ramp of a parked ship from its hull and the ground under it (#4796). A pure function: the
/// result is never saved and is no part of the hull, its air or its hit points.
/// </summary>
public static class LandingGearLayout
{
    /// <summary>Ships of this length and longer stand on six legs, shorter ones on four.</summary>
    public const int LongShip = 14;

    public const int MaxRampWidth = 3;

    /// <summary>A longer way down becomes a ladder.</summary>
    public const int MaxRampLength = 8;

    /// <summary>The longest ladder; over a deeper drop a ship puts out nothing.</summary>
    public const int MaxLadderLength = 32;

    /// <summary>The gear of a ship of <paramref name="width"/> × <paramref name="length"/> cells.</summary>
    /// <param name="width">The design box along x.</param>
    /// <param name="length">The design box along z.</param>
    /// <param name="bottomY">The lowest filled cell per ship-local column, <see cref="int.MaxValue"/> = no cell there.</param>
    /// <param name="groundY">The ground cell's height per ship-local column, relative to the ship's origin (so usually negative);
    /// <see cref="int.MinValue"/> = no ground. Asked for the columns under the ship and in front of its hatch.</param>
    /// <param name="hatch">The cells of the ship's outer doors.</param>
    /// <param name="blocked">Whether something stands in a ship-local cell the ramp would need.</param>
    /// <param name="deepest">A leg to lower ground than this is left out.</param>
    public static LandingGear Compute(int width, int length, Func<int, int, int> bottomY, Func<int, int, int> groundY,
        IReadOnlyList<Vector3i> hatch, Func<Vector3i, bool> blocked, int deepest = int.MinValue)
    {
        var legs = Legs(width, length, bottomY, (x, z) => groundY(x, z) is var ground && ground < deepest ? int.MinValue : ground);
        if (ExitOf(width, length, hatch) is not { } exit)
        {
            return new LandingGear(legs, Array.Empty<GearCell>(), false);
        }

        if (Ramp(exit, groundY, blocked) is { } ramp)
        {
            return new LandingGear(legs, ramp, false);
        }

        var ladder = Ladder(exit, groundY, blocked);
        return new LandingGear(legs, ladder, ladder.Count > 0);
    }

    /// <summary>The ground a leg on a landing pad still reaches, relative to the ship's origin.</summary>
    public const int DeepestOnPad = -1 - LandingSpotRules.StrutClearance - LandingSpotRules.MaxStep;

    /// <summary>Whether somebody can walk out of a ship and back in: a doorway, a ramp or a level doorstep, room for a body all the way
    /// and somewhere to go at its end. A ladder does not count.</summary>
    /// <param name="filled">Whether a ship-local cell leaves no room: a block of the ship or of the world.</param>
    public static bool WalksOut(int width, int length, Func<int, int, int> groundY, IReadOnlyList<Vector3i> hatch, Func<Vector3i, bool> filled)
    {
        if (ExitOf(width, length, hatch) is not { } exit || Ramp(exit, groundY, filled) is not { } ramp)
        {
            return false;
        }

        int steps = 0;
        while (ramp.Exists(c => new Vector3i(c.X, c.Y, c.Z) == exit.At(steps, 0, exit.FloorY - steps)))
        {
            if (!Room(steps, 0, exit.FloorY - steps + 1))
            {
                return false;
            }

            steps++;
        }

        int left = (exit.Count - 1) / 2, right = exit.Count / 2, feet = exit.FloorY - steps + 1;
        for (int side = -left; side <= right; side++)
        {
            if (Room(steps, side, feet) || Room(steps, side, feet + 1)) // straight on, also up a step
            {
                return true;
            }
        }

        return steps > 0 && (Room(steps - 1, -left - 1, feet) || Room(steps - 1, right + 1, feet));

        bool Room(int @out, int side, int y) => !filled(exit.At(@out, side, y)) && !filled(exit.At(@out, side, y + 1));
    }

    // ---------------- Legs ----------------

    private static List<GearLeg> Legs(int width, int length, Func<int, int, int> bottomY, Func<int, int, int> groundY)
    {
        var rows = new List<int> { 1, length - 2 };
        if (length >= LongShip)
        {
            rows.Insert(1, length / 2);
        }

        var legs = new List<GearLeg>();
        foreach (int z in rows)
        {
            foreach (int side in new[] { 1, width - 2 })
            {
                if (LegAt(width, side, z, bottomY, groundY) is { } leg && !legs.Exists(l => l.X == leg.X && l.Z == leg.Z))
                {
                    legs.Add(leg);
                }
            }
        }

        return legs;
    }

    /// <summary>The leg of one side and row; under a gap in the hull it moves towards the middle. Null when the row has no hull there, or
    /// no ground is under it, or the hull rests on the ground.</summary>
    private static GearLeg? LegAt(int width, int side, int z, Func<int, int, int> bottomY, Func<int, int, int> groundY)
    {
        int middle = width / 2, step = Math.Sign(middle - side);
        int x = side;
        while (x != middle && bottomY(x, z) == int.MaxValue)
        {
            x += step;
        }

        int bottom = bottomY(x, z), ground = groundY(x, z);
        return bottom == int.MaxValue || ground == int.MinValue || ground >= bottom - 1
            ? null
            : new GearLeg(x, z, bottom - 1, bottom - 1 - ground);
    }

    // ---------------- The way out ----------------

    /// <summary>The doorway the way out starts at: its lowest row of cells along the wall, the step out of the ship and the column
    /// distance of the first cell outside.</summary>
    private readonly struct Exit
    {
        public Exit(int floorY, int along, int count, int outX, int outZ, int edge)
        {
            FloorY = floorY;
            Along = along;
            Count = count;
            OutX = outX;
            OutZ = outZ;
            Edge = edge;
        }

        /// <summary>The row of the hatch's floor: the first piece lies here, its high side level with the doorstep.</summary>
        public int FloorY { get; }

        /// <summary>The middle column along the wall, and how many columns the way is wide.</summary>
        public int Along { get; }
        public int Count { get; }

        public int OutX { get; }
        public int OutZ { get; }

        /// <summary>The first cell outside the ship, on the axis the hatch looks along.</summary>
        public int Edge { get; }

        /// <summary>A cell of the way: <paramref name="out"/> cells from the ship, <paramref name="side"/> columns from the middle.</summary>
        public Vector3i At(int @out, int side, int y) => OutX != 0
            ? new Vector3i(Edge + (OutX * @out), y, Along + side)
            : new Vector3i(Along + side, y, Edge + (OutZ * @out));
    }

    /// <summary>The way a door looks out of the ship: the side of the design box it lies nearest to, the rear (−z) first — there an
    /// authored ship has its hatch.</summary>
    private static Exit? ExitOf(int width, int length, IReadOnlyList<Vector3i> hatch)
    {
        if (hatch.Count == 0)
        {
            return null;
        }

        int lowest = int.MaxValue;
        foreach (var c in hatch)
        {
            lowest = Math.Min(lowest, c.Y);
        }

        Exit? best = null;
        int bestDepth = int.MaxValue;
        foreach (var (outX, outZ) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
        {
            foreach (var door in hatch)
            {
                int depth = outZ < 0 ? door.Z : outZ > 0 ? length - 1 - door.Z : outX < 0 ? door.X : width - 1 - door.X;
                if (door.Y == lowest && depth < bestDepth && RowOf(hatch, door, outX, outZ) is var (along, count) && count > 0)
                {
                    int edge = outZ < 0 ? Math.Min(-1, door.Z - 1) : outX < 0 ? Math.Min(-1, door.X - 1)
                        : outZ > 0 ? Math.Max(length, door.Z + 1) : Math.Max(width, door.X + 1);
                    best = new Exit(lowest - 1, along, Math.Min(count, MaxRampWidth), outX, outZ, edge);
                    bestDepth = depth;
                }
            }
        }

        return best;
    }

    /// <summary>The unbroken row of hatch cells through <paramref name="door"/> along its wall: the middle column and the width.</summary>
    private static (int Along, int Count) RowOf(IReadOnlyList<Vector3i> hatch, Vector3i door, int outX, int outZ)
    {
        int stepX = outZ != 0 ? 1 : 0, stepZ = outX != 0 ? 1 : 0;
        int lo = 0, hi = 0;
        while (Has(lo - 1))
        {
            lo--;
        }

        while (Has(hi + 1))
        {
            hi++;
        }

        return ((stepX != 0 ? door.X : door.Z) + lo + ((hi - lo) / 2), hi - lo + 1);

        bool Has(int k)
        {
            var at = new Vector3i(door.X + (stepX * k), door.Y, door.Z + (stepZ * k));
            foreach (var c in hatch)
            {
                if (c == at)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>The ramp from the doorstep to the ground, one cell lower with every cell; empty when the doorstep is level with the
    /// ground, null when it would be too long or something is in the way.</summary>
    private static List<GearCell>? Ramp(Exit exit, Func<int, int, int> groundY, Func<Vector3i, bool> blocked)
    {
        var cells = new List<GearCell>();
        byte yaw = (byte)ShapeCode.YawToward(-exit.OutX, -exit.OutZ); // the high side looks at the ship
        for (int k = 0; k <= MaxRampLength; k++)
        {
            int y = exit.FloorY - k;
            var middle = exit.At(k, 0, y);
            int ground = groundY(middle.X, middle.Z);
            if (ground >= y)
            {
                return cells; // the last piece already leads onto the ground
            }

            if (k == MaxRampLength || blocked(middle))
            {
                return null;
            }

            cells.Add(new GearCell(middle.X, middle.Y, middle.Z, (byte)BlockShape.Ramp, yaw));
            AddSides(exit, k, y, yaw, groundY, blocked, cells);
            if (ground == y - 1)
            {
                return cells;
            }
        }

        return null;
    }

    private static void AddSides(Exit exit, int k, int y, byte yaw, Func<int, int, int> groundY, Func<Vector3i, bool> blocked, List<GearCell> cells)
    {
        int left = (exit.Count - 1) / 2, right = exit.Count / 2;
        for (int side = -left; side <= right; side++)
        {
            var at = exit.At(k, side, y);
            if (side != 0 && groundY(at.X, at.Z) < y && !blocked(at))
            {
                cells.Add(new GearCell(at.X, at.Y, at.Z, (byte)BlockShape.Ramp, yaw));
            }
        }
    }

    /// <summary>One column of rungs in front of the doorstep, the middle of the hatch first; empty when no column of the hatch is free
    /// down to its ground.</summary>
    private static List<GearCell> Ladder(Exit exit, Func<int, int, int> groundY, Func<Vector3i, bool> blocked)
    {
        byte yaw = (byte)ShapeCode.YawToward(-exit.OutX, -exit.OutZ);
        int left = (exit.Count - 1) / 2, right = exit.Count / 2;
        for (int k = 0; k <= left + right; k++)
        {
            int side = k % 2 == 1 ? (k + 1) / 2 : -(k / 2); // 0, 1, -1
            var top = exit.At(0, side, exit.FloorY);
            int ground = groundY(top.X, top.Z);
            if (side < -left || side > right || ground == int.MinValue || top.Y - ground > MaxLadderLength)
            {
                continue;
            }

            var rungs = new List<GearCell>();
            for (int y = top.Y; y > ground && !blocked(new Vector3i(top.X, y, top.Z)); y--)
            {
                rungs.Add(new GearCell(top.X, y, top.Z, 0, yaw));
            }

            if (rungs.Count == top.Y - ground)
            {
                return rungs;
            }
        }

        return new List<GearCell>();
    }
}
