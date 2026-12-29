// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The pilot's seat of a ship with an open cockpit (#4785), read from the blocks of the hull: a seat form that faces the
    /// helm console on the same deck, one or two cells ahead, with free room for the legs between them and nothing above the
    /// seat. The same reading serves the own ship, another player's and a parked one, because all of them arrive as blocks. A
    /// chair in a closed cabin has a roof above it and is no such seat. No Unity, tested headless.
    /// </summary>
    public readonly struct OpenSeat : IEquatable<OpenSeat>
    {
        /// <summary>How far ahead of the seat the helm may stand, in cells.</summary>
        public const int HelmReach = 2;

        /// <summary>The eye over the floor of the seat's cell: a little above the seated figure's own (1.44), so that the pilot
        /// looks over the upper edge of a low windscreen and not along it.</summary>
        public const float EyeHeight = 1.6f;

        /// <summary>The block a stock ship's helm is made of (the "cockpit" station).</summary>
        private const string HelmBlock = "data_cache";

        public OpenSeat(int x, int y, int z, float yawDegrees)
        {
            X = x;
            Y = y;
            Z = z;
            YawDegrees = yawDegrees;
        }

        /// <summary>The seat's cell in the hull.</summary>
        public int X { get; }

        /// <inheritdoc cref="X"/>
        public int Y { get; }

        /// <inheritdoc cref="X"/>
        public int Z { get; }

        /// <summary>Where the pilot looks (0 = +Z, the bow of every stock ship; 90 = +X).</summary>
        public float YawDegrees { get; }

        /// <summary>The way the pilot looks, in whole cells.</summary>
        public (int X, int Z) Ahead => Way(YawDegrees);

        /// <summary>The pilot's eye in hull cells (cell (x, y, z) spans x..x+1).</summary>
        public (float X, float Y, float Z) Eye => (X + 0.5f, Y + EyeHeight, Z + 0.5f);

        /// <summary>Looks for the seat of a hull. False for a hull with a closed cockpit, and for one with two such seats: nobody
        /// could say which of them is the pilot's.</summary>
        public static bool TryFind(IReadOnlyDictionary<Vector3i, BlockId>? cells, IReadOnlyDictionary<Vector3i, int>? shapes, GameContent? content, out OpenSeat seat)
        {
            seat = default;
            if (cells == null || shapes == null || content == null || content.GetBlock(HelmBlock) is not { } helm)
            {
                return false;
            }

            bool found = false;
            foreach (var kv in shapes)
            {
                var at = kv.Key;
                if (!cells.ContainsKey(at) || !FurnitureShapes.TrySeatFacingYawDegrees(kv.Value, out float yaw)
                    || !FacesHelm(cells, at, Way(yaw), helm.NumericId) || !FreeAbove(cells, at))
                {
                    continue;
                }

                if (found)
                {
                    seat = default;
                    return false;
                }

                found = true;
                seat = new OpenSeat(at.X, at.Y, at.Z, yaw);
            }

            return found;
        }

        private static (int X, int Z) Way(float yawDegrees) => ((int)Math.Round(yawDegrees / 90f) & 3) switch
        {
            0 => (0, 1),
            1 => (1, 0),
            2 => (0, -1),
            _ => (-1, 0),
        };

        /// <summary>The helm stands ahead of the seat, and the cells between them have room for the legs and the chest.</summary>
        private static bool FacesHelm(IReadOnlyDictionary<Vector3i, BlockId> cells, Vector3i seat, (int X, int Z) ahead, BlockId helm)
        {
            for (int step = 1; step <= HelmReach; step++)
            {
                var at = new Vector3i(seat.X + (ahead.X * step), seat.Y, seat.Z + (ahead.Z * step));
                if (cells.TryGetValue(at, out var block) && !block.IsAir)
                {
                    return step > 1 && block.Equals(helm); // right against the seat there would be no room to sit down
                }

                if (Filled(cells, new Vector3i(at.X, at.Y + 1, at.Z)))
                {
                    return false;
                }
            }

            return false;
        }

        private static bool FreeAbove(IReadOnlyDictionary<Vector3i, BlockId> cells, Vector3i seat)
        {
            foreach (var kv in cells)
            {
                if (kv.Key.X == seat.X && kv.Key.Z == seat.Z && kv.Key.Y > seat.Y && !kv.Value.IsAir)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Filled(IReadOnlyDictionary<Vector3i, BlockId> cells, Vector3i at) => cells.TryGetValue(at, out var block) && !block.IsAir;

        public bool Equals(OpenSeat other) => X == other.X && Y == other.Y && Z == other.Z && Way(YawDegrees) == Way(other.YawDegrees);

        public override bool Equals(object? obj) => obj is OpenSeat other && Equals(other);

        public override int GetHashCode() => (((X * 397) ^ Y) * 397) ^ Z;

        public static bool operator ==(OpenSeat a, OpenSeat b) => a.Equals(b);

        public static bool operator !=(OpenSeat a, OpenSeat b) => !a.Equals(b);
    }
}
