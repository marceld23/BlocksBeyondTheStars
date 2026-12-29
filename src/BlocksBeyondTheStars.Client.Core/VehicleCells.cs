// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The blocks a vehicle is made of (#4771), each in one cell of its hull box: the block, its dye and glow, and its form with
    /// the way it is turned. Nothing of a vehicle's body is outside this list, so what one sees is what one could place.
    /// </summary>
    public sealed class VehicleCells
    {
        public VehicleCells(Dictionary<Vector3i, BlockId>? blocks = null, Dictionary<Vector3i, (int Tint, int Glow)>? dyes = null)
        {
            Blocks = blocks ?? new Dictionary<Vector3i, BlockId>();
            Dyes = dyes ?? new Dictionary<Vector3i, (int Tint, int Glow)>();
        }

        public Dictionary<Vector3i, BlockId> Blocks { get; }

        /// <summary>The dyed cells only.</summary>
        public Dictionary<Vector3i, (int Tint, int Glow)> Dyes { get; }

        /// <summary>The form of every cell that is not a cube (<see cref="ShapeCode"/> descriptor).</summary>
        public Dictionary<Vector3i, int> Shapes { get; } = new Dictionary<Vector3i, int>();

        /// <summary>Puts one block; <paramref name="form"/> 0 is a cube, <paramref name="tint"/> 0 no dye.</summary>
        public void Put(int x, int y, int z, BlockId block, int form = 0, int tint = 0)
        {
            var at = new Vector3i(x, y, z);
            Blocks[at] = block;
            if (form != 0)
            {
                Shapes[at] = form;
            }

            if (tint != 0)
            {
                Dyes[at] = (tint, 0);
            }
        }

        /// <summary>A form that stands upright, its local back toward the bow.</summary>
        public static int Form(int shape) => ShapeCode.Pack(shape, 0);

        /// <summary>A form resting on the side opposite <paramref name="up"/>, with its high side (local +Z) toward
        /// <paramref name="high"/>: a ramp's direction, also upside down or on its side.</summary>
        public static int Turned(BlockShape shape, (int X, int Y, int Z) up, (int X, int Y, int Z) high)
            => Find(shape, d => BlockShapeFacts.Turn(d, 0, 1, 0) == up && BlockShapeFacts.Turn(d, 0, 0, 1) == high);

        /// <summary>A corner form resting on the side opposite <paramref name="up"/> with its two high sides toward
        /// <paramref name="a"/> and <paramref name="b"/>, in either order (the form is the same mirrored).</summary>
        public static int Corner(BlockShape shape, (int X, int Y, int Z) up, (int X, int Y, int Z) a, (int X, int Y, int Z) b)
            => Find(shape, d => BlockShapeFacts.Turn(d, 0, 1, 0) == up
                && ((BlockShapeFacts.Turn(d, 1, 0, 0) == a && BlockShapeFacts.Turn(d, 0, 0, 1) == b)
                    || (BlockShapeFacts.Turn(d, 1, 0, 0) == b && BlockShapeFacts.Turn(d, 0, 0, 1) == a)));

        private static int Find(BlockShape shape, Func<int, bool> fits)
        {
            for (int up = 0; up < 6; up++)
            {
                for (int yaw = 0; yaw < 4; yaw++)
                {
                    int descriptor = ShapeCode.Pack(shape, yaw, up);
                    if (fits(descriptor))
                    {
                        return descriptor;
                    }
                }
            }

            throw new ArgumentException($"{shape} cannot be turned that way.", nameof(shape));
        }
    }
}
