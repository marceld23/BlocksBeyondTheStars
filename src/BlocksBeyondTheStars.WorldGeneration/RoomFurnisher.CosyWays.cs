// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

public static partial class RoomFurnisher
{
    /// <summary>
    /// The ways through a level-2 room (#4341): a cosy piece that blocks the way never cuts the room in two. The walkable
    /// floor is every region cell without a piece a body cannot pass at foot height (a carpet, a torch or a floor lamp it
    /// can); a piece may only go where every two walkable cells that were connected before (4-neighbour, inside the room)
    /// stay connected, every level-1 bed, crate, chair, terminal or station that had a walkable cell beside it keeps one,
    /// and never in front of a used fixture beside the room (<see cref="Beside.Fixture"/>) nor on a cell kept as level 1
    /// left it. Rooms are small (at most a few hundred cells), so each check is a plain flood fill.
    /// </summary>
    private sealed partial class CosyRoom
    {
        /// <summary>Region cells a body cannot walk through at foot height.</summary>
        private readonly HashSet<(int X, int Z)> _blocked = new();

        /// <summary>Region cells no blocking piece may take: the floor in front of a used fixture, and <see cref="_keepAsIs"/>.</summary>
        private readonly HashSet<(int X, int Z)> _keep = new();

        /// <summary>Region cells the dressing leaves exactly as level 1 left them (no piece, no carpet, no lamp moved).</summary>
        private readonly HashSet<(int X, int Z)> _keepAsIs = new();

        /// <summary>The level-1 pieces somebody walks up to (a bed, a crate, a chair, a terminal, a station).</summary>
        private readonly List<(int X, int Z)> _used = new();

        private void InitWays(IReadOnlyCollection<(int X, int Z)>? keepAsIs)
        {
            foreach (var c in _out)
            {
                if (c.Y != _floorY)
                {
                    continue;
                }

                if (Blocks(c.Block, c.Shape))
                {
                    _blocked.Add((c.X, c.Z));
                }

                if (IsUsedPiece(c))
                {
                    _used.Add((c.X, c.Z));
                }
            }

            if (keepAsIs != null)
            {
                foreach (var c in keepAsIs)
                {
                    if (_cells.Contains(c))
                    {
                        _keepAsIs.Add(c);
                        _keep.Add(c);
                    }
                }
            }

            if (_beside is null)
            {
                return;
            }

            foreach (var c in _region)
            {
                foreach (var d in Sides)
                {
                    int x = c.X + d.X, z = c.Z + d.Z;
                    if (!_cells.Contains((x, z)) && (_beside(x, _floorY, z) == Beside.Fixture || _beside(x, _floorY + 1, z) == Beside.Fixture))
                    {
                        _keep.Add(c);
                        break;
                    }
                }
            }
        }

        /// <summary>True when a body cannot walk through <paramref name="block"/> in the form <paramref name="shape"/> at foot
        /// height: anything but a floor plate, a step, or a block that is not solid (a torch, a floor lamp).</summary>
        private bool Blocks(ushort block, int shape)
            => block != 0 && !WalkableAtFoot(shape) && (_p.IsSolid?.Invoke(block) ?? true);

        private bool IsUsedPiece(CosyCell c)
        {
            if (c.Block == 0)
            {
                return false;
            }

            if (c.Block == _p.ChairMaterial && ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.Chair)
            {
                return true;
            }

            return c.Block == _p.Bed || c.Block == _p.Storage || c.Block == _p.Terminal || c.Block == _p.TerminalAlt
                || c.Block == _p.Workbench || c.Block == _p.Forge;
        }

        private bool Walkable((int X, int Z) c, HashSet<(int X, int Z)>? gone)
            => _cells.Contains(c) && !_blocked.Contains(c) && (gone is null || !gone.Contains(c));

        /// <summary>True when a piece that blocks the way may stand on <paramref name="piece"/> (see the class summary).</summary>
        private bool MayBlock(IReadOnlyList<(int X, int Z)> piece)
        {
            foreach (var c in piece)
            {
                if (_keep.Contains(c))
                {
                    return false;
                }
            }

            var gone = new HashSet<(int X, int Z)>(piece);
            return KeepsTheUsedPiecesReachable(gone) && KeepsEveryWayOpen(gone);
        }

        private bool KeepsTheUsedPiecesReachable(HashSet<(int X, int Z)> gone)
        {
            foreach (var u in _used)
            {
                bool before = false, after = false;
                foreach (var d in Sides)
                {
                    var n = (u.X + d.X, u.Z + d.Z);
                    before |= Walkable(n, null);
                    after |= Walkable(n, gone);
                }

                if (before && !after)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>True when every two walkable cells that are connected now stay connected without <paramref name="gone"/>.</summary>
        private bool KeepsEveryWayOpen(HashSet<(int X, int Z)> gone)
        {
            var before = Components(null);
            var after = Components(gone);
            var seen = new Dictionary<int, int>();
            foreach (var c in _region)
            {
                if (!after.TryGetValue(c, out int a) || !before.TryGetValue(c, out int b))
                {
                    continue;
                }

                if (seen.TryGetValue(b, out int was))
                {
                    if (was != a)
                    {
                        return false;
                    }
                }
                else
                {
                    seen[b] = a;
                }
            }

            return true;
        }

        /// <summary>The 4-connected parts of the walkable floor (without <paramref name="gone"/>): a label per cell.</summary>
        private Dictionary<(int X, int Z), int> Components(HashSet<(int X, int Z)>? gone)
        {
            var label = new Dictionary<(int X, int Z), int>();
            var queue = new Queue<(int X, int Z)>();
            int next = 0;
            foreach (var start in _region)
            {
                if (label.ContainsKey(start) || !Walkable(start, gone))
                {
                    continue;
                }

                label[start] = next;
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    var c = queue.Dequeue();
                    foreach (var d in Sides)
                    {
                        var n = (c.X + d.X, c.Z + d.Z);
                        if (!label.ContainsKey(n) && Walkable(n, gone))
                        {
                            label[n] = next;
                            queue.Enqueue(n);
                        }
                    }
                }

                next++;
            }

            return label;
        }
    }
}
