// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Terrain generation 62 — the finger coral's places, partial of <see cref="WorldGenerator"/>. A coral is a heart like the others
/// (WorldGenerator.GrowthGen62.cs), but it takes its share of the hearts that find its place, the edge of the sea or of lava,
/// before the other forms are drawn; and a plant group that lies on the sea floor may be a reef: a few corals and nothing else.
/// </summary>
public sealed partial class WorldGenerator
{
    private const long GrowthCoralSalt = 0x62_6E0B05, GrowthReefSalt = 0x62_6E0B06;

    /// <summary>How deep the water over a coral on the sea floor is at least: a tall one reaches past its own cell.</summary>
    private const int ReefDepth = 2;

    /// <summary>The form of a heart and the column it leans on, or −1 when nothing finds ground: a coral where the roll and the
    /// place allow one, else what the world's shares draw.</summary>
    private int GrowthFormAt(in GrowthProbe p, int gi, int gj, int mx, int mz, ulong hash, out int ax, out int az, out int ay)
    {
        long seed = p.K.Seed;
        ax = az = ay = 0;
        if (PlantsOn && p.Plan.CoralShare > 0.0 && Noise.Value01(seed + GrowthCoralSalt, gi, 0, gj) < p.Plan.CoralShare
            && FindGrowthPlace(p, p.Plan.Coral, mx, mz, hash, out ax, out az, out ay))
        {
            return p.Plan.Coral;
        }

        int form = p.Plan.FormFor(Noise.Value01(seed + GrowthFormSalt, gi, 0, gj));
        return form >= 0 && FindGrowthPlace(p, form, mx, mz, hash, out ax, out az, out ay) ? form : -1;
    }

    /// <summary>Whether a column is open sea of a coral's depth. Ice and everything else that stands in the water keep it out.</summary>
    private static bool IsDeepSeaFloor(in GrowthProbe p, ColumnProfile col)
        => col.WaterTop >= col.SeabedY + ReefDepth && col.WaterTop == p.K.FluidLevel && col.ColumnFluid == p.K.SeaWaterId
            && col.IceTop == 0 && !col.MaterialBands;

    /// <summary>The corals of a plant group on the sea floor, or null. No small plant stands there, so nothing makes room.</summary>
    private GrowthHeart? BuildReef(in GrowthProbe p, int gi, int gj, int mx, int mz, ulong hash)
    {
        int coral = p.Plan.Coral;
        if (coral < 0 || Noise.Value01(p.K.Seed + GrowthReefSalt, gi, 0, gj) >= p.Plan.SeabedShare)
        {
            return null;
        }

        int floor = GrowthColumn(p, mx, mz).SeabedY;
        var bundles = new List<(sbyte, sbyte, byte)>();
        foreach (var s in GrowthRules.SpotsFor(hash, p.Plan.Rows[coral], coral, -1))
        {
            int x = mx + s.DX, z = mz + s.DZ;
            var col = GrowthColumn(p, x, z);
            if (IsDeepSeaFloor(p, col) && System.Math.Abs(col.SeabedY - floor) <= 1 && p.Plan.Hosts[coral].Contains(col.SurfaceId.Value)
                && col.OilSeepLo == int.MaxValue && !GrowthKeepsOut(p, col, x, z))
            {
                bundles.Add(((sbyte)s.DX, (sbyte)s.DZ, (byte)coral));
            }
        }

        return bundles.Count == 0 ? null : new GrowthHeart { X = mx, Z = mz, Rank = hash | 1UL, Bundles = bundles.ToArray() };
    }
}
