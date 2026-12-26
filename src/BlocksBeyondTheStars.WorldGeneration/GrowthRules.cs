// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>What a plant gives when it is picked, as far as the growth forms are weighed against the small plants.</summary>
internal readonly struct GrowthYield : IEquatable<GrowthYield>
{
    public GrowthYield(int fibre, int berries, int crystals)
    {
        Fibre = fibre;
        Berries = berries;
        Crystals = crystals;
    }

    public int Fibre { get; }

    public int Berries { get; }

    public int Crystals { get; }

    /// <summary>How far a balance is from even. A crystal counts twice: it is the rarest of the three, and a plant that gives one
    /// gives fibre as well, so at even weight none would ever make room for a crystal group.</summary>
    public int Size => Math.Abs(Fibre) + Math.Abs(Berries) + (2 * Math.Abs(Crystals));

    /// <summary>The yield of a block's fixed drops.</summary>
    public static GrowthYield Of(BlockDefinition block)
    {
        int Count(string item)
        {
            int n = 0;
            foreach (var drop in block.Drops)
            {
                n += drop.Item == item ? drop.Count : 0;
            }

            return n;
        }

        return new GrowthYield(Count("plant_fiber"), Count("berries"), Count("crystal"));
    }

    /// <summary>Whether a yield says everything the block gives: one with a gift of its own has more to lose.</summary>
    public static bool Covers(BlockDefinition block)
    {
        foreach (var drop in block.Drops)
        {
            if (drop.Item is not ("plant_fiber" or "berries" or "crystal"))
            {
                return false;
            }
        }

        return true;
    }

    public GrowthYield Plus(GrowthYield o) => new GrowthYield(Fibre + o.Fibre, Berries + o.Berries, Crystals + o.Crystals);

    public GrowthYield Minus(GrowthYield o) => new GrowthYield(Fibre - o.Fibre, Berries - o.Berries, Crystals - o.Crystals);

    public bool Equals(GrowthYield other) => Fibre == other.Fibre && Berries == other.Berries && Crystals == other.Crystals;

    public override bool Equals(object? obj) => obj is GrowthYield other && Equals(other);

    public override int GetHashCode() => (Fibre * 31 + Berries) * 31 + Crystals;
}

/// <summary>A place where a bundle would like to stand: its cell from the heart's middle and its form (an index into the
/// table's forms).</summary>
internal readonly struct GrowthSpot
{
    public GrowthSpot(int dx, int dz, int form)
    {
        DX = dx;
        DZ = dz;
        Form = form;
    }

    public int DX { get; }

    public int DZ { get; }

    public int Form { get; }
}

/// <summary>A bundle that found ground: what it gives, what the small plant in its cell gave, and whether it asks for a payment
/// (a crystal group does not: it stands where no plant grows).</summary>
internal readonly struct GrowthBid
{
    public GrowthBid(GrowthYield gives, GrowthYield stands, bool free)
    {
        Gives = gives;
        Stands = stands;
        Free = free;
    }

    public GrowthYield Gives { get; }

    public GrowthYield Stands { get; }

    public bool Free { get; }
}

/// <summary>
/// The pure rules of the growth hearts (terrain generation 62): where the bundles of a heart lie around its middle, and which
/// small plants make room for them. Hashes in, numbers out — no world, no chunk.
/// </summary>
internal static class GrowthRules
{
    /// <summary>A heart is at most this far across from its middle (blocks): its cells lie within the disc.</summary>
    public const int HeartRadius = 2;

    /// <summary>How much a cell's hash may shuffle the order from the middle outwards: enough for a ragged heart, too little to
    /// put a bundle at the rim before the middle is full.</summary>
    private const double Shuffle = 0.9;

