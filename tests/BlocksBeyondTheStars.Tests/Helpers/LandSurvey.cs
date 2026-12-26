// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Counts what stands on some areas of 16 × 16 columns of one generated world, per area: the small plants and the natural set
/// dressing (boulders, crystals, dead trees and their kin). How far the counts lie apart says whether things gather in stands or
/// lie evenly over the land.
/// </summary>
public sealed class LandSurvey
{
    private const int Size = WorldConstants.ChunkSize;

    /// <summary>The rows of the prop table that gather in stands from generation 62 on: what nature put there.</summary>
    public static readonly string[] NaturalRows =
    {
        "boulder", "ice-boulder", "lava-spatter", "cairn", "crystal-shard", "crystal-cluster", "dead-tree", "fallen-log", "termite-mound", "bone-pile",
    };

    private readonly WorldGenerator _gen;
    private readonly PlanetType _planet;
    private readonly HashSet<(string Row, int X, int Z)> _roots = new(), _giants = new();
    private readonly List<(int X, int Z, int Size)> _squares = new();
    private readonly HashSet<ushort> _plants, _wet;
    private readonly ushort _crystal;
    private WorldProbe _probe;

    public LandSurvey(WorldGenerator gen, PlanetType planet, GameContent content)
    {
        (_gen, _planet, _probe) = (gen, planet, new WorldProbe(gen, planet));
        ushort Id(string key) => content.GetBlock(key)!.NumericId.Value;
        _plants = content.Blocks.Values.Where(b => FloraCatalog.Find(b.Key) is { Aquatic: false }).Select(b => b.NumericId.Value).ToHashSet();
        _wet = content.Blocks.Values.Where(b => FloraCatalog.Find(b.Key) is { Aquatic: true }).Select(b => b.NumericId.Value).ToHashSet();
        _wet.UnionWith(new[] { Id("water"), Id("ice"), Id("lava") });
        _crystal = Id("crystal");
        gen.PropCellWrittenForTest = (row, x, z, _) => _roots.Add((row, x, z));
        gen.GiantStampedForTest = (row, x, z) => _giants.Add((row, x, z));
    }

    /// <summary>The counts per area, of the areas that are nearly all land.</summary>
    public List<int> Plants { get; } = new();

    public List<int> Props { get; } = new();

    /// <summary>Every natural prop that roots in an area. A group of stones counts each stone, a group of shards once.</summary>
    public List<(string Row, int X, int Z)> Roots { get; } = new();

    /// <summary>Every giant plant whose stem stands in an area.</summary>
    public List<(string Row, int X, int Z)> Giants { get; } = new();

    public int LandColumns { get; private set; }

    public int CrystalBlocks { get; private set; }

    /// <summary>Counts <paramref name="edge"/> × <paramref name="edge"/> areas spread over the world.</summary>
    public LandSurvey Spread(int edge)
    {
        for (int a = 0; a < edge * edge; a++)
        {
            Count(-2864 + (5760 / edge / Size * Size * (a % edge)), -1376 + (2816 / edge / Size * Size * (a / edge)));
        }

        return this;
    }

    /// <summary>Counts one whole square of <paramref name="edge"/> × <paramref name="edge"/> areas, so that what stands near each other
    /// is seen together (<see cref="Neighbours"/>).</summary>
    public LandSurvey Square(int x0, int z0, int edge)
    {
        _squares.Add((x0, z0, edge * Size));
        for (int a = 0; a < edge * edge; a++)
        {
            Count(x0 + (a % edge * Size), z0 + (a / edge * Size));
        }

        return this;
    }

    /// <summary>How many neighbours within 12 blocks the things of the squares have, all together, and how many they would have if as
    /// many were strewn evenly over the land. Those near a square's edge count as neighbours only.</summary>
    public (int Found, double Even) Neighbours(IReadOnlyCollection<(string Row, int X, int Z)> things)
    {
        const int near = 12, columns = 440; // the columns within 12 blocks of one
        int found = 0, centres = 0;
        foreach (var (x0, z0, size) in _squares)
        {
            foreach (var t in things.Where(t => t.X >= x0 + near && t.X < x0 + size - near && t.Z >= z0 + near && t.Z < z0 + size - near))
            {
                centres++;
                found += things.Count(o => ((o.X - t.X) * (o.X - t.X)) + ((o.Z - t.Z) * (o.Z - t.Z)) <= near * near) - 1;
            }
        }

        return (found, centres * (double)columns * things.Count / System.Math.Max(1, LandColumns));
    }

