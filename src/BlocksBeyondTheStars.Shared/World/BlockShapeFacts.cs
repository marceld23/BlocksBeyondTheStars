// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// Facts about the built-in forms that gameplay rules need without the geometry (#2438). The client's fall guard
/// (the last-resort rescue for a player embedded in solid geometry) used to ask only the block KEY at chest and eye
/// height — so a carpet, a plate or a slab laid into the cell the player stands in read as "stuck in stone" and
/// teleported the player back to the last safe spot. Whether a cell can really enclose someone depends on its form.
/// </summary>
public static class BlockShapeFacts
{
    /// <summary>
    /// True when a cell of this form fills enough of its volume to trap a player standing in it — the plain cube and
    /// the forms that reach the cell's full height over most of its floor. Thin and open forms (slab, panel, sheet, low
    /// ramp, quarter cube, pot, post, beam, table, chair, fence, bench, bed) never count: the real collider already
    /// handles them, and a false rescue is far worse than a missed one (the out-of-world floor check still catches a
    /// genuine fall). A player-designed micro form (<see cref="ShapeCode.IsCustomShape"/>) counts as enclosing — its
    /// cells may be solid and the guard has no cheaper way to know. An index this build does not know (a reserved
    /// built-in slot nobody defined yet, #4334) is drawn and collided as a plain cube, so it counts as one here too.
    /// Of the bitmap furniture (#4336) only the counter fills its cell (a body to its full height); the seats, the shelf,
    /// the open-fronted bookcase, the low planter box and the window frame do not. The two corner ramps (#4762) count like
    /// the ramp they join; the small ship parts (#4765) stand free in their cell and never do.
    /// </summary>
    public static bool CanEnclosePlayer(int shapeIndex)
    {
        if (ShapeCode.IsCustomShape(shapeIndex) || !ShapeCode.IsBuiltIn(shapeIndex))
        {
            return true;
        }

        return (BlockShape)shapeIndex switch
        {
            BlockShape.Cube => true,
            BlockShape.Pyramid => true,
            BlockShape.Dome => true,
            BlockShape.Sphere => true,
            BlockShape.Ramp => true,
            BlockShape.CornerRamp => true,
            BlockShape.InnerCornerRamp => true,
            BlockShape.Stairs => true,
            BlockShape.Cone => true,
            BlockShape.Cylinder => true,
            BlockShape.Counter => true,
            _ => false,
        };
    }

    /// <summary>
    /// Whether a slope (ramp, low ramp, the two corner ramps) covers the whole side of its cell that looks along the unit
    /// direction (<paramref name="dx"/>, <paramref name="dy"/>, <paramref name="dz"/>), as it was turned and tilted (#4762).
    /// A slope covers the side it stands on and its high walls; false for every other form. The hull mesher asks it: a cube
    /// that meets such a side needs no cut edge there.
    /// </summary>
    public static bool SlopeFillsSide(int descriptor, int dx, int dy, int dz)
    {
        if (IsLocalSide(descriptor, 0, -1, 0, dx, dy, dz))
        {
            return (BlockShape)ShapeCode.ShapeOf(descriptor) is BlockShape.Ramp or BlockShape.LowRamp
                or BlockShape.CornerRamp or BlockShape.InnerCornerRamp;
        }

        return (BlockShape)ShapeCode.ShapeOf(descriptor) switch
        {
            BlockShape.Ramp => IsLocalSide(descriptor, 0, 0, 1, dx, dy, dz),
            BlockShape.InnerCornerRamp => IsLocalSide(descriptor, 0, 0, 1, dx, dy, dz) || IsLocalSide(descriptor, 1, 0, 0, dx, dy, dz),
            _ => false,
        };
    }

    /// <summary>How much of the side of its cell along the unit direction (<paramref name="dx"/>, <paramref name="dy"/>,
    /// <paramref name="dz"/>) a slab, a panel or one of the four slopes covers, as it was turned and tilted (#4808);
    /// <see cref="SideCover.None"/> for every other form. <see cref="FormSides"/> compares two such sides exactly.</summary>
    public static SideCover SideCoverOf(int descriptor, int dx, int dy, int dz)
        => FormSides.CoverOf(descriptor, ShapeCode.FaceFromDirection(dx, dy, dz));

    private static bool IsLocalSide(int descriptor, int lx, int ly, int lz, int dx, int dy, int dz)
        => Turn(descriptor, lx, ly, lz) == (dx, dy, dz);

    /// <summary>A direction of a form's own frame as it points in the world: the quarter turns first, then the tilt that sends
    /// the form's up to its up-face (the client's geometry turns its corners the same way).</summary>
    public static (int X, int Y, int Z) Turn(int descriptor, int x, int y, int z)
    {
        for (int turns = ShapeCode.OrientationOf(descriptor); turns > 0; turns--)
        {
            (x, z) = (-z, x);
        }

        return ShapeCode.UpFaceOf(descriptor) switch
        {
            1 => (x, -y, -z),
            2 => (y, -x, z),
            3 => (-y, x, z),
            4 => (x, -z, y),
            5 => (x, z, -y),
            _ => (x, y, z),
        };
    }
}
