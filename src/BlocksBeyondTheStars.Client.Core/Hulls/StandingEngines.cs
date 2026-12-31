// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How a ship lies that stands in the world as blocks (#4891). Everything about engines and bells is written for a ship whose stern
    /// looks toward −Z; a frame turns its cells and points into the world, by quarter turns about the upright axis.
    /// </summary>
    public readonly struct EngineFrame : IEquatable<EngineFrame>
    {
        /// <param name="face">The side the exhaust leaves through: 2..5 = +X, −X, +Z, −Z (the mesher's face order).</param>
        public EngineFrame(int face) => Face = face;

        public int Face { get; }

        public static bool operator ==(EngineFrame left, EngineFrame right) => left.Equals(right);

        public static bool operator !=(EngineFrame left, EngineFrame right) => !left.Equals(right);

        /// <summary>A direction of the ship, in the world.</summary>
        public Vector3 Direction(Vector3 v) => Face switch
        {
            2 => new Vector3(-v.Z, v.Y, v.X),
            3 => new Vector3(v.Z, v.Y, -v.X),
            4 => new Vector3(-v.X, v.Y, -v.Z),
            _ => v,
        };

        /// <summary>A point of the ship, in the world.</summary>
        public Vector3 Point(Vector3 p) => Direction(p);

        /// <summary>The world cell a cell of the ship is.</summary>
        public Vector3i Cell(Vector3i c) => Face switch
        {
            2 => new Vector3i(-1 - c.Z, c.Y, c.X),
            3 => new Vector3i(c.Z, c.Y, -1 - c.X),
            4 => new Vector3i(-1 - c.X, c.Y, -1 - c.Z),
            _ => c,
        };

        /// <summary>The cell of the ship a world cell is: the way back of <see cref="Cell"/>.</summary>
        public Vector3i ToShip(Vector3i c) => Face switch
        {
            2 => new Vector3i(c.Z, c.Y, -1 - c.X),
            3 => new Vector3i(-1 - c.Z, c.Y, c.X),
            4 => new Vector3i(-1 - c.X, c.Y, -1 - c.Z),
            _ => c,
        };

        public bool Equals(EngineFrame other) => Face == other.Face;

        public override bool Equals(object? obj) => obj is EngineFrame other && Equals(other);

        public override int GetHashCode() => Face;
    }

    /// <summary>
    /// #4891: the bells of ships that stand in the world as blocks, parked in a giant wreck or crashed on a planet. Their engine blocks
    /// carry the side the exhaust leaves through (<see cref="Shared.World.CubeFacing"/>); touching blocks with the same side are one
    /// engine and get one bell, by the rule of a flying ship (<see cref="EngineGroups"/>). An engine block without a side is somebody's
    /// building block and gets none.
    /// </summary>
    public static class StandingEngines
    {
        /// <summary>More touching blocks than this are no engine of a small ship. The search then gives up from wherever it started, so
        /// all chunks agree.</summary>
        public const int MaxCells = 24;

        /// <summary>
        /// The bell of the engine <paramref name="start"/> belongs to, in the frame of its ship; false when it is walled in.
        /// <paramref name="sideAt"/>: the side of the engine block in a cell, −1 for anything else. <paramref name="blocked"/>: whether
        /// something stands in a cell. The engine's cells go into <paramref name="seen"/>.
        /// </summary>
        public static bool TryFind(Vector3i start, Func<int, int, int, int> sideAt, Func<int, int, int, bool> blocked,
            ISet<Vector3i> seen, out HullBell bell, out EngineFrame frame)
        {
            if (sideAt is null)
            {
                throw new ArgumentNullException(nameof(sideAt));
            }

            if (blocked is null)
            {
                throw new ArgumentNullException(nameof(blocked));
            }

            if (seen is null)
            {
                throw new ArgumentNullException(nameof(seen));
            }

            int side = sideAt(start.X, start.Y, start.Z);
            frame = new EngineFrame(side);
            bell = default;
            var cells = Touching(start, side, sideAt, seen);
            if (cells.Count > MaxCells)
            {
                return false;
            }

            var ship = new List<(int X, int Y, int Z)>(cells.Count);
            foreach (var c in cells)
            {
                var s = frame.ToShip(c);
                ship.Add((s.X, s.Y, s.Z));
            }

            var turned = frame;
            var engine = EngineGroups.Find(ship, (x, y, z) =>
            {
                var c = turned.Cell(new Vector3i(x, y, z));
                return blocked(c.X, c.Y, c.Z);
            })[0];
            if (!engine.HasOpening)
            {
                return false;
            }

            bell = new HullBell(engine.X, engine.Y, engine.Z, engine.W, engine.H);
            return true;
        }

        private static List<Vector3i> Touching(Vector3i start, int side, Func<int, int, int, int> sideAt, ISet<Vector3i> seen)
        {
            var cells = new List<Vector3i> { start };
            var found = new HashSet<Vector3i> { start };
            seen.Add(start);
            for (int i = 0; i < cells.Count && cells.Count <= MaxCells; i++)
            {
                for (int face = 0; face < 6; face++)
                {
                    var (dx, dy, dz) = Shared.World.ShapeCode.FaceDirection(face);
                    var next = new Vector3i(cells[i].X + dx, cells[i].Y + dy, cells[i].Z + dz);
                    if (sideAt(next.X, next.Y, next.Z) == side && found.Add(next))
                    {
                        cells.Add(next);
                        seen.Add(next);
                    }
                }
            }

            return cells;
        }
    }
}
