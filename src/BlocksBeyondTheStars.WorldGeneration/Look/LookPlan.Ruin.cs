// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of a fallen building: what is left of the intact look, then broken edges where something broke away, and smaller
/// pieces in the rubble. Never fewer blocks, only smaller ones, so the ruin pass keeps the last word on what stands.</summary>
internal sealed partial class LookPlan
{
    private static readonly int[] RubbleForms = { (int)BlockShape.Slab, (int)BlockShape.QuarterCube, (int)BlockShape.LowRamp };

    private BitArray? _wasSolid;

    private void RememberIntact(VoxelGrid grid)
    {
        _wasSolid = new BitArray(grid.Blocks.Length);
        for (int i = 0; i < grid.Blocks.Length; i++)
        {
            _wasSolid[i] = grid.Blocks[i] != 0;
        }
    }

    /// <summary>Lays the look over a ruin. <paramref name="seated"/>: the markers as they came to rest; nothing changes under, at or over
    /// one. Small parts are gone with the power.</summary>
    public int LayRuin(VoxelGrid grid, IReadOnlyList<SettlementMarker> seated, in LookGround ground)
    {
        var clear = new HashSet<int>();
        foreach (var m in seated)
        {
            for (int y = m.LocalPos.Y - 1; y <= m.LocalPos.Y + 2; y++)
            {
                if (grid.In(m.LocalPos.X, y, m.LocalPos.Z))
                {
                    clear.Add(grid.Index(m.LocalPos.X, y, m.LocalPos.Z));
                }
            }
        }

        int laid = Lay(grid, c => c.Kind != LookKind.Part && !clear.Contains(c.Index));
        if (_wasSolid is null)
        {
            return laid;
        }

        var field = new LookField(grid, ground, _content, seated);
        foreach (var region in _regions)
        {
            if (region.Profile.RuinEdges > 0 || region.Profile.Rubble > 0)
            {
                laid += Break(field, region, clear);
            }
        }

        return laid;
    }

    private int Break(LookField field, LookRegion region, HashSet<int> clear)
    {
        int broken = 0;
        var g = field.Grid;
        ulong seed = StableHashing.Mixed("look:ruin", region.Seed);
        for (int x = System.Math.Max(0, region.X0); x <= System.Math.Min(g.W - 1, region.X1); x++)
            for (int y = System.Math.Max(1, region.Y0); y <= System.Math.Min(g.H - 1, region.Y1); y++)
                for (int z = System.Math.Max(0, region.Z0); z <= System.Math.Min(g.L - 1, region.Z1); z++)
                {
                    int i = g.Index(x, y, z);
                    if (!region.Owns(x, z) || !Breakable(field, i, clear) || region.Mask?.Covers(x - region.X0, y - region.Y0, z - region.Z0) == true
                        || !field.Sides(i, false, out int open, out _) || (open & 1) == 0)
                    {
                        continue;
                    }

                    bool loose = !_wasSolid![i];
                    double share = loose ? region.Profile.Rubble : Fresh(field, i, open) && y > field.Ground.FloorAt(x, z) + region.Profile.RuinKeepRows
                        ? region.Profile.RuinEdges : 0;
                    ulong roll = StableHashing.Mix64(seed ^ ((ulong)(uint)(x - region.X0) << 40) ^ ((ulong)(uint)(y - region.Y0) << 20) ^ (uint)(z - region.Z0));
                    if (StableHashing.Unit(roll) < share)
                    {
                        g.Shapes[i] = BrokenForm(StableHashing.Mix64(roll), open, loose);
                        broken++;
                    }
                }

        return broken;
    }

    /// <summary>A plain block that lies on another one and carries nothing.</summary>
    private static bool Breakable(LookField field, int i, HashSet<int> clear)
        => field.Is(i, LookField.Full) && field.Blocks.Is(field.Grid.Blocks[i], LookBlocks.Material) && !field.Grid.Shapes.ContainsKey(i)
            && !field.Grid.Keep[i] && !clear.Contains(i) && field.Next(i, 1, out int under) && field.Is(under, LookField.Full);

    /// <summary>Whether something that stood beside or on a block broke away.</summary>
    private bool Fresh(LookField field, int i, int open)
    {
        for (int side = 0; side < 6; side++)
        {
            if ((open & (1 << side)) != 0 && field.Next(i, side, out int next) && _wasSolid![next])
            {
                return true;
            }
        }

        return false;
    }

    private static int BrokenForm(ulong roll, int open, bool loose)
    {
        int yaw = (int)(roll & 3);
        for (int n = 0; !loose && (roll >> 8 & 1) == 0 && n < 4; n++)
        {
            int low = 2 + ((yaw + n) % 4);
            if ((open & (1 << low)) != 0)
            {
                return HullEdgeForms.Slope(HullEdgeForms.Sides[0], HullEdgeForms.Sides[low]);
            }
        }

        return ShapeCode.Pack(RubbleForms[StableHashing.Index(roll, RubbleForms.Length)], yaw);
    }
}
