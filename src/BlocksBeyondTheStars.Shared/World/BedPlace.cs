// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// Where a body lies in a bed (#1869, #4573) — one answer for the sleeping settler, for the player other clients draw in a
/// bed and for the own figure in the third-person view. <see cref="Middle"/> is the middle of the bed on the floor of its
/// cells (the drawing side lifts the body onto the mattress), <see cref="HeadYaw"/> the heading from the foot to the head.
/// </summary>
public sealed class BedPlace
{
    /// <summary>How far a body on a one-cell bed or bunk moves back from its middle, against the head's direction: the body is
    /// longer than the cell and usually a wall stands behind the head, so the feet stick out. The shift alone does not keep the
    /// head inside the cell — a figure in full size would reach 0.29 blocks into the wall; the drawing side fits it to the bed
    /// (#4733, <c>BedFigure</c> in Client.Core), and then its crown ends at the edge of the cell.</summary>
    public const float ShortBedShift = 0.4f;

    /// <summary>A bunk that fills its cell carries the body half a block higher than a low bed.</summary>
    public const float FullCellLift = 0.5f;

    private BedPlace(Vector3i cell, Vector3i partner, Vector3f middle, float headYaw)
    {
        Cell = cell;
        Partner = partner;
        Middle = middle;
        HeadYaw = headYaw;
    }

    /// <summary>The bed cell that was asked about.</summary>
    public Vector3i Cell { get; }

    /// <summary>The other half of a two-cell bed; <see cref="Cell"/> itself for a one-cell bed or a bunk.</summary>
    public Vector3i Partner { get; }

    /// <summary>The middle of the bed, on the floor of its cells.</summary>
    public Vector3f Middle { get; }

    /// <summary>The heading from the foot to the head, in radians (0 = +Z, like an NPC's facing).</summary>
    public float HeadYaw { get; }

    /// <summary><see cref="HeadYaw"/> in degrees, like a player's yaw.</summary>
    public float HeadYawDegrees => HeadYaw * (180f / (float)Math.PI);

    /// <summary>The place in the bed at <paramref name="cell"/> with the packed form <paramref name="descriptor"/>. A two-cell
    /// bed knows its ends, whichever half is asked about; for a one-cell bed or a bunk the head points where the sleeper
    /// looked (<paramref name="lookYawDegrees"/>), turned onto the nearest axis.</summary>
    public static BedPlace At(Vector3i cell, int descriptor, float lookYawDegrees = 0f)
    {
        float cx = cell.X + 0.5f, cz = cell.Z + 0.5f;
        if (FurnitureShapes.TryBedPartnerOffset(descriptor, out int dx, out int dz))
        {
            bool head = ShapeCode.ShapeOf(descriptor) == (int)BlockShape.BedHead;
            int hx = head ? -dx : dx, hz = head ? -dz : dz; // foot → head
            return new BedPlace(cell, new Vector3i(cell.X + dx, cell.Y, cell.Z + dz),
                new Vector3f(cx + (dx * 0.5f), cell.Y, cz + (dz * 0.5f)), (float)Math.Atan2(hx, hz));
        }

        int quarter = (int)Math.Round(lookYawDegrees / 90f, MidpointRounding.AwayFromZero);
        float yaw = quarter * 0.5f * (float)Math.PI;
        float lift = ShapeCode.IsCube(descriptor) ? FullCellLift : 0f;
        return new BedPlace(cell, cell,
            new Vector3f(cx - ((float)Math.Sin(yaw) * ShortBedShift), cell.Y + lift, cz - ((float)Math.Cos(yaw) * ShortBedShift)), yaw);
    }
}
