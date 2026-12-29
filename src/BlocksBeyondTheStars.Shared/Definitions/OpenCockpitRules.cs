// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// What the hull layout of a ship with an open cockpit (#4784, <see cref="ShipDefinition.OpenCockpit"/>) must have, because
/// the rest of the game relies on it: exactly one helm; exactly one seat near it, with free sky above; beside the helm a
/// place with a floor where the pilot stands after a landing; and no door, because there is no cabin to close.
/// </summary>
public static class OpenCockpitRules
{
    /// <summary>How far the seat may be from the helm, in cells on each axis of the deck.</summary>
    public const int SeatReach = 2;

    /// <summary>The one seat of an open cockpit: the cell with a seat form (a chair, a bench, a seat form) near the helm, on
    /// the helm's deck. Null when the layout has none, or more than one, or not exactly one helm.</summary>
    public static ShipLayoutCell? SeatOf(ShipLayout layout)
        => HelmOf(layout) is { } helm && Seats(layout, helm) is { Count: 1 } seats ? seats[0] : null;

    /// <summary>The one helm of the layout, or null.</summary>
    public static ShipLayoutCell? HelmOf(ShipLayout layout)
    {
        var helms = layout.Cells.Where(c => c.Kind == "station" && c.Id == "cockpit").ToList();
        return helms.Count == 1 ? helms[0] : null;
    }

    /// <summary>Whether the cell is a doorway or a hatch.</summary>
    public static bool IsDoorway(ShipLayoutCell cell) => cell.Id is "hatch" or "door_slide" or "door_hinge" or "door_energy";

    /// <summary>Everything that is wrong with the layout for an open cockpit; empty when it fits.</summary>
    public static List<string> Problems(ShipLayout layout)
    {
        var problems = new List<string>();
        if (layout.Cells.Any(IsDoorway))
        {
            problems.Add("an open cockpit has no doors and no hatch");
        }

        if (HelmOf(layout) is not { } helm)
        {
            problems.Add("an open cockpit needs exactly one cockpit station");
            return problems;
        }

        var filled = new HashSet<(int X, int Y, int Z)>(layout.Cells.Select(c => (c.X, c.Y, c.Z)));
        var seats = Seats(layout, helm);
        if (seats.Count != 1)
        {
            problems.Add($"an open cockpit needs exactly one seat within {SeatReach} cells of the helm (found {seats.Count})");
        }
        else if (layout.Cells.Any(c => c.X == seats[0].X && c.Z == seats[0].Z && c.Y > seats[0].Y))
        {
            problems.Add("nothing may hang above the seat of an open cockpit");
        }

        if (!PlaceBesideHelm(layout, helm, filled))
        {
            problems.Add("an open cockpit needs a free place with a floor beside the helm, inside the design box");
        }

        return problems;
    }

    private static List<ShipLayoutCell> Seats(ShipLayout layout, ShipLayoutCell helm)
        => layout.Cells.Where(c => c.Y == helm.Y && Math.Abs(c.X - helm.X) <= SeatReach && Math.Abs(c.Z - helm.Z) <= SeatReach
                                   && FurnitureShapes.IsSeat(ShapeCode.ShapeOf(c.Shape))).ToList();

    private static bool PlaceBesideHelm(ShipLayout layout, ShipLayoutCell helm, HashSet<(int X, int Y, int Z)> filled)
    {
        foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            int x = helm.X + dx, z = helm.Z + dz;
            if (x >= 0 && x < layout.Width && z >= 0 && z < layout.Length
                && !filled.Contains((x, helm.Y, z)) && !filled.Contains((x, helm.Y + 1, z)) && filled.Contains((x, helm.Y - 1, z)))
            {
                return true;
            }
        }

        return false;
    }
}
