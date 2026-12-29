// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// What revision 4 breaks nothing out of: the shortest way from outside to every marker above the ground floor — its steps, its ladder
/// and the floor beside them, so the chest up there can still be reached — and a column of blocks under every kept part that stands
/// off the ground, so it does not end up in the air. A lattice keeps no ways: its top falls with what lay in it.
/// </summary>
internal sealed partial class StructureRuiner
{
    private readonly struct Footing
    {
        public Footing(bool passes, bool carries, bool climbs) => (Passes, Carries, Climbs) = (passes, carries, climbs);

        /// <summary>A body goes through the cell.</summary>
        public bool Passes { get; }

        /// <summary>Feet stand on the block; a plate carries them in its own cell.</summary>
        public bool Carries { get; }

        public bool Climbs { get; }
    }

    /// <summary>How many cells one slice of a walk over the grid goes through.</summary>
    private const int WalkPart = 1 << 13;

    private readonly Dictionary<(ushort Block, int Shape), Footing> _footing = new();
    private BitArray? _passed; // the cells whose way down is spared already
    private BitArray? _spared; // revision 4: cells the decay leaves alone, though what holds them may still fall

    private IEnumerable<int> SpareWays(IReadOnlyList<Vector3i> markerCells)
    {
        if (!_bites)
        {
            yield break;
        }

        var spared = new BitArray(_g.Blocks.Length);
        foreach (int cut in HoldKeptParts(spared))
        {
            yield return cut;
        }

        if (_profile != LandmarkRules.ProfileLattice)
        {
            var upstairs = new List<Vector3i>();
            foreach (var m in markerCells)
            {
                if (_g.In(m.X, m.Y, m.Z) && m.Y > Lowest(m.X, m.Z))
                {
                    upstairs.Add(m);
                }
            }

            if (upstairs.Count > 0)
            {
                foreach (int cut in SpareWaysTo(upstairs, spared))
                {
                    yield return cut;
                }
            }
        }

        _spared = spared;
    }

    /// <summary>The spared cells of a zone's window (its corner at x0, y0, z0 of the whole grid).</summary>
    private void SpareAs(StructureRuiner whole, int x0, int y0, int z0)
    {
        if (whole._spared is null || _profile == LandmarkRules.ProfileLattice)
        {
            return;
        }

        _spared = new BitArray(_g.Blocks.Length);
        for (int i = 0; i < _g.Blocks.Length; i++)
        {
            int layer = _g.H * _g.L;
            _spared[i] = whole._spared[whole._g.Index((i / layer) + x0, ((i % layer) / _g.L) + y0, (i % _g.L) + z0)];
        }
    }

    // ---------------------------------------------------------------- the ways up

    private Footing FootingAt(int x, int y, int z)
    {
        ushort block = _g.Get(x, y, z);
        if (block == 0)
        {
            return new Footing(true, false, false);
        }

        int shape = _g.ShapeAt(x, y, z);
        if (!_footing.TryGetValue((block, shape), out var footing))
        {
            var def = _content.BlockById(new Shared.Primitives.BlockId(block));
            var kind = NpcFootings.Of(def?.Key, shape);
            bool solid = def is { Solid: true };
            footing = new Footing(!solid || NpcFootings.PassesBody(kind), solid && kind is NpcFooting.Floor or NpcFooting.FloorPlate, KindOf(block) == 3);
            _footing[(block, shape)] = footing;
        }

        return footing;
    }

    private bool StandsAt(int x, int y, int z)
    {
        if (!_g.In(x, y, z) || !FootingAt(x, y, z).Passes || !FootingAt(x, y + 1, z).Passes)
        {
            return false;
        }

        var (here, below) = (FootingAt(x, y, z), FootingAt(x, y - 1, z));
        return y == 0 || here.Climbs || here.Carries || below.Climbs || (below.Carries && !below.Passes);
    }

    /// <summary>One walk in from every side over every cell a player can stand in (a block up or down a step, ladders both ways), then
    /// back from each marker.</summary>
    private IEnumerable<int> SpareWaysTo(List<Vector3i> upstairs, BitArray spared)
    {
        var from = new int[_g.Blocks.Length]; // 0 = not reached, else the cell before + 2 (1 = the start)
        var open = new Queue<int>();
        for (int x = 0; x < _g.W; x++)
        {
            for (int z = 0; z < _g.L; z += x == 0 || x == _g.W - 1 ? 1 : System.Math.Max(1, _g.L - 1))
            {
                for (int y = Ground(x, z); y <= Ground(x, z) + 2; y++)
                {
                    Step(x, y, z, 1, from, open);
                }
            }
        }

        while (open.Count > 0)
        {
            WalkOn(from, open);
            yield return open.Count;
        }

        foreach (var m in upstairs)
        {
            SpareWay(m, from, spared);
        }
    }

    /// <summary>One slice of the walk.</summary>
    private void WalkOn(int[] from, Queue<int> open)
    {
        int layer = _g.H * _g.L;
        for (int done = 0; done < WalkPart && open.Count > 0; done++)
        {
            int i = open.Dequeue(), x = i / layer, y = (i % layer) / _g.L, z = i % _g.L;
            bool room = FootingAt(x, y + 2, z).Passes;
            foreach (var (dx, dy, dz) in Faces)
            {
                Step(x + dx, y + dy, z + dz, i + 2, from, open);
                if (dy == 0 && room)
                {
                    Step(x + dx, y + 1, z + dz, i + 2, from, open);
                }

                if (dy == 0 && FootingAt(x + dx, y + 1, z + dz).Passes)
                {
                    Step(x + dx, y - 1, z + dz, i + 2, from, open);
                }
            }
        }
    }

