// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a crown body is made of.</summary>
    public enum CrownBodyKind : byte
    {
        /// <summary>No crown body: an ordinary block.</summary>
        None,

        /// <summary>The petals of the giant flower: loose small cubes, like a tree crown.</summary>
        Petals,

        /// <summary>The leaves of the giant flower: a stiff slab with a closed core.</summary>
        Slab,

        /// <summary>The cap of a giant mushroom: stiff, a closed core and a closed underside with gills.</summary>
        Cap,

        /// <summary>The blossoms of the Fifi plant: loose small cubes that glow.</summary>
        Blossom,
    }

    /// <summary>
    /// The solid blocks a big plant wears as its crown (#4724). They look like the tree crowns (small cubes near the eye, a
    /// painted cube beyond), but they are no tree crowns in the rules: <c>TreeFoliage.Keys</c> also decides collision, light,
    /// fire, doors and what creatures walk through, and there these four stay full, solid cubes.
    /// </summary>
    public static class CrownBodies
    {
        private static readonly Dictionary<string, CrownBodyKind> Kinds = new Dictionary<string, CrownBodyKind>(StringComparer.Ordinal)
        {
            ["paul_petals"] = CrownBodyKind.Petals,
            ["paul_leaf"] = CrownBodyKind.Slab,
            ["mushroom_cap"] = CrownBodyKind.Cap,
            ["fifi_blossom"] = CrownBodyKind.Blossom,
        };

        /// <summary>The block keys of the crown bodies.</summary>
        public static IReadOnlyCollection<string> Keys => Kinds.Keys;

        public static CrownBodyKind KindOf(string? key)
            => key != null && Kinds.TryGetValue(key, out var kind) ? kind : CrownBodyKind.None;

        /// <summary>A stiff body: a closed cube in the middle of the cell, and no movement in the wind.</summary>
        public static bool HasCore(CrownBodyKind kind) => kind == CrownBodyKind.Slab || kind == CrownBodyKind.Cap;

        /// <summary>Whether a cell is drawn as a crown body or as the plain cube. A cell a player placed or changed stays the
        /// smooth cube it was built with; a Fifi blossom does not, so that a planted Fifi plant, whose cells all count as
        /// changed, looks like a wild one. A cell with a building form, a turned front or a painted picture keeps that.</summary>
        public static bool Shown(CrownBodyKind kind, bool changed, int shapeDescriptor)
            => kind != CrownBodyKind.None && shapeDescriptor == 0 && (!changed || kind == CrownBodyKind.Blossom);

        /// <summary>Whether a crown body draws its face toward a neighbour. <paramref name="open"/> = a full cube would draw it.
        /// Where clusters replace the painted cube near the eye, the body also draws the face it presses against a solid block:
        /// that block's edge is cut there, and the cut would open onto nothing. Two bodies seal each other while they move alike;
        /// a swaying petal leaves a slit beside a giant leaf that stands still, so there both draw.</summary>
        public static bool DrawsFace(bool clusters, CrownBodyKind body, CrownBodyKind neighbour, bool open)
            => open || (clusters && (neighbour == CrownBodyKind.None || HasCore(body) != HasCore(neighbour)));

        /// <summary>Whether the cell needs only the cheap filling: nothing around it can be looked through.
        /// <paramref name="bodies"/> and <paramref name="sealing"/> = the sides (bits) with another crown body or a solid cube.</summary>
        public static bool Inside(int bodies, int sealing) => ((bodies | sealing) & 63) == 63;

        /// <summary>The place on the block's picture (0..1, the middle of one of its 8 × 8 fields) a small cube takes its one
        /// colour from, by the cube's middle in the cell.</summary>
        public static Vector2 ColourPlace(Vector3 middle)
            => new Vector2(Field(middle.X + (middle.Y * 0.37f)), Field(middle.Z + (middle.Y * 0.61f)));

        private static float Field(float at)
        {
            float f = at - MathF.Floor(at);
            return (MathF.Min(MathF.Floor(f * 8f), 7f) + 0.5f) / 8f;
        }
    }
}
