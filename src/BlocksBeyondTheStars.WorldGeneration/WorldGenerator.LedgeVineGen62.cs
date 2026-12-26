// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Terrain generation 62 — the ledge vines, partial of <see cref="WorldGenerator"/>: curtains of leafy strands before walls of
/// <see cref="LedgeWall"/> blocks and more, a cliff's face or the rim of a sky island. Every cell holds on to the block beside it.
/// <para>
/// The world is laid out in stretches of <see cref="LedgeStretch"/> columns, never in line with the chunks, and a stretch's hash
/// says whether it has a curtain, how wide it is and where it begins. Whether a column hangs a strand and how long it is follows
/// from that, from the column and from its neighbour's profile — seed and world position alone, so a curtain that lies across a
/// chunk's edge goes on behind it.
/// </para>
/// </summary>
public sealed partial class WorldGenerator
{
    private const long LedgeStretchSalt = 0x62_6E0B07, LedgeStrandSalt = 0x62_6E0B08;

    private const int LedgeWall = 3;
    private const int LedgeStretch = 22;
    private const int LedgeLongest = 4;

    /// <summary>How far above the ground (or the water) the lowest cell of a strand is: one block stays open under it.</summary>
    private const int LedgeFoot = 2;

    /// <summary>One column of a curtain: its cell in the chunk, its place in the world, how long its strand may get, and the strands
    /// it has so far.</summary>
    private readonly struct LedgeColumn
    {
        public LedgeColumn(int lx, int lz, int x, int z, int length, ColumnProfile profile, List<(int Top, int Bottom)> strands)
        {
            Lx = lx;
            Lz = lz;
            X = x;
            Z = z;
            Length = length;
            Profile = profile;
            Strands = strands;
        }

        public readonly int Lx, Lz, X, Z, Length;
        public readonly ColumnProfile Profile;
        public readonly List<(int Top, int Bottom)> Strands;
    }

    private void StampLedgeVines(ChunkData chunk, FillContext k, GrowthPlan plan, System.ReadOnlySpan<int> groundTops)
    {
        const int cs = WorldConstants.ChunkSize;
        if (plan.LedgeShare <= 0.0)
        {
            return;
        }

        var p = new GrowthProbe(k, BuildColumnContext(k), plan);
        var strands = new List<(int Top, int Bottom)>();
        for (int i = 0; i < cs * cs; i++)
        {
            if (groundTops[i] + LedgeFoot >= k.Origin.Y + cs)
            {
                continue; // the chunk ends in this column's rock
            }

            int x = WorldConstants.WrapX(k.Origin.X + (i / cs), _circumference), z = Wz(k.Origin.Z + (i % cs));
            bool eastWest = InLedgeCurtain(k.Seed, plan, alongZ: true, x, z), northSouth = InLedgeCurtain(k.Seed, plan, alongZ: false, x, z);
            if (!eastWest && !northSouth)
            {
                continue;
            }

            ulong roll = StableHashing.Mix64(unchecked((ulong)(k.Seed + LedgeStrandSalt)) ^ (((ulong)(uint)x << 32) | (uint)z));
            strands.Clear();
            var at = new LedgeColumn(i / cs, i % cs, x, z, 1 + StableHashing.Index(roll, LedgeLongest), GrowthColumn(p, x, z), strands);
            foreach (var (sx, sz) in GrowthSides)
            {
                if (sx != 0 ? eastWest : northSouth)
                {
                    HangLedgeStrands(chunk, p, at, x + sx, z + sz);
                }
            }
        }
    }

    /// <summary>Whether a column lies in the curtain of its stretch: for the walls that run along z (they face east or west), or
    /// for those that run along x.</summary>
    private bool InLedgeCurtain(long seed, GrowthPlan plan, bool alongZ, int x, int z)
    {
        int lat = LatPeriod, down = z + (lat / 2);
        int i = LedgeStretchAt(x, _circumference, out int atX, out int sizeX), j = LedgeStretchAt(down, lat, out int atZ, out int sizeZ);
        ulong h = StableHashing.Mix64(unchecked((ulong)(seed + LedgeStretchSalt + (alongZ ? 1L : 0L) * 0x10000L)) ^ (((ulong)(uint)i << 32) | (uint)j));
        if (StableHashing.Unit(h) >= plan.LedgeShare)
        {
            return false;
        }

        var row = plan.Rows[plan.Ledge];
        int size = alongZ ? sizeZ : sizeX, at = alongZ ? atZ : atX;
        int width = System.Math.Min(size, row.Min + StableHashing.Index(StableHashing.Mix64(h + 1UL), row.Max - row.Min + 1));
        int begin = StableHashing.Index(StableHashing.Mix64(h + 2UL), size - width); // the last column stays free: no two curtains join
        return at >= begin && at < begin + width;
    }

    /// <summary>The stretch a coordinate (0..<paramref name="period"/> − 1) falls into, its place in it and the stretch's size: a whole
    /// number of them goes round the world, so a few are a column wider.</summary>
    private static int LedgeStretchAt(int at, int period, out int place, out int size)
    {
        int count = System.Math.Max(1, period / LedgeStretch);
        int index = (int)((long)at * count / period);
        int first = (int)((((long)index * period) + count - 1) / count), next = (int)(((((long)index + 1) * period) + count - 1) / count);
        place = at - first;
        size = next - first;
        return index;
    }