    private void Step(int x, int y, int z, int before, int[] from, Queue<int> open)
    {
        if (StandsAt(x, y, z) && from[_g.Index(x, y, z)] == 0)
        {
            from[_g.Index(x, y, z)] = before;
            open.Enqueue(_g.Index(x, y, z));
        }
    }

    private void SpareWay(Vector3i marker, int[] from, BitArray spared)
    {
        int layer = _g.H * _g.L, at = -1;
        foreach (var (dx, dy, dz) in new[] { (0, 0, 0), (0, -1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, 1, 0) })
        {
            if (at < 0 && _g.In(marker.X + dx, marker.Y + dy, marker.Z + dz) && from[_g.Index(marker.X + dx, marker.Y + dy, marker.Z + dz)] != 0)
            {
                at = _g.Index(marker.X + dx, marker.Y + dy, marker.Z + dz);
            }
        }

        while (at >= 0 && !(_passed ??= new BitArray(from.Length))[at])
        {
            _passed[at] = true;
            int x = at / layer, y = (at % layer) / _g.L, z = at % _g.L, before = from[at] - 2;
            foreach (var (dx, dy, dz) in Faces)
            {
                if (dy == 0)
                {
                    Spare(x + dx, FootingAt(x, y, z).Climbs ? y : y - 1, z + dz, spared); // the wall a ladder hangs on, the floor beside a step
                }
            }

            Spare(x, y, z, spared);
            Spare(x, y - 1, z, spared);
            Spare(x, y - 2, z, spared); // under a step up: the two steps hold each other through it
            at = before;
        }
    }

    private void Spare(int x, int y, int z, BitArray spared)
    {
        if (_g.Solid(x, y, z))
        {
            spared[_g.Index(x, y, z)] = true;
        }
    }

    // ---------------------------------------------------------------- under what is kept

    /// <summary>From every kept part that does not reach the ground, the shortest way down through blocks that touch — face to face
    /// where there is such a way, over an edge only where there is none.</summary>
    private IEnumerable<int> HoldKeptParts(BitArray spared)
    {
        int layer = _g.H * _g.L;
        bool any = false;
        foreach (int cut in Parts(_g.Blocks.Length, (from, to) => any |= HasRaisedKeep(from, to)))
        {
            yield return cut;
        }

        if (!any)
        {
            yield break;
        }

        var down = new int[_g.Blocks.Length]; // per block the block next to it on its way down + 2; 1 = on the ground, 0 = nothing holds it
        var (open, corners) = (new Queue<int>(), new Queue<int>());
        foreach (int cut in Parts(_g.Blocks.Length, OnTheGround))
        {
            yield return cut;
        }

        while (open.Count > 0 || corners.Count > 0)
        {
            WayDown(down, open, corners);
            yield return open.Count;
        }

        var seen = new BitArray(_g.Blocks.Length);
        foreach (int cut in Parts(_g.Blocks.Length, (from, to) => SpareWayDown(from, to, down, seen, spared)))
        {
            yield return cut;
        }

        void OnTheGround(int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                if (_g.Blocks[i] != 0 && (i % layer) / _g.L <= _ground)
                {
                    down[i] = 1;
                    open.Enqueue(i);
                }
            }
        }
    }

    /// <summary>Whether a part of the grid has a kept block that does not stand on the ground.</summary>
    private bool HasRaisedKeep(int from, int to)
    {
        int layer = _g.H * _g.L;
        for (int i = from; i < to; i++)
        {
            if (_g.Keep[i] && _g.Blocks[i] != 0 && (i % layer) / _g.L > _ground + 1)
            {
                return true;
            }
        }

        return false;
    }

    private void SpareWayDown(int from, int to, int[] down, BitArray seen, BitArray spared)
    {
        for (int i = from; i < to; i++)
        {
            if (_g.Keep[i] && !seen[i] && down[i] != 0)
            {
                for (int at = LowestOfPart(i, seen); at >= 0 && !spared[at]; at = down[at] - 2)
                {
                    spared[at] = true;
                }
            }
        }
    }

    /// <summary>One slice of the walk from the ground up through everything that holds together.</summary>
    private void WayDown(int[] down, Queue<int> open, Queue<int> corners)
    {
        int layer = _g.H * _g.L;
        for (int done = 0; done < WalkPart && (open.Count > 0 || corners.Count > 0); done++)
        {
            bool faces = open.Count > 0;
            int i = faces ? open.Dequeue() : corners.Dequeue(), x = i / layer, y = (i % layer) / _g.L, z = i % _g.L;
            foreach (var (dx, dy, dz) in faces ? Faces : Neighbours)
            {
                if (_g.Solid(x + dx, y + dy, z + dz) && down[_g.Index(x + dx, y + dy, z + dz)] == 0)
                {
                    down[_g.Index(x + dx, y + dy, z + dz)] = i + 2;
                    open.Enqueue(_g.Index(x + dx, y + dy, z + dz));
                }
            }

            if (faces)
            {
                corners.Enqueue(i);
            }
        }
    }

    /// <summary>The lowest block of the kept part a cell belongs to.</summary>
    private int LowestOfPart(int first, BitArray seen)
    {
        int layer = _g.H * _g.L, lowest = first;
        var open = new Stack<int>();
        seen[first] = true;
        open.Push(first);
        while (open.Count > 0)
        {
            int i = open.Pop(), x = i / layer, y = (i % layer) / _g.L, z = i % _g.L;
            lowest = y < (lowest % layer) / _g.L ? i : lowest;
            foreach (var (dx, dy, dz) in Faces)
            {
                if (_g.Solid(x + dx, y + dy, z + dz) && _g.Index(x + dx, y + dy, z + dz) is var n && _g.Keep[n] && !seen[n])
                {
                    seen[n] = true;
                    open.Push(n);
                }
            }
        }

        return lowest;
    }
}
