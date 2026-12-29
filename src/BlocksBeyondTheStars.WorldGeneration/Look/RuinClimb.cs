// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Which block tops of a labyrinth may be cut (#4813). A cut lowers a top by up to one block, and at its low side that is one block less
/// to jump: this must never open a way up that was not there. For every jump height from normal weight to almost none it floods the tops a
/// player might get to, generously (across gaps, round corners), and forbids to cut a top that would come within reach of one of them,
/// unless the player surely gets onto it already. Somebody who can jump from where he stands to the height of the walls is over them, so
/// nothing beyond such a place counts: the heads of the pillars may be cut although one may hop onto them from a wall.
/// </summary>
internal sealed class RuinClimb
{
    /// <summary>Jump heights in blocks (1.2 at normal weight) and how many blocks the jump may go sideways.</summary>
    private static readonly (double Jump, int Far)[] Jumps = { (1.3, 3), (2, 4), (3, 5), (4, 6), (5, 7), (6.2, 9) };

    private readonly VoxelGrid _grid;
    private readonly List<int>[] _tops; // per column: the heights a player can stand at, from below
    private readonly List<int>[] _raised; // of these the ones over the floor
    private readonly BitArray _floor;
    private readonly int _highestFloor;
    private readonly BitArray[] _maybe = new BitArray[Jumps.Length];
    private readonly BitArray[] _surely = new BitArray[Jumps.Length];

    private readonly int _wall;

    /// <param name="grid">The labyrinth as it fell, with the statues that stand in it.</param>
    /// <param name="ground">Its floor.</param>
    /// <param name="wall">How high a player stands on its walls (<see cref="WallTop"/>).</param>
    public RuinClimb(VoxelGrid grid, in LookGround ground, int wall)
    {
        _grid = grid;
        _wall = wall;
        _tops = new List<int>[grid.W * grid.L];
        _raised = new List<int>[grid.W * grid.L];
        _floor = new BitArray(grid.W * (grid.H + 1) * grid.L);
        for (int x = 0; x < grid.W; x++)
            for (int z = 0; z < grid.L; z++)
            {
                int first = Math.Max(0, ground.FloorAt(x, z) + 1);
                var tops = _tops[(x * grid.L) + z] = new List<int>();
                var raised = _raised[(x * grid.L) + z] = new List<int>();
                for (int y = 0; y <= grid.H; y++)
                {
                    if (!grid.Solid(x, y, z) && !grid.Solid(x, y + 1, z) && (y == first || (y > 0 && grid.Solid(x, y - 1, z))))
                    {
                        tops.Add(y);
                        if (y <= first)
                        {
                            _floor[Key(x, y, z)] = true;
                            _highestFloor = Math.Max(_highestFloor, y);
                        }
                        else
                        {
                            raised.Add(y);
                        }
                    }
                }
            }

        for (int n = 0; n < Jumps.Length; n++)
        {
            _maybe[n] = Flood(Jumps[n].Jump, Jumps[n].Far, false);
            _surely[n] = Flood(Jumps[n].Jump, 2, true);
        }
    }

    /// <summary>How high the walls of the intact labyrinth are: 19 of 20 built columns end there or below, the rest are pillars.</summary>
    public static int WallTop(VoxelGrid grid, BitArray wasSolid)
    {
        var tops = new List<int>();
        for (int x = 0; x < grid.W; x++)
            for (int z = 0; z < grid.L; z++)
            {
                int y = grid.H - 1;
                while (y > 0 && !wasSolid[grid.Index(x, y, z)])
                {
                    y--;
                }

                if (y > 0)
                {
                    tops.Add(y + 1);
                }
            }

        tops.Sort();
        return tops.Count == 0 ? 0 : tops[(tops.Count - 1) * 19 / 20];
    }

    /// <summary>Whether the top of a block may get a slope or lose half its height.</summary>
    public bool MayLower(int i)
    {
        int x = i / (_grid.H * _grid.L), top = (i / _grid.L % _grid.H) + 1, z = i % _grid.L;
        for (int n = 0; n < Jumps.Length; n++)
        {
            if (!_surely[n][Key(x, top, z)] && ComesNear(x, top, z, _maybe[n], Jumps[n].Jump, Jumps[n].Far))
            {
                return false;
            }
        }

        return true;
    }

    private bool ComesNear(int x, int top, int z, BitArray reached, double jump, int far)
    {
        for (int cx = Math.Max(0, x - far); cx <= Math.Min(_grid.W - 1, x + far); cx++)
            for (int cz = Math.Max(0, z - far); cz <= Math.Min(_grid.L - 1, z + far); cz++)
            {
                foreach (int from in _tops[(cx * _grid.L) + cz])
                {
                    if (from + jump >= top - 1 && !Over(from, jump) && reached[Key(cx, from, cz)] && !Walled(cx, cz, x, z, Math.Max(from, top - 1), from + (int)jump + 1))
                    {
                        return true;
                    }
                }
            }

        return false;
    }

