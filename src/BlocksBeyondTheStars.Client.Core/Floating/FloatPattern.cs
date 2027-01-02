// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Floating
{
    /// <summary>One stone of a floating item at rest: its place from the middle of the pattern (+z forward, +y up), how it is turned,
    /// its edges in metres, and the group it moves with.</summary>
    public readonly struct FloatStone
    {
        public FloatStone(Vector3 at, float roll, Vector3 size, int group)
        {
            At = at;
            Roll = roll;
            Size = size;
            Group = group;
        }

        public Vector3 At { get; }

        /// <summary>Its turn about the forward axis, in degrees.</summary>
        public float Roll { get; }

        public Vector3 Size { get; }

        public int Group { get; }
    }

    /// <summary>
    /// How the stones of a floating item stand (#4928): worked out from its data block (<see cref="HeldFloatProperties"/>) alone, so every
    /// client builds the same one from the item's key. It knows no time; what moves is <see cref="FloatMotion"/>, where it floats is
    /// <see cref="FloatPlaces"/>.
    /// </summary>
    public sealed class FloatPattern
    {
        // A cone: of every 13 stones 5 in the back ring, 4, 3, and one at the tip; each ring's share of the radius and its depth.
        private static readonly int[] ConeShare = { 5, 4, 3 };
        private static readonly float[] ConeRadius = { 1f, 0.70f, 0.39f, 0f };
        private static readonly float[] ConeDepth = { -0.87f, -0.17f, 0.48f, 1.13f };

        // What the figure shows instead of the eye's view: a small ring of bigger stones, or it could not be seen from behind.
        private const float FigureRingRadius = 0.5f, FigureRingSize = 1.33f, FigureTriangleRadius = 0.57f, FigureTriangleSize = 1.47f;

        private readonly FloatStone[] _stones;

        private FloatPattern(string kind, bool front, FloatStone[] stones, float radius, int groups)
        {
            Kind = kind;
            Front = front;
            _stones = stones;
            Radius = radius;
            Groups = groups;
            foreach (var s in stones)
            {
                Nose = Math.Max(Nose, s.At.Z + (s.Size.Z * 0.5f));
                Reach = Math.Max(Reach, new Vector2(s.At.X, s.At.Y).Length() + (Math.Max(s.Size.X, s.Size.Y) * 0.71f));
            }
        }

        /// <summary>One of the names in <see cref="HeldFloatProperties"/>.</summary>
        public string Kind { get; }

        /// <summary>It floats round the middle of the view; otherwise at the player's side.</summary>
        public bool Front { get; }

        public IReadOnlyList<FloatStone> Stones => _stones;

        /// <summary>From the middle to the outer stones.</summary>
        public float Radius { get; }

        /// <summary>How many groups turn by themselves.</summary>
        public int Groups { get; }

        /// <summary>How far the foremost stone reaches forward from the middle.</summary>
        public float Nose { get; }

        /// <summary>How far the stones reach sideways from the middle.</summary>
        public float Reach { get; }

        /// <summary>Its stones shoot one after the other (the ring, the triangle).</summary>
        public bool Shoots => Kind is HeldFloatProperties.Ring or HeldFloatProperties.Triangle;

        /// <summary>The pattern of <paramref name="shape"/>. <paramref name="figure"/>: as a figure carries it, seen from outside.</summary>
        public static FloatPattern Of(HeldFloatProperties shape, bool figure = false)
        {
            int count = Math.Min(HeldFloatProperties.MaxStones, Math.Max(1, shape.Stones));
            float radius = shape.Radius, size = shape.Size;
            bool front = shape.Place != HeldFloatProperties.Side;
            if (figure && shape.Pattern == HeldFloatProperties.Ring)
            {
                (radius, size) = (radius * FigureRingRadius, size * FigureRingSize);
            }
            else if (figure && shape.Pattern == HeldFloatProperties.Triangle)
            {
                (radius, size) = (radius * FigureTriangleRadius, size * FigureTriangleSize);
            }

            int groups = 1;
            var stones = new List<FloatStone>(count);
            switch (shape.Pattern)
            {
                case HeldFloatProperties.Cone:
                    groups = ConeShare.Length + 1;
                    Cone(stones, count, radius, size);
                    break;
                case HeldFloatProperties.Eye:
                    Eye(stones, count, radius, size);
                    break;
                case HeldFloatProperties.Orbit:
                    for (int i = 0; i < count; i++)
                    {
                        double a = i * Math.PI * 2.0 / count;
                        stones.Add(new FloatStone(new Vector3(radius * (float)Math.Sin(a), 0f, radius * (float)Math.Cos(a)), 0f, new Vector3(size), 0));
                    }

                    break;
                case HeldFloatProperties.Pump:
                    Round(stones, count, radius, 0f, new Vector3(size, size, size * 1.3f), 0);
                    break;
                case HeldFloatProperties.Triangle:
                    Round(stones, count, radius, 0f, new Vector3(size, size, size * 1.3f), 0);
                    break;
                default: // the ring, and a pattern this client does not know yet
                    Round(stones, count, radius, 0f, new Vector3(size, size, size * 1.5f), 0);
                    break;
            }

            return new FloatPattern(shape.Pattern, front, stones.ToArray(), radius, groups);
        }

        /// <summary>Stones side by side round the forward axis, the first one on top, clockwise for whoever holds them.</summary>
        private static void Round(List<FloatStone> to, int count, float radius, float z, Vector3 size, int group)
        {
            for (int i = 0; i < count; i++)
            {
                double a = i * Math.PI * 2.0 / count;
                to.Add(new FloatStone(new Vector3(radius * (float)Math.Sin(a), radius * (float)Math.Cos(a), z), -i * 360f / count, size, group));
            }
        }

        private static void Cone(List<FloatStone> to, int count, float radius, float size)
        {
            int left = count - 1; // the tip
            for (int ring = 0; ring < ConeShare.Length; ring++)
            {
                int here = ring == ConeShare.Length - 1 ? left : Math.Min(left, (int)Math.Round((count - 1) * ConeShare[ring] / 12.0));
                left -= here;
                Round(to, here, radius * ConeRadius[ring], radius * ConeDepth[ring], new Vector3(size), ring);
            }

            int tip = ConeShare.Length;
            to.Add(new FloatStone(new Vector3(0f, 0f, radius * ConeDepth[tip]), 45f, new Vector3(size * 0.8f, size * 0.8f, size * 1.7f), tip));
        }

        /// <summary>One big stone in the middle, the others along two bows over and under it, like lids half open.</summary>
        private static void Eye(List<FloatStone> to, int count, float radius, float size)
        {
            to.Add(new FloatStone(new Vector3(0f, 0f, size * 0.4f), 45f, new Vector3(size * 1.7f), 0));
            int over = count / 2;
            for (int i = 1; i < count; i++)
            {
                bool up = i <= over;
                int at = up ? i - 1 : i - 1 - over, row = up ? over : count - 1 - over;
                float side = row == 1 ? 0f : (at / (row - 1f) * 2f) - 1f; // −1 … 1 from corner to corner
                float angle = side * 52f;
                float x = radius * (float)Math.Sin(angle * Math.PI / 180.0), y = radius * (float)Math.Cos(angle * Math.PI / 180.0);
                to.Add(new FloatStone(new Vector3(x, up ? y : -y, 0f), up ? -angle : angle, new Vector3(size * 1.5f, size * 0.8f, size), 0));
            }
        }
    }
}