    /// <summary>The cells of a heart in the order they are filled, the middle first: the row's own form, then the bundles of
    /// its rim (<paramref name="rim"/> = −1: none).</summary>
    public static List<GrowthSpot> SpotsFor(ulong hash, GrowthFormRow row, int form, int rim)
    {
        var cells = new List<(double Rank, int X, int Z)>(21);
        for (int x = -HeartRadius; x <= HeartRadius; x++)
        {
            for (int z = -HeartRadius; z <= HeartRadius; z++)
            {
                int d2 = x * x + z * z;
                if (d2 <= HeartRadius * HeartRadius + 1)
                {
                    cells.Add((Math.Sqrt(d2) + (Shuffle * StableHashing.Unit(CellHash(hash, x, z))), x, z));
                }
            }
        }

        cells.Sort((a, b) => a.Rank.CompareTo(b.Rank));
        int own = Between(hash, 1, row.Min, row.Max);
        int all = Math.Min(cells.Count, own + (rim < 0 ? 0 : Between(hash, 2, row.RimMin, row.RimMax)));
        var spots = new List<GrowthSpot>(all);
        for (int i = 0; i < all; i++)
        {
            spots.Add(new GrowthSpot(cells[i].X, cells[i].Z, i < own ? form : rim));
        }

        return spots;
    }

    /// <summary>
    /// Settles a heart with its group, so that a hectare gives about as much as before: a bundle is planted only when the small
    /// plants can pay for its fibre, and then as many of them go as bring fibre, berries and crystal closest to even.
    /// </summary>
    /// <param name="bids">The bundles that found ground, the most wanted first.</param>
    /// <param name="small">What the group's other small plants give, in the order they would go.</param>
    /// <param name="kept">The share of them that stays in any case.</param>
    /// <param name="owed">What the heart gives up for others: a crystal plant for the crystal groups, which stand where none grows,
    /// fibre and berries for the vines. It never keeps a bundle away.</param>
    /// <param name="planted">Per bid, whether the bundle is planted.</param>
    /// <param name="gone">Per small plant, whether it makes room.</param>
    /// <returns>What is left open: above zero the group gave more than it got back.</returns>
    public static GrowthYield Settle(IReadOnlyList<GrowthBid> bids, IReadOnlyList<GrowthYield> small, double kept, GrowthYield owed,
        bool[] planted, bool[] gone)
    {
        int mayGo = (int)((1.0 - kept) * small.Count);
        double purse = 0;
        foreach (var plant in small)
        {
            purse += plant.Fibre * (1.0 - kept);
        }

        var open = default(GrowthYield).Minus(owed);
        for (int i = 0; i < bids.Count; i++)
        {
            var after = open.Plus(bids[i].Stands).Minus(bids[i].Gives);
            planted[i] = bids[i].Free || after.Fibre + owed.Fibre + purse >= 0;
            open = planted[i] ? after : open;
        }

        for (; mayGo > 0; mayGo--)
        {
            int best = -1, size = open.Size;
            for (int i = 0; i < small.Count; i++)
            {
                int left = gone[i] ? int.MaxValue : open.Plus(small[i]).Size;
                if (left < size)
                {
                    size = left;
                    best = i;
                }
            }

            if (best < 0)
            {
                break;
            }

            gone[best] = true;
            open = open.Plus(small[best]);
        }

        return open;
    }

    /// <summary>A whole number that is <paramref name="mean"/> on average over many hearts.</summary>
    public static int Owed(ulong hash, int roll, double mean)
        => (int)(mean + StableHashing.Unit(StableHashing.Mix64(hash + ((ulong)roll * 0x9E3779B97F4A7C15UL))));

    /// <summary>A number from a range, from one of a hash's independent rolls.</summary>
    private static int Between(ulong hash, int roll, int min, int max)
        => min + StableHashing.Index(StableHashing.Mix64(hash + ((ulong)roll * 0x9E3779B97F4A7C15UL)), max - min + 1);

    private static ulong CellHash(ulong hash, int x, int z)
        => StableHashing.Mix64(hash ^ ((ulong)(uint)((x * 31) + z + 1000) * 0xC2B2AE3D27D4EB4FUL));
}
