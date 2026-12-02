// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Shared.Posters;

/// <summary>
/// Where a poster's cells are (#4140). A poster is not a block: it lies on the faces of the blocks BEHIND it
/// (the <b>backing</b> cells) and looks into the cells in FRONT of them (the <b>front</b> cells), and it owns
/// neither. Server validation, client rendering and the client's fit search all ask here, so they cannot disagree
/// about which wall a poster hangs on.
/// <para>
/// A poster is described by its <b>anchor</b> — the backing cell at the bottom-left as seen by someone standing in
/// front of it — its wall <b>face</b> (the side of the backing blocks it lies on, numbered like
/// <c>ShapeCode.FaceFromDirection</c>: 2 = +X, 3 = −X, 4 = +Z, 5 = −Z) and its size in faces. Picture column
/// <c>i</c> runs to the viewer's right, picture row <c>j</c> runs up.
/// </para>
/// <para>
/// Coordinates are plain cells of whatever grid the poster lives in (a world, or a ship's local grid). A world
/// wraps in X; wrapping is the caller's business (the server canonicalises, the client compares with the wrap).
/// </para>
/// </summary>
public static class PosterGeometry
{
    /// <summary>The direction a wall face looks in — out of the backing block, toward the viewer.</summary>
    public static Vector3i Normal(int face) => face switch
    {
        2 => new Vector3i(1, 0, 0),
        3 => new Vector3i(-1, 0, 0),
        4 => new Vector3i(0, 0, 1),
        5 => new Vector3i(0, 0, -1),
        _ => Vector3i.Zero,
    };

    /// <summary>The direction that is "to the right" for someone looking at the face from the front
    /// (the game's axes: X right, Y up, Z forward). Zero for a face that is not a wall.</summary>
    public static Vector3i Right(int face)
    {
        var n = Normal(face);
        return new Vector3i(-n.Z, 0, n.X);
    }

    /// <summary>The backing cell of picture cell (<paramref name="i"/>, <paramref name="j"/>).</summary>
    public static Vector3i Backing(Vector3i anchor, int face, int i, int j)
    {
        var r = Right(face);
        return new Vector3i(anchor.X + (r.X * i), anchor.Y + j, anchor.Z + (r.Z * i));
    }

    /// <summary>The cell in front of picture cell (<paramref name="i"/>, <paramref name="j"/>) — where the
    /// viewer's side of the paper is.</summary>
    public static Vector3i Front(Vector3i anchor, int face, int i, int j)
        => Backing(anchor, face, i, j) + Normal(face);

    /// <summary>The anchor of a poster whose picture cell (<paramref name="i"/>, <paramref name="j"/>) lies on
    /// <paramref name="backing"/> — the inverse of <see cref="Backing"/>.</summary>
    public static Vector3i AnchorFor(Vector3i backing, int face, int i, int j)
    {
        var r = Right(face);
        return new Vector3i(backing.X - (r.X * i), backing.Y - j, backing.Z - (r.Z * i));
    }

    /// <summary>Which picture cell of a poster lies on <paramref name="backing"/>, if any. No wrap handling: pass
    /// cells of the same unwrapped neighbourhood.</summary>
    public static bool TryLocate(Vector3i anchor, int face, int w, int h, Vector3i backing, out int i, out int j)
    {
        i = 0;
        j = backing.Y - anchor.Y;
        var r = Right(face);
        int dx = backing.X - anchor.X;
        int dz = backing.Z - anchor.Z;
        if (r.X != 0)
        {
            if (dz != 0)
            {
                return false;
            }

            i = dx * r.X;
        }
        else if (r.Z != 0)
        {
            if (dx != 0)
            {
                return false;
            }

            i = dz * r.Z;
        }
        else
        {
            return false;
        }

        return i >= 0 && i < w && j >= 0 && j < h;
    }
}
