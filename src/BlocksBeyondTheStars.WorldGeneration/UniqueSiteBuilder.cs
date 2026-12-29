// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// The geometry of the galaxy's one-of-a-kind surface sites (#1129; #3522 moved it out of <c>GameServerUniqueSites</c>):
/// the Singing Shrine and the Sealed Observatory, each around its centre column with its floor on the ground row
/// (<c>groundY</c>, the measured surface — the plinth and the floor disc replace the top terrain cells). Neither reads the
/// ground: both stand as built on whatever is there. Their loot spots end the emission (the server spawns that loot on every
/// load from its own generator).
/// <para>With the look (#4817, <see cref="StoryForms"/>) the shrine's dark pillars get a pointed head and a low kerb on both sides, and
/// the observatory's dome sits on a closed ring of stone whose outer edge is cut.</para>
/// </summary>
public static class UniqueSiteBuilder
{
    /// <summary>The Singing Shrine: a brick plinth, a ring of rune pillars, a humming green beacon — and glowing strip-light
    /// "voices" between the stones. Nothing without ancient brick and rune stone in the content.</summary>
    public static void BuildShrine(IStructureCellSink sink, GameContent content, int cx, int groundY, int cz)
    {
        var brick = content.GetBlock("ancient_brick")?.NumericId ?? BlockId.Air;
        var rune = content.GetBlock("rune_stone")?.NumericId ?? BlockId.Air;
        var beam = content.GetBlock("beam_block")?.NumericId ?? BlockId.Air;
        var light = content.GetBlock("strip_light_cyan")?.NumericId ?? BlockId.Air;
        if (brick.IsAir || rune.IsAir)
        {
            return;
        }

        for (int dx = -6; dx <= 6; dx++)
            for (int dz = -6; dz <= 6; dz++)
            {
                if (dx * dx + dz * dz <= 36)
                {
                    sink.Put(cx + dx, groundY, cz + dz, brick);
                }
            }

        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4.0;
            int px = cx + (int)Math.Round(Math.Cos(a) * 5.0);
            int pz = cz + (int)Math.Round(Math.Sin(a) * 5.0);
            for (int dy = 1; dy <= 3; dy++)
            {
                sink.Put(px, groundY + dy, pz, rune);
            }

            if (!light.IsAir && i % 2 == 0)
            {
                sink.Put(px, groundY + 4, pz, light); // the "voices": four softly glowing crowns
            }
        }

        if (StoryForms.Wanted(sink))
        {
            BuildShrineEdges(sink, content, cx, groundY, cz, brick);
        }

        sink.Put(cx, groundY + 1, cz, rune);
        sink.Put(cx, groundY + 2, cz, rune);
        if (!beam.IsAir)
        {
            sink.Put(cx, groundY + 3, cz, beam); // the shrine's green song, visible from afar
        }

        sink.Mark("relic_cache", cx + 2, groundY + 1, cz);
    }

    /// <summary>The four pillars that carry no light: a point of brick on top and a kerb to both sides along the edge of the disc, falling
    /// away to the lit pillars, where the ways in are; and a foot round the stone in the middle.</summary>
    private static void BuildShrineEdges(IStructureCellSink sink, GameContent content, int cx, int groundY, int cz, BlockId brick)
    {
        void OnDisc(int dx, int dz, int form)
        {
            if (StoryForms.IsFree(sink, content, cx + dx, groundY + 1, cz + dz))
            {
                sink.PutForm(cx + dx, groundY + 1, cz + dz, brick, form);
            }
        }

        int slab = ShapeCode.Pack(BlockShape.Slab, 0);
        for (int sx = 2; sx < 4; sx++)
            for (int sz = 4; sz < 6; sz++)
            {
                int dx = HullEdgeForms.Sides[sx].X, dz = HullEdgeForms.Sides[sz].Z;
                sink.PutForm(cx + (dx * 4), groundY + 4, cz + (dz * 4), brick, ShapeCode.Pack(BlockShape.Pyramid, 0));
                OnDisc(dx * 5, dz * 3, slab);
                OnDisc(dx * 5, dz * 2, StoryForms.LowRamp(sz ^ 1));
                OnDisc(dx * 3, dz * 5, slab);
                OnDisc(dx * 2, dz * 5, StoryForms.LowRamp(sx ^ 1));
            }

        for (int side = 2; side < 6; side++)
        {
            OnDisc(HullEdgeForms.Sides[side].X, HullEdgeForms.Sides[side].Z, StoryForms.LowRamp(side));
        }
    }

    /// <summary>The Sealed Observatory: a granite drum under a glass dome, one narrow entrance in the south, and the old
    /// Service's survey terminal still blinking inside. Nothing without granite and glass in the content.</summary>
    public static void BuildObservatory(IStructureCellSink sink, GameContent content, int cx, int groundY, int cz)
    {
        var stone = content.GetBlock("granite")?.NumericId ?? BlockId.Air;
        var glass = content.GetBlock("glass")?.NumericId ?? BlockId.Air;
        if (stone.IsAir || glass.IsAir)
        {
            return;
        }

        for (int dx = -4; dx <= 4; dx++)
            for (int dz = -4; dz <= 4; dz++)
            {
                int r2 = dx * dx + dz * dz;
                if (r2 > 16)
                {
                    continue;
                }

                sink.Put(cx + dx, groundY, cz + dz, stone); // floor disc
                if (r2 >= 12) // the drum wall, with a 2-tall south doorway
                {
                    bool doorway = dx == 0 && dz > 0;
                    for (int dy = 1; dy <= 2 && !doorway; dy++)
                    {
                        sink.Put(cx + dx, groundY + dy, cz + dz, stone);
                    }

                    sink.Put(cx + dx, groundY + 3, cz + dz, stone); // lintel ring closes over the door
                }
            }

        if (StoryForms.Wanted(sink))
        {
            BuildDomeSeat(sink, cx, groundY + 3, cz, stone);
        }

        // The dome: shrinking glass rings up to the cap.
        for (int dy = 4; dy <= 6; dy++)
        {
            int r = 6 - dy + 1; // 3, 2, 1
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (dx * dx + dz * dz >= (r - 1) * (r - 1) && dx * dx + dz * dz <= r * r)
                    {
                        sink.Put(cx + dx, groundY + dy, cz + dz, glass);
                    }
                }
        }

        sink.Put(cx, groundY + 7, cz, glass); // the cap
        sink.Mark("data_terminal", cx, groundY + 1, cz);
    }

    /// <summary>The row of the lintels as a whole ring, over everybody's head: its outer edge falls away, and under the lowest glass lies a
    /// coved stone.</summary>
    private static void BuildDomeSeat(IStructureCellSink sink, int cx, int y, int cz, BlockId stone)
    {
        static bool Drum(int dx, int dz) => (dx * dx) + (dz * dz) <= 16;
        static bool Hall(int dx, int dz) => Math.Max(Math.Abs(dx), Math.Abs(dz)) <= 2;
        for (int dx = -4; dx <= 4; dx++)
            for (int dz = -4; dz <= 4; dz++)
            {
                int form = Hall(dx, dz) ? StoryForms.Cove(Hall, dx, dz) : StoryForms.Edge(Drum, dx, dz);
                if (form != 0 || (Drum(dx, dz) && !Hall(dx, dz))) // before a lintel lies a whole stone: the dome's widest panes rest on it
                {
                    sink.PutForm(cx + dx, y, cz + dz, stone, form);
                }
            }
    }
}
