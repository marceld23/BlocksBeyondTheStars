// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Client.Core;

/// <summary>One lamp of a ship's cabin, in the ship's own blocks.</summary>
public readonly struct CabinLamp
{
    public CabinLamp(Vector3 lens, Vector3 color, float level)
    {
        Lens = lens;
        Color = color;
        Level = level;
    }

    /// <summary>The middle of the glowing underside.</summary>
    public Vector3 Lens { get; }

    /// <summary>The light it gives, linear: 1 is a full white lamp.</summary>
    public Vector3 Color { get; }

    /// <summary>What the baked light holds at the lens if this lamp is alone, 0..1.</summary>
    public float Level { get; }
}

/// <summary>
/// Which lights of a parked ship are the lamps of its cabin, and which of them the shader gets (docs/developer/LOOK.md §15). A lamp hangs
/// from something and has room under it: a light strip in a wall, the lights on the wings and a lamp standing on a table are none, their
/// light stays the baked one.
/// </summary>
public static class CabinLampRules
{
    /// <summary>So many lamps light the cabin at a time (the arrays of CabinLamps.hlsl).</summary>
    public const int Most = 8;

    /// <summary>The radius of the round lens in the middle of a lamp block's underside.</summary>
    public const float LensRadius = 0.33f;

    /// <summary>A level this wide has to be free to be a deck: a table or a bunk is none.</summary>
    private const int DeckCells = 6;

    /// <summary>The way over which a lamp gives its place to a nearer one, so that none goes on or off at once.</summary>
    private const float HandOver = 1.5f;

    /// <summary>A lamp of a smaller reach starts weaker (ChunkMesher.NaturalEmitterLevel).</summary>
    private const float ShortStart = 0.8f;

    /// <summary>The baked light loses this much per block on its way from a full lamp.</summary>
    private const float Step = 1f / BlockLight.DefaultRadius;

    /// <summary>How far over its cell's floor a lamp's glowing underside hangs, by the block's key (DeviceFormLamps).</summary>
    public static float LensHeight(string? key) => key switch
    {
        "light_panel" => 7f / 8f,
        "ceiling_lamp" => 2f / 8f,
        "ring_lamp" or "wall_lamp" or "neon_tube" => 3f / 8f,
        _ => 0f,
    };

    /// <summary>The lamps of a cabin among the <paramref name="lights"/> of a ship (cell and packed light, <see cref="BlockLight"/>): the
    /// blocks made to be lamps, and what a player gave a glow (<paramref name="glowing"/>). <paramref name="size"/> = the hull's box.</summary>
    public static List<CabinLamp> Find(GameContent content, IEnumerable<(Vector3i Pos, int Rgb)> lights, Vector3i size,
        Func<Vector3i, BlockId> blockAt, Func<Vector3i, bool> glowing)
    {
        var lamps = new List<CabinLamp>();
        foreach (var (cell, packed) in lights)
        {
            var def = content.BlockById(blockAt(cell));
            if ((def?.Category == "light" || glowing(cell)) && IsLamp(cell, size, c => !blockAt(c).IsAir))
            {
                lamps.Add(Lamp(cell, packed, LensHeight(def?.Key)));
            }
        }

        return lamps;
    }

    /// <summary>Whether the light in <paramref name="cell"/> is a lamp of the cabin. <paramref name="size"/> = the hull's box,
    /// <paramref name="filled"/> = a cell of the ship that is not air.</summary>
    public static bool IsLamp(Vector3i cell, Vector3i size, Func<Vector3i, bool> filled)
    {
        bool Filled(int x, int y, int z) => filled(new Vector3i(cell.X + x, cell.Y + y, cell.Z + z));
        bool inHull = cell.X >= 0 && cell.Y >= 1 && cell.Z >= 0 && cell.X < size.X && cell.Y < size.Y && cell.Z < size.Z;
        if (!inHull || Filled(0, -1, 0))
        {
            return false;
        }

        // Under a roof, or set into the roof itself.
        return Filled(0, 1, 0) || Filled(0, 2, 0) || (Filled(-1, 0, 0) && Filled(1, 0, 0)) || (Filled(0, 0, -1) && Filled(0, 0, 1));
    }