    /// <summary>Hangs what the neighbouring column holds: a strand before its ground, and one before each band of rock over it.</summary>
    private void HangLedgeStrands(ChunkData chunk, in GrowthProbe p, in LedgeColumn at, int wx, int wz)
    {
        var wall = GrowthColumn(p, wx, wz);
        int ground = System.Math.Max(at.Profile.SeabedY, at.Profile.WaterTop);
        if (wall.SeabedY - ground >= LedgeWall && wall.WaterTop <= wall.SeabedY && wall.OilSeepLo == int.MaxValue
            && p.Plan.Hosts[p.Plan.Ledge].Contains(wall.SurfaceId.Value))
        {
            HangLedgeStrand(chunk, p, at, wall, wx, wz, wall.SeabedY, ground + LedgeFoot);
        }

        foreach (var band in wall.Bands)
        {
            bool rock = band.Kind is BandKind.Island or BandKind.Crown or BandKind.Rock or BandKind.Cap;
            if (rock && (p.K.IceId.IsAir || band.Material != p.K.IceId))
            {
                // A thin rim is no wall: one cell beside its underside, where a longer strand would have nothing to hold on to.
                int top = band.Top - band.Bottom + 1 >= LedgeWall ? band.Top : band.Bottom;
                HangLedgeStrand(chunk, p, at, wall, wx, wz, top, System.Math.Max(ground + LedgeFoot, band.Bottom));
            }
        }
    }

    /// <summary>Writes one strand from <paramref name="top"/> down to <paramref name="low"/> at most, into air only.</summary>
    private void HangLedgeStrand(ChunkData chunk, in GrowthProbe p, in LedgeColumn at, ColumnProfile wall, int wx, int wz, int top, int low)
    {
        int length = at.Length;
        foreach (var band in at.Profile.Bands)
        {
            if (band.Bottom <= top + 1 && band.Top >= top)
            {
                (top, length) = (band.Bottom - 1, 1); // an overhang closes on the wall: one cell in its shade
            }
            else if (band.Top < top)
            {
                low = System.Math.Max(low, band.Top + LedgeFoot);
            }
        }

        const int cs = WorldConstants.ChunkSize;
        int bottom = System.Math.Max(low, top - length + 1), y0 = p.K.Origin.Y;
        foreach (var other in at.Strands)
        {
            if (top >= other.Bottom - 1 && bottom <= other.Top + 1)
            {
                return; // two walls of one column: strands that meet would read as one of up to eight cells
            }
        }

        if (top < bottom)
        {
            return;
        }

        at.Strands.Add((top, bottom)); // before the look at this chunk's share: the chunks above and below must count the same strands
        if (bottom >= y0 + cs || top < y0 || LedgeKeepsOut(p, at, wx, wz))
        {
            return;
        }

        var caves = default(TorusColumnSampler);
        for (int y = top; y >= bottom; y--)
        {
            if (LedgeWallIsOpen(p, wall, wx, wz, y, ref caves))
            {
                return; // a cave mouth in the wall: the strand ends above it
            }

            if (y >= y0 && y < y0 + cs && chunk.Get(at.Lx, y - y0, at.Lz).IsAir)
            {
                chunk.Set(at.Lx, y - y0, at.Lz, p.Plan.Ids[p.Plan.Ledge]);
            }
        }
    }

    /// <summary>Whether a later pass clears the ground here or takes the wall away: a shrine, a reserved site, a landing pad.</summary>
    private bool LedgeKeepsOut(in GrowthProbe p, in LedgeColumn at, int wx, int wz)
        => RuneShrineClaims(p.K.Planet, at.X, at.Z, 1) || PadColumnAt(at.X, at.Z, out _, out _)
            || PadColumnAt(WorldConstants.WrapX(wx, _circumference), Wz(wz), out _, out _);

    /// <summary>Whether something was carved out of the wall at this height: a tunnel, a cave, a cavern, a geode, a river under the
    /// ground (the order and the depths of <see cref="FillColumnCells"/>). A band is solid all through.</summary>
    private bool LedgeWallIsOpen(in GrowthProbe p, ColumnProfile wall, int wx, int wz, int y, ref TorusColumnSampler caves)
    {
        int depth = wall.SeabedY - y;
        if (depth < 0)
        {
            return false;
        }

        if ((wall.CavernHere && y >= wall.CavLo && y <= wall.CavHi) || (wall.GeodeHere && y >= wall.GeoInLo && y <= wall.GeoInHi)
            || (wall.OilHere && y >= wall.OilInLo && y <= wall.OilInHi) || TunnelOpensGround(p.K.Planet, wx, wz, y))
        {
            return true;
        }

        foreach (var water in wall.SubFluid)
        {
            if (y >= water.Lo && y <= water.Hi)
            {
                return true;
            }
        }

        if (p.K.CaveThreshold <= 0.0 || depth <= 1)
        {
            return false;
        }

        if (!caves.Ready)
        {
            caves = new TorusColumnSampler(p.K.Seed + 7777, wx, wz, _circumference, LatPeriod, 22.0, 16.0, 22.0);
        }

        return caves.Sample(y) > p.K.CaveThreshold;
    }
}
