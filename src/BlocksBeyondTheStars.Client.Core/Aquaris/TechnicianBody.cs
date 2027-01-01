// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Aquaris
{
    /// <summary>The five rigid bodies the living technician is made of.</summary>
    public enum TechnicianGroup
    {
        Eye,
        Collar,
        Halo,
        WingLeft,
        WingRight,
    }

    /// <summary>One stone of the technician: its middle measured from the pivot of its group, its size in metres and its turn.</summary>
    public readonly struct TechnicianStone
    {
        public TechnicianStone(TechnicianGroup group, Vector3 centre, Vector3 size, Quaternion turn)
        {
            Group = group;
            Centre = centre;
            Size = size;
            Turn = turn;
        }

        public TechnicianGroup Group { get; }

        public Vector3 Centre { get; }

        public Vector3 Size { get; }

        public Quaternion Turn { get; }
    }

    /// <summary>
    /// The shape of a living Grand Technician (#4924), after the three on the mural in the sunken ruins: a big round eye in a thick ring of
    /// stones, a loose halo of small ones around it and two short wings behind. 32 stones and the eye, all floating: nothing touches
    /// anything, and nothing touches the ground. Measured from the spot between the feet an ordinary figure would have, +z forward.
    /// </summary>
    public static class TechnicianBody
    {
        /// <summary>The server's look key of this figure (<c>NetNpc.Look</c>).</summary>
        public const string LookKey = "aquaris";

        /// <summary>The height of the eye's middle over the ground.</summary>
        public const float EyeHeight = 1.40f;

        /// <summary>The eye's width and height.</summary>
        public const float EyeWidth = 0.60f;

        /// <summary>The eye's depth.</summary>
        public const float EyeDepth = 0.40f;

        public const int CollarStones = 10;
        public const int HaloStones = 12;
        public const int WingStones = 5;

        /// <summary>How many groups there are.</summary>
        public const int Groups = 5;

        /// <summary>The eye's cut edges: a regular octagon from the front, a low dome from the side.</summary>
        public static readonly Vector3 EyeCut = new Vector3(EyeWidth * 0.2929f, EyeWidth * 0.2929f, 0.12f);

        // A wing's stones: where its feather starts (beside the eye's middle), which way it points, how far out the stone lies, its size
        // along, across and through the feather. The right wing; the left one is its mirror image.
        private static readonly (float X, float Y, float Degrees, float Out, float Long, float Wide, float Deep)[] Feathers =
        {
            (0.40f, 0.16f, 52f, 0.13f, 0.22f, 0.13f, 0.11f),
            (0.40f, 0.16f, 52f, 0.37f, 0.20f, 0.11f, 0.09f),
            (0.43f, 0.01f, 20f, 0.10f, 0.20f, 0.13f, 0.11f),
            (0.43f, 0.01f, 20f, 0.32f, 0.17f, 0.11f, 0.09f),
            (0.42f, -0.15f, -14f, 0.13f, 0.21f, 0.12f, 0.10f),
        };

        private static readonly TechnicianStone[] All = Build();

        /// <summary>Every stone without the eye: the collar, the halo, the left and the right wing.</summary>
        public static IReadOnlyList<TechnicianStone> Stones => All;

        /// <summary>Whether an NPC's look key asks for this figure.</summary>
        public static bool Is(string? look) => look == LookKey;

        /// <summary>The point a group turns about, from the feet.</summary>
        public static Vector3 Pivot(TechnicianGroup group) => group switch
        {
            TechnicianGroup.WingLeft => new Vector3(-0.40f, EyeHeight + 0.02f, -0.24f),
            TechnicianGroup.WingRight => new Vector3(0.40f, EyeHeight + 0.02f, -0.24f),
            _ => new Vector3(0f, EyeHeight, 0f),
        };

        private static TechnicianStone[] Build()
        {
            var stones = new List<TechnicianStone>(CollarStones + HaloStones + (2 * WingStones));
            for (int i = 0; i < CollarStones; i++)
            {
                float a = MathF.PI * 2f * (i + 0.5f) / CollarStones;
                stones.Add(new TechnicianStone(TechnicianGroup.Collar, Around(a, 0.46f, 0f), new Vector3(0.22f, 0.20f, 0.26f), Facing(a)));
            }

            for (int i = 0; i < HaloStones; i++)
            {
                float a = (MathF.PI * 2f * i / HaloStones) + 0.13f;
                float size = 0.10f + (0.01f * ((i * 7) % 4));
                float lean = 0.28f * MathF.Sin(i * 2.9f);
                stones.Add(new TechnicianStone(TechnicianGroup.Halo, Around(a, 0.73f + (0.03f * MathF.Sin(i * 2.4f)), -0.02f + (0.05f * MathF.Sin(i * 1.7f))),
                    new Vector3(size * 1.15f, size, size), Facing(a + lean)));
            }

            for (int side = -1; side <= 1; side += 2)
            {
                var group = side < 0 ? TechnicianGroup.WingLeft : TechnicianGroup.WingRight;
                var pivot = Pivot(group);
                foreach (var f in Feathers)
                {
                    float a = f.Degrees * MathF.PI / 180f;
                    var at = new Vector3(side * (f.X + (MathF.Cos(a) * f.Out)), EyeHeight + f.Y + (MathF.Sin(a) * f.Out), -0.27f - (0.35f * f.Out));
                    // Along the feather, and its end a little further back than its start.
                    var turn = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, side * 0.34f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, side * a));
                    stones.Add(new TechnicianStone(group, at - pivot, new Vector3(f.Long, f.Wide, f.Deep), turn));
                }
            }

            return stones.ToArray();
        }

        /// <summary>A point on a ring seen from the front, <paramref name="a"/> from the top.</summary>
        private static Vector3 Around(float a, float radius, float z) => new Vector3(radius * MathF.Sin(a), radius * MathF.Cos(a), z);

        /// <summary>The turn that lays a stone's up side away from the middle of the ring.</summary>
        private static Quaternion Facing(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -a);
    }
}