    /// <summary>The lamp a light cell is: <paramref name="packed"/> its light (<see cref="BlockLight"/>), <paramref name="lensHeight"/>
    /// from <see cref="LensHeight"/>.</summary>
    public static CabinLamp Lamp(Vector3i cell, int packed, float lensHeight)
    {
        int reach = BlockLight.RadiusFrom(packed);
        bool full = reach >= BlockLight.DefaultRadius;
        float start = full ? 1f : ShortStart;
        int rgb = BlockLight.ColorFrom(packed);
        float peak = Math.Max((rgb >> 16) & 0xFF, Math.Max((rgb >> 8) & 0xFF, rgb & 0xFF)) / 255f; // the flood of a dyed lamp starts at its strongest channel
        return new CabinLamp(
            new Vector3(cell.X + 0.5f, cell.Y + lensHeight, cell.Z + 0.5f),
            Linear(rgb) * (start * reach * Step),
            (start * peak) - ((0.5f - lensHeight) * Step));
    }

    /// <summary>The lamps nearest to <paramref name="eye"/>, at most <see cref="Most"/>, into <paramref name="picked"/>. A lamp that is nearly
    /// as far away as the first one left out is weak already. Returns how many there are.</summary>
    public static int Nearest(IReadOnlyList<CabinLamp> lamps, Vector3 eye, CabinLamp[] picked)
    {
        Span<int> order = stackalloc int[Most + 1];
        Span<float> away = stackalloc float[Most + 1];
        int n = 0;
        for (int i = 0; i < lamps.Count; i++)
        {
            float d = Vector3.Distance(lamps[i].Lens, eye);
            int at = n;
            while (at > 0 && away[at - 1] > d)
            {
                at--;
            }

            if (at > Most)
            {
                continue;
            }

            n = Math.Min(n + 1, Most + 1);
            for (int k = n - 1; k > at; k--)
            {
                order[k] = order[k - 1];
                away[k] = away[k - 1];
            }

            order[at] = i;
            away[at] = d;
        }

        int count = Math.Min(n, Most);
        for (int k = 0; k < count; k++)
        {
            float share = n > Most ? Math.Clamp((away[Most] - away[k]) / HandOver, 0f, 1f) : 1f;
            CabinLamp lamp = lamps[order[k]];
            picked[k] = new CabinLamp(lamp.Lens, lamp.Color * share, lamp.Level - (0.6f * (1f - share))); // its baked light comes back meanwhile
        }

        return count;
    }

    /// <summary>The height of the deck the eye is over: the nearest level under <paramref name="eyeHeight"/> with enough free floor. -1 = none.</summary>
    public static int Deck(Vector3i size, Func<Vector3i, bool> filled, float eyeHeight)
    {
        for (int y = Math.Min((int)MathF.Floor(eyeHeight), size.Y - 1); y > 0; y--)
        {
            int free = 0;
            for (int x = 0; x < size.X; x++)
            {
                for (int z = 0; z < size.Z; z++)
                {
                    if (filled(new Vector3i(x, y - 1, z)) && !filled(new Vector3i(x, y, z)) && !filled(new Vector3i(x, y + 1, z)) && ++free >= DeckCells)
                    {
                        return y;
                    }
                }
            }
        }

        return -1;
    }

    /// <summary>A lamp's colour as the light it gives: linear, with the brightness it had before (ChunkMesher.DisplayLight).</summary>
    private static Vector3 Linear(int rgb)
    {
        var w = new Vector3(0.2126f, 0.7152f, 0.0722f);
        var shown = new Vector3((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF) / 255f;
        float level = Math.Max(shown.X, Math.Max(shown.Y, shown.Z));
        if (level <= 0f)
        {
            return Vector3.Zero;
        }

        shown /= level;
        var linear = new Vector3(Linear(shown.X), Linear(shown.Y), Linear(shown.Z));
        return linear * (level * Math.Clamp(Vector3.Dot(w, shown) / Vector3.Dot(w, linear), 1f, 1.5f));
    }

    private static float Linear(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
}
