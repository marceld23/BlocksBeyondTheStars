// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The small parts: vents, pipes, antennas on flat plates — a house's in one group, a giant's spread alike over both
/// halves.</summary>
internal sealed partial class LookPlanner
{
    private void FindParts()
    {
        var roof = new List<(int At, int Side)>();
        var walls = new List<(int At, int Side)>();
        bool onWalls = false;
        foreach (var part in _p.Parts)
        {
            onWalls |= part.Walls;
        }

        for (int n = 0; n < _blocks.Count; n++)
        {
            int i = _blocks[n], shows = _shows[n];
            for (int side = 0; side < (onWalls ? 6 : 1); side++)
            {
                if (side != Down && (shows & (1 << side)) != 0 && _f.Next(i, side, out int spot) && FlatPlate(i, side)) // nothing hangs from a belly
                {
                    (side == Up ? roof : walls).Add((spot, side));
                }
            }
        }

        if (_p.PartsInGroup)
        {
            GroupParts(roof);
        }
        else
        {
            SpreadParts(roof, walls);
        }
    }

    /// <summary>Whether a block is the middle of a flat plate three by three with nothing in front of any of the nine.</summary>
    private bool FlatPlate(int middle, int side)
    {
        int u = side < 2 ? 2 : 0, v = side is 4 or 5 ? 2 : 4;
        for (int a = -1; a <= 1; a++)
            for (int b = -1; b <= 1; b++)
            {
                if (!Beside(middle, u, a, out int at) || !Beside(at, v, b, out at) || !PlainCube(at) || _cells.ContainsKey(at)
                    || !_f.Next(at, side, out int front) || !_f.Is(front, LookField.Outside) || !FreeSpot(front, _p.KeepRows))
                {
                    return false;
                }
            }

        return true;
    }

    private static int PartGoal(LookPart part, int spots) => Math.Min(part.Max, (int)Math.Round(part.Per100 * spots / 100.0, MidpointRounding.AwayFromZero));

    // ---------------------------------------------------------------- one group

    /// <summary>One group beside each other along the roof's long side, off its middle; where it begins is a hash of the seed.</summary>
    private void GroupParts(List<(int At, int Side)> roof)
    {
        if (roof.Count == 0)
        {
            return;
        }

        var spots = new HashSet<int>();
        roof.ForEach(r => spots.Add(r.At));
        bool alongX = _region.X1 - _region.X0 >= _region.Z1 - _region.Z0;
        int along = alongX ? 2 : 4;
        var starts = roof.FindAll(r => OffMiddle(r.At));
        starts = starts.Count > 0 ? starts : roof;
        var order = Around(starts[StableHashing.Index("look:parts", _region.Seed, starts.Count)].At, along, spots);
        int next = 0, group = ++_group;
        foreach (var part in _p.Parts)
        {
            for (int n = PartGoal(part, roof.Count); n > 0 && next < order.Count; n--)
            {
                int length = part.Form == BlockShape.PipeRun ? 2 + (int)(StableHashing.Mixed($"look:pipe:{n}", _region.Seed) % 2) : 1;
                for (int c = 0; c < length && next < order.Count && (c == 0 || order[next] == order[next - 1] + _f.Step(along)); c++, next++)
                {
                    AddPart(order[next], Up, part, group, along);
                }
            }
        }
    }

    private bool OffMiddle(int i)
    {
        var p = _f.CellOf(i);
        return Math.Abs((2 * p.X) - _region.X0 - _region.X1) > 2 || Math.Abs((2 * p.Z) - _region.Z0 - _region.Z1) > 2;
    }

    /// <summary>The spots of the start's row from the start on, then those before it, then the row beside it.</summary>
    private List<int> Around(int start, int along, HashSet<int> spots)
    {
        var order = new List<int>();
        int across = along == 2 ? 4 : 2;
        for (int row = 0; row < 3; row++)
        {
            if (!Beside(start, across, row == 2 ? -1 : row, out int first))
            {
                continue;
            }

            for (int at = first; spots.Contains(at); at += _f.Step(along))
            {
                order.Add(at);
            }

            for (int at = first - _f.Step(along); spots.Contains(at); at -= _f.Step(along))
            {
                order.Add(at);
            }
        }

        return order;
    }

