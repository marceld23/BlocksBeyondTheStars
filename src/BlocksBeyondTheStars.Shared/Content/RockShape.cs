// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>
/// #4921/#4922: everything a rock is built from — a field rock, or any rock bigger than <see cref="AsteroidRocks.BigRadius"/>.
/// Server and client build the same blocks from it (<see cref="RockShape.Build"/>), so a field sends recipes instead of
/// blocks. <see cref="Titanium"/> is how many titanium ores it holds (a field has a fixed number of them).
/// </summary>
public readonly record struct RockRecipe(uint Seed, int Radius, string Family, int Titanium)
{
    /// <summary>The text form that travels and is read back by <see cref="TryParse"/>. It starts with the version of the
    /// builder: whoever changes what <see cref="RockShape.Build"/> makes of a recipe raises it, and an older client's rocks
    /// are then sent block by block.</summary>
    public override string ToString()
        => FormattableString.Invariant($"{RockShape.Version}|{Seed}|{Radius}|{Family}|{Titanium}");

    /// <summary>Reads <see cref="ToString"/>; false for another builder's recipe or nonsense.</summary>
    public static bool TryParse(string? text, out RockRecipe recipe)
    {
        recipe = default;
        var p = (text ?? string.Empty).Split('|');
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        const System.Globalization.NumberStyles Plain = System.Globalization.NumberStyles.None;
        if (p.Length != 5 || !int.TryParse(p[0], Plain, culture, out int version) || version != RockShape.Version
            || !uint.TryParse(p[1], Plain, culture, out uint seed)
            || !int.TryParse(p[2], Plain, culture, out int radius) || radius < 1 || radius > RockShape.MaxRadius
            || !int.TryParse(p[4], Plain, culture, out int titanium))
        {
            return false;
        }

        recipe = new RockRecipe(seed, radius, p[3], titanium);
        return true;
    }
}

/// <summary>
/// #4922: builds a rock with a shape of its own — a few lumps grown together instead of a ball — of plain stone with its
/// ores in the core and in veins that come out at the surface. It holds exactly the ores its size pays
/// (<see cref="AsteroidRocks.Loot"/>), so mining it by hand and shooting it bring the same. Whole numbers only: the same
/// rock on every machine.
/// </summary>
public static class RockShape
{
    /// <summary>The builder's version (see <see cref="RockRecipe.ToString"/>).</summary>
    public const int Version = 1;

    /// <summary>The biggest rock there can be.</summary>
    public const int MaxRadius = 15;

    public const string StoneBlock = "stone";

    /// <summary>Every block a rock can hold, in the order a recipe's block ids travel in.</summary>
    public static readonly string[] Palette = { StoneBlock, "iron_ore", AsteroidRocks.TitaniumOre, "carbon", "crystal", "ice" };

    private const int Unit = 64; // one block in the sub-block units of the lumps

    private readonly record struct Lump(int X, int Y, int Z, int R);

    /// <summary>The rock's blocks: cell (around 0, 0, 0, within the radius) and block key, in a fixed order.</summary>
    public static List<KeyValuePair<Vector3i, string>> Build(RockRecipe recipe)
    {
        int r = Math.Max(1, Math.Min(MaxRadius, recipe.Radius));
        uint state = recipe.Seed | 1u;
        var lumps = Lumps(r, ref state);
        var cells = new List<Vector3i>();
        for (int x = -r; x <= r; x++)
        {
            for (int y = -r; y <= r; y++)
            {
                for (int z = -r; z <= r; z++)
                {
                    if ((x * x) + (y * y) + (z * z) <= (r * r) + 1 && Inside(lumps, x, y, z))
                    {
                        cells.Add(new Vector3i(x, y, z));
                    }
                }
            }
        }

        var ores = PlaceOres(cells, recipe, r, ref state);
        var blocks = new List<KeyValuePair<Vector3i, string>>(cells.Count);
        foreach (var c in cells)
        {
            blocks.Add(new KeyValuePair<Vector3i, string>(c, ores.TryGetValue(c, out string? ore) ? ore : StoneBlock));
        }

        return blocks;
    }

    /// <summary>Which of a rock's blocks are gone, as text: one bit per block in <see cref="Build"/>'s order. "" = none.</summary>
    public static string PackGone(IReadOnlyList<KeyValuePair<Vector3i, string>> whole, Func<Vector3i, bool> isThere)
    {
        var bits = new byte[(whole.Count + 7) / 8];
        bool any = false;
        for (int i = 0; i < whole.Count; i++)
        {
            if (!isThere(whole[i].Key))
            {
                bits[i >> 3] |= (byte)(1 << (i & 7));
                any = true;
            }
        }

        return any ? Convert.ToBase64String(bits) : string.Empty;
    }