    /// <summary>Whether a jump goes over the walls from here.</summary>
    private bool Over(int from, double jump) => from + jump >= _wall;

    private int Key(int x, int height, int z) => (((x * (_grid.H + 1)) + height) * _grid.L) + z;

    /// <summary>The tops a player gets to from the floor. A labyrinth is mostly open floor, so the first jump is asked for from the raised
    /// tops (is there a floor to come from?) and only the ones reached look further.</summary>
    private BitArray Flood(double jump, int far, bool sure)
    {
        var reached = new BitArray(_floor);
        var open = new Queue<(int X, int Top, int Z)>();
        for (int x = 0; x < _grid.W; x++)
            for (int z = 0; z < _grid.L; z++)
            {
                foreach (int top in _raised[(x * _grid.L) + z])
                {
                    if (top - 1 <= _highestFloor + jump && FromFloor(x, top, z, jump, far, sure))
                    {
                        reached[Key(x, top, z)] = true;
                        open.Enqueue((x, top, z));
                    }
                }
            }

        while (open.Count > 0)
        {
            var (x, from, z) = open.Dequeue();
            if (Over(from, jump))
            {
                continue;
            }

            for (int cx = Math.Max(0, x - far); cx <= Math.Min(_grid.W - 1, x + far); cx++)
                for (int cz = Math.Max(0, z - far); cz <= Math.Min(_grid.L - 1, z + far); cz++)
                {
                    foreach (int to in _raised[(cx * _grid.L) + cz])
                    {
                        if (!reached[Key(cx, to, cz)] && GetsOnto(x, from, z, cx, to, cz, jump, sure))
                        {
                            reached[Key(cx, to, cz)] = true;
                            open.Enqueue((cx, to, cz));
                        }
                    }
                }
        }

        return reached;
    }

    private bool FromFloor(int cx, int to, int cz, double jump, int far, bool sure)
    {
        for (int x = Math.Max(0, cx - far); x <= Math.Min(_grid.W - 1, cx + far); x++)
            for (int z = Math.Max(0, cz - far); z <= Math.Min(_grid.L - 1, cz + far); z++)
            {
                foreach (int from in _tops[(x * _grid.L) + z])
                {
                    if (_floor[Key(x, from, z)] && !Over(from, jump) && GetsOnto(x, from, z, cx, to, cz, jump, sure))
                    {
                        return true;
                    }
                }
            }

        return false;
    }

    /// <summary>One jump from a top to another one.</summary>
    private bool GetsOnto(int x, int from, int z, int cx, int to, int cz, double jump, bool sure)
    {
        bool formed = to > 0 && _grid.ShapeAt(cx, to - 1, cz) != 0; // a statue's arm, a slope: one may get onto its low side
        return to - (formed && !sure ? 1 : 0) <= from + jump
            && (sure ? !formed && Easy(x, from, z, cx, to, cz) : !Walled(x, z, cx, cz, Math.Max(from, to), from + (int)jump + 1));
    }

    /// <summary>A jump nobody misses: to the next block or straight across a gap one wide, with room for the player all the way.</summary>
    private bool Easy(int x, int from, int z, int cx, int to, int cz)
        => Math.Abs(cx - x) + Math.Abs(cz - z) <= 2 && (cx == x || cz == z) && Free(x, from, z, to) && Free(cx, to, cz, from)
            && Free((x + cx) / 2, Math.Max(from, to), (z + cz) / 2, 0);

    /// <summary>Whether a wall stands between two columns: one on the straight line that is solid all the way from <paramref name="low"/>
    /// up to <paramref name="high"/>, as far as a jump goes.</summary>
    private bool Walled(int x, int z, int cx, int cz, int low, int high)
    {
        int steps = Math.Max(Math.Abs(cx - x), Math.Abs(cz - z));
        for (int n = 1; n < steps; n++)
        {
            int at = x + (int)Math.Floor(((double)((cx - x) * n) / steps) + 0.5), across = z + (int)Math.Floor(((double)((cz - z) * n) / steps) + 0.5);
            bool solid = true;
            for (int y = low; solid && y <= high; y++)
            {
                solid = _grid.Solid(at, y, across);
            }

            if (solid)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Room for a player over a top, up to the height of the other one.</summary>
    private bool Free(int x, int top, int z, int other)
    {
        for (int y = top; y <= Math.Max(top, other) + 1; y++)
        {
            if (_grid.Solid(x, y, z))
            {
                return false;
            }
        }

        return true;
    }
}
