// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// One texture slot of a block rendered as a built-in form (#1900): which part of the form and which face side it
/// covers, which tile it shows and — optionally — the region of that tile the face is stretched onto.
/// <para>
/// Without a slot every face shows the slice of the block's own tile it covers ("cut material"), which is right for
/// stone, wood or steel on any form. A tile that is a PICTURE of an object (the bed, the flower pot) only fits the
/// one face it was drawn for, so such a block names a region per part: the bed's two mattress tops each show half
/// of the drawn blanket, its boards the drawn frame.
/// </para>
/// </summary>
public sealed class BlockFaceTexture
{
    /// <summary>Part name (<see cref="ShapeParts.Name(ShapePart)"/>) or <c>"*"</c> for every part.</summary>
    public string Part { get; set; } = "*";

    /// <summary><c>"top"</c>, <c>"bottom"</c>, <c>"side"</c>, <c>"front"</c> (a cube with
    /// <see cref="BlockDefinition.Facing"/>, #2124) or <c>"*"</c> for every side.</summary>
    public string Side { get; set; } = "*";

    /// <summary>The tile the face shows: a block key (that block's tile) or, since #2124, the key of a bundled
    /// texture that is no block (<c>Resources/textures/&lt;key&gt;.bytes</c> — a casing side, a crate lid), which the
    /// client deals into the atlas's extras band. Null = the block's own tile.</summary>
    public string? Tile { get; set; }

    /// <summary>
    /// Optional region <c>[x0, y0, x1, y1]</c> in fractions of the tile IMAGE (0,0 = the top-left pixel as the PNG is
    /// drawn). The face is stretched onto it: (x0, y0) lands on the face's start corner and (x1, y1) on its end corner.
    /// A face's start is its lowest corner along its two axes — top and bottom faces run along X then Z, faces toward
    /// ±X along Z then height, faces toward ±Z along X then height (all in the form's own frame). So for a side face
    /// y0 is the row at its bottom edge and y1 the row at its top edge; swapping a pair mirrors that axis.
    /// Null = no stretching: the face shows the slice of the tile it covers. Built-in forms only — a plain cube face
    /// always shows its whole tile.
    /// </summary>
    public float[]? Rect { get; set; }
}

/// <summary>Resolution and validation of <see cref="BlockFaceTexture"/> slots — pure data, shared by the client's
/// mesher and the content tests.</summary>
public static class BlockFaceTextures
{
    /// <summary><see cref="BlockDefinition.TileKind"/> for a tile that shows a surface (the default).</summary>
    public const string Material = "material";

    /// <summary><see cref="BlockDefinition.TileKind"/> for a tile that is a drawing of a whole object.</summary>
    public const string Picture = "picture";

    /// <summary>The most specific slot for a part and side: part + side, then part + any side, then any part + side,
    /// then any + any. Null when none matches (the face shows the cut material of the block's own tile).</summary>
    public static BlockFaceTexture? Resolve(IReadOnlyList<BlockFaceTexture>? faces, ShapePart part, FaceSide side)
    {
        if (faces == null || faces.Count == 0)
        {
            return null;
        }

        string partName = ShapeParts.Name(part), sideName = ShapeParts.Name(side);
        BlockFaceTexture? best = null;
        int bestScore = -1;
        foreach (var f in faces)
        {
            bool anyPart = f.Part == "*", anySide = f.Side == "*";
            if ((!anyPart && f.Part != partName) || (!anySide && f.Side != sideName))
            {
                continue;
            }

            int score = (anyPart ? 0 : 2) + (anySide ? 0 : 1);
            if (score > bestScore)
            {
                best = f;
                bestScore = score;
            }
        }

        return best;
    }

    /// <summary>A slot's image region as texture coordinates (v up): the start corner (u0, v0) and end corner (u1, v1).</summary>
    public static (float U0, float V0, float U1, float V1) ToUv(float[] rect)
        => (rect[0], 1f - rect[1], rect[2], 1f - rect[3]);

    /// <summary>Everything wrong with a block's slots, as human-readable lines (empty = valid). <paramref name="tileExists"/>
    /// answers whether a tile key names a tile — a block key, or a bundled texture that is no block (#2124).</summary>
    public static List<string> Validate(BlockDefinition def, Func<string, bool> tileExists)
    {
        var problems = new List<string>();
        if (def.TileKind != null && def.TileKind != Material && def.TileKind != Picture)
        {
            problems.Add($"{def.Key}: tileKind '{def.TileKind}' is neither '{Material}' nor '{Picture}'");
        }

        if (!CubeFacing.IsValidMode(def.Facing))
        {
            problems.Add($"{def.Key}: facing '{def.Facing}' is not '{CubeFacing.Toward}', '{CubeFacing.Away}' or '{CubeFacing.Wall}'");
        }

        if (def.Faces == null)
        {
            return problems;
        }

        for (int i = 0; i < def.Faces.Count; i++)
        {
            var f = def.Faces[i];
            if (f.Part != "*" && !ShapeParts.TryParsePart(f.Part, out _))
            {
                problems.Add($"{def.Key}: faces[{i}] has unknown part '{f.Part}'");
            }

            if (f.Side != "*" && !ShapeParts.TryParseSide(f.Side, out _))
            {
                problems.Add($"{def.Key}: faces[{i}] has unknown side '{f.Side}'");
            }

            if (f.Side == ShapeParts.Name(FaceSide.Front) && def.Facing == null)
            {
                problems.Add($"{def.Key}: faces[{i}] dresses the front, but the block declares no facing");
            }

            if (f.Tile != null && !tileExists(f.Tile))
            {
                problems.Add($"{def.Key}: faces[{i}] names tile '{f.Tile}', which is neither a block nor a bundled texture");
            }

            if (f.Rect != null && (f.Rect.Length != 4 || Array.Exists(f.Rect, v => v < 0f || v > 1f || float.IsNaN(v))))
            {
                problems.Add($"{def.Key}: faces[{i}] rect must be four fractions in [0, 1]");
            }
        }

        return problems;
    }

    /// <summary>The tile keys the blocks' slots name that are NOT blocks (#2124) — the bundled textures a face shows
    /// on its own, which the client deals into the atlas's extras band. Distinct and in ordinal order, so every
    /// client (and the content tests) derive the same list, hence the same atlas slots, from the same content.
    /// #3289: the biome looks of a block (<see cref="BiomePalettes.LookKeysOf"/>) are such tiles too.</summary>
    public static List<string> TextureOnlyKeys(IEnumerable<BlockDefinition> blocks, Func<string, bool> isBlock)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var def in blocks)
        {
            foreach (string look in BiomePalettes.LookKeysOf(def))
            {
                if (!isBlock(look))
                {
                    keys.Add(look);
                }
            }

            if (def.Faces == null)
            {
                continue;
            }

            foreach (var f in def.Faces)
            {
                if (!string.IsNullOrEmpty(f.Tile) && !isBlock(f.Tile!))
                {
                    keys.Add(f.Tile!);
                }
            }
        }

        return new List<string>(keys);
    }
}
