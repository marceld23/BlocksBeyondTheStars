// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>
/// The rock of the fly-by: a lump of real blocks with three craters and a few veins of ore, the same one every time. It is a design like
/// a ship's, so the block mesher builds it.
/// </summary>
public static class FilmRock
{
    /// <summary>The craters: the way to each and how far it cuts into a rock of radius 1.</summary>
    private static readonly (Vector3 At, float Size)[] Craters =
    {
        (Vector3.Normalize(new Vector3(0.35f, 0.30f, 1f)), 0.46f),
        (Vector3.Normalize(new Vector3(-0.80f, 0.55f, 0.35f)), 0.34f),
        (Vector3.Normalize(new Vector3(0.55f, -0.75f, -0.40f)), 0.40f),
    };

    /// <summary>The rock's cells, all inside <see cref="IntroFilm.RockRadius"/> of the middle; null without a stone block.</summary>
    public static SpaceShipDesign? Design(GameContent? content)
    {
        var stone = content?.GetBlock("stone");
        if (stone == null)
        {
            return null;
        }

        var dark = content!.GetBlock("basalt") ?? stone;
        var ore = content.GetBlock("iron_ore") ?? stone;
        const int half = (int)IntroFilm.RockRadius, size = half * 2;
        List<int> xs = new List<int>(), ys = new List<int>(), zs = new List<int>();
        var blocks = new List<ushort>();
        for (int i = 0; i < size * size * size; i++)
        {
            int x = i / (size * size), y = i / size % size, z = i % size;
            var at = new Vector3(x + 0.5f - half, y + 0.5f - half, z + 0.5f - half) / IntroFilm.RockRadius;
            if (!Inside(at))
            {
                continue;
            }

            float vein = MathF.Sin((at.X * 7.1f) + (at.Y * 3.7f) + 0.6f) * MathF.Sin((at.Z * 6.3f) - (at.Y * 5.1f) + 1.9f);
            xs.Add(x);
            ys.Add(y);
            zs.Add(z);
            blocks.Add((vein > 0.86f ? ore : vein < -0.45f ? dark : stone).NumericId.Value);
        }

        return new SpaceShipDesign
        {
            Id = "film:rock",
            Kind = "asteroid",
            Width = size,
            Height = size,
            Length = size,
            X = xs.ToArray(),
            Y = ys.ToArray(),
            Z = zs.ToArray(),
            Block = blocks.ToArray(),
        };
    }

    private static bool Inside(Vector3 at)
    {
        float far = at.Length();
        if (far > 0.93f)
        {
            return false; // a cell's corner may stick out by half its diagonal
        }

        var way = at / MathF.Max(far, 1e-3f);
        float lumps = 0.80f + (0.08f * MathF.Sin((way.X * 5.3f) + (way.Z * 2.1f) + 0.4f)) + (0.07f * MathF.Sin((way.Y * 6.1f) - (way.X * 3.2f) + 2.2f))
            - (0.10f * way.Y * way.Y);
        if (far > lumps)
        {
            return false;
        }

        foreach (var (crater, cut) in Craters)
        {
            if ((at - (crater * 1.02f)).Length() < cut)
            {
                return false;
            }
        }

        return true;
    }
}
