// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>
/// #4922: what an asteroid field is made of. Every rolled star system has one: about 90 rocks of radius 2 to 7 in a band of
/// 240 by 400 flight units. Which rocks it has — size, family, titanium — depends on the field's seed and the rock's number
/// alone, so a rock that is half mined stays itself whatever changes around it. The place of each rock comes from
/// <c>AsteroidFieldPlanner</c>.
/// </summary>
public static class AsteroidFieldRules
{
    /// <summary>The ids of a field's rocks: <c>rock:&lt;field&gt;:&lt;number&gt;</c>.</summary>
    public const string RockIdPrefix = "rock:";

    /// <summary>The most rocks a field can have (the world option at "frequent").</summary>
    public const int MaxRocks = 120;

    /// <summary>The rocks of a field at the normal setting.</summary>
    public const int NormalRocks = 90;

    /// <summary>The titanium ore in the first <see cref="NormalRocks"/> rocks together — 30 plates, for laser and drill alike.</summary>
    public const int NormalTitanium = 60;

    /// <summary>The titanium ore in the rocks beyond them.</summary>
    public const int ExtraTitanium = 20;

    /// <summary>Seconds after a rock was last mined until it is whole again.</summary>
    public const double RegrowSeconds = 2 * 60 * 60;

    /// <summary>The first rocks of a field are small and near its middle.</summary>
    public const int NearRocks = 6;

    private const int GroupSize = 45;

    // Per 45 rocks, and for the last 30: how many of radius 2, 3, 4, 5, 6 and 7.
    private static readonly int[] GroupRadii = { 12, 12, 9, 6, 4, 2 };
    private static readonly int[] TailRadii = { 8, 8, 6, 4, 3, 1 };

    // The same for the families. Ice has next to no use, so a field has far less of it than the rocks near a launch.
    private static readonly (string Family, int Count, int Tail)[] GroupFamilies =
    {
        (AsteroidRocks.Stony, 22, 15),
        (AsteroidRocks.Metallic, 13, 8),
        (AsteroidRocks.Carbonaceous, 5, 4),
        (AsteroidRocks.Crystalline, 3, 2),
        (AsteroidRocks.Icy, 2, 1),
    };

    /// <summary>How many rocks a field has under the world option "asteroid fields"; 0 = no fields, every system keeps the few
    /// rocks it had around its asteroids.</summary>
    public static int RocksFor(Frequency frequency) => frequency switch
    {
        Frequency.Off => 0,
        Frequency.VeryRare => 30,
        Frequency.Rare => 60,
        Frequency.Frequent => MaxRocks,
        _ => NormalRocks,
    };

    public static string RockId(string fieldKey, int index)
        => RockIdPrefix + fieldKey + ":" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The first <paramref name="count"/> rocks of the field with this seed. A shorter list is the start of a longer
    /// one.</summary>
    public static List<RockRecipe> Rocks(uint fieldSeed, int count)
    {
        uint state = fieldSeed | 1u;
        var rocks = new List<RockRecipe>(MaxRocks);
        for (int group = 0; group * GroupSize < MaxRocks; group++)
        {
            AddGroup(rocks, tail: (group + 1) * GroupSize > MaxRocks, ref state);
        }

        count = Math.Max(0, Math.Min(MaxRocks, count));
        rocks.RemoveRange(count, MaxRocks - count);
        return rocks;
    }

    private static void AddGroup(List<RockRecipe> rocks, bool tail, ref uint state)
    {
        var radii = new List<int>();
        for (int i = 0; i < GroupRadii.Length; i++)
        {
            Add(radii, i + 2, tail ? TailRadii[i] : GroupRadii[i]);
        }

        var families = new List<string>();
        foreach (var (family, count, rest) in GroupFamilies)
        {
            Add(families, family, tail ? rest : count);
        }

        Shuffle(radii, ref state);
        Shuffle(families, ref state);
        if (rocks.Count == 0)
        {
            SmallFirst(radii);
        }

        var titanium = Titanium(radii, families, tail ? ExtraTitanium : NormalTitanium / 2);
        for (int i = 0; i < radii.Count; i++)
        {
            rocks.Add(new RockRecipe(RockShape.Next(ref state), radii[i], families[i], titanium[i]));
        }
    }

    private static void Add<T>(List<T> list, T item, int count)
    {
        for (int i = 0; i < count; i++)
        {
            list.Add(item);
        }
    }

    private static void Shuffle<T>(List<T> list, ref uint state)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = (int)(RockShape.Next(ref state) % (uint)(i + 1));
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static void SmallFirst(List<int> radii)
    {
        int from = NearRocks;
        for (int i = 0; i < NearRocks; i++)
        {
            if (radii[i] > AsteroidRocks.BigRadius)
            {
                while (radii[from] > AsteroidRocks.BigRadius)
                {
                    from++;
                }

                (radii[i], radii[from]) = (radii[from], radii[i]);
            }
        }
    }

    /// <summary>Shares the titanium among the metallic rocks by their hull, to the last ore.</summary>
    private static int[] Titanium(List<int> radii, List<string> families, int total)
    {
        var share = new int[radii.Count];
        var metallic = new List<int>();
        int hulls = 0;
        for (int i = 0; i < radii.Count; i++)
        {
            if (families[i] == AsteroidRocks.Metallic)
            {
                metallic.Add(i);
                hulls += HullOf(radii[i]);
            }
        }

        int left = total;
        foreach (int i in metallic)
        {
            share[i] = total * HullOf(radii[i]) / hulls;
            left -= share[i];
        }

        // What the whole numbers left over goes to the rocks that lost most by them.
        metallic.Sort((a, b) =>
        {
            int c = (total * HullOf(radii[b]) % hulls).CompareTo(total * HullOf(radii[a]) % hulls);
            return c != 0 ? c : a.CompareTo(b);
        });
        for (int i = 0; i < left; i++)
        {
            share[metallic[i % metallic.Count]]++;
        }

        return share;
    }

    private static int HullOf(int radius) => AsteroidRocks.Hull(radius, radius == 2 ? 33 : 123);
}