    public void Count(int x0, int z0)
    {
        _probe = new WorldProbe(_gen, _planet); // nothing of the last area is asked for again
        _roots.Clear();
        _giants.Clear();
        int land = 0, plants = 0;
        for (int i = 0; i < Size * Size; i++)
        {
            int x = x0 + (i % Size), z = z0 + (i / Size), ground = _probe.Surface(x, z);
            ushort above = ground < 0 ? (ushort)0 : _probe.At(x, ground + 1, z).Value;
            if (ground < 0 || _wet.Contains(above))
            {
                continue;
            }

            land++;
            plants += _plants.Contains(above) ? 1 : 0;
            for (int y = ground + 1; y <= ground + 6 && _probe.At(x, y, z).Value == _crystal; y++)
            {
                CrystalBlocks++;
            }
        }

        bool Here((string Row, int X, int Z) r) => r.X >= x0 && r.X < x0 + Size && r.Z >= z0 && r.Z < z0 + Size;
        var here = _roots.Where(r => Here(r) && NaturalRows.Contains(r.Row)).ToList();
        Roots.AddRange(here);
        Giants.AddRange(_giants.Where(Here));
        LandColumns += land;
        if (land >= 230)
        {
            Plants.Add(plants);
            Props.Add(here.Count);
        }
    }

    /// <summary>The variance of the counts over their mean: 1 for an even random scatter, more when things gather.</summary>
    public static double Clump(IReadOnlyCollection<int> counts)
    {
        double mean = counts.Average();
        return counts.Sum(c => (c - mean) * (c - mean)) / (counts.Count - 1) / mean;
    }

    /// <summary>The share of areas with less than a quarter of the mean: open ground.</summary>
    public static double Open(IReadOnlyCollection<int> counts)
    {
        double mean = counts.Average();
        return counts.Count(c => c < mean / 4) / (double)counts.Count;
    }

    /// <summary>Whether the ground makes a step of two blocks or more at most <paramref name="reach"/> columns away, on one of the
    /// four sides: the foot of a wall, a rock edge.</summary>
    public bool WallWithin(int x, int z, int reach)
    {
        foreach (var (sx, sz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            for (int i = 1, last = _gen.SurfaceHeight(_planet, x, z); i <= reach; i++)
            {
                int next = _gen.SurfaceHeight(_planet, x + (i * sx), z + (i * sz));
                if (System.Math.Abs(next - last) >= 2)
                {
                    return true;
                }

                last = next;
            }
        }

        return false;
    }

    /// <summary>The small plants per land column within six blocks of open water, over the first <paramref name="wanted"/> shores
    /// of a lattice over the world.</summary>
    public (double Plants, int Columns) AtTheShore(int wanted)
    {
        int plants = 0, columns = 0;
        for (int n = 0; n < 6000 && wanted > 0; n++)
        {
            int x = n * 487 % 6000, z = (n * 211 % 2976) - 1488; // hops far apart, so the shores belong to many waters
            if (_gen.IsSurfaceWater(_planet, x, z) || !_gen.IsSurfaceWater(_planet, x + 5, z) || !_gen.IsSurfaceWater(_planet, x + 7, z + 2))
            {
                continue;
            }

            wanted--;
            _probe = new WorldProbe(_gen, _planet);
            for (int i = 0; i < 49; i++)
            {
                int px = x - 3 + (i % 7), pz = z - 3 + (i / 7), ground = _probe.Surface(px, pz);
                ushort above = ground < 0 ? (ushort)0 : _probe.At(px, ground + 1, pz).Value;
                if (ground >= 0 && !_wet.Contains(above))
                {
                    columns++;
                    plants += _plants.Contains(above) ? 1 : 0;
                }
            }
        }

        return (plants / (double)System.Math.Max(1, columns), columns);
    }
}
