// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>What a wall gets: awnings, merlon gaps, sills, bands, canopies, struts, tips, the dark base.</summary>
internal sealed partial class LookPlanner
{
    /// <summary>Upper windows, bands and canopies begin this many rows above the floor: over everybody's head.</summary>
    private const int UpperRow = 4;

    /// <summary>The forms of blocks that stand already; they come before the edges, which then see them.</summary>
    private void FindWallForms()
    {
        if (_p.Awnings)
        {
            FindAwnings();
        }

        if (_p.StrutsAsBeams)
        {
            FindStruts();
        }

        if (_p.PlainRimShare > 0 && StableHashing.Unit("look:rim", _region.Seed) < _p.PlainRimShare)
        {
            FindCopings();
        }
    }

    /// <summary>What is added, and what is laid on blocks no edge took.</summary>
    private void FindAdditions()
    {
        if (_p.Tips != BlockShape.Cube)
        {
            FindTips();
        }

        if (_p.Battlements)
        {
            FindBattlements();
        }

        if (_p.Canopies)
        {
            FindCanopies();
        }

        if (_p.Sills)
        {
            FindSills();
        }

        if (_p.Parts.Count > 0)
        {
            FindParts();
        }

        if (_p.Bands)
        {
            FindBands();
        }

        if (_p.BaseDye != 0)
        {
            FindBase();
        }
    }

    /// <summary>The free cells of a line that all satisfy a rule, from its first one on.</summary>
    private List<int>? Line(int first, int along, System.Func<int, bool> fits)
    {
        if (!fits(first) || (_f.Next(first, along ^ 1, out int before) && fits(before)))
        {
            return null;
        }

        var line = new List<int> { first };
        for (int at = first; _f.Next(at, along, out at) && fits(at);)
        {
            line.Add(at);
        }

        return line;
    }

    // ---------------------------------------------------------------- forms that stand already

    /// <summary>Two or more slabs in a row that hang on a wall over free air: the same cells, now falling away from the wall.</summary>
    private void FindAwnings()
    {
        var slabs = new List<int>();
        foreach (int i in _f.Slabs)
        {
            var p = _f.CellOf(i);
            if (_region.Contains(p.X, p.Y, p.Z))
            {
                slabs.Add(i);
            }
        }

        foreach (int i in slabs)
        {
            for (int low = 2; low < 6; low++)
            {
                bool Hangs(int at) => slabs.BinarySearch(at) >= 0 && !_g.Keep[at] && !_cells.ContainsKey(at) && HighEnough(at, 3)
                    && _f.LooksOut(at, low) && _f.LooksOut(at, Up) && _f.Next(at, Down, out int under) && _g.Blocks[under] == 0
                    && _f.Next(at, LookField.Back(low), out int wall) && _f.Is(wall, LookField.Full);
                if (Line(i, AlongOf(Up, low), Hangs) is { Count: >= 2 } row)
                {
                    _group++;
                    row.ForEach(at => Add(at, LookKind.Awning, _group, LowRamp(low)));
                }
            }
        }
    }

    private bool HighEnough(int i, int row)
    {
        var p = _f.CellOf(i);
        return (!_f.Ground.Grounded || p.Y >= _f.Ground.FloorAt(p.X, p.Z) + row) && !Masked(p.X, p.Y, p.Z);
    }

    /// <summary>A strut one block thick between two full blocks.</summary>
    private void FindStruts()
    {
        foreach (int i in _blocks)
        {
            for (int along = 0; along < 6; along += 2)
            {
                if (Line(i, along, at => IsStrut(at, along)) is { Count: >= 2 } strut && _f.Next(strut[0], along ^ 1, out int foot)
                    && _f.Is(foot, LookField.Full) && _f.Next(strut[^1], along, out int head) && _f.Is(head, LookField.Full))
                {
                    int shape = along == 0 ? ShapeCode.Pack(BlockShape.Post, 0) : ShapeCode.Pack(BlockShape.Beam, along == 2 ? 0 : 1);
                    _group++;
                    strut.ForEach(at => Add(at, LookKind.Strut, _group, shape));
                    strut.ForEach(at => _f.State[at] = LookField.Shaped); // it closes no side any more
                }
            }
        }
    }

    /// <summary>Free all round but for its own line, and outside on at least one side; under a deck or between four legs the others need not
    /// see the sky.</summary>
    private bool IsStrut(int i, int along)
    {
        if (!PlainCube(i) || _cells.ContainsKey(i) || !Allowed(i, _p.KeepRows))
        {
            return false;
        }

        bool outside = false;
        for (int side = 0; side < 6; side++)
        {
            bool block = _f.Next(i, side, out int next) && _g.Blocks[next] != 0;
            if (block != (side / 2 == along / 2))
            {
                return false;
            }

            outside |= !block && _f.LooksOut(i, side);
        }

        return outside;
    }

    // ---------------------------------------------------------------- tops

    /// <summary>The top of a column that stands free: a palisade's point, a pillar's head.</summary>
    private void FindTips()
    {
        const int Around = 0b111101;
        foreach (int i in _blocks)
        {
            if (PlainCube(i) && !_cells.ContainsKey(i) && !_steps.Contains(i) && Allowed(i, _p.TipRows) && _f.Sides(i, false, out int open, out _)
                && open == Around)
            {
                Add(i, LookKind.Tip, ++_group, ShapeCode.Pack(_p.Tips, 0));
            }
        }
    }