    /// <summary>Reads <see cref="PackGone"/>; a text that does not fit the rock counts as nothing gone.</summary>
    public static HashSet<Vector3i> UnpackGone(IReadOnlyList<KeyValuePair<Vector3i, string>> whole, string? packed)
    {
        var gone = new HashSet<Vector3i>();
        var bits = new byte[(whole.Count + 7) / 8];
        if (string.IsNullOrEmpty(packed) || !Convert.TryFromBase64String(packed!, bits, out int read) || read != bits.Length)
        {
            return gone;
        }

        for (int i = 0; i < whole.Count; i++)
        {
            if ((bits[i >> 3] & (1 << (i & 7))) != 0)
            {
                gone.Add(whole[i].Key);
            }
        }

        return gone;
    }

    /// <summary>The next number of the rocks' own generator (xorshift; never 0 for a state that is not 0).</summary>
    public static uint Next(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return state;
    }

    private static int Range(int min, int max, ref uint state) => min + (int)(Next(ref state) % (uint)(max - min + 1));

    private static List<Lump> Lumps(int r, ref uint state)
    {
        int unit = r * Unit;
        var lumps = new List<Lump> { new(0, 0, 0, unit * Range(74, 88, ref state) / 100) };
        int more = 3 + (r / 2);
        for (int i = 0; i < more; i++)
        {
            int reach = unit / 2;
            lumps.Add(new Lump(
                Range(-reach, reach, ref state), Range(-reach, reach, ref state), Range(-reach, reach, ref state),
                unit * Range(38, 62, ref state) / 100));
        }

        return lumps;
    }

    private static bool Inside(List<Lump> lumps, int x, int y, int z)
    {
        foreach (var l in lumps)
        {
            long dx = (x * Unit) - l.X, dy = (y * Unit) - l.Y, dz = (z * Unit) - l.Z;
            if ((dx * dx) + (dy * dy) + (dz * dz) <= (long)l.R * l.R)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The ore cells: a third (and the titanium first) in the core, the rest along crooked veins from the middle to
    /// the surface.</summary>
    private static Dictionary<Vector3i, string> PlaceOres(List<Vector3i> cells, RockRecipe recipe, int r, ref uint state)
    {
        var loads = new List<string>();
        for (int i = 0; i < recipe.Titanium; i++)
        {
            loads.Add(AsteroidRocks.TitaniumOre);
        }

        foreach (var drop in AsteroidRocks.Loot(recipe.Family, r))
        {
            for (int i = 0; i < drop.Count && drop.Item != AsteroidRocks.TitaniumOre; i++)
            {
                loads.Add(drop.Item);
            }
        }

        var byDepth = new List<Vector3i>(cells);
        byDepth.Sort((a, b) =>
        {
            int d = Square(a).CompareTo(Square(b));
            return d != 0 ? d : a.X != b.X ? a.X.CompareTo(b.X) : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.Z.CompareTo(b.Z);
        });
        int total = Math.Min(loads.Count, cells.Count);
        int core = Math.Min(total, Math.Max(recipe.Titanium, (total + 2) / 3));
        var order = new List<Vector3i>(total);
        var taken = new HashSet<Vector3i>();
        for (int i = 0; i < core; i++)
        {
            taken.Add(byDepth[i]);
            order.Add(byDepth[i]);
        }

        GrowVeins(new HashSet<Vector3i>(cells), order, taken, total, ref state);
        for (int i = core; order.Count < total; i++)
        {
            if (taken.Add(byDepth[i]))
            {
                order.Add(byDepth[i]);
            }
        }

        var ores = new Dictionary<Vector3i, string>(total);
        for (int i = 0; i < total; i++)
        {
            ores[order[i]] = loads[i];
        }

        return ores;
    }

    private static void GrowVeins(HashSet<Vector3i> body, List<Vector3i> order, HashSet<Vector3i> taken, int total, ref uint state)
    {
        for (int vein = 0; vein < 24 && order.Count < total; vein++)
        {
            int sx = (Next(ref state) & 1) == 0 ? -1 : 1, sy = (Next(ref state) & 1) == 0 ? -1 : 1, sz = (Next(ref state) & 1) == 0 ? -1 : 1;
            int ax = Range(1, 6, ref state), ay = Range(1, 6, ref state), az = Range(1, 6, ref state);
            var at = new Vector3i(0, 0, 0);
            while (order.Count < total)
            {
                int roll = (int)(Next(ref state) % (uint)(ax + ay + az));
                at = roll < ax ? new Vector3i(at.X + sx, at.Y, at.Z)
                    : roll < ax + ay ? new Vector3i(at.X, at.Y + sy, at.Z)
                    : new Vector3i(at.X, at.Y, at.Z + sz);
                if (!body.Contains(at))
                {
                    break; // out at the surface
                }

                if (taken.Add(at))
                {
                    order.Add(at);
                }
            }
        }
    }

    private static int Square(Vector3i c) => (c.X * c.X) + (c.Y * c.Y) + (c.Z * c.Z);
}
