// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>Stepped roofs: a ramp in the free cell before every step two deep. The step itself then stays a cube — cutting both would
/// give a saw tooth.</summary>
internal sealed partial class LookPlanner
{
    /// <summary>A step must be this long to be filled, so nothing leans against a merlon or a chimney.</summary>
    private const int StepRun = 3;

    /// <summary>The blocks that carry or back a fill: they keep their cube.</summary>
    private readonly HashSet<int> _steps = new();

    private void FindFills()
    {
        if (!_p.FillSteps && !_p.FillDeepTreads)
        {
            return;
        }

        var spots = new Dictionary<int, int>(); // free cell -> the low sides its ramps would have
        for (int n = 0; n < _blocks.Count; n++)
        {
            int i = _blocks[n];
            bool top = (_shows[n] & (1 << Up)) != 0 && PlainCube(i);
            for (int low = 2; top && low < 6; low++)
            {
                if (IsStep(i, low, out int spot))
                {
                    spots[spot] = (spots.TryGetValue(spot, out int lows) ? lows : 0) | (1 << low);
                }
            }
        }

        var kept = LongEnough(spots);
        var order = new List<int>(kept.Keys);
        order.Sort();
        foreach (int spot in order)
        {
            int lows = kept[spot], a = First(lows), b = First(lows & ~(1 << a));
            if (b >= 0 && a / 2 == b / 2)
            {
                continue; // a gutter one block wide
            }

            int riser = spot + _f.Step(LookField.Back(a));
            Fill(spot, riser, b < 0 ? Slope(Up, a) : HullEdgeForms.InnerCorner(HullEdgeForms.Sides[Up], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]));
            _steps.Add(riser);
            if (b >= 0)
            {
                _steps.Add(spot + _f.Step(LookField.Back(b)));
            }
        }

        foreach (int spot in order)
        {
            FillCorner(spot, kept);
        }
    }

    /// <summary>Whether a block is a step one high whose fill toward <paramref name="low"/> is wanted.</summary>
    private bool IsStep(int riser, int low, out int spot)
    {
        if (!_f.Next(riser, low, out spot) || _f.LooksOut(riser, LookField.Back(low)) || !FillSpot(spot))
        {
            return false;
        }

        // Before the spot the tread goes on, else the edge itself is cut; how much further it goes makes it a step or a terrace.
        if (!_f.Next(spot, low, out int before) || _g.Blocks[before] != 0 || !_f.Next(before, Down, out int tread) || _g.Blocks[tread] == 0)
        {
            return false;
        }

        bool deep = _f.Next(before, low, out int further) && _f.Next(further, Down, out int course) && _g.Blocks[course] != 0;
        return deep ? _p.FillDeepTreads : _p.FillSteps;
    }

    private bool FillSpot(int spot)
        => FreeSpot(spot, _p.KeepRows) && _f.LooksOut(spot, Up) && _f.Next(spot, Down, out int under) && _f.Is(under, LookField.Full)
            && !_f.Is(under, LookField.Taken) && _region.Contains(_f.CellOf(spot).X, _f.CellOf(spot).Y, _f.CellOf(spot).Z);

    private Dictionary<int, int> LongEnough(Dictionary<int, int> spots)
    {
        var kept = new Dictionary<int, int>();
        var run = new List<int>();
        foreach (int i in new List<int>(spots.Keys))
        {
            for (int low = 2; low < 6; low++)
            {
                bool Has(int at) => spots.TryGetValue(at, out int lows) && (lows & (1 << low)) != 0;
                int along = AlongOf(Up, low);
                if (!Has(i) || (_f.Next(i, along ^ 1, out int before) && Has(before)))
                {
                    continue;
                }

                run.Clear();
                for (int at = i; ;)
                {
                    run.Add(at);
                    if (!_f.Next(at, along, out at) || !Has(at))
                    {
                        break;
                    }
                }

                foreach (int at in run.Count >= StepRun ? run : new List<int>())
                {
                    kept[at] = (kept.TryGetValue(at, out int lows) ? lows : 0) | (1 << low);
                }
            }
        }

        return kept;
    }

    private void Fill(int spot, int riser, int shape)
    {
        Add(spot, LookKind.Fill, 0, shape, _g.Blocks[riser], riser);
        _steps.Add(spot + _f.Step(Down));
    }

    /// <summary>Where the fills of two sides of a hip roof meet, the cell before the corner of the step.</summary>
    private void FillCorner(int spot, Dictionary<int, int> kept)
    {
        int a = First(kept[spot]);
        int riser = spot + _f.Step(LookField.Back(a));
        for (int b = 2; b < 6; b++)
        {
            if (a / 2 != b / 2 && _f.Next(riser, b, out int other) && kept.TryGetValue(other, out int lows) && lows == 1 << b
                && kept[spot] == 1 << a && _f.Next(spot, b, out int corner) && !_cells.ContainsKey(corner) && FillSpot(corner))
            {
                Fill(corner, riser, HullEdgeForms.OuterCorner(HullEdgeForms.Sides[Up], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]));
            }
        }
    }
}