    /// <summary>A rim that stays plain gets slabs on top, whole strips and the corners between them. Where the box ends above it, there
    /// is no room, and the rim is cut like any other.</summary>
    private void FindCopings()
    {
        bool Bare(int at) => _f.Next(at, Up, out int over) && _f.Is(over, LookField.Outside) && PlainCube(at) && !_steps.Contains(at) && FreeSpot(over, _p.KeepRows);
        System.Func<int, bool> Rim(int side) => at => _f.LooksOut(at, side) && _f.LooksOut(at, side ^ 1) && Bare(at);
        var rims = new[] { Rim(2), Rim(4) };
        _group++;
        for (int n = 0; n < _blocks.Count; n++)
        {
            int i = _blocks[n], shows = _shows[n];
            for (int side = 2; side < 6; side += 2)
            {
                if ((shows & Bits(side, side ^ 1)) == Bits(side, side ^ 1) && Line(i, AlongOf(Up, side), rims[(side / 2) - 1]) is { Count: >= StepRun } rim)
                {
                    rim.ForEach(Cope);
                }
            }
        }

        foreach (int i in _blocks)
        {
            bool Coped(int side) => _f.Next(i, side, out int next) && _steps.Contains(next) && _cells.ContainsKey(next + _f.Step(Up));
            if (Bare(i) && (Coped(2) || Coped(3)) && (Coped(4) || Coped(5)))
            {
                Cope(i);
            }
        }
    }

    private void Cope(int rim)
    {
        Add(rim + _f.Step(Up), LookKind.Coping, _group, ShapeCode.Pack(BlockShape.Slab, 0), _g.Blocks[rim], rim);
        _steps.Add(rim); // it carries the slab
    }

    /// <summary>One or two free cells between merlons of the same row.</summary>
    private void FindBattlements()
    {
        System.Func<int, bool> Gap(int along) => at => _f.Is(at, LookField.Outside) && _f.LooksOut(at, along ^ 6) && _f.LooksOut(at, along ^ 7) && _f.LooksOut(at, Up)
            && _f.Next(at, Down, out int under) && PlainCube(under) && !_cells.ContainsKey(under) && FreeSpot(at, _p.KeepRows);
        var gaps = new[] { Gap(2), Gap(4) };
        for (int n = 0; n < _blocks.Count; n++)
        {
            int merlon = _blocks[n], shows = _shows[n];
            if ((shows & (1 << Up)) == 0 || (shows & Bits(2, 4)) == 0 || !PlainCube(merlon))
            {
                continue;
            }

            for (int along = 2; along < 6; along += 2)
            {
                if ((shows & (1 << along)) == 0 || !_f.Next(merlon, along, out int first)
                    || Line(first, along, gaps[(along / 2) - 1]) is not { Count: <= 2 } gap
                    || !_f.Next(gap[^1], along, out int second) || !PlainCube(second) || !_f.LooksOut(second, Up))
                {
                    continue;
                }

                _group++;
                gap.ForEach(at => Add(at, LookKind.Battlement, _group, ShapeCode.Pack(BlockShape.Slab, 0), _g.Blocks[at + _f.Step(Down)], at + _f.Step(Down)));
            }
        }
    }

    // ---------------------------------------------------------------- on the wall

    /// <summary>A sill under every upper window: a plate at the top of the cell before the wall block below the pane, whole windows only,
    /// where three cells before the wall are free.</summary>
    private void FindSills()
    {
        foreach (int i in _blocks)
        {
            for (int side = 2; side < 6; side++)
            {
                bool Pane(int at) => _f.Blocks.Is(_g.Blocks[at], LookBlocks.Glass) && _f.LooksOut(at, side)
                    && _f.Next(at, Down, out int wall) && _g.Blocks[wall] != 0 && !_f.Blocks.Is(_g.Blocks[wall], LookBlocks.Glass) && HighEnough(at, UpperRow);
                bool Sill(int at) => _f.Next(at, Down, out int wall) && PlainCube(wall) && !_cells.ContainsKey(wall) && _f.Next(wall, side, out int spot)
                    && SillSpot(spot, side);
                if (Line(i, AlongOf(Up, side), Pane) is { } window && window.TrueForAll(Sill))
                {
                    _group++;
                    window.ForEach(at => Add(at + _f.Step(Down) + _f.Step(side), LookKind.Sill, _group, ShapeCode.Pack(BlockShape.Panel, 0, 1),
                        _g.Blocks[at + _f.Step(Down)], at + _f.Step(Down)));
                }
            }
        }
    }

    // The cell above the spot holds the pane's own free cell; a sill reaches up to it, never into it.
    private bool SillSpot(int spot, int side)
        => FreeSpot(spot, UpperRow - 2) && (!_f.Next(spot, side, out int second) || (_g.Blocks[second] == 0
            && (!_f.Next(second, side, out int third) || _g.Blocks[third] == 0)));

    /// <summary>The lowest wall course in a dark dye, where it is iron or steel.</summary>
    private void FindBase()
    {
        for (int n = 0; n < _blocks.Count; n++)
        {
            int i = _blocks[n];
            if ((_shows[n] & 0b111100) == 0 || !_f.Is(i, LookField.Full) || !_f.Blocks.Is(_g.Blocks[i], LookBlocks.Plating))
            {
                continue;
            }

            var p = _f.CellOf(i);
            bool lowest = _f.Ground.Grounded ? p.Y == _f.Ground.FloorAt(p.X, p.Z) + 1 : _f.LooksOut(i, Down);
            if (!lowest || _cells.ContainsKey(i) || _g.Keep[i] || Masked(p.X, p.Y, p.Z)
                || (_g.Mods.TryGetValue(i, out var mods) && mods.Glow != 0))
            {
                continue;
            }

            _cells[i] = new LookCell(i, LookKind.Base, 0, _g.Blocks[i], _g.Blocks[i], 0, 0) { Dye = _p.BaseDye };
        }
    }
}