    // ---------------------------------------------------------------- spread

    /// <summary>Spread by a hash that is the same for a cell and its mirror images, so both halves carry the same parts.</summary>
    private void SpreadParts(List<(int At, int Side)> roof, List<(int At, int Side)> walls)
    {
        for (int n = 0; n < _p.Parts.Count; n++)
        {
            var part = _p.Parts[n];
            var spots = new List<(int At, int Side)>(roof);
            if (part.Walls)
            {
                spots.AddRange(walls);
            }

            int goal = PartGoal(part, spots.Count);
            var picked = new List<(ulong Roll, int At, int Side)>();
            spots.ForEach(s => picked.Add((Roll(s.At, s.Side, n), s.At, s.Side)));
            picked.Sort();
            int laid = 0;
            for (int k = 0; k < picked.Count && laid < goal;)
            {
                int same = k;
                for (; same < picked.Count && picked[same].Roll == picked[k].Roll; same++)
                {
                }

                var images = picked.GetRange(k, same - k); // a spot and its mirror images: all or none
                k = same;
                if (images.TrueForAll(s => FreeSpot(s.At, _p.KeepRows) && !BesidePart(s.At) && !BesideOne(s.At, images)))
                {
                    images.ForEach(s => AddPart(s.At, s.Side, part, ++_group, s.Side is 2 or 3 ? 4 : 2));
                    laid += images.Count;
                }
            }
        }
    }

    private bool BesidePart(int i)
    {
        for (int side = 0; side < 6; side++)
        {
            if (_f.Next(i, side, out int next) && _cells.TryGetValue(next, out var cell) && cell.Kind == LookKind.Part)
            {
                return true;
            }
        }

        return false;
    }

    private bool BesideOne(int i, List<(ulong Roll, int At, int Side)> spots)
    {
        for (int side = 0; side < 6; side++)
        {
            if (_f.Next(i, side, out int next) && spots.Exists(s => s.At == next))
            {
                return true;
            }
        }

        return false;
    }

    private ulong Roll(int i, int side, int part)
    {
        var p = _f.CellOf(i);
        int x = Math.Min(p.X - _region.X0, _region.X1 - p.X), z = Math.Min(p.Z - _region.Z0, _region.Z1 - p.Z);
        ulong cell = ((ulong)(uint)x << 40) ^ ((ulong)(uint)(p.Y - _region.Y0) << 20) ^ (uint)z ^ ((ulong)(uint)(side / 2) << 60) ^ ((ulong)(uint)part << 56);
        return StableHashing.Mix64(cell ^ StableHashing.Mixed("look:spread", _region.Seed));
    }

    // ---------------------------------------------------------------- one part

    private void AddPart(int i, int side, LookPart part, int group, int along)
    {
        int support = i + _f.Step(LookField.Back(side));
        ushort block = _f.Content.GetBlock(part.Block ?? "iron_wall")?.NumericId.Value ?? _g.Blocks[support];
        _cells[i] = new LookCell(i, LookKind.Part, group, 0, block, ShapeCode.Pack(part.Form, YawAlong(part.Form, side, along), side), 1 << LookField.Back(side))
        {
            Source = support,
        };
    }

    /// <summary>The turn that lays a pipe along a side: it runs along its own X.</summary>
    private static int YawAlong(BlockShape form, int side, int along)
    {
        var d = HullEdgeForms.Sides[along];
        for (int yaw = 0; form == BlockShape.PipeRun && yaw < 2; yaw++)
        {
            var (x, y, z) = BlockShapeFacts.Turn(ShapeCode.Pack(form, yaw, side), 1, 0, 0);
            if ((x * d.X) + (y * d.Y) + (z * d.Z) != 0)
            {
                return yaw;
            }
        }

        return 0;
    }
}
